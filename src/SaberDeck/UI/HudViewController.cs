using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.ViewControllers;
using SaberDeck.Core.Actions;
using SaberDeck.Core.Config;
using SaberDeck.Core.Localization;
using SaberDeck.Core.Obs;
using UnityEngine;
using Zenject;

namespace SaberDeck.UI
{
    /// <summary>One status line during songs. Updates once per second from the cached snapshot only (no OBS requests).</summary>
    [ViewDefinition("SaberDeck.UI.Views.saberdeck-hud.bsml")]
    internal sealed class HudViewController : BSMLAutomaticViewController
    {
        private ObsController _obs = null!;
        private ObsConnectionManager _connection = null!;
        private ActionsService _actions = null!;
        private Localizer _loc = null!;
        private ConfigStore _config = null!;
        private ObsMonitor _monitor = null!;
        private bool _active;
        private string MeterOwner => "hudmeter-" + GetInstanceID();
        /// <summary>Menu HUD and in-game HUD request statistics independently.</summary>
        private string StatsOwner => "hud-" + GetInstanceID();
        private string _shown = string.Empty;

        private LanguageService? _language;

        [Inject]
        public void Construct(ObsController obs, ObsConnectionManager connection, ActionsService actions, Localizer loc, ConfigStore config, ObsMonitor monitor,
            [InjectOptional] LanguageService? language)
        {
            _language = language;
            _monitor = monitor;
            _config = config;
            _obs = obs;
            _connection = connection;
            _actions = actions;
            _loc = loc;
        }

        protected override void DidActivate(bool firstActivation, bool addedToHierarchy, bool screenSystemEnabling)
        {
            base.DidActivate(firstActivation, addedToHierarchy, screenSystemEnabling);
            _active = true;
            _language?.Refresh(); // the game language may have changed since the HUD was built
            if (_config.Current.Hud.Content.AnyStats) _obs.SetStatisticsWanted(StatsOwner, true);
            if (_config.Current.Hud.ShowMicLevel) _monitor.SetMetersWanted(MeterOwner, true);
            StartTick();
        }

        private Coroutine? _tick;

        private void StartTick()
        {
            if (_tick != null) StopCoroutine(_tick);
            _tick = StartCoroutine(Tick());
        }

        // The menu HUD is hidden (SetActive false) during songs. Unity stops coroutines then, but the view stays
        // "activated" – without this the HUD would show frozen text (old language, old timers) afterwards.
        private void OnEnable()
        {
            if (!_active) return;
            _language?.Refresh();
            _shown = string.Empty;
            StartTick();
        }

        private void OnDisable() => _tick = null;

        protected override void DidDeactivate(bool removedFromHierarchy, bool screenSystemDisabling)
        {
            _active = false;
            _obs.SetStatisticsWanted(StatsOwner, false);
            _monitor.SetMetersWanted(MeterOwner, false);
            base.DidDeactivate(removedFromHierarchy, screenSystemDisabling);
        }

        private IEnumerator Tick()
        {
            var slow = new WaitForSecondsRealtime(1f);
            var fast = new WaitForSecondsRealtime(0.1f); // the mic level needs a fast refresh
            while (_active)
            {
                var wait = _config.Current.Hud.ShowMicLevel ? fast : slow;
                var text = Build();
                if (text != _shown)
                {
                    _shown = text;
                    NotifyPropertyChanged(nameof(HudText));
                }
                yield return wait;
            }
        }

        [UIValue("HudText")] private string HudText => _shown;

        private static string C(string color, string text) => "<color=" + color + ">" + text + "</color>";

        private string Build()
        {
            var show = _config.Current.Hud.Content;
            var lines = new List<string>();
            var status = WarningTag() + StatusLine(show);
            if (status.Length > 0) lines.Add(status);
            if (show.AnyStats) lines.Add("<size=85%>" + StatsLine(show) + "</size>");
            if (_config.Current.Hud.ShowMicLevel) lines.Add(MicLine());
            return string.Join("\n", lines);
        }

        private string StatusLine(HudContentConfig show)
        {
            if (_connection.State != ObsConnectionState.Connected)
                return show.ShowConnection ? C("#FFD166", "OBS: " + _loc.Get("state.disconnected")) : string.Empty;
            var snap = _obs.Snapshot;
            var parts = new List<string>();
            if (show.ShowConnection) parts.Add(snap.IsStale ? C("#FFD166", "OBS ?") : C("#5BE37D", "OBS"));
            if (show.ShowStream && snap.Stream.Active) parts.Add(C("#FF6B6B", "<b>" + _loc.Get("dash.live") + "</b>" + Time(snap.Stream)));
            if (show.ShowRecord && snap.Record.Active)
                parts.Add(snap.Record.Paused
                    ? C("#FFD166", _loc.Get("astate.rec_paused"))
                    : C("#FF6B6B", "<b>REC</b>" + Time(snap.Record)));
            if (show.ShowPrivacy && _actions.Privacy.Active) parts.Add(C("#FF6B6B", "<b>" + _loc.Get("privacy.title").ToUpperInvariant() + "</b>"));
            return string.Join(C("#A0A0A0", " | "), parts);
        }

        /// <summary>Short red tag in front of the status line while OBS reports stream problems.</summary>
        private string WarningTag()
        {
            if (!_config.Current.Hud.StreamWarnings) return string.Empty;
            var w = _monitor.Warnings;
            if (w == StreamWarning.None) return string.Empty;
            var parts = new List<string>();
            if ((w & StreamWarning.Reconnecting) != 0) parts.Add(_loc.Get("warn.reconnecting"));
            if ((w & StreamWarning.Congestion) != 0) parts.Add(_loc.Get("warn.congestion"));
            if ((w & StreamWarning.SkippedFrames) != 0) parts.Add(_loc.Get("warn.frames"));
            return C("#FF4D4D", "<b>!! " + string.Join(" / ", parts) + "</b>") + C("#A0A0A0", " | ");
        }

        private const int MeterSegments = 20;

        /// <summary>"MIC ||||||||||        -18 dB": green up to -20 dB, yellow up to -6 dB, red above (too loud).</summary>
        private string MicLine()
        {
            var input = ResolveMic();
            if (input == null) return C("#A0A0A0", "MIC: " + _loc.Get("hud.mic_choose"));
            var label = "MIC";
            if (_connection.State != ObsConnectionState.Connected) return C("#A0A0A0", label + " -");
            var audio = _obs.Snapshot.AudioInputs.FirstOrDefault(a => a.Matches(input.Name, input.Uuid));
            if (audio != null && audio.Muted) return C("#FF6B6B", "<b>" + label + " " + _loc.Get("astate.muted") + "</b>");
            if (!_monitor.TryGetLevel(input.Name, input.Uuid, out var level) || (DateTime.UtcNow - level.Utc).TotalSeconds > 1.5)
                return C("#A0A0A0", label + " -");
            var lit = (int)Math.Round((level.PeakDb - ObsMonitor.SilenceDb) / -ObsMonitor.SilenceDb * MeterSegments);
            lit = Math.Max(0, Math.Min(MeterSegments, lit));
            var sb = new System.Text.StringBuilder();
            sb.Append(label).Append(' ');
            for (var i = 0; i < MeterSegments; i++)
            {
                var db = ObsMonitor.SilenceDb + (i + 1) * (-ObsMonitor.SilenceDb / MeterSegments);
                var color = i >= lit ? "#40404A" : db > -6 ? "#FF4D4D" : db > -20 ? "#FFD166" : "#5BE37D";
                sb.Append("<color=").Append(color).Append(">|</color>");
            }
            var dbText = level.PeakDb <= ObsMonitor.SilenceDb ? "-inf" : level.PeakDb.ToString("0", CultureInfo.InvariantCulture);
            sb.Append(' ').Append(level.PeakDb > -3 ? C("#FF4D4D", "<b>" + dbText + " dB</b>") : C("#D0D0D0", dbText + " dB"));
            return sb.ToString();
        }

        private InputRef? ResolveMic() => MainMic.Resolve(_config.Current, _obs.Snapshot);

        private string StatsLine(HudContentConfig show)
        {
            var s = _obs.Snapshot.Stats;
            if (s == null || _connection.State != ObsConnectionState.Connected) return C("#A0A0A0", _loc.Get("stats.header") + ": -");
            var ci = _loc.Culture;
            var parts = new List<string>();
            if (show.ShowFps) parts.Add("FPS " + (s.ActiveFps?.ToString("0", ci) ?? "-"));
            if (show.ShowCpu) parts.Add("CPU " + (s.CpuUsage != null ? s.CpuUsage.Value.ToString("0.0", ci) + "%" : "-"));
            if (show.ShowBitrate) parts.Add(s.StreamKbps != null ? s.StreamKbps.Value.ToString("0", ci) + " kbit/s" : "- kbit/s");
            if (show.ShowFrames)
            {
                // Stream drops while live, otherwise encoder + render skips.
                long skipped, total;
                if (s.StreamTotalFrames != null && s.StreamTotalFrames > 0) { skipped = s.StreamSkippedFrames ?? 0; total = s.StreamTotalFrames.Value; }
                else { skipped = (s.OutputSkippedFrames ?? 0) + (s.RenderSkippedFrames ?? 0); total = Math.Max(1, (s.OutputTotalFrames ?? 0) + (s.RenderTotalFrames ?? 0)); }
                var pct = skipped * 100.0 / total;
                var text = _loc.Get("hud.dropped") + " " + skipped.ToString(CultureInfo.InvariantCulture) + " (" + pct.ToString("0.0", ci) + "%)";
                parts.Add(skipped > 0 ? C("#FFD166", text) : text);
            }
            return C("#D0D0D0", string.Join("  ", parts));
        }

        private static string Time(ObsOutputStatus status)
        {
            var d = status.DurationAt(DateTime.UtcNow);
            if (d == null) return string.Empty;
            return " " + ((int)d.Value.TotalHours).ToString("0", CultureInfo.InvariantCulture) + ":" +
                   d.Value.Minutes.ToString("00", CultureInfo.InvariantCulture) + ":" + d.Value.Seconds.ToString("00", CultureInfo.InvariantCulture);
        }
    }
}

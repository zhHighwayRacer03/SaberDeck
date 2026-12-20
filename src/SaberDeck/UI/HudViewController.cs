using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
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
        private bool _active;
        /// <summary>Menu HUD and in-game HUD request statistics independently.</summary>
        private string StatsOwner => "hud-" + GetInstanceID();
        private string _shown = string.Empty;

        [Inject]
        public void Construct(ObsController obs, ObsConnectionManager connection, ActionsService actions, Localizer loc, ConfigStore config)
        {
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
            if (_config.Current.Hud.Content.AnyStats) _obs.SetStatisticsWanted(StatsOwner, true);
            StartCoroutine(Tick());
        }

        protected override void DidDeactivate(bool removedFromHierarchy, bool screenSystemDisabling)
        {
            _active = false;
            _obs.SetStatisticsWanted(StatsOwner, false);
            base.DidDeactivate(removedFromHierarchy, screenSystemDisabling);
        }

        private IEnumerator Tick()
        {
            var wait = new WaitForSecondsRealtime(1f);
            while (_active)
            {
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
            var status = StatusLine(show);
            if (!show.AnyStats) return status;
            var stats = StatsLine(show);
            return status.Length == 0 ? stats : status + "\n<size=85%>" + stats + "</size>";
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

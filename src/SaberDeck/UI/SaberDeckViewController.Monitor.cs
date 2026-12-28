using System;
using System.Linq;
using System.Threading.Tasks;
using BeatSaberMarkupLanguage.Attributes;
using SaberDeck.Core.Config;
using SaberDeck.Core.Obs;
using SaberDeck.Platform;
using UnityEngine;
using Zenject;

namespace SaberDeck.UI
{
    /// <summary>Mic level and stream warnings (Panel &amp; HUD tab) and chapter markers (Outputs tab).</summary>
    internal partial class SaberDeckViewController
    {
        private ObsMonitor _monitor = null!;
        private WarningHaptics _haptics = null!;

        [Inject]
        public void ConstructMonitor(ObsMonitor monitor, WarningHaptics haptics)
        {
            _monitor = monitor;
            _haptics = haptics;
        }

        private HudConfig HudCfg => _config.Current.Hud;

        private void OnActivateMonitor() => _monitor.ChapterSupportChanged += OnBackgroundChange;
        private void OnDeactivateMonitor() => _monitor.ChapterSupportChanged -= OnBackgroundChange;

        private void RefreshMonitor()
        {
            NotifyPropertyChanged(nameof(ChapterState));
            NotifyPropertyChanged(nameof(LblChaptersButton));
            NotifyPropertyChanged(nameof(HudMicInputName));
        }

        private void ApplyLanguageMonitor()
        {
            SetSettingLabel(_tglHudMic, LblHudMic);
            SetSettingLabel(_tglHudWarnings, LblHudWarnings);
            SetSettingLabel(_tglHudHaptics, LblHudHaptics);
            SetSettingLabel(_tglFollowRotation, LblFollowRotation);
            SetButtonLabel(_btnHapticsTest, LblHapticsTest);
            SetButtonLabel(_btnChapters, LblChaptersButton);
            foreach (var name in new[] { nameof(LblHudMicInput), nameof(LblChapters), nameof(ChapterState), nameof(HudMicInputName) })
                NotifyPropertyChanged(name);
        }

        [UIObject("tglHudMic")] private GameObject? _tglHudMic = null;
        [UIObject("tglHudWarnings")] private GameObject? _tglHudWarnings = null;
        [UIObject("tglHudHaptics")] private GameObject? _tglHudHaptics = null;
        [UIObject("btnHapticsTest")] private GameObject? _btnHapticsTest = null;
        [UIObject("btnChapters")] private GameObject? _btnChapters = null;
        [UIObject("tglFollowRotation")] private GameObject? _tglFollowRotation = null;

        [UIValue("FollowRotation")]
        private bool FollowRotation { get => _config.Current.Ui.FollowRotation; set { _config.Current.Ui.FollowRotation = value; SaveDisplay(); } }
        [UIValue("LblFollowRotation")] private string LblFollowRotation => _loc.Get("display.follow_rotation");
        [UIValue("HintFollowRotation")] private string HintFollowRotation => _loc.Get("display.follow_rotation_hint");

        // ---------- mic level ----------

        [UIValue("HudShowMic")]
        private bool HudShowMic
        {
            get => HudCfg.ShowMicLevel;
            set
            {
                HudCfg.ShowMicLevel = value;
                SaveDisplayNow();
            }
        }

        /// <summary>Main microphone (Settings tab). Index 0 = automatic (first microphone), then the audio inputs OBS reports.</summary>
        private void StepMicInput(int delta)
        {
            var inputs = _obs.Snapshot.AudioInputs;
            if (inputs.Count == 0)
            {
                SetSettingsMessage(Warn(_loc.Get("hud.mic_no_inputs")));
                return;
            }
            var current = _config.Current.MainMic;
            var index = current == null ? 0 : inputs.ToList().FindIndex(i => i.Matches(current.Name, current.Uuid)) + 1;
            index = Mod(index + delta, inputs.Count + 1);
            _config.Current.MainMic = index == 0 ? null : new InputRef { Name = inputs[index - 1].Name, Uuid = inputs[index - 1].Uuid };
            _config.Save();
            SetSettingsMessage(string.Empty);
            NotifyPropertyChanged(nameof(HudMicInputName));
        }

        [UIAction("MicInputPrev")] private void MicInputPrev() => StepMicInput(-1);
        [UIAction("MicInputNext")] private void MicInputNext() => StepMicInput(1);

        [UIValue("HudMicInputName")]
        private string HudMicInputName
        {
            get
            {
                if (_config.Current.MainMic != null) return Escape(_config.Current.MainMic.Name);
                var auto = MainMic.Resolve(_config.Current, _obs.Snapshot);
                return Color(Grey, _loc.Get("hud.mic_auto") + (auto != null ? ": " + Escape(auto.Name) : string.Empty));
            }
        }

        // ---------- stream warnings ----------

        [UIValue("HudWarnings")] private bool HudWarnings { get => HudCfg.StreamWarnings; set { HudCfg.StreamWarnings = value; SaveDisplayNow(); } }
        [UIValue("HudHaptics")] private bool HudHaptics { get => HudCfg.WarningHaptics; set { HudCfg.WarningHaptics = value; SaveDisplayNow(); } }

        [UIAction("HapticsTestClicked")]
        private void HapticsTestClicked()
        {
            _haptics.Play();
            SetDisplayMessage(Color(Green, _loc.Get("hud.haptics_tested")));
        }

        private void SetDisplayMessage(string text)
        {
            _displayMessage = text;
            NotifyPropertyChanged(nameof(DisplayMessage));
        }

        // ---------- chapters ----------

        [UIValue("ChapterState")]
        private string ChapterState
        {
            get
            {
                if (!_config.Current.Recording.ChapterPerSong) return Color(Grey, _loc.Get("chapters.state_off"));
                switch (_monitor.ChapterSupport)
                {
                    case ChapterSupport.Supported: return Color(Green, _loc.Format("chapters.state_on", FormatName(_monitor.RecordFormat)));
                    case ChapterSupport.Unknown: return Warn(_loc.Get("chapters.state_unchecked"));
                    default: return Error(_loc.Get("chapters.state_unsupported"));
                }
            }
        }

        private static string FormatName(string? format)
        {
            switch ((format ?? string.Empty).ToLowerInvariant())
            {
                case "hybrid_mp4": return "Hybrid MP4";
                case "hybrid_mov": return "Hybrid MOV";
                default: return string.IsNullOrEmpty(format) ? "?" : format!;
            }
        }

        [UIAction("ChaptersClicked")]
        private void ChaptersClicked()
        {
            if (_config.Current.Recording.ChapterPerSong)
            {
                _config.Current.Recording.ChapterPerSong = false;
                _config.Save();
                SetOutputsMessage(Color(Green, _loc.Get("chapters.turned_off")));
                RefreshMonitor();
                return;
            }
            if (!CanAct)
            {
                SetOutputsMessage(Error(_loc.Get("chapters.connect_first")));
                return;
            }
            SetOutputsMessage(Color(Yellow, _loc.Get("chapters.checking")));
            _ = EnableChaptersAsync();
        }

        /// <summary>Switches chapters on only after OBS confirmed that its recording format supports them.</summary>
        private async Task EnableChaptersAsync()
        {
            var support = await _monitor.CheckChapterSupportAsync().ConfigureAwait(false);
            await MainThread.Run(() =>
            {
                switch (support)
                {
                    case ChapterSupport.Supported:
                        _config.Current.Recording.ChapterPerSong = true;
                        _config.Save();
                        SetOutputsMessage(Color(Green, _loc.Format("chapters.turned_on", FormatName(_monitor.RecordFormat))));
                        break;
                    case ChapterSupport.ObsTooOld:
                        SetOutputsMessage(Error(_loc.Get("chapters.obs_too_old")));
                        break;
                    case ChapterSupport.WrongFormat:
                        SetOutputsMessage(Error(_loc.Format("chapters.wrong_format", FormatName(_monitor.RecordFormat))));
                        break;
                    case ChapterSupport.NotReadable:
                        SetOutputsMessage(Error(_loc.Get("chapters.not_readable")));
                        break;
                    default:
                        SetOutputsMessage(Error(_loc.Get("chapters.connect_first")));
                        break;
                }
                RefreshMonitor();
            }).ConfigureAwait(false);
        }

        // ---------- labels ----------

        [UIValue("LblHudMic")] private string LblHudMic => _loc.Get("hud.mic");
        [UIValue("HintHudMic")] private string HintHudMic => _loc.Get("hud.mic_hint");
        [UIValue("LblHudMicInput")] private string LblHudMicInput => _loc.Get("settings.main_mic");
        [UIValue("HintMainMic")] private string HintMainMic => _loc.Get("settings.main_mic_hint");
        [UIValue("LblHudWarnings")] private string LblHudWarnings => _loc.Get("hud.warnings");
        [UIValue("HintHudWarnings")] private string HintHudWarnings => _loc.Get("hud.warnings_hint");
        [UIValue("LblHudHaptics")] private string LblHudHaptics => _loc.Get("hud.haptics");
        [UIValue("HintHudHaptics")] private string HintHudHaptics => _loc.Get("hud.haptics_hint");
        [UIValue("LblHapticsTest")] private string LblHapticsTest => _loc.Get("hud.haptics_test");
        [UIValue("LblChapters")] private string LblChapters => _loc.Get("chapters.label");
        [UIValue("HintChapters")] private string HintChapters => _loc.Get("chapters.hint");
        [UIValue("LblChaptersButton")] private string LblChaptersButton => _loc.Get(_config.Current.Recording.ChapterPerSong ? "chapters.button_off" : "chapters.button_on");
    }
}

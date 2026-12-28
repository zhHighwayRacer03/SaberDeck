using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Components;
using BeatSaberMarkupLanguage.Components.Settings;
using BeatSaberMarkupLanguage.ViewControllers;
using HMUI;
using SaberDeck.Core.Config;
using SaberDeck.Core.Localization;
using SaberDeck.Core.Logging;
using SaberDeck.Core.Obs;
using SaberDeck.Platform;
using UnityEngine;
using Zenject;

namespace SaberDeck.UI
{
    /// <summary>Main SaberDeck screen: Dashboard, Scenes and Settings. Only implemented categories are shown.
    /// All OBS callbacks arrive on background threads and are coalesced onto Unity's main thread.</summary>
    [ViewDefinition("SaberDeck.UI.Views.saberdeck-main.bsml")]
    internal sealed partial class SaberDeckViewController : BSMLAutomaticViewController
    {
        private const string Green = "#5BE37D";
        private const string Yellow = "#FFD166";
        private const string Red = "#FF6B6B";
        private const string Grey = "#A0A0A0";

        private ObsController _obs = null!;
        private ObsConnectionManager _connection = null!;
        private ConfigStore _config = null!;
        private SecretStore _secrets = null!;
        private Localizer _loc = null!;
        private LanguageService _language = null!;
        private ILog _log = null!;

        private CoalescedMainThreadAction _refresh = null!;
        private string? _parsedLanguage;
        private string _scenesMessage = string.Empty;
        private string _settingsMessage = string.Empty;
        private string? _pendingSceneName;
        private List<ObsScene> _shownScenes = new List<ObsScene>();
        private string _shownScenesSignature = string.Empty;
        private bool _active;
        private CancellationTokenSource? _testCts;
        private VrKeyboard _keyboard = null!;

        [UIObject("tabDashboard")] private GameObject? _tabDashboard = null;
        [UIObject("tabScenes")] private GameObject? _tabScenes = null;
        [UIObject("tabSettings")] private GameObject? _tabSettings = null;
        [UIObject("btnConnect1")] private GameObject? _btnConnect1 = null;
        [UIObject("btnDisconnect1")] private GameObject? _btnDisconnect1 = null;
        [UIObject("btnTest1")] private GameObject? _btnTest1 = null;
        [UIObject("btnConnect2")] private GameObject? _btnConnect2 = null;
        [UIObject("btnDisconnect2")] private GameObject? _btnDisconnect2 = null;
        [UIObject("btnTest2")] private GameObject? _btnTest2 = null;
        [UIObject("btnRefresh")] private GameObject? _btnRefresh = null;
        [UIObject("btnEditHost")] private GameObject? _btnEditHost = null;
        [UIObject("btnEditPort")] private GameObject? _btnEditPort = null;
        [UIObject("btnEditPassword")] private GameObject? _btnEditPassword = null;
        [UIObject("btnClearPassword")] private GameObject? _btnClearPassword = null;
        [UIObject("tglUseAuth")] private GameObject? _tglUseAuth = null;
        [UIObject("tglAutoConnect")] private GameObject? _tglAutoConnect = null;
        [UIObject("tglAutoReconnect")] private GameObject? _tglAutoReconnect = null;
        [UIComponent("lstLanguage")] private ListSetting? _lstLanguage = null;

        [UIComponent("sceneList")]
        private CustomListTableData? _sceneList = null;

        [Inject]
        public void Construct(ObsController obs, ObsConnectionManager connection, ConfigStore config, SecretStore secrets,
            Localizer loc, LanguageService language, ILog log)
        {
            _obs = obs;
            _connection = connection;
            _config = config;
            _secrets = secrets;
            _loc = loc;
            _language = language;
            _log = log;
            _refresh = new CoalescedMainThreadAction(RefreshAll);
            _keyboard = new VrKeyboard(loc, log);
        }

        // ---------- lifecycle ----------

        protected override void DidActivate(bool firstActivation, bool addedToHierarchy, bool screenSystemEnabling)
        {
            _language.Refresh();
            base.DidActivate(firstActivation, addedToHierarchy, screenSystemEnabling);
            if (firstActivation)
            {
                _keyboard = BuildKeyboard();
                ScrollKeeper.AttachAll(gameObject, _log); // settings lists keep their scroll position when rows change
                _parsedLanguage = _loc.CurrentLanguage;
                _currentTab = 0;
            }
            else if (_parsedLanguage != _loc.CurrentLanguage)
            {
                ApplyLanguageInPlace();
            }

            _active = true;
            _obs.SnapshotChanged += OnBackgroundChange;
            _obs.ReplaySaved += OnReplaySaved;
            _connection.StateChanged += OnBackgroundChange;
            _language.LanguageChanged += OnLanguageChanged;
            OnActivateActions();
            OnActivateStreamerBot();
            OnActivateMonitor();
            if (_secrets.DecryptionFailed) _settingsMessage = Warn(_loc.Get("settings.password_decrypt_failed"));
            ShowTab(_currentTab); // also refreshes everything
            StartCoroutine(TickWhileActive());
        }

        protected override void DidDeactivate(bool removedFromHierarchy, bool screenSystemDisabling)
        {
            _active = false;
            _obs.SnapshotChanged -= OnBackgroundChange;
            _obs.ReplaySaved -= OnReplaySaved;
            _obs.SetStatisticsWanted(false);
            _connection.StateChanged -= OnBackgroundChange;
            _language.LanguageChanged -= OnLanguageChanged;
            OnDeactivateActions();
            OnDeactivateStreamerBot();
            OnDeactivateMonitor();
            _testCts?.Cancel();
            base.DidDeactivate(removedFromHierarchy, screenSystemDisabling);
        }

        private void OnBackgroundChange() => _refresh.Request();

        private void OnLanguageChanged()
        {
            if (_active && _parsedLanguage != _loc.CurrentLanguage) ApplyLanguageInPlace();
        }

        /// <summary>Switches every label to the current language without re-parsing the view,
        /// so the user stays on the tab they are on.</summary>
        private void ApplyLanguageInPlace()
        {
            ScrollKeeper.HoldAll(gameObject); // many texts change length at once: keep the settings list where it is
            try
            {
                RefreshTabTexts();

                SetButtonLabel(_btnConnect1, LblConnect);
                SetButtonLabel(_btnConnect2, LblConnect);
                SetButtonLabel(_btnDisconnect1, LblDisconnect);
                SetButtonLabel(_btnDisconnect2, LblDisconnect);
                SetButtonLabel(_btnTest1, LblTest);
                SetButtonLabel(_btnTest2, LblTest);
                SetButtonLabel(_btnRefresh, LblRefresh);
                SetButtonLabel(_btnRefreshAudio, LblRefresh);
                SetButtonLabel(_btnRefreshSources, LblRefresh);
                SetButtonLabel(_btnEditHost, LblEdit);
                SetButtonLabel(_btnEditPort, LblEdit);
                SetButtonLabel(_btnEditPassword, LblEdit);
                SetButtonLabel(_btnClearPassword, LblClearPassword);

                SetSettingLabel(_tglUseAuth, LblUseAuth);
                SetSettingLabel(_tglAutoConnect, LblAutoConnect);
                SetSettingLabel(_tglAutoReconnect, LblAutoReconnect);
                ApplyLanguageObsTabs();
                ApplyLanguageActions();
                ApplyLanguageStreamerBot();
                ApplyLanguageAbout();
                ApplyLanguageMonitor();
                if (_lstLanguage != null)
                {
                    SetSettingLabel(_lstLanguage.gameObject, LblLanguage);
                    _lstLanguage.ReceiveValue(); // re-run the formatter ("Follow game (...)")
                }

                foreach (var name in new[] { nameof(LblHost), nameof(LblPort), nameof(LblPassword), nameof(HostDisplay),
                             nameof(PortDisplay), nameof(PasswordDisplay) })
                    NotifyPropertyChanged(name);

                _keyboard.Destroy();
                _keyboard = BuildKeyboard();
                _shownScenesSignature = string.Empty;
                _settingsMessage = string.Empty;
                _scenesMessage = string.Empty;
                _parsedLanguage = _loc.CurrentLanguage;
                RefreshAll();
                _log.Info("UI switched to language '" + _loc.CurrentLanguage + "'.");
            }
            catch (Exception ex)
            {
                _log.Error("Switching the UI language failed.", ex);
            }
        }

        private static void SetButtonLabel(GameObject? button, string text)
        {
            if (button == null) return;
            var tmp = button.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
            if (tmp != null) tmp.text = text;
        }

        /// <summary>BSML settings show their label in a child TextMeshPro named "NameText".</summary>
        private static void SetSettingLabel(GameObject? setting, string text)
        {
            if (setting == null) return;
            foreach (var tmp in setting.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true))
            {
                if (tmp.gameObject.name == "NameText")
                {
                    tmp.text = text;
                    return;
                }
            }
        }

        private VrKeyboard BuildKeyboard()
        {
            var keyboard = new VrKeyboard(_loc, _log);
            try
            {
                keyboard.Build(gameObject);
            }
            catch (Exception ex)
            {
                _log.Error("Could not build the SaberDeck keyboard.", ex);
            }
            return keyboard;
        }

        /// <summary>1 Hz refresh while visible so the stream/recording duration and retry countdown tick.</summary>
        private IEnumerator TickWhileActive()
        {
            var wait = new WaitForSecondsRealtime(1f);
            while (_active)
            {
                yield return wait;
                if (!_active) break;
                // Statistics are only requested from OBS while the dashboard is actually visible.
                _obs.SetStatisticsWanted(_tabDashboard != null && _tabDashboard.activeInHierarchy);
                RefreshTexts();
            }
        }

        private void RefreshAll()
        {
            if (!_active) return;
            RefreshTexts();
            RefreshSceneList();
            RefreshObsTabs();
            RefreshActions();
        }

        private void RefreshTexts()
        {
            NotifyPropertyChanged(nameof(StatusLine));
            NotifyPropertyChanged(nameof(DashboardText));
            NotifyPropertyChanged(nameof(ScenesHeader));
            NotifyPropertyChanged(nameof(ScenesMessage));
            NotifyPropertyChanged(nameof(SettingsMessage));
            RefreshObsTabTexts();
            RefreshActionButtons();
            RefreshActionTexts();
            RefreshStreamerBot();
            RefreshMonitor();
        }

        // ---------- tabs (BSML tab-selector handles visibility) ----------

        [UIValue("TabDashboard")] private string TabDashboard => _loc.Get("tab.dashboard");
        [UIValue("TabScenes")] private string TabScenes => _loc.Get("tab.scenes");
        [UIValue("TabSettings")] private string TabSettings => _loc.Get("tab.settings");
        [UIValue("TabAudio")] private string TabAudio => _loc.Get("tab.audio");
        [UIValue("TabSources")] private string TabSources => _loc.Get("tab.sources");
        [UIValue("TabOutputs")] private string TabOutputs => _loc.Get("tab.outputs");

        // ---------- status / dashboard ----------

        private static string Color(string color, string text) => "<color=" + color + ">" + text + "</color>";
        private static string Warn(string text) => Color(Yellow, text);
        private static string Error(string text) => Color(Red, text);
        private static string Escape(string text) => "<noparse>" + text.Replace("</noparse>", "") + "</noparse>";

        private string ConnectionText()
        {
            switch (_connection.State)
            {
                case ObsConnectionState.Connected:
                    return Color(Green, _loc.Get("state.connected"));
                case ObsConnectionState.Connecting:
                    return Color(Yellow, _loc.Get("state.connecting"));
                case ObsConnectionState.Reconnecting:
                    var retry = _connection.NextRetryUtc;
                    if (retry != null)
                    {
                        var seconds = Math.Max(0, (int)Math.Ceiling((retry.Value - DateTime.UtcNow).TotalSeconds));
                        return Color(Yellow, _loc.Format("state.reconnecting_in", seconds));
                    }
                    return Color(Yellow, _loc.Get("state.reconnecting"));
                case ObsConnectionState.AuthenticationFailed:
                    return Color(Red, _loc.Get("state.auth_failed"));
                default:
                    return Color(Grey, _loc.Get("state.disconnected"));
            }
        }

        private string StreamText(ObsSnapshot snap)
        {
            var pending = PendingText("stream");
            if (pending != null) return pending;
            if (!snap.Stream.Known) return Color(Grey, _loc.Get("dash.unknown"));
            if (!snap.Stream.Active) return Color(Grey, _loc.Get("dash.offline"));
            var label = snap.Stream.Reconnecting ? _loc.Get("dash.stream_reconnecting") : _loc.Get("dash.live");
            return Color(snap.Stream.Reconnecting ? Yellow : Red, "<b>" + label + "</b>") + Duration(snap.Stream);
        }

        private string RecordText(ObsSnapshot snap)
        {
            var pending = PendingText("record") ?? PendingText("pause");
            if (pending != null) return pending;
            if (!snap.Record.Known) return Color(Grey, _loc.Get("dash.unknown"));
            if (!snap.Record.Active) return Color(Grey, _loc.Get("dash.not_recording"));
            if (snap.Record.Paused) return Color(Yellow, _loc.Get("dash.record_paused")) + Duration(snap.Record);
            return Color(Red, "<b>" + _loc.Get("dash.recording") + "</b>") + Duration(snap.Record);
        }

        private static string Duration(ObsOutputStatus status)
        {
            var d = status.DurationAt(DateTime.UtcNow);
            if (d == null) return string.Empty;
            return "  " + ((int)d.Value.TotalHours).ToString("00", CultureInfo.InvariantCulture) + ":" +
                   d.Value.Minutes.ToString("00", CultureInfo.InvariantCulture) + ":" + d.Value.Seconds.ToString("00", CultureInfo.InvariantCulture);
        }

        [UIValue("StatusLine")]
        private string StatusLine
        {
            get
            {
                var snap = _obs.Snapshot;
                var sb = new StringBuilder();
                if (!_config.Current.Enabled) return Color(Grey, "<b>SaberDeck: " + _loc.Get("settings.mod_off_short") + "</b>");
                sb.Append("OBS: ").Append(ConnectionText());
                if (snap.HasData)
                {
                    var stale = snap.IsStale ? Color(Grey, " (?)") : string.Empty;
                    sb.Append("   |   ").Append(_loc.Get("dash.stream")).Append(": ").Append(StreamText(snap)).Append(stale);
                    sb.Append("   |   ").Append(_loc.Get("dash.record")).Append(": ").Append(RecordText(snap)).Append(stale);
                }
                if (_actions.Privacy.Active) sb.Append("   |   ").Append(Color(Red, "<b>" + _loc.Get("privacy.title") + "</b>"));
                return sb.ToString();
            }
        }

        [UIValue("DashboardText")]
        private string DashboardText
        {
            get
            {
                // Compact on purpose: the text must never run into the buttons below it.
                var snap = _obs.Snapshot;
                var sb = new StringBuilder();
                sb.Append("<b>").Append(_loc.Get("dash.connection")).Append(":</b> ").Append(ConnectionText()).Append('\n');
                var obs = _config.Current.Obs;
                var info = obs.Host + ":" + obs.Port.ToString(CultureInfo.InvariantCulture);
                if (snap.ObsVersion != null) info += "   " + _loc.Format("dash.obs_version", snap.ObsVersion, _connection.ObsWebSocketVersion ?? "?");
                sb.Append(Color(Grey, Escape(info))).Append('\n');
                if (_connection.LastErrorKey != null && _connection.State != ObsConnectionState.Connected)
                    sb.Append(Error(_loc.Get(_connection.LastErrorKey))).Append('\n');
                else if (snap.IsStale)
                    sb.Append(Warn(_loc.Get("dash.stale"))).Append('\n');
                else
                    sb.Append('\n');

                sb.Append("<b>").Append(_loc.Get("dash.current_scene")).Append(":</b> ")
                  .Append(snap.CurrentProgramScene != null ? Escape(snap.CurrentProgramScene) : _loc.Get("dash.none")).Append('\n');
                sb.Append("<b>").Append(_loc.Get("dash.stream")).Append(":</b> ").Append(StreamText(snap)).Append('\n');
                sb.Append("<b>").Append(_loc.Get("dash.record")).Append(":</b> ").Append(RecordText(snap));
                sb.Append('\n').Append(StatsText(snap));
                return sb.ToString();
            }
        }

        // ---------- scenes ----------

        [UIValue("ScenesHeader")]
        private string ScenesHeader
        {
            get
            {
                var snap = _obs.Snapshot;
                var header = "<b>" + _loc.Get("scenes.header") + "</b>";
                if (snap.IsStale) return header + "   " + Warn(_loc.Get("scenes.stale"));
                if (_connection.State != ObsConnectionState.Connected) return header + "   " + Color(Grey, _loc.Get("scenes.disconnected"));
                if (snap.HasData && snap.Scenes.Count == 0) return header + "   " + Color(Grey, _loc.Get("scenes.empty"));
                if (snap.StudioMode == true)
                    return header + "   " + Color(Yellow, _loc.Get("studio.active") + " - " + _loc.Get("studio.preview") + ": ") +
                           (snap.PreviewScene != null ? Escape(snap.PreviewScene) : _loc.Get("dash.none"));
                return header;
            }
        }

        [UIValue("ScenesMessage")] private string ScenesMessage => _scenesMessage;

        private void RefreshSceneList()
        {
            if (_sceneList == null) return;
            var snap = _obs.Snapshot;
            var activeSuffix = _loc.Get("scenes.active_suffix");
            var signature = string.Join("\u0001", snap.Scenes.Select(s => s.Name + (snap.IsCurrent(s) ? "*" : "") + (snap.IsPreview(s) ? "+" : ""))) + "|" + snap.IsStale + "|" + _loc.CurrentLanguage;
            if (signature == _shownScenesSignature) return;
            _shownScenesSignature = signature;
            _shownScenes = snap.Scenes.ToList();

            var data = new List<CustomListTableData.CustomCellInfo>(_shownScenes.Count);
            foreach (var scene in _shownScenes)
            {
                // Scene names come from OBS and are never translated; <noparse> keeps them literal.
                var text = Escape(scene.Name);
                if (snap.IsCurrent(scene)) text = Color(snap.IsStale ? Grey : Green, "<b>" + text + activeSuffix + "</b>");
                else if (snap.IsPreview(scene)) text = Color(snap.IsStale ? Grey : Yellow, text + " (" + _loc.Get("studio.preview") + ")");
                else if (snap.IsStale) text = Color(Grey, text);
                data.Add(new CustomListTableData.CustomCellInfo(text, null, null));
            }
            _sceneList.Data = data;
            _sceneList.TableView.ReloadDataKeepingPosition();

            if (_pendingSceneName != null && snap.CurrentProgramScene == _pendingSceneName)
            {
                _scenesMessage = Color(Green, _loc.Format("scenes.switched", Escape(_pendingSceneName)));
                _pendingSceneName = null;
                NotifyPropertyChanged(nameof(ScenesMessage));
            }
        }

        [UIAction("SceneSelected")]
        private void SceneSelected(TableView tableView, int row)
        {
            tableView.ClearSelection();
            if (row < 0 || row >= _shownScenes.Count) return;
            var snap = _obs.Snapshot;
            if (_connection.State != ObsConnectionState.Connected || snap.IsStale)
            {
                SetScenesMessage(Error(_loc.Get("error.not_connected")));
                return;
            }
            var scene = _shownScenes[row];
            if (snap.StudioMode == true)
            {
                // Studio mode: a click only changes the preview; "Transition" puts it live.
                if (!snap.IsPreview(scene)) SetPreviewScene(scene);
                return;
            }
            if (snap.IsCurrent(scene)) return;
            _pendingSceneName = scene.Name;
            SetScenesMessage(Color(Yellow, _loc.Format("scenes.switching", Escape(scene.Name))));
            _ = SwitchSceneAsync(scene);
        }

        private async Task SwitchSceneAsync(ObsScene scene)
        {
            var result = await _obs.SwitchSceneAsync(scene).ConfigureAwait(false);
            if (result.Success) return; // confirmation comes from the CurrentProgramSceneChanged event
            await MainThread.Run(() =>
            {
                _pendingSceneName = null;
                SetScenesMessage(Error(_loc.Get(result.ErrorKey ?? "error.request_failed")));
            }).ConfigureAwait(false);
        }

        [UIAction("RefreshClicked")]
        private void RefreshClicked() => RefreshTab(SetScenesMessage);

        [UIObject("btnRefreshAudio")] private GameObject? _btnRefreshAudio = null;
        [UIObject("btnRefreshSources")] private GameObject? _btnRefreshSources = null;

        [UIAction("RefreshAudioClicked")]
        private void RefreshAudioClicked() => RefreshTab(m => { _audioMessage = m; NotifyPropertyChanged(nameof(AudioMessage)); });

        [UIAction("RefreshSourcesClicked")]
        private void RefreshSourcesClicked() => RefreshTab(m => { _sourcesMessage = m; NotifyPropertyChanged(nameof(SourcesMessage)); });

        /// <summary>Reloads everything from OBS (scenes, audio, sources) and reports in the tab's own message line.</summary>
        private void RefreshTab(Action<string> report)
        {
            if (_connection.State != ObsConnectionState.Connected)
            {
                report(Error(_loc.Get("error.not_connected")));
                return;
            }
            report(Color(Yellow, _loc.Get("obs.refreshing")));
            _ = Task.Run(async () =>
            {
                var result = await _obs.RefreshAsync().ConfigureAwait(false);
                await MainThread.Run(() => report(result.Success
                    ? Color(Green, _loc.Get("obs.refreshed"))
                    : Error(_loc.Get(result.ErrorKey ?? "error.request_failed")))).ConfigureAwait(false);
            });
        }

        private void SetScenesMessage(string text)
        {
            _scenesMessage = text;
            NotifyPropertyChanged(nameof(ScenesMessage));
        }

        // ---------- settings ----------

        [UIValue("SettingsMessage")] private string SettingsMessage => _settingsMessage;

        private void SetSettingsMessage(string text)
        {
            _settingsMessage = text;
            NotifyPropertyChanged(nameof(SettingsMessage));
        }

        private void SaveConnectionSetting()
        {
            _config.Save();
            // New host/port/password: drop the old connection right away (so nothing stale is shown) but do not connect
            // yet – the user may still be entering the password. "Connect" uses the new settings.
            if (_connection.IsActive || _connection.State != ObsConnectionState.Disconnected)
            {
                _ = _connection.DisconnectAsync();
                SetSettingsMessage(Warn(_loc.Get("settings.saved_press_connect")));
            }
            else SetSettingsMessage(Color(Green, _loc.Get("settings.saved")));
            RefreshAll();
        }

        // Host, port and password are edited with SaberDeck's own keyboard (VrKeyboard).
        [UIValue("HostDisplay")] private string HostDisplay => Escape(_config.Current.Obs.Host);
        [UIValue("PortDisplay")] private string PortDisplay => _config.Current.Obs.Port.ToString(CultureInfo.InvariantCulture);
        [UIValue("PasswordDisplay")]
        private string PasswordDisplay => _secrets.HasObsPassword ? _loc.Get("settings.password_set") : Color(Grey, _loc.Get("settings.password_not_set"));

        [UIAction("EditHostClicked")]
        private void EditHostClicked() => _keyboard.Open(_loc.Get("settings.host"), _config.Current.Obs.Host, false, ApplyHost);

        [UIAction("EditPortClicked")]
        private void EditPortClicked() => _keyboard.Open(_loc.Get("settings.port"), PortDisplay, false, ApplyPort);

        [UIAction("EditPasswordClicked")]
        private void EditPasswordClicked() => _keyboard.Open(_loc.Get("settings.password"), string.Empty, true, ApplyPassword);

        private void ApplyHost(string value)
        {
            var host = (value ?? string.Empty).Trim();
            var error = ObsEndpoint.TryCreate(host, _config.Current.Obs.Port, out _);
            if (error != null)
            {
                SetSettingsMessage(Error(_loc.Get(error)));
                return;
            }
            if (host == _config.Current.Obs.Host) return;
            _config.Current.Obs.Host = host;
            NotifyPropertyChanged(nameof(HostDisplay));
            SaveConnectionSetting();
        }

        private void ApplyPort(string value)
        {
            if (!int.TryParse((value ?? string.Empty).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var port) || port < 1 || port > 65535)
            {
                SetSettingsMessage(Error(_loc.Get("error.port_invalid")));
                return;
            }
            if (port == _config.Current.Obs.Port) return;
            _config.Current.Obs.Port = port;
            NotifyPropertyChanged(nameof(PortDisplay));
            SaveConnectionSetting();
        }

        private void ApplyPassword(string value)
        {
            if (string.IsNullOrEmpty(value)) return; // empty = keep current; use "Clear password" to remove
            _secrets.SetObsPassword(value);
            NotifyPropertyChanged(nameof(PasswordDisplay));
            SaveConnectionSetting();
        }

        [UIValue("UseAuth")]
        private bool UseAuth
        {
            get => _config.Current.Obs.UseAuthentication;
            set
            {
                if (value == _config.Current.Obs.UseAuthentication) return;
                _config.Current.Obs.UseAuthentication = value;
                SaveConnectionSetting();
            }
        }

        [UIValue("AutoConnect")]
        private bool AutoConnect
        {
            get => _config.Current.Obs.AutoConnect;
            set
            {
                _config.Current.Obs.AutoConnect = value;
                _config.Save();
                SetSettingsMessage(Color(Green, _loc.Get("settings.saved")));
            }
        }

        [UIValue("AutoReconnect")]
        private bool AutoReconnect
        {
            get => _config.Current.Obs.AutoReconnect;
            set
            {
                _config.Current.Obs.AutoReconnect = value;
                _config.Save();
                SetSettingsMessage(Color(Green, _loc.Get("settings.saved")));
            }
        }

        private const string FollowGameOption = "auto";

        [UIValue("LanguageOptions")]
        private List<object> LanguageOptions => new List<object> { FollowGameOption }.Concat(SupportedLanguages.AllCodes).ToList();

        [UIValue("LanguageChoice")]
        private object LanguageChoice
        {
            get => _config.Current.Language.Mode == LanguageModes.Manual ? _config.Current.Language.Manual : FollowGameOption;
            set
            {
                var code = value as string ?? FollowGameOption;
                if (code == FollowGameOption) _config.Current.Language.Mode = LanguageModes.FollowGame;
                else
                {
                    _config.Current.Language.Mode = LanguageModes.Manual;
                    _config.Current.Language.Manual = SupportedLanguages.IsSupported(code) ? code : SupportedLanguages.Fallback;
                }
                _config.Save();
                _language.RefreshAndNotify(); // panels and HUD follow; this view below
                if (_parsedLanguage != _loc.CurrentLanguage) ApplyLanguageInPlace();
            }
        }

        [UIAction("FormatLanguage")]
        private string FormatLanguage(object value)
        {
            var code = value as string ?? FollowGameOption;
            if (code == FollowGameOption)
            {
                var game = _language.GameLanguageCode != null ? SupportedLanguages.NativeNames[_language.GameLanguageCode] : "English";
                return _loc.Format("settings.language_follow", game);
            }
            return SupportedLanguages.NativeNames.TryGetValue(code, out var name) ? name : code;
        }

        [UIAction("ConnectClicked")]
        private void ConnectClicked()
        {
            if (!_config.Current.Enabled)
            {
                SetSettingsMessage(Warn(_loc.Get("settings.mod_off")));
                return;
            }
            var obs = _config.Current.Obs;
            var error = ObsEndpoint.TryCreate(obs.Host, obs.Port, out _);
            if (error != null)
            {
                SetSettingsMessage(Error(_loc.Get(error)));
                return;
            }
            SetSettingsMessage(string.Empty);
            _ = ReconnectAsync();
        }

        private async Task ReconnectAsync()
        {
            // Apply new settings: drop an existing/looping connection first, then connect fresh.
            if (_connection.IsActive || _connection.State != ObsConnectionState.Disconnected)
                await _connection.DisconnectAsync().ConfigureAwait(false);
            _connection.Connect();
        }

        [UIAction("DisconnectClicked")]
        private void DisconnectClicked()
        {
            SetSettingsMessage(string.Empty);
            _ = _connection.DisconnectAsync();
        }

        [UIAction("TestClicked")]
        private void TestClicked()
        {
            _testCts?.Cancel();
            _testCts = new CancellationTokenSource();
            var token = _testCts.Token;
            SetSettingsMessage(Color(Yellow, _loc.Get("settings.testing")));
            var settings = ConnectionSettingsFactory.Create(_config, _secrets)();
            _ = Task.Run(async () =>
            {
                ObsTestResult result;
                try
                {
                    result = await ObsConnectionManager.TestAsync(settings, _log, token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                await MainThread.Run(() =>
                {
                    if (!_active) return;
                    SetSettingsMessage(result.Success
                        ? Color(Green, _loc.Format("settings.test_ok", Escape(result.ObsVersion ?? "?"), Escape(result.WebSocketVersion ?? "?")))
                        : Error(_loc.Format("settings.test_failed", _loc.Get(result.ErrorKey ?? "error.obs_unreachable"))));
                }).ConfigureAwait(false);
            });
        }

        [UIAction("ClearPasswordClicked")]
        private void ClearPasswordClicked()
        {
            _secrets.SetObsPassword(null);
            SetSettingsMessage(Color(Green, _loc.Get("settings.password_cleared")));
            NotifyPropertyChanged(nameof(PasswordDisplay));
        }

        // ---------- localized labels (bound at parse time) ----------

        [UIValue("LblRefresh")] private string LblRefresh => _loc.Get("scenes.refresh");
        [UIValue("LblHost")] private string LblHost => _loc.Get("settings.host");
        [UIValue("HintHost")] private string HintHost => _loc.Get("settings.host_hint");
        [UIValue("LblPort")] private string LblPort => _loc.Get("settings.port");
        [UIValue("LblUseAuth")] private string LblUseAuth => _loc.Get("settings.use_auth");
        [UIValue("LblPassword")] private string LblPassword => _loc.Get("settings.password");
        [UIValue("HintPassword")] private string HintPassword => _loc.Get("settings.password_hint");
        [UIValue("LblAutoConnect")] private string LblAutoConnect => _loc.Get("settings.auto_connect");
        [UIValue("LblAutoReconnect")] private string LblAutoReconnect => _loc.Get("settings.auto_reconnect");
        [UIValue("LblLanguage")] private string LblLanguage => _loc.Get("settings.language");
        [UIValue("LblConnect")] private string LblConnect => _loc.Get("settings.connect");
        [UIValue("LblDisconnect")] private string LblDisconnect => _loc.Get("settings.disconnect");
        [UIValue("LblTest")] private string LblTest => _loc.Get("settings.test");
        [UIValue("LblClearPassword")] private string LblClearPassword => _loc.Get("settings.password_clear");
        [UIValue("LblEdit")] private string LblEdit => _loc.Get("settings.edit");
    }
}

using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using BeatSaberMarkupLanguage.Attributes;
using SaberDeck.Core.Config;
using SaberDeck.Core.Obs;
using SaberDeck.Core.StreamerBot;
using UnityEngine;
using Zenject;

namespace SaberDeck.UI
{
    /// <summary>Settings section "Streamer.bot" and the Streamer.bot step in the action editor.</summary>
    internal partial class SaberDeckViewController
    {
        private StreamerBotBridge _sb = null!;
        private string _sbMessage = string.Empty;

        [Inject]
        public void ConstructStreamerBot(StreamerBotBridge bridge) => _sb = bridge;

        private StreamerBotConfig SbCfg => _config.Current.StreamerBot;

        private void OnActivateStreamerBot()
        {
            _sb.Client.StateChanged += OnBackgroundChange;
            _sb.Client.ActionsChanged += OnBackgroundChange;
            _sb.LogChanged += OnBackgroundChange;
        }

        private void OnDeactivateStreamerBot()
        {
            _sb.Client.StateChanged -= OnBackgroundChange;
            _sb.Client.ActionsChanged -= OnBackgroundChange;
            _sb.LogChanged -= OnBackgroundChange;
        }

        private void RefreshStreamerBot()
        {
            foreach (var name in new[] { nameof(SbStatus), nameof(SbHostDisplay), nameof(SbPortDisplay), nameof(SbPasswordDisplay), nameof(SbLastCommand) })
                NotifyPropertyChanged(name);
            var connected = _sb.Client.State == StreamerBotState.Connected;
            SetInteractable(_btnSbRefresh, connected);
            SetInteractable(_btnSbReconnect, SbCfg.Enabled && ModOn);
        }

        private void ApplyLanguageStreamerBot()
        {
            SetSettingLabel(_tglSbEnabled, LblSbEnabled);
            SetSettingLabel(_tglSbUseAuth, LblUseAuth);
            SetSettingLabel(_tglSbAllowRemote, LblSbAllowRemote);
            SetSettingLabel(_tglSbAllowOutputs, LblSbAllowOutputs);
            SetSettingLabel(_tglSbAllowPrivacyOff, LblSbAllowPrivacyOff);
            SetButtonLabel(_btnSbEditHost, LblEdit);
            SetButtonLabel(_btnSbEditPort, LblEdit);
            SetButtonLabel(_btnSbEditPassword, LblEdit);
            SetButtonLabel(_btnSbClearPassword, LblClearPassword);
            SetButtonLabel(_btnSbReconnect, LblSbReconnect);
            SetButtonLabel(_btnSbRefresh, LblSbRefresh);
            foreach (var name in new[] { nameof(LblSbHeader), nameof(LblSbHost), nameof(LblSbPort), nameof(LblPassword), nameof(LblSbLast) })
                NotifyPropertyChanged(name);
        }

        private void SetSbMessage(string text)
        {
            _sbMessage = text;
            NotifyPropertyChanged(nameof(SbStatus));
        }

        // ---------- components ----------

        [UIObject("tglSbEnabled")] private GameObject? _tglSbEnabled = null;
        [UIObject("tglSbUseAuth")] private GameObject? _tglSbUseAuth = null;
        [UIObject("tglSbAllowRemote")] private GameObject? _tglSbAllowRemote = null;
        [UIObject("tglSbAllowOutputs")] private GameObject? _tglSbAllowOutputs = null;
        [UIObject("tglSbAllowPrivacyOff")] private GameObject? _tglSbAllowPrivacyOff = null;
        [UIObject("btnSbEditHost")] private GameObject? _btnSbEditHost = null;
        [UIObject("btnSbEditPort")] private GameObject? _btnSbEditPort = null;
        [UIObject("btnSbEditPassword")] private GameObject? _btnSbEditPassword = null;
        [UIObject("btnSbClearPassword")] private GameObject? _btnSbClearPassword = null;
        [UIObject("btnSbReconnect")] private GameObject? _btnSbReconnect = null;
        [UIObject("btnSbRefresh")] private GameObject? _btnSbRefresh = null;

        // ---------- values ----------

        [UIValue("SbEnabled")]
        private bool SbEnabled
        {
            get => SbCfg.Enabled;
            set
            {
                if (value == SbCfg.Enabled) return;
                SbCfg.Enabled = value;
                _config.Save();
                _sbMessage = string.Empty;
                _ = _sb.ApplyEnabledAsync();
                RefreshStreamerBot();
            }
        }

        [UIValue("SbUseAuth")]
        private bool SbUseAuth
        {
            get => SbCfg.UseAuthentication;
            set
            {
                if (value == SbCfg.UseAuthentication) return;
                SbCfg.UseAuthentication = value;
                SaveSbConnection();
            }
        }

        [UIValue("SbAllowRemote")]
        private bool SbAllowRemote { get => SbCfg.AllowRemote; set { SbCfg.AllowRemote = value; _config.Save(); } }

        [UIValue("SbAllowOutputs")]
        private bool SbAllowOutputs { get => SbCfg.AllowRemoteOutputs; set { SbCfg.AllowRemoteOutputs = value; _config.Save(); } }

        [UIValue("SbAllowPrivacyOff")]
        private bool SbAllowPrivacyOff { get => SbCfg.AllowRemotePrivacyOff; set { SbCfg.AllowRemotePrivacyOff = value; _config.Save(); } }

        [UIValue("SbHostDisplay")] private string SbHostDisplay => Escape(SbCfg.Host);
        [UIValue("SbPortDisplay")] private string SbPortDisplay => SbCfg.Port.ToString(CultureInfo.InvariantCulture);

        [UIValue("SbPasswordDisplay")]
        private string SbPasswordDisplay => _secrets.HasSecret(SecretStore.StreamerBotKey)
            ? _loc.Get("settings.password_set")
            : Color(Grey, _loc.Get("settings.password_not_set"));

        [UIValue("SbStatus")]
        private string SbStatus
        {
            get
            {
                string state;
                if (!SbCfg.Enabled) state = Color(Grey, _loc.Get("sb.state_off"));
                else
                {
                    switch (_sb.Client.State)
                    {
                        case StreamerBotState.Connected:
                            state = Color(Green, _loc.Format("sb.state_connected", _sb.Client.Actions.Count)); break;
                        case StreamerBotState.Connecting:
                        case StreamerBotState.Reconnecting:
                            state = Warn(_loc.Get("sb.state_connecting")); break;
                        case StreamerBotState.AuthenticationFailed:
                            state = Error(_loc.Get("sb.error_auth")); break;
                        default:
                            state = Error(_loc.Get(_sb.Client.LastErrorKey ?? "sb.state_disconnected")); break;
                    }
                }
                return string.IsNullOrEmpty(_sbMessage) ? state : state + "  " + _sbMessage;
            }
        }

        [UIValue("SbLastCommand")]
        private string SbLastCommand
        {
            get
            {
                var last = _sb.Log.FirstOrDefault();
                if (last == null) return Color(Grey, _loc.Get("sb.no_commands"));
                var ok = last.ResultKey == "sb.remote_ok";
                return last.Time.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "  " + Escape(last.Command) + "  " +
                       (ok ? Color(Green, _loc.Get(last.ResultKey)) : Warn(_loc.Get(last.ResultKey)));
            }
        }

        // ---------- editing ----------

        [UIAction("SbEditHostClicked")]
        private void SbEditHostClicked() => _keyboard.Open(_loc.Get("sb.host"), SbCfg.Host, false, value =>
        {
            var host = (value ?? string.Empty).Trim();
            if (ObsEndpoint.TryCreate(host, SbCfg.Port, out _) is string error)
            {
                SetSbMessage(Error(_loc.Get(error)));
                return;
            }
            if (host == SbCfg.Host) return;
            SbCfg.Host = host;
            SaveSbConnection();
        });

        [UIAction("SbEditPortClicked")]
        private void SbEditPortClicked() => _keyboard.Open(_loc.Get("sb.port"), SbPortDisplay, false, value =>
        {
            if (!int.TryParse((value ?? string.Empty).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var port) || port < 1 || port > 65535)
            {
                SetSbMessage(Error(_loc.Get("error.port_invalid")));
                return;
            }
            if (port == SbCfg.Port) return;
            SbCfg.Port = port;
            SaveSbConnection();
        });

        [UIAction("SbEditPasswordClicked")]
        private void SbEditPasswordClicked() => _keyboard.Open(_loc.Get("settings.password"), string.Empty, true, value =>
        {
            if (string.IsNullOrEmpty(value)) return;
            _secrets.SetSecret(SecretStore.StreamerBotKey, value);
            SaveSbConnection();
        });

        [UIAction("SbClearPasswordClicked")]
        private void SbClearPasswordClicked()
        {
            _secrets.SetSecret(SecretStore.StreamerBotKey, null);
            SaveSbConnection();
        }

        /// <summary>Connection data changed: save, then reconnect with the new values if Streamer.bot is enabled.</summary>
        private void SaveSbConnection()
        {
            _config.Save();
            _sbMessage = string.Empty;
            if (SbCfg.Enabled && ModOn) _ = _sb.ReconnectAsync();
            RefreshStreamerBot();
        }

        [UIAction("SbReconnectClicked")]
        private void SbReconnectClicked()
        {
            _sbMessage = string.Empty;
            _ = _sb.ReconnectAsync();
            RefreshStreamerBot();
        }

        [UIAction("SbRefreshClicked")]
        private void SbRefreshClicked() => _ = RefreshSbActionsAsync();

        private async Task RefreshSbActionsAsync()
        {
            try { await _sb.Client.RefreshActionsAsync().ConfigureAwait(false); }
            catch (Exception) { /* state line shows the connection problem */ }
            _refresh.Request();
        }

        // ---------- action editor: Streamer.bot step ----------

        private StreamerBotAction? SbStepAction
        {
            get
            {
                var list = _sb.Client.Actions;
                return list.Count == 0 ? null : list[Mod(_stepTargetIndex, list.Count)];
            }
        }

        private string SbStepTargetText()
        {
            if (_sb.Client.State != StreamerBotState.Connected) return Color(Grey, _loc.Get("sb.error_not_connected"));
            var action = SbStepAction;
            if (action == null) return Color(Grey, _loc.Get("sb.no_actions"));
            var name = string.IsNullOrEmpty(action.Group) || action.Group == "None" ? action.Name : action.Group + " / " + action.Name;
            return action.Enabled ? Escape(name) : Color(Grey, Escape(name));
        }

        // ---------- labels ----------

        [UIValue("LblSbHeader")] private string LblSbHeader => "<b>Streamer.bot</b>";
        [UIValue("LblSbEnabled")] private string LblSbEnabled => _loc.Get("sb.enabled");
        [UIValue("HintSbEnabled")] private string HintSbEnabled => _loc.Get("sb.enabled_hint");
        [UIValue("LblSbHost")] private string LblSbHost => _loc.Get("sb.host");
        [UIValue("LblSbPort")] private string LblSbPort => _loc.Get("sb.port");
        [UIValue("LblSbAllowRemote")] private string LblSbAllowRemote => _loc.Get("sb.allow_remote");
        [UIValue("HintSbAllowRemote")] private string HintSbAllowRemote => _loc.Get("sb.allow_remote_hint");
        [UIValue("LblSbAllowOutputs")] private string LblSbAllowOutputs => _loc.Get("sb.allow_outputs");
        [UIValue("HintSbAllowOutputs")] private string HintSbAllowOutputs => _loc.Get("sb.allow_outputs_hint");
        [UIValue("LblSbAllowPrivacyOff")] private string LblSbAllowPrivacyOff => _loc.Get("sb.allow_privacy_off");
        [UIValue("HintSbAllowPrivacyOff")] private string HintSbAllowPrivacyOff => _loc.Get("sb.allow_privacy_off_hint");
        [UIValue("LblSbReconnect")] private string LblSbReconnect => _loc.Get("sb.reconnect");
        [UIValue("LblSbRefresh")] private string LblSbRefresh => _loc.Get("sb.refresh_actions");
        [UIValue("LblSbLast")] private string LblSbLast => _loc.Get("sb.last_command");
    }
}

using System;
using System.ComponentModel;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Settings;
using SaberDeck.Core.Config;
using SaberDeck.Core.Localization;
using SaberDeck.Core.Obs;
using SaberDeck.Core.StreamerBot;
using SaberDeck.Core.Logging;
using Zenject;

namespace SaberDeck.UI
{
    /// <summary>Entry "SaberDeck" in Beat Saber's Settings → Mod Settings: the on/off switch for the whole mod and the
    /// same About content as the About tab. All other settings stay in Mods → SaberDeck.</summary>
    internal sealed class ModSettingsAbout : IInitializable, IDisposable, INotifyPropertyChanged
    {
        private const string Resource = "SaberDeck.UI.Views.saberdeck-modsettings.bsml";

        private readonly BSMLSettings _settings;
        private readonly Localizer _loc;
        private readonly LanguageService _language;
        private readonly ILog _log;
        private readonly ConfigStore _config;
        private readonly ObsConnectionManager _connection;
        private readonly StreamerBotBridge _sb;
        private string _hint = string.Empty;
        private string? _gameLanguage;

        /// <summary>This page always uses the game language (Beat Saber's own settings), not SaberDeck's language choice.</summary>
        private string T(string key) => _loc.GetIn(_gameLanguage, key);

        public event PropertyChangedEventHandler? PropertyChanged;

        public ModSettingsAbout(BSMLSettings settings, Localizer loc, LanguageService language, ILog log,
            ConfigStore config, ObsConnectionManager connection, StreamerBotBridge sb)
        {
            _config = config;
            _connection = connection;
            _sb = sb;
            _settings = settings;
            _loc = loc;
            _language = language;
            _log = log;
        }

        public void Initialize()
        {
            try
            {
                _language.Refresh();
                _gameLanguage = _language.GameLanguageCode;
                _settings.AddSettingsMenu("SaberDeck", Resource, this);
            }
            catch (Exception ex)
            {
                _log.Error("Could not add the Mod Settings entry.", ex);
            }
        }

        public void Dispose()
        {
            try { _settings.RemoveSettingsMenu(this); } catch (Exception) { /* game is closing */ }
        }

        private void Open(string url)
        {
            _hint = AboutLinks.Open(url, _log) ? "<color=#5BE37D>" + T("about.opened") + "</color>" : "<color=#FF6B6B>" + T("about.open_failed") + "</color>";
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LinkHint)));
        }

        /// <summary>Same as the switch in Mods → SaberDeck → Settings: off only closes the connections, nothing in OBS
        /// changes (stream and recording keep running).</summary>
        [UIValue("ModEnabled")]
        private bool ModEnabled
        {
            get => _config.Current.Enabled;
            set
            {
                if (value == _config.Current.Enabled) return;
                _config.Current.Enabled = value;
                _config.Save();
                if (!value) _ = _connection.DisconnectAsync();
                else if (_config.Current.Obs.AutoConnect) _connection.Connect();
                _ = _sb.ApplyEnabledAsync();
                _log.Info(value ? "SaberDeck switched on in Mod Settings." : "SaberDeck switched off in Mod Settings.");
            }
        }

        [UIValue("LblModEnabled")] private string LblModEnabled => T("settings.mod_enabled");
        [UIValue("HintModEnabled")] private string HintModEnabled => T("settings.mod_enabled_hint");

        [UIAction("OpenGitHub")] private void OpenGitHub() => Open(AboutLinks.GitHub);
        [UIAction("OpenDiscord")] private void OpenDiscord() => Open(AboutLinks.Discord);
        [UIAction("OpenTwitch")] private void OpenTwitch() => Open(AboutLinks.Twitch);
        [UIAction("OpenKofi")] private void OpenKofi() => Open(AboutLinks.Kofi);
        [UIAction("OpenLinktree")] private void OpenLinktree() => Open(AboutLinks.Linktree);

        [UIValue("Thanks")] private string Thanks => T("about.thanks");
        [UIValue("Title")] private string Title => "SaberDeck " + Plugin.Version;
        [UIValue("Author")] private string Author => string.Format(T("about.author"), AboutLinks.Author);
        [UIValue("DiscordLabel")] private string DiscordLabel => T("about.discord");
        [UIValue("WhereSettings")] private string WhereSettings => T("about.where_settings");
        [UIValue("LinkHint")] private string LinkHint => string.IsNullOrEmpty(_hint) ? "<color=#A0A0A0>" + T("about.link_hint") + "</color>" : _hint;
        [UIValue("License")] private string License => T("about.license");
        [UIValue("Translations")] private string Translations => T("about.translations");
    }
}

using System;
using System.ComponentModel;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Settings;
using SaberDeck.Core.Localization;
using SaberDeck.Core.Logging;
using Zenject;

namespace SaberDeck.UI
{
    /// <summary>Entry "SaberDeck" in Beat Saber's Settings → Mod Settings: thanks, version, links, license.
    /// All SaberDeck settings stay in Mods → SaberDeck; this page only points there.</summary>
    internal sealed class ModSettingsAbout : IInitializable, IDisposable, INotifyPropertyChanged
    {
        private const string Resource = "SaberDeck.UI.Views.saberdeck-modsettings.bsml";

        private readonly BSMLSettings _settings;
        private readonly Localizer _loc;
        private readonly LanguageService _language;
        private readonly ILog _log;
        private string _hint = string.Empty;

        public event PropertyChangedEventHandler? PropertyChanged;

        public ModSettingsAbout(BSMLSettings settings, Localizer loc, LanguageService language, ILog log)
        {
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
            _hint = AboutLinks.Open(url, _log) ? "<color=#5BE37D>" + _loc.Get("about.opened") + "</color>" : "<color=#FF6B6B>" + _loc.Get("about.open_failed") + "</color>";
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LinkHint)));
        }

        [UIAction("OpenGitHub")] private void OpenGitHub() => Open(AboutLinks.GitHub);
        [UIAction("OpenDiscord")] private void OpenDiscord() => Open(AboutLinks.Discord);
        [UIAction("OpenTwitch")] private void OpenTwitch() => Open(AboutLinks.Twitch);
        [UIAction("OpenKofi")] private void OpenKofi() => Open(AboutLinks.Kofi);
        [UIAction("OpenLinktree")] private void OpenLinktree() => Open(AboutLinks.Linktree);

        [UIValue("Thanks")] private string Thanks => _loc.Get("about.thanks");
        [UIValue("Title")] private string Title => "SaberDeck " + Plugin.Version;
        [UIValue("Author")] private string Author => _loc.Format("about.author", AboutLinks.Author);
        [UIValue("DiscordLabel")] private string DiscordLabel => _loc.Get("about.discord");
        [UIValue("WhereSettings")] private string WhereSettings => _loc.Get("about.where_settings");
        [UIValue("LinkHint")] private string LinkHint => string.IsNullOrEmpty(_hint) ? "<color=#A0A0A0>" + _loc.Get("about.link_hint") + "</color>" : _hint;
        [UIValue("License")] private string License => _loc.Get("about.license");
        [UIValue("Translations")] private string Translations => _loc.Get("about.translations");
    }
}

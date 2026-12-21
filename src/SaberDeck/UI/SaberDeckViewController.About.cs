using BeatSaberMarkupLanguage.Attributes;
using UnityEngine;

namespace SaberDeck.UI
{
    /// <summary>Tab "About": thanks, version, project links (open in the desktop browser), license and translation notes.</summary>
    internal partial class SaberDeckViewController
    {
        [UIObject("tabAbout")] private GameObject? _tabAbout = null;
        private string _aboutHint = string.Empty;

        [UIAction("AboutGitHubClicked")] private void AboutGitHubClicked() => OpenLink(AboutLinks.GitHub);
        [UIAction("AboutDiscordClicked")] private void AboutDiscordClicked() => OpenLink(AboutLinks.Discord);
        [UIAction("AboutTwitchClicked")] private void AboutTwitchClicked() => OpenLink(AboutLinks.Twitch);
        [UIAction("AboutKofiClicked")] private void AboutKofiClicked() => OpenLink(AboutLinks.Kofi);
        [UIAction("AboutLinktreeClicked")] private void AboutLinktreeClicked() => OpenLink(AboutLinks.Linktree);

        /// <summary>Only the fixed addresses in <see cref="AboutLinks"/> are ever opened.</summary>
        private void OpenLink(string url)
        {
            _aboutHint = AboutLinks.Open(url, _log) ? Color(Green, _loc.Get("about.opened")) : Error(_loc.Get("about.open_failed"));
            NotifyPropertyChanged(nameof(AboutLinkHint));
        }

        private void ApplyLanguageAbout()
        {
            _aboutHint = string.Empty;
            foreach (var name in new[] { nameof(AboutThanks), nameof(AboutAuthor), nameof(LblDiscord), nameof(AboutLinkHint), nameof(AboutLicense), nameof(AboutTranslations) })
                NotifyPropertyChanged(name);
        }

        [UIValue("TabAbout")] private string TabAbout => _loc.Get("tab.about");
        [UIValue("AboutThanks")] private string AboutThanks => _loc.Get("about.thanks");
        [UIValue("AboutTitle")] private string AboutTitle => "SaberDeck " + Plugin.Version;
        [UIValue("AboutAuthor")] private string AboutAuthor => _loc.Format("about.author", AboutLinks.Author);
        [UIValue("LblDiscord")] private string LblDiscord => _loc.Get("about.discord");
        [UIValue("AboutLinkHint")] private string AboutLinkHint => string.IsNullOrEmpty(_aboutHint) ? Color(Grey, _loc.Get("about.link_hint")) : _aboutHint;
        [UIValue("AboutLicense")] private string AboutLicense => _loc.Get("about.license");
        [UIValue("AboutTranslations")] private string AboutTranslations => _loc.Get("about.translations");
    }
}

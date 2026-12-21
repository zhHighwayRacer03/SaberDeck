using System;
using BeatSaberMarkupLanguage.Attributes;
using UnityEngine;

namespace SaberDeck.UI
{
    /// <summary>"About" window (Settings → About): version, project links, license and translation notes.</summary>
    internal partial class SaberDeckViewController
    {
        [UIObject("btnAbout")] private GameObject? _btnAbout = null;
        [UIObject("btnAboutClose")] private GameObject? _btnAboutClose = null;
        private string _aboutHint = string.Empty;

        [UIAction("AboutClicked")]
        private void AboutClicked()
        {
            _aboutHint = string.Empty;
            NotifyPropertyChanged(nameof(AboutLinkHint));
            _parserParams?.EmitEvent("about-show");
        }

        [UIAction("AboutClose")] private void AboutClose() => _parserParams?.EmitEvent("about-hide");
        [UIAction("AboutGitHubClicked")] private void AboutGitHubClicked() => OpenLink(AboutLinks.GitHub);
        [UIAction("AboutDiscordClicked")] private void AboutDiscordClicked() => OpenLink(AboutLinks.Discord);
        [UIAction("AboutTwitchClicked")] private void AboutTwitchClicked() => OpenLink(AboutLinks.Twitch);
        [UIAction("AboutKofiClicked")] private void AboutKofiClicked() => OpenLink(AboutLinks.Kofi);
        [UIAction("AboutLinktreeClicked")] private void AboutLinktreeClicked() => OpenLink(AboutLinks.Linktree);

        /// <summary>Only these two fixed addresses are ever opened; they open in the desktop browser.</summary>
        private void OpenLink(string url)
        {
            _aboutHint = AboutLinks.Open(url, _log) ? Color(Green, _loc.Get("about.opened")) : Error(_loc.Get("about.open_failed"));
            NotifyPropertyChanged(nameof(AboutLinkHint));
        }

        private void ApplyLanguageAbout()
        {
            SetButtonLabel(_btnAbout, LblAbout);
            SetButtonLabel(_btnAboutClose, LblClose);
            foreach (var name in new[] { nameof(AboutVersion), nameof(AboutDescription), nameof(AboutAuthor), nameof(AboutLinkHint), nameof(AboutLicense), nameof(AboutTranslations) })
                NotifyPropertyChanged(name);
        }

        [UIValue("LblAbout")] private string LblAbout => _loc.Get("about.button");
        [UIValue("LblDiscord")] private string LblDiscord => _loc.Get("about.discord");
        [UIValue("LblClose")] private string LblClose => _loc.Get("about.close");
        [UIValue("AboutVersion")] private string AboutVersion => _loc.Format("about.version", Plugin.Version);
        [UIValue("AboutDescription")] private string AboutDescription => _loc.Get("menu.hint");
        [UIValue("AboutAuthor")] private string AboutAuthor => _loc.Format("about.author", AboutLinks.Author);
        [UIValue("AboutLinkHint")] private string AboutLinkHint => string.IsNullOrEmpty(_aboutHint) ? Color(Grey, _loc.Get("about.link_hint")) : _aboutHint;
        [UIValue("AboutLicense")] private string AboutLicense => _loc.Get("about.license");
        [UIValue("AboutTranslations")] private string AboutTranslations => _loc.Get("about.translations");
    }
}

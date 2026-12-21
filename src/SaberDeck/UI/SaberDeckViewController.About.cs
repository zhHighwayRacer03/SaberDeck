using System;
using BeatSaberMarkupLanguage.Attributes;
using UnityEngine;

namespace SaberDeck.UI
{
    /// <summary>"About" window (Settings → About): version, project links, license and translation notes.</summary>
    internal partial class SaberDeckViewController
    {
        internal const string GitHubUrl = "https://github.com/zhHighwayRacer03/SaberDeck";
        internal const string KofiUrl = "https://ko-fi.com/zhhighwayracer03";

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
        [UIAction("AboutGitHubClicked")] private void AboutGitHubClicked() => OpenLink(GitHubUrl);
        [UIAction("AboutKofiClicked")] private void AboutKofiClicked() => OpenLink(KofiUrl);

        /// <summary>Only these two fixed addresses are ever opened; they open in the desktop browser.</summary>
        private void OpenLink(string url)
        {
            try
            {
                Application.OpenURL(url);
                _aboutHint = Color(Green, _loc.Get("about.opened"));
            }
            catch (Exception ex)
            {
                _log.Error("Could not open the link.", ex);
                _aboutHint = Error(_loc.Get("about.open_failed"));
            }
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
        [UIValue("LblClose")] private string LblClose => _loc.Get("about.close");
        [UIValue("AboutVersion")] private string AboutVersion => _loc.Format("about.version", Plugin.Version);
        [UIValue("AboutDescription")] private string AboutDescription => _loc.Get("menu.hint");
        [UIValue("AboutAuthor")] private string AboutAuthor => _loc.Format("about.author", "zhHighwayRacer03");
        [UIValue("AboutLinkHint")] private string AboutLinkHint => string.IsNullOrEmpty(_aboutHint) ? Color(Grey, _loc.Get("about.link_hint")) : _aboutHint;
        [UIValue("AboutLicense")] private string AboutLicense => _loc.Get("about.license");
        [UIValue("AboutTranslations")] private string AboutTranslations => _loc.Get("about.translations");
    }
}

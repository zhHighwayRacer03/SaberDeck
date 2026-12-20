using System;
using System.Linq;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Components.Settings;
using SaberDeck.Core.Config;
using UnityEngine;

namespace SaberDeck.UI
{
    /// <summary>Phase 5: several saved OBS connections (e.g. gaming PC and laptop). Switching closes the current
    /// connection; the user presses Connect afterwards. Each profile has its own encrypted password.</summary>
    internal sealed partial class SaberDeckViewController
    {
        [UIObject("btnProfileNew")] private GameObject? _btnProfileNew = null;
        [UIObject("btnProfileRename")] private GameObject? _btnProfileRename = null;
        [UIObject("btnProfileDelete")] private GameObject? _btnProfileDelete = null;

        private SaberDeckConfig.ObsProfile? ActiveProfile =>
            _config.Current.Obs.Profiles.FirstOrDefault(p => p.Id == _config.Current.Obs.ActiveProfile);

        [UIValue("ProfileName")]
        private string ProfileName
        {
            get
            {
                var profiles = _config.Current.Obs.Profiles;
                var active = ActiveProfile;
                if (active == null) return "-";
                var index = profiles.IndexOf(active) + 1;
                return "<b>" + Escape(active.Name) + "</b>" + (profiles.Count > 1 ? Color(Grey, "  " + index + "/" + profiles.Count) : string.Empty);
            }
        }

        private void RefreshProfileButtons()
        {
            SetInteractable(_btnProfileNew, _config.Current.Obs.Profiles.Count < SaberDeckConfig.ObsProfile.MaxProfiles);
            SetInteractable(_btnProfileDelete, _config.Current.Obs.Profiles.Count > 1);
        }

        private void ApplyLanguageProfiles()
        {
            SetButtonLabel(_btnProfileNew, LblProfileNew);
            SetButtonLabel(_btnProfileRename, LblProfileRename);
            SetButtonLabel(_btnProfileDelete, LblDelete);
            NotifyPropertyChanged(nameof(LblProfile));
            SetSettingLabel(_tglHud, LblHud);
        }

        [UIAction("ProfilePrev")] private void ProfilePrev() => CycleProfile(-1);
        [UIAction("ProfileNext")] private void ProfileNext() => CycleProfile(1);

        private void CycleProfile(int delta)
        {
            var profiles = _config.Current.Obs.Profiles;
            if (profiles.Count < 2 || ActiveProfile == null) return;
            var next = profiles[Mod(profiles.IndexOf(ActiveProfile) + delta, profiles.Count)];
            SwitchProfile(next.Id);
        }

        private void SwitchProfile(string id)
        {
            if (!ConfigStore.ActivateProfile(_config.Current, id)) return;
            _secrets.SetActiveProfile(id);
            _config.Save();
            var wasActive = _connection.IsActive || _connection.State != Core.Obs.ObsConnectionState.Disconnected;
            if (wasActive) _ = _connection.DisconnectAsync(); // never connected to two OBS at once; nothing changes in OBS
            ReloadConnectionFields();
            SetSettingsMessage(Color(Yellow, _loc.Format("profiles.switched", Escape(ActiveProfile?.Name ?? "?"))));
        }

        /// <summary>Host/port/password/use-password show the active profile's values.</summary>
        private void ReloadConnectionFields()
        {
            foreach (var name in new[] { nameof(ProfileName), nameof(HostDisplay), nameof(PortDisplay), nameof(PasswordDisplay) })
                NotifyPropertyChanged(name);
            var toggle = _tglUseAuth != null ? _tglUseAuth.GetComponent<ToggleSetting>() : null;
            if (toggle != null) toggle.ReceiveValue();
            _itemCache.Clear();
            RefreshAll();
        }

        [UIAction("ProfileNewClicked")]
        private void ProfileNewClicked()
        {
            var profiles = _config.Current.Obs.Profiles;
            if (profiles.Count >= SaberDeckConfig.ObsProfile.MaxProfiles) return;
            ConfigStore.SyncActiveProfile(_config.Current);
            var profile = new SaberDeckConfig.ObsProfile { Name = "OBS " + (profiles.Count + 1) };
            profiles.Add(profile);
            SwitchProfile(profile.Id);
            SetSettingsMessage(Color(Green, _loc.Format("profiles.created", Escape(profile.Name))));
        }

        [UIAction("ProfileRenameClicked")]
        private void ProfileRenameClicked()
        {
            var profile = ActiveProfile;
            if (profile == null) return;
            _keyboard.Open(_loc.Get("profiles.name"), profile.Name, false, value =>
            {
                var name = (value ?? string.Empty).Trim();
                if (name.Length == 0) return;
                if (name.Length > SaberDeckConfig.ObsProfile.MaxNameLength) name = name.Substring(0, SaberDeckConfig.ObsProfile.MaxNameLength);
                profile.Name = name;
                _config.Save();
                NotifyPropertyChanged(nameof(ProfileName));
            });
        }

        [UIAction("ProfileDeleteClicked")]
        private void ProfileDeleteClicked()
        {
            var profile = ActiveProfile;
            if (profile == null || _config.Current.Obs.Profiles.Count < 2) return;
            AskCustom(_loc.Get("profiles.delete_title"), _loc.Format("profiles.delete_text", Escape(profile.Name)), () =>
            {
                var profiles = _config.Current.Obs.Profiles;
                var index = profiles.IndexOf(profile);
                profiles.Remove(profile);
                _secrets.RemoveProfile(profile.Id);
                var next = profiles[Math.Max(0, Math.Min(index, profiles.Count - 1))];
                // Activate without syncing the deleted profile's fields into the next one.
                _config.Current.Obs.ActiveProfile = next.Id;
                _config.Current.Obs.Host = next.Host;
                _config.Current.Obs.Port = next.Port;
                _config.Current.Obs.UseAuthentication = next.UseAuthentication;
                SwitchProfile(next.Id);
            });
        }

        [UIObject("tglHud")] private GameObject? _tglHud = null;

        [UIValue("HudEnabled")]
        private bool HudEnabled
        {
            get => _config.Current.Hud.Enabled;
            set
            {
                _config.Current.Hud.Enabled = value;
                SaveDisplay();
            }
        }

        [UIValue("LblHud")] private string LblHud => _loc.Get("hud.setting");
        [UIValue("HintHud")] private string HintHud => _loc.Get("hud.hint");

        [UIValue("LblProfile")] private string LblProfile => _loc.Get("profiles.label");
        [UIValue("LblProfileNew")] private string LblProfileNew => _loc.Get("profiles.new");
        [UIValue("LblProfileRename")] private string LblProfileRename => _loc.Get("profiles.rename");
    }
}

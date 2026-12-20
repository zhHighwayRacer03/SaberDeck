using System.Collections.Generic;
using System.Linq;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Components.Settings;
using SaberDeck.Core.Config;
using UnityEngine;

namespace SaberDeck.UI
{
    /// <summary>Tab "Panel &amp; HUD": what the pause panel and the HUD show, and whether only the headset or also the
    /// desktop/Camera2 (stream) can see them. Changes apply from the next song.</summary>
    internal sealed partial class SaberDeckViewController
    {
        [UIObject("tabDisplay")] private GameObject? _tabDisplay = null;
        private string _displayMessage = string.Empty;

        [UIValue("TabDisplay")] private string TabDisplay => _loc.Get("tab.display");
        [UIValue("DisplayMessage")] private string DisplayMessage => _displayMessage;

        private PanelContentConfig PanelContent => _config.Current.PauseMenu.Content;
        private HudContentConfig HudContent => _config.Current.Hud.Content;

        private void SaveDisplay()
        {
            _config.Save();
            _displayMessage = Color(Green, _loc.Get("hud.next_song"));
            NotifyPropertyChanged(nameof(DisplayMessage));
        }

        [UIValue("VisibilityOptions")] private List<object> VisibilityOptions => Visibility.All.Cast<object>().ToList();

        [UIAction("FormatVisibility")]
        private string FormatVisibility(object value)
        {
            switch (value as string)
            {
                case Visibility.Everywhere: return _loc.Get("display.visible_all");
                case Visibility.DesktopOnly: return _loc.Get("display.visible_desktop");
                default: return _loc.Get("display.visible_hmd");
            }
        }

        [UIValue("WhenOptions")] private List<object> WhenOptions => ShowWhen.All.Cast<object>().ToList();

        [UIAction("FormatWhen")]
        private string FormatWhen(object value) => _loc.Get((value as string) == ShowWhen.Always ? "display.when_always" : "display.when_pause");

        [UIValue("PanelWhen")]
        private object PanelWhen { get => PanelContent.When; set { PanelContent.When = value as string ?? ShowWhen.PauseOnly; SaveDisplay(); } }
        [UIValue("HudWhen")]
        private object HudWhen { get => HudContent.When; set { HudContent.When = value as string ?? ShowWhen.Always; SaveDisplay(); } }
        [UIComponent("lstPanelWhen")] private ListSetting? _lstPanelWhen = null;
        [UIComponent("lstHudWhen")] private ListSetting? _lstHudWhen = null;
        [UIValue("LblWhen")] private string LblWhen => _loc.Get("display.when");

        [UIValue("PanelVisibility")]
        private object PanelVisibility { get => PanelContent.Visibility; set { PanelContent.Visibility = value as string ?? Visibility.HeadsetOnly; SaveDisplay(); } }
        [UIValue("HudVisibility")]
        private object HudVisibility { get => HudContent.Visibility; set { HudContent.Visibility = value as string ?? Visibility.HeadsetOnly; SaveDisplay(); } }

        [UIValue("PanelShowStatus")] private bool PanelShowStatus { get => PanelContent.ShowStatus; set { PanelContent.ShowStatus = value; SaveDisplay(); } }
        [UIValue("PanelShowPrivacy")] private bool PanelShowPrivacy { get => PanelContent.ShowPrivacy; set { PanelContent.ShowPrivacy = value; SaveDisplay(); } }
        [UIValue("PanelShowFavorites")] private bool PanelShowFavorites { get => PanelContent.ShowFavorites; set { PanelContent.ShowFavorites = value; SaveDisplay(); } }
        [UIValue("HudShowStream")] private bool HudShowStream { get => HudContent.ShowStream; set { HudContent.ShowStream = value; SaveDisplay(); } }
        [UIValue("HudShowRecord")] private bool HudShowRecord { get => HudContent.ShowRecord; set { HudContent.ShowRecord = value; SaveDisplay(); } }
        [UIValue("HudShowPrivacy")] private bool HudShowPrivacy { get => HudContent.ShowPrivacy; set { HudContent.ShowPrivacy = value; SaveDisplay(); } }
        [UIValue("HudShowConnection")] private bool HudShowConnection { get => HudContent.ShowConnection; set { HudContent.ShowConnection = value; SaveDisplay(); } }

        [UIValue("HudShowFps")] private bool HudShowFps { get => HudContent.ShowFps; set { HudContent.ShowFps = value; SaveDisplay(); } }
        [UIValue("HudShowCpu")] private bool HudShowCpu { get => HudContent.ShowCpu; set { HudContent.ShowCpu = value; SaveDisplay(); } }
        [UIValue("HudShowFrames")] private bool HudShowFrames { get => HudContent.ShowFrames; set { HudContent.ShowFrames = value; SaveDisplay(); } }
        [UIValue("HudShowBitrate")] private bool HudShowBitrate { get => HudContent.ShowBitrate; set { HudContent.ShowBitrate = value; SaveDisplay(); } }
        [UIObject("tglHudFps")] private GameObject? _tglHudFps = null;
        [UIObject("tglHudCpu")] private GameObject? _tglHudCpu = null;
        [UIObject("tglHudFrames")] private GameObject? _tglHudFrames = null;
        [UIObject("tglHudBitrate")] private GameObject? _tglHudBitrate = null;

        [UIValue("PanelShowInMenu")] private bool PanelShowInMenu { get => _config.Current.PauseMenu.ShowInMenu; set { _config.Current.PauseMenu.ShowInMenu = value; SaveDisplayNow(); } }
        [UIValue("HudShowInMenu")] private bool HudShowInMenu { get => _config.Current.Hud.ShowInMenu; set { _config.Current.Hud.ShowInMenu = value; SaveDisplayNow(); } }
        [UIObject("tglPanelMenu")] private GameObject? _tglPanelMenu = null;
        [UIObject("tglHudMenu")] private GameObject? _tglHudMenu = null;
        [UIValue("LblShowInMenu")] private string LblShowInMenu => _loc.Get("display.show_in_menu");
        [UIValue("HintShowInMenu")] private string HintShowInMenu => _loc.Get("display.show_in_menu_hint");

        /// <summary>Menu overlays react immediately (not only from the next song).</summary>
        private void SaveDisplayNow()
        {
            _config.Save();
            _displayMessage = Color(Green, _loc.Get("settings.saved"));
            NotifyPropertyChanged(nameof(DisplayMessage));
        }

        [UIObject("tglPanelStatus")] private GameObject? _tglPanelStatus = null;
        [UIObject("tglPanelPrivacy")] private GameObject? _tglPanelPrivacy = null;
        [UIObject("tglPanelFavorites")] private GameObject? _tglPanelFavorites = null;
        [UIObject("tglHudStream")] private GameObject? _tglHudStream = null;
        [UIObject("tglHudRecord")] private GameObject? _tglHudRecord = null;
        [UIObject("tglHudPrivacy")] private GameObject? _tglHudPrivacy = null;
        [UIObject("tglHudConnection")] private GameObject? _tglHudConnection = null;
        [UIComponent("lstPanelVisibility")] private ListSetting? _lstPanelVisibility = null;
        [UIComponent("lstHudVisibility")] private ListSetting? _lstHudVisibility = null;

        private void ApplyLanguageDisplay()
        {
            SetSettingLabel(_tglPanelStatus, LblShowStatus);
            SetSettingLabel(_tglPanelMenu, LblShowInMenu);
            SetSettingLabel(_tglHudMenu, LblShowInMenu);
            SetSettingLabel(_tglPanelPrivacy, LblShowPrivacy);
            SetSettingLabel(_tglPanelFavorites, LblShowFavorites);
            SetSettingLabel(_tglHudStream, LblShowStream);
            SetSettingLabel(_tglHudRecord, LblShowRecord);
            SetSettingLabel(_tglHudPrivacy, LblShowPrivacy);
            SetSettingLabel(_tglHudConnection, LblShowConnection);
            SetSettingLabel(_tglHudFps, LblShowFps);
            SetSettingLabel(_tglHudCpu, LblShowCpu);
            SetSettingLabel(_tglHudFrames, LblShowFrames);
            SetSettingLabel(_tglHudBitrate, LblShowBitrate);
            foreach (var list in new[] { _lstPanelVisibility, _lstHudVisibility })
            {
                if (list == null) continue;
                SetSettingLabel(list.gameObject, LblVisibility);
                list.ReceiveValue();
            }
            foreach (var list in new[] { _lstPanelWhen, _lstHudWhen })
            {
                if (list == null) continue;
                SetSettingLabel(list.gameObject, LblWhen);
                list.ReceiveValue();
            }
            NotifyPropertyChanged(nameof(LblSectionPanel));
            NotifyPropertyChanged(nameof(LblSectionHud));
            _displayMessage = string.Empty;
        }

        [UIValue("LblSectionPanel")] private string LblSectionPanel => "<b>" + _loc.Get("display.section_panel") + "</b>";
        [UIValue("LblSectionHud")] private string LblSectionHud => "<b>" + _loc.Get("display.section_hud") + "</b>";
        [UIValue("LblVisibility")] private string LblVisibility => _loc.Get("display.visibility");
        [UIValue("HintVisibility")] private string HintVisibility => _loc.Get("display.visibility_hint");
        [UIValue("LblShowStatus")] private string LblShowStatus => _loc.Get("display.show_status");
        [UIValue("LblShowPrivacy")] private string LblShowPrivacy => _loc.Get("display.show_privacy");
        [UIValue("LblShowFavorites")] private string LblShowFavorites => _loc.Get("display.show_favorites");
        [UIValue("LblShowStream")] private string LblShowStream => _loc.Get("display.show_stream");
        [UIValue("LblShowRecord")] private string LblShowRecord => _loc.Get("display.show_record");
        [UIValue("LblShowFps")] private string LblShowFps => _loc.Get("display.show_fps");
        [UIValue("LblShowCpu")] private string LblShowCpu => _loc.Get("display.show_cpu");
        [UIValue("LblShowFrames")] private string LblShowFrames => _loc.Get("display.show_frames");
        [UIValue("LblShowBitrate")] private string LblShowBitrate => _loc.Get("display.show_bitrate");
        [UIValue("HintStats")] private string HintStats => _loc.Get("display.stats_hint");
        [UIValue("LblShowConnection")] private string LblShowConnection => _loc.Get("display.show_connection");
    }
}

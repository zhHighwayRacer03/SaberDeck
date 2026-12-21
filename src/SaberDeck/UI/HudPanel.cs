using System;
using BeatSaberMarkupLanguage.FloatingScreen;
using HMUI;
using SaberDeck.Core.Config;
using SaberDeck.Core.Logging;
using UnityEngine;
using Zenject;

namespace SaberDeck.UI
{
    /// <summary>Shows the HUD during the song (solo/campaign) if enabled – the whole song or only while paused. It can be moved while paused: opening the
    /// lock of the pause panel also shows the HUD's handle.</summary>
    internal sealed class HudPanel : IInitializable, IDisposable
    {
        private static readonly Vector2 OneLine = new Vector2(78f, 9f);
        private static readonly Vector2 TwoLines = new Vector2(78f, 14f);

        /// <summary>HUD size: one status line, plus one line each for statistics and the mic level.</summary>
        internal static Vector2 SizeFor(HudConfig hud)
        {
            var extra = (hud.Content.AnyStats ? 1 : 0) + (hud.ShowMicLevel ? 1 : 0);
            return extra == 0 ? OneLine : new Vector2(OneLine.x, TwoLines.y + (extra - 1) * 5f);
        }

        private readonly HudViewController _view;
        private readonly PauseMenuViewController _pauseView;
        private readonly ConfigStore _config;
        private readonly ILog _log;
        private readonly PauseController? _pause;
        private FloatingScreen? _screen;

        public HudPanel(HudViewController view, PauseMenuViewController pauseView, ConfigStore config, ILog log,
            [InjectOptional] PauseController? pause)
        {
            _pause = pause;
            _view = view;
            _pauseView = pauseView;
            _config = config;
            _log = log;
        }

        public void Initialize()
        {
            if (!_config.Current.Enabled || !_config.Current.Hud.Enabled) return;
            try
            {
                var hud = _config.Current.Hud;
                var saved = hud.Position is float[] p && p.Length == 3 && hud.Rotation is float[] r && r.Length == 4;
                var (panelPos, panelRot) = PauseMenuPanel.PoseOf(_config.Current.PauseMenu);
                var size = SizeFor(hud);
                var position = saved ? new Vector3(hud.Position![0], hud.Position[1], hud.Position[2]) : panelPos;
                var rotation = saved ? new Quaternion(hud.Rotation![0], hud.Rotation[1], hud.Rotation[2], hud.Rotation[3]) : panelRot;
                _screen = FloatingScreen.CreateFloatingScreen(size, true, position, rotation);
                if (!saved) SaberDeck.Platform.ScreenUtil.PlaceAbove(_screen, size, panelPos, panelRot, PauseMenuPanel.PanelSize);
                _screen.name = "SaberDeckHud";
                _screen.HandleSide = FloatingScreen.Side.Bottom;
                _screen.ShowHandle = false;
                _screen.HandleReleased += OnHandleReleased;
                _screen.SetRootViewController(_view, ViewController.AnimationType.None);
                SaberDeck.Platform.ScreenUtil.FitHandle(_screen, OneLine.x);
                SaberDeck.Platform.ScreenUtil.ApplyVisibility(_screen.gameObject, hud.Content.Visibility);
                _pauseView.MoveModeChanged += OnMoveModeChanged;
                if (hud.Content.When == ShowWhen.PauseOnly)
                {
                    _screen.gameObject.SetActive(false);
                    if (_pause != null)
                    {
                        _pause.didPauseEvent += ShowHud;
                        _pause.didStartToResumeEvent += HideHud;
                        _pause.didResumeEvent += HideHud;
                    }
                }
            }
            catch (Exception ex)
            {
                _log.Error("Could not create the SaberDeck HUD.", ex);
            }
        }

        private void ShowHud()
        {
            if (_screen == null) return;
            _screen.gameObject.SetActive(true);
            SaberDeck.Platform.ScreenUtil.ApplyVisibility(_screen.gameObject, _config.Current.Hud.Content.Visibility);
        }

        private void HideHud()
        {
            if (_screen != null) _screen.gameObject.SetActive(false);
        }

        public void Dispose()
        {
            _pauseView.MoveModeChanged -= OnMoveModeChanged;
            if (_pause != null)
            {
                _pause.didPauseEvent -= ShowHud;
                _pause.didStartToResumeEvent -= HideHud;
                _pause.didResumeEvent -= HideHud;
            }
            if (_screen != null)
            {
                _screen.HandleReleased -= OnHandleReleased;
                UnityEngine.Object.Destroy(_screen.gameObject);
            }
            _screen = null;
        }

        private void OnMoveModeChanged(bool unlocked)
        {
            if (_screen == null) return;
            _screen.ShowHandle = unlocked;
            // Same bar as the pause panel (BSML derives the bar from each screen's size, so the HUD's would be thin).
            if (_screen.Handle != null && PauseMenuPanel.HandleScale is Vector3 scale) _screen.Handle.transform.localScale = scale;
            else SaberDeck.Platform.ScreenUtil.FitHandle(_screen, OneLine.x);
            SaberDeck.Platform.ScreenUtil.ApplyVisibility(_screen.gameObject, _config.Current.Hud.Content.Visibility);
        }

        private void OnHandleReleased(object sender, FloatingScreenHandleEventArgs args)
        {
            var p = args.Position;
            var r = args.Rotation;
            _config.Current.Hud.Position = new[] { p.x, p.y, p.z };
            _config.Current.Hud.Rotation = new[] { r.x, r.y, r.z, r.w };
            _config.Save();
        }
    }
}

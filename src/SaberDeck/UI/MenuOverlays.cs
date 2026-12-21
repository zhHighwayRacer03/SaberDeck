using System;
using BeatSaberMarkupLanguage.FloatingScreen;
using HMUI;
using SaberDeck.Core.Config;
using SaberDeck.Core.Logging;
using SaberDeck.Platform;
using UnityEngine;
using Zenject;

namespace SaberDeck.UI
{
    /// <summary>Optionally shows the SaberDeck panel and the HUD in the main menu as well (Panel &amp; HUD tab →
    /// "show in menu"). They have their own positions there; the lock on the panel makes both movable.
    /// Reacts to setting changes right away.</summary>
    internal sealed class MenuOverlays : IInitializable, IDisposable
    {
        // Defaults placed by the user in testing (left of the menu screens).
        internal static readonly Vector3 PanelDefaultPosition = new Vector3(-3.5971f, 1.0956f, -0.0717f);
        internal static readonly Quaternion PanelDefaultRotation = new Quaternion(-0.0091f, -0.7042f, -0.0024f, 0.7099f);

        private static readonly Vector2 HudOneLine = new Vector2(78f, 9f);
        private static readonly Vector2 HudTwoLines = new Vector2(78f, 14f);

        private readonly PauseMenuViewController _panelView;
        private readonly HudViewController _hudView;
        private readonly ConfigStore _config;
        private readonly ILog _log;
        private FloatingScreen? _panel;
        private FloatingScreen? _hud;

        /// <summary>Set by the gameplay scene: menu overlays must never show up during a song.</summary>
        private static bool _inGame;
        private static event Action? InGameChanged;

        private static event Action? RepositionRequested;

        /// <summary>After "reset position": move the menu screens to the default places right away.
        /// They are moved, not rebuilt: destroying a screen would also destroy the shared view inside it.</summary>
        internal static void ResetPositions() => RepositionRequested?.Invoke();

        private void OnRepositionRequested() => MainThread.Run(() =>
        {
            try
            {
                var cfg = _config.Current;
                var (panelPos, panelRot) = Pose(cfg.PauseMenu.MenuPosition, cfg.PauseMenu.MenuRotation, PanelDefaultPosition, PanelDefaultRotation);
                if (_panel != null)
                {
                    _panel.transform.position = panelPos;
                    _panel.transform.rotation = panelRot;
                }
                if (_hud != null)
                {
                    var size = HudPanel.SizeFor(cfg.Hud);
                    if (cfg.Hud.MenuPosition != null && cfg.Hud.MenuRotation != null)
                    {
                        var (pos, rot) = Pose(cfg.Hud.MenuPosition, cfg.Hud.MenuRotation, panelPos, panelRot);
                        _hud.transform.position = pos;
                        _hud.transform.rotation = rot;
                    }
                    else ScreenUtil.PlaceAbove(_hud, size, panelPos, panelRot, PauseMenuPanel.PanelSize);
                }
                Apply();
            }
            catch (Exception ex)
            {
                _log.Error("Could not reset the SaberDeck menu overlay positions.", ex);
            }
        });

        internal static void SetInGame(bool inGame)
        {
            _inGame = inGame;
            InGameChanged?.Invoke();
        }

        public MenuOverlays(PauseMenuViewController panelView, HudViewController hudView, ConfigStore config, ILog log)
        {
            _panelView = panelView;
            _hudView = hudView;
            _config = config;
            _log = log;
        }

        public void Initialize()
        {
            _config.Changed += OnConfigChanged;
            InGameChanged += OnConfigChanged;
            RepositionRequested += OnRepositionRequested;
            _panelView.MoveModeChanged += OnMoveModeChanged;
            Apply();
        }

        public void Dispose()
        {
            _config.Changed -= OnConfigChanged;
            InGameChanged -= OnConfigChanged;
            RepositionRequested -= OnRepositionRequested;
            _panelView.MoveModeChanged -= OnMoveModeChanged;
            DestroyPanel();
            DestroyHud();
        }

        private void OnConfigChanged() => MainThread.Run(Apply);

        private void Apply()
        {
            try
            {
                var cfg = _config.Current;
                var showPanel = cfg.Enabled && cfg.PauseMenu.ShowInMenu;
                var showHud = cfg.Enabled && cfg.Hud.Enabled && cfg.Hud.ShowInMenu;
                // Created and destroyed only while in the menu (so they live in the menu scene); during a song they are
                // just hidden and come back when the song ends or is left.
                if (!_inGame)
                {
                    if (showPanel && _panel == null) CreatePanel();
                    if (!showPanel && _panel != null) DestroyPanel();
                    if (showHud && _hud == null) CreateHud();
                    if (!showHud && _hud != null) DestroyHud();
                }
                if (_panel != null) _panel.gameObject.SetActive(!_inGame);
                if (_hud != null) _hud.gameObject.SetActive(!_inGame);
                if (_panel != null) ScreenUtil.ApplyVisibility(_panel.gameObject, cfg.PauseMenu.Content.Visibility);
                if (_hud != null) ScreenUtil.ApplyVisibility(_hud.gameObject, cfg.Hud.Content.Visibility);
                if (_hud != null && _hud.ScreenSize != HudPanel.SizeFor(cfg.Hud)) _hud.ScreenSize = HudPanel.SizeFor(cfg.Hud);
            }
            catch (Exception ex)
            {
                _log.Error("Could not update the SaberDeck menu overlays.", ex);
            }
        }

        private static (Vector3, Quaternion) Pose(float[]? p, float[]? r, Vector3 defaultPos, Quaternion defaultRot) =>
            p != null && p.Length == 3 && r != null && r.Length == 4
                ? (new Vector3(p[0], p[1], p[2]), new Quaternion(r[0], r[1], r[2], r[3]))
                : (defaultPos, defaultRot);

        private void CreatePanel()
        {
            var cfg = _config.Current.PauseMenu;
            var (pos, rot) = Pose(cfg.MenuPosition, cfg.MenuRotation, PanelDefaultPosition, PanelDefaultRotation);
            _panel = FloatingScreen.CreateFloatingScreen(PauseMenuPanel.PanelSize, true, pos, rot);
            _panel.name = "SaberDeckMenuPanel";
            _panel.HandleSide = FloatingScreen.Side.Bottom;
            _panel.ShowHandle = false;
            _panel.HandleReleased += OnPanelReleased;
            _panel.SetRootViewController(_panelView, ViewController.AnimationType.None);
            ScreenUtil.FitHandle(_panel, PauseMenuPanel.PanelSize.x);
        }

        private void CreateHud()
        {
            var cfg = _config.Current.Hud;
            var (panelPos, panelRot) = Pose(_config.Current.PauseMenu.MenuPosition, _config.Current.PauseMenu.MenuRotation, PanelDefaultPosition, PanelDefaultRotation);
            var saved = cfg.MenuPosition != null && cfg.MenuRotation != null;
            var (pos, rot) = Pose(cfg.MenuPosition, cfg.MenuRotation, panelPos, panelRot);
            var size = HudPanel.SizeFor(cfg);
            _hud = FloatingScreen.CreateFloatingScreen(size, true, pos, rot);
            if (!saved) ScreenUtil.PlaceAbove(_hud, size, panelPos, panelRot, PauseMenuPanel.PanelSize); // same as the panel, just above
            _hud.name = "SaberDeckMenuHud";
            _hud.HandleSide = FloatingScreen.Side.Bottom;
            _hud.ShowHandle = false;
            _hud.HandleReleased += OnHudReleased;
            _hud.SetRootViewController(_hudView, ViewController.AnimationType.None);
        }

        private void DestroyPanel()
        {
            if (_panel == null) return;
            _panel.HandleReleased -= OnPanelReleased;
            UnityEngine.Object.Destroy(_panel.gameObject);
            _panel = null;
        }

        private void DestroyHud()
        {
            if (_hud == null) return;
            _hud.HandleReleased -= OnHudReleased;
            UnityEngine.Object.Destroy(_hud.gameObject);
            _hud = null;
        }

        private void OnMoveModeChanged(bool unlocked)
        {
            if (_panel != null)
            {
                _panel.ShowHandle = unlocked;
                ScreenUtil.FitHandle(_panel, PauseMenuPanel.PanelSize.x);
            }
            if (_hud != null)
            {
                _hud.ShowHandle = unlocked;
                if (_panel != null && _panel.Handle != null && _hud.Handle != null) _hud.Handle.transform.localScale = _panel.Handle.transform.localScale;
                else ScreenUtil.FitHandle(_hud, HudOneLine.x);
            }
        }

        private void OnPanelReleased(object sender, FloatingScreenHandleEventArgs args)
        {
            _config.Current.PauseMenu.MenuPosition = new[] { args.Position.x, args.Position.y, args.Position.z };
            _config.Current.PauseMenu.MenuRotation = new[] { args.Rotation.x, args.Rotation.y, args.Rotation.z, args.Rotation.w };
            _config.Save();
        }

        private void OnHudReleased(object sender, FloatingScreenHandleEventArgs args)
        {
            _config.Current.Hud.MenuPosition = new[] { args.Position.x, args.Position.y, args.Position.z };
            _config.Current.Hud.MenuRotation = new[] { args.Rotation.x, args.Rotation.y, args.Rotation.z, args.Rotation.w };
            _config.Save();
        }
    }
}

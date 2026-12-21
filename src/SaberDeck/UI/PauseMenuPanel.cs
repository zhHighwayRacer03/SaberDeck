using System;
using BeatSaberMarkupLanguage.FloatingScreen;
using HMUI;
using SaberDeck.Core.Config;
using SaberDeck.Core.Logging;
using UnityEngine;
using Zenject;

namespace SaberDeck.UI
{
    /// <summary>Shows the SaberDeck panel to the left of the pause menu while the game is paused, and hides it as soon
    /// as the game resumes. Nothing is shown during gameplay and nothing touches the game itself.</summary>
    internal sealed class PauseMenuPanel : IInitializable, IDisposable
    {
        // Left of the pause menu, turned towards the player. Units: metres in the game scene.
        internal static readonly Vector2 PanelSize = new Vector2(58f, 66f);
        internal static readonly Vector3 DefaultPosition = new Vector3(-1.926f, 1.364f, 1.717f);
        internal static readonly Quaternion DefaultRotation = new Quaternion(-0.0026f, -0.4143f, 0.0071f, 0.9101f); // placed by the user in testing
        private static readonly Vector2 Size = PanelSize;

        private readonly PauseController? _pause;
        private readonly PauseMenuViewController _view;
        private readonly ConfigStore _config;
        private readonly ILog _log;
        private FloatingScreen? _screen;
        private readonly EnvironmentSpawnRotation? _spawnRotation;
        private SaberDeck.Platform.SpawnRotationPivot? _pivot;

        /// <summary>Size of the pause panel's handle bar; the HUD copies it so both bars look the same.</summary>
        internal static Vector3? HandleScale { get; private set; }

        private void RememberHandle()
        {
            if (_screen != null && _screen.Handle != null) HandleScale = _screen.Handle.transform.localScale;
        }

        public PauseMenuPanel([InjectOptional] PauseController? pause, PauseMenuViewController view, ConfigStore config, ILog log,
            [InjectOptional] EnvironmentSpawnRotation? spawnRotation)
        {
            _spawnRotation = spawnRotation;
            _pause = pause;
            _view = view;
            _config = config;
            _log = log;
        }

        public void Initialize()
        {
            MenuOverlays.SetInGame(true);
            if (!_config.Current.Enabled || !_config.Current.PauseMenu.Enabled) return;
            if (_pause == null)
            {
                _log.Info("Pause panel: no PauseController in this scene, panel not available.");
                return;
            }
            _pause.didPauseEvent += Show;
            _pause.didResumeEvent += LockAgain;
            if (_config.Current.PauseMenu.Content.When == ShowWhen.Always)
            {
                Show(); // visible the whole song; it only shows information then, nothing has to be pressed
            }
            else
            {
                _pause.didStartToResumeEvent += Hide;
                _pause.didResumeEvent += Hide;
            }
            _pause.didReturnToMenuEvent += Hide;
            _view.MoveModeChanged += OnMoveModeChanged;
        }

        public void Dispose()
        {
            MenuOverlays.SetInGame(false);
            if (_pause != null)
            {
                _pause.didPauseEvent -= Show;
                _pause.didResumeEvent -= LockAgain;
                _pause.didStartToResumeEvent -= Hide;
                _pause.didResumeEvent -= Hide;
                _pause.didReturnToMenuEvent -= Hide;
            }
            _view.MoveModeChanged -= OnMoveModeChanged;
            if (_screen != null) _screen.HandleReleased -= OnHandleReleased;
            if (_screen != null) UnityEngine.Object.Destroy(_screen.gameObject);
            _screen = null;
            if (_pivot != null) UnityEngine.Object.Destroy(_pivot.gameObject);
            _pivot = null;
        }

        private void Show()
        {
            try
            {
                if (_screen == null)
                {
                    var (position, rotation) = SavedPose();
                    _screen = FloatingScreen.CreateFloatingScreen(Size, true, position, rotation);
                    _screen.name = "SaberDeckPauseScreen";
                    _screen.HandleSide = FloatingScreen.Side.Bottom;
                    _screen.ShowHandle = false; // locked until the user opens the lock
                    _screen.HandleReleased += OnHandleReleased;
                    SaberDeck.Platform.ScreenUtil.FitHandle(_screen, PanelSize.x);
                    RememberHandle();
                    _screen.SetRootViewController(_view, ViewController.AnimationType.None);
                    if (_config.Current.Ui.FollowRotation)
                    {
                        _pivot = SaberDeck.Platform.SpawnRotationPivot.Create("SaberDeckPausePivot", _spawnRotation);
                        _pivot?.Adopt(_screen.transform, position, rotation);
                    }
                }
                _screen.gameObject.SetActive(true);
                SaberDeck.Platform.ScreenUtil.ApplyVisibility(_screen.gameObject, _config.Current.PauseMenu.Content.Visibility);
            }
            catch (Exception ex)
            {
                _log.Error("Could not show the SaberDeck pause panel.", ex);
            }
        }

        internal static (Vector3, Quaternion) PoseOf(PauseMenuConfig cfg)
        {
            if (cfg.Position is float[] p && p.Length == 3 && cfg.Rotation is float[] r && r.Length == 4)
                return (new Vector3(p[0], p[1], p[2]), new Quaternion(r[0], r[1], r[2], r[3]));
            return (DefaultPosition, DefaultRotation);
        }

        private (Vector3, Quaternion) SavedPose()
        {
            var cfg = _config.Current.PauseMenu;
            if (cfg.Position is float[] p && p.Length == 3 && cfg.Rotation is float[] r && r.Length == 4)
                return (new Vector3(p[0], p[1], p[2]), new Quaternion(r[0], r[1], r[2], r[3]));
            return (DefaultPosition, DefaultRotation);
        }

        private void OnMoveModeChanged(bool unlocked)
        {
            if (_screen == null) return;
            _screen.ShowHandle = unlocked;
            SaberDeck.Platform.ScreenUtil.FitHandle(_screen, PanelSize.x);
            RememberHandle();
            if (unlocked)
            {
                SaberDeck.Platform.ScreenUtil.ApplyVisibility(_screen.gameObject, _config.Current.PauseMenu.Content.Visibility);
            }
        }

        private void OnHandleReleased(object sender, FloatingScreenHandleEventArgs args)
        {
            var p = args.Position;
            var r = args.Rotation;
            if (_pivot != null) (p, r) = _pivot.ToLocal(p, r); // saved relative to the play direction
            _config.Current.PauseMenu.Position = new[] { p.x, p.y, p.z };
            _config.Current.PauseMenu.Rotation = new[] { r.x, r.y, r.z, r.w };
            _config.Save();
        }

        private void LockAgain() => _view.ForceLock();

        private void Hide()
        {
            if (_screen == null) return;
            _screen.ShowHandle = false;
            _screen.gameObject.SetActive(false);
        }
    }
}

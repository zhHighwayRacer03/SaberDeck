using System;
using System.Linq;
using Libraries.HM.HMLib.VR;
using SaberDeck.Core.Config;
using SaberDeck.Core.Logging;
using SaberDeck.Core.Obs;
using UnityEngine;
using UnityEngine.XR;
using Zenject;

namespace SaberDeck.Platform
{
    /// <summary>Short double vibration on both controllers when a new stream warning appears. Off by default
    /// (Panel &amp; HUD → "Vibrate on stream warnings"). Uses the game's own haptics and its vibration setting.</summary>
    internal sealed class WarningHaptics : IInitializable, IDisposable
    {
        private readonly ObsMonitor _monitor;
        private readonly ConfigStore _config;
        private readonly ILog _log;
        private HapticPresetSO? _preset;
        private DateTime _last = DateTime.MinValue;

        public WarningHaptics(ObsMonitor monitor, ConfigStore config, ILog log)
        {
            _monitor = monitor;
            _config = config;
            _log = log;
        }

        public void Initialize() => _monitor.WarningsChanged += OnWarningsChanged;
        public void Dispose() => _monitor.WarningsChanged -= OnWarningsChanged;

        private void OnWarningsChanged(StreamWarning old, StreamWarning now)
        {
            var c = _config.Current;
            if (!c.Enabled || !c.Hud.WarningHaptics) return;
            if ((now & ~old) == StreamWarning.None) return; // only for a newly appeared warning
            if (DateTime.UtcNow - _last < TimeSpan.FromSeconds(15)) return; // never a vibration storm
            _last = DateTime.UtcNow;
            MainThread.Run(Play);
        }

        public void Play()
        {
            try
            {
                var manager = Resources.FindObjectsOfTypeAll<HapticFeedbackManager>().FirstOrDefault(m => m != null && m.isActiveAndEnabled);
                if (manager == null) return;
                if (_preset == null)
                {
                    _preset = ScriptableObject.CreateInstance<HapticPresetSO>();
                    _preset._duration = 0.35f;
                    _preset._strength = 0.8f;
                    _preset._frequency = 0.5f;
                    _preset._continuous = false;
                }
                manager.PlayHapticFeedback(XRNode.LeftHand, _preset);
                manager.PlayHapticFeedback(XRNode.RightHand, _preset);
            }
            catch (Exception ex)
            {
                _log.Debug("Vibration not possible: " + ex.Message);
            }
        }
    }
}

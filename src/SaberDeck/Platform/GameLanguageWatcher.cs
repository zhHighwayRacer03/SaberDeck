using System;
using SaberDeck.Core.Logging;

namespace SaberDeck.Platform
{
    /// <summary>Gets told by Beat Saber (BGLib.Polyglot) when the game language changes. Registered once per game
    /// session (Beat Saber 1.40 has no way to unregister), and forwards to a static event.</summary>
    internal sealed class GameLanguageWatcher : BGLib.Polyglot.ILocalize
    {
        private static GameLanguageWatcher? _registered;

        /// <summary>Raised on the main thread after the game switched its language.</summary>
        public static event Action? Changed;

        public static void EnsureRegistered(ILog log)
        {
            if (_registered != null) return;
            try
            {
                var model = BGLib.Polyglot.Localization.Instance;
                if (model == null) return;
                var watcher = new GameLanguageWatcher();
                _registered = watcher; // set first: AddOnLocalizeEvent may call OnLocalize right away
                model.AddOnLocalizeEvent(watcher);
            }
            catch (Exception ex)
            {
                _registered = null;
                log.Debug("Game language watcher not available: " + ex.GetType().Name);
            }
        }

        public void OnLocalize(BGLib.Polyglot.LocalizationModel localization)
        {
            try { Changed?.Invoke(); }
            catch (Exception) { /* a listener failed; the game must not be affected */ }
        }
    }
}

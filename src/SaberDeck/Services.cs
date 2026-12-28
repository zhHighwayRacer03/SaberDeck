using System;
using SaberDeck.Core.Config;
using SaberDeck.Core.Localization;
using SaberDeck.Core.Logging;
using SaberDeck.Core.Obs;
using SaberDeck.Platform;
using Zenject;

namespace SaberDeck
{
    /// <summary>Decides the UI language: follow Beat Saber (default) or the manual choice; English fallback.</summary>
    internal sealed class LanguageService : IDisposable
    {
        private readonly ConfigStore _config;
        private readonly Localizer _localizer;
        private readonly ILog _log;
        private string? _lastLogged;

        public LanguageService(ConfigStore config, Localizer localizer, ILog log)
        {
            _config = config;
            _localizer = localizer;
            _log = log;
            GameLanguageWatcher.Changed += OnGameLanguageChanged;
        }

        /// <summary>Raised on the main thread when the SaberDeck UI language changed (game language switched while
        /// following the game, or a manual choice). Panels and the HUD re-read their texts.</summary>
        public event Action? LanguageChanged;

        public void Dispose() => GameLanguageWatcher.Changed -= OnGameLanguageChanged;

        private void OnGameLanguageChanged()
        {
            if (Refresh()) LanguageChanged?.Invoke();
        }

        /// <summary>Like <see cref="Refresh"/>, and tells every listener when the language changed.</summary>
        public bool RefreshAndNotify()
        {
            var changed = Refresh();
            if (changed) LanguageChanged?.Invoke();
            return changed;
        }

        /// <summary>Raw name of the game's language (for display), if known.</summary>
        public string? GameLanguageRaw { get; private set; }
        public string? GameLanguageCode { get; private set; }

        /// <summary>Re-evaluates the language. Returns true if the UI language changed.</summary>
        public bool Refresh()
        {
            GameLanguageWatcher.EnsureRegistered(_log);
            var (code, raw) = GameLanguage.Detect(_log);
            GameLanguageCode = code;
            GameLanguageRaw = raw;
            var lang = _config.Current.Language;
            var wanted = lang.Mode == LanguageModes.Manual ? lang.Manual : code ?? SupportedLanguages.Fallback;
            var changed = _localizer.SetLanguage(wanted);
            var summary = lang.Mode + " game=" + (raw ?? "unknown") + " -> " + _localizer.CurrentLanguage;
            if (summary != _lastLogged)
            {
                _log.Info("UI language: " + summary);
                _lastLogged = summary;
            }
            return changed;
        }
    }

    /// <summary>Starts the connection on game start if the user enabled Auto Connect. Never sends any OBS
    /// output command (stream/record) on its own.</summary>
    internal sealed class AutoConnectStarter : IInitializable
    {
        private readonly ConfigStore _config;
        private readonly ObsConnectionManager _connection;
        private readonly ILog _log;

        public AutoConnectStarter(ConfigStore config, ObsConnectionManager connection, ILog log)
        {
            _config = config;
            _connection = connection;
            _log = log;
        }

        public void Initialize()
        {
            if (!_config.Current.Enabled)
            {
                _log.Info("SaberDeck is switched off in its settings; not connecting.");
                return;
            }
            if (!_config.Current.Obs.AutoConnect) return;
            _log.Info("Auto connect is enabled; connecting to OBS in the background.");
            _connection.Connect();
        }
    }

    internal static class ConnectionSettingsFactory
    {
        public static Func<ObsConnectionSettings> Create(ConfigStore config, SecretStore secrets) => () =>
        {
            var obs = config.Current.Obs;
            return new ObsConnectionSettings
            {
                Host = obs.Host,
                Port = obs.Port,
                Password = obs.UseAuthentication ? secrets.GetObsPassword() : null,
                AutoReconnect = obs.AutoReconnect,
            };
        };
    }
}

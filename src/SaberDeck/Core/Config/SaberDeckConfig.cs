using Newtonsoft.Json;
using SaberDeck.Core.Obs;

namespace SaberDeck.Core.Config
{
    /// <summary>Versioned, non-secret settings stored as UserData/SaberDeck/SaberDeck.json.
    /// Passwords are NEVER stored here (see SecretStore).</summary>
    public sealed class SaberDeckConfig
    {
        public const int CurrentVersion = 7;

        [JsonProperty("configVersion")] public int ConfigVersion { get; set; } = CurrentVersion;
        /// <summary>Master switch. false = no OBS connection, no auto connect, no pause panel; only the menu stays
        /// reachable so the mod can be switched on again.</summary>
        [JsonProperty("enabled")] public bool Enabled { get; set; } = true;
        [JsonProperty("obs")] public ObsConfig Obs { get; set; } = new ObsConfig();
        [JsonProperty("language")] public LanguageConfig Language { get; set; } = new LanguageConfig();
        [JsonProperty("logging")] public LoggingConfig Logging { get; set; } = new LoggingConfig();
        [JsonProperty("quickActions")] public System.Collections.Generic.List<QuickActionConfig> QuickActions { get; set; } = new System.Collections.Generic.List<QuickActionConfig>();
        [JsonProperty("privacy")] public PrivacyConfig Privacy { get; set; } = new PrivacyConfig();
        [JsonProperty("automation")] public AutomationConfig Automation { get; set; } = new AutomationConfig();
        [JsonProperty("ui")] public UiConfig Ui { get; set; } = new UiConfig();
        [JsonProperty("streamerBot")] public StreamerBotConfig StreamerBot { get; set; } = new StreamerBotConfig();
        [JsonProperty("recording")] public RecordingConfig Recording { get; set; } = new RecordingConfig();
        /// <summary>The streamer's main microphone in OBS (HUD level bar, mute state in HUD and pause panel).
        /// null = automatic: the first microphone OBS reports.</summary>
        [JsonProperty("mainMic", NullValueHandling = NullValueHandling.Ignore)] public InputRef? MainMic { get; set; }
        [JsonProperty("hud")] public HudConfig Hud { get; set; } = new HudConfig();
        [JsonProperty("pauseMenu")] public PauseMenuConfig PauseMenu { get; set; } = new PauseMenuConfig();

        public sealed class ObsConfig
        {
            [JsonProperty("host")] public string Host { get; set; } = ObsProtocolInfo.DefaultHost;
            [JsonProperty("port")] public int Port { get; set; } = ObsProtocolInfo.DefaultPort;
            [JsonProperty("useAuthentication")] public bool UseAuthentication { get; set; } = true;
            [JsonProperty("autoConnect")] public bool AutoConnect { get; set; } = false;
            [JsonProperty("autoReconnect")] public bool AutoReconnect { get; set; } = true;
            /// <summary>Saved OBS connections (e.g. "PC", "Laptop"). host/port/useAuthentication above always hold the
            /// active profile's values.</summary>
            [JsonProperty("profiles")] public System.Collections.Generic.List<ObsProfile> Profiles { get; set; } = new System.Collections.Generic.List<ObsProfile>();
            [JsonProperty("activeProfile")] public string ActiveProfile { get; set; } = SecretStore.DefaultProfileId;
        }

        public sealed class ObsProfile
        {
            public const int MaxProfiles = 10;
            public const int MaxNameLength = 24;
            [JsonProperty("id")] public string Id { get; set; } = System.Guid.NewGuid().ToString("N");
            [JsonProperty("name")] public string Name { get; set; } = "OBS";
            [JsonProperty("host")] public string Host { get; set; } = ObsProtocolInfo.DefaultHost;
            [JsonProperty("port")] public int Port { get; set; } = ObsProtocolInfo.DefaultPort;
            [JsonProperty("useAuthentication")] public bool UseAuthentication { get; set; } = true;
        }

        public sealed class LanguageConfig
        {
            /// <summary>"FollowGame" (default) or "Manual".</summary>
            [JsonProperty("mode")] public string Mode { get; set; } = LanguageModes.FollowGame;
            /// <summary>Language code used when Mode == Manual. One of SupportedLanguages.Codes.</summary>
            [JsonProperty("manual")] public string Manual { get; set; } = "en";
        }

        public sealed class LoggingConfig
        {
            [JsonProperty("verbose")] public bool Verbose { get; set; } = false;
        }
    }

    public static class LanguageModes
    {
        public const string FollowGame = "FollowGame";
        public const string Manual = "Manual";
    }
}

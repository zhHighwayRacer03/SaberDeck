using System.Linq;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SaberDeck.Core.Localization;
using SaberDeck.Core.Logging;
using SaberDeck.Core.Obs;

namespace SaberDeck.Core.Config
{
    /// <summary>Loads, validates, migrates and saves SaberDeck.json. An unreadable file is backed up
    /// (never silently deleted) and replaced by defaults.</summary>
    public sealed class ConfigStore
    {
        public const string FileName = "SaberDeck.json";

        private readonly string _directory;
        private readonly ILog _log;
        private readonly object _gate = new object();

        public string FilePath => Path.Combine(_directory, FileName);
        public SaberDeckConfig Current { get; private set; } = new SaberDeckConfig();

        /// <summary>Human readable notes from the last load (validation fixes, recovery).</summary>
        public IReadOnlyList<string> LoadNotes { get; private set; } = Array.Empty<string>();

        public event Action? Changed;

        public ConfigStore(string directory, ILog log)
        {
            _directory = directory;
            _log = log;
        }

        public SaberDeckConfig Load()
        {
            lock (_gate)
            {
                var notes = new List<string>();
                SaberDeckConfig config;
                if (!File.Exists(FilePath))
                {
                    config = new SaberDeckConfig();
                    notes.Add("No config file found; using defaults.");
                    Validate(config, notes); // creates the default OBS profile etc.
                    Current = config;
                    SaveLocked();
                }
                else
                {
                    try
                    {
                        var text = File.ReadAllText(FilePath, Encoding.UTF8);
                        var json = JObject.Parse(text);
                        Migrate(json, notes);
                        config = json.ToObject<SaberDeckConfig>() ?? new SaberDeckConfig();
                    }
                    catch (Exception ex) when (ex is JsonException || ex is IOException || ex is UnauthorizedAccessException)
                    {
                        var backup = BackupInvalidFile();
                        notes.Add("Config file was invalid (" + ex.GetType().Name + "); backed up to " + Path.GetFileName(backup) + " and reset to defaults.");
                        config = new SaberDeckConfig();
                    }
                    Validate(config, notes);
                    Current = config;
                    SaveLocked();
                }
                LoadNotes = notes;
                foreach (var note in notes) _log.Info("Config: " + note);
                return Current;
            }
        }

        /// <summary>Upgrades older config layouts in place. Version 1 is the first released layout.</summary>
        public static void Migrate(JObject json, List<string> notes)
        {
            var version = (int?)json["configVersion"] ?? 0;
            if (version > SaberDeckConfig.CurrentVersion)
            {
                notes.Add("Config was written by a newer SaberDeck (version " + version + "); unknown fields are ignored.");
                return;
            }
            if (version < 1)
            {
                // Pre-release / hand-written file without version: fields already match v1.
                json["configVersion"] = 1;
                version = 1;
                notes.Add("Migrated config to version 1.");
            }
            if (version < 2)
            {
                // v2 (0.3.0): quick actions and privacy mode. Existing settings stay untouched.
                if (json["quickActions"] == null) json["quickActions"] = new JArray();
                if (json["privacy"] == null) json["privacy"] = JObject.FromObject(new PrivacyConfig());
                if (json["pauseMenu"] == null) json["pauseMenu"] = JObject.FromObject(new PauseMenuConfig());
                json["configVersion"] = 2;
                version = 2;
                notes.Add("Migrated config to version 2 (quick actions, privacy mode).");
            }
            if (version < 3)
            {
                // v3: the recording step got start/stop; its old "toggle" meant pause/resume.
                foreach (var action in (json["quickActions"] as JArray ?? new JArray()).OfType<JObject>())
                    foreach (var step in (action["steps"] as JArray ?? new JArray()).OfType<JObject>())
                    {
                        var type = (string?)step["type"];
                        var mode = (string?)step["mode"];
                        if (type == "record_pause" && mode == "toggle") step["mode"] = "pause_toggle";
                        if (type == "replay_save" && mode == "run") step["mode"] = "save";
                    }
                json["configVersion"] = 3;
                notes.Add("Migrated config to version 3 (recording/stream/replay/delay steps).");
                version = 3;
            }
            if (version < 4)
            {
                // v4 (0.4.0): automations, off by default.
                if (json["automation"] == null) json["automation"] = JObject.FromObject(new AutomationConfig());
                json["configVersion"] = 4;
                version = 4;
                notes.Add("Migrated config to version 4 (automations, off by default).");
            }
            if (version < 5)
            {
                // v5 (0.5.0): OBS profiles. The existing connection becomes the default profile (see ValidateProfiles).
                json["configVersion"] = 5;
                notes.Add("Migrated config to version 5 (OBS profiles).");
            }
            if (version < 6)
            {
                // v6 (1.1.0): mic level, stream warnings, chapters, filter/media steps – all new fields have safe defaults.
                json["configVersion"] = 6;
                notes.Add("Migrated config to version 6 (mic level, stream warnings, chapters, filter/media steps).");
            }
            if (version < 7)
            {
                // v7 (1.2.0): one main microphone in the settings instead of a HUD-only choice.
                if (json["hud"] is JObject hud && hud["micInput"] is JObject mic && json["mainMic"] == null)
                {
                    json["mainMic"] = mic.DeepClone();
                    hud.Remove("micInput");
                }
                json["configVersion"] = 7;
                notes.Add("Migrated config to version 7 (main microphone).");
            }
        }

        public static void Validate(SaberDeckConfig config, List<string> notes)
        {
            if (config.Obs == null) { config.Obs = new SaberDeckConfig.ObsConfig(); notes.Add("Missing obs section restored."); }
            if (config.Language == null) { config.Language = new SaberDeckConfig.LanguageConfig(); notes.Add("Missing language section restored."); }
            if (config.Logging == null) config.Logging = new SaberDeckConfig.LoggingConfig();

            config.Obs.Host = (config.Obs.Host ?? string.Empty).Trim();
            if (ObsEndpoint.TryCreate(config.Obs.Host, config.Obs.Port, out _) != null)
            {
                if (ObsEndpoint.TryCreate(config.Obs.Host, ObsProtocolInfo.DefaultPort, out _) != null)
                {
                    notes.Add("Invalid OBS host '" + config.Obs.Host + "' replaced by " + ObsProtocolInfo.DefaultHost + ".");
                    config.Obs.Host = ObsProtocolInfo.DefaultHost;
                }
                if (config.Obs.Port < 1 || config.Obs.Port > 65535)
                {
                    notes.Add("Invalid OBS port " + config.Obs.Port.ToString(CultureInfo.InvariantCulture) + " replaced by " + ObsProtocolInfo.DefaultPort + ".");
                    config.Obs.Port = ObsProtocolInfo.DefaultPort;
                }
            }

            if (config.Language.Mode != LanguageModes.FollowGame && config.Language.Mode != LanguageModes.Manual)
            {
                notes.Add("Unknown language mode '" + config.Language.Mode + "'; using FollowGame.");
                config.Language.Mode = LanguageModes.FollowGame;
            }
            if (!SupportedLanguages.IsSupported(config.Language.Manual))
            {
                notes.Add("Unsupported manual language '" + config.Language.Manual + "'; using en.");
                config.Language.Manual = SupportedLanguages.Fallback;
            }
            if (config.Hud != null && config.Hud.MicInput != null)
            {
                if (config.MainMic == null) config.MainMic = config.Hud.MicInput;
                config.Hud.MicInput = null;
            }
            if (config.MainMic != null && string.IsNullOrWhiteSpace(config.MainMic.Name) && string.IsNullOrWhiteSpace(config.MainMic.Uuid))
                config.MainMic = null;
            ValidateActions(config, notes);
            config.ConfigVersion = SaberDeckConfig.CurrentVersion;
        }

        public const int MaxQuickActions = 50;

        /// <summary>Host/port/auth edited in the settings belong to the active profile.</summary>
        public static void SyncActiveProfile(SaberDeckConfig config)
        {
            var obs = config.Obs;
            var active = obs.Profiles?.FirstOrDefault(p => p.Id == obs.ActiveProfile);
            if (active == null) return;
            active.Host = obs.Host;
            active.Port = obs.Port;
            active.UseAuthentication = obs.UseAuthentication;
        }

        /// <summary>Makes another profile active: its values are copied into config.Obs. Caller saves.</summary>
        public static bool ActivateProfile(SaberDeckConfig config, string profileId)
        {
            SyncActiveProfile(config);
            var obs = config.Obs;
            var target = obs.Profiles.FirstOrDefault(p => p.Id == profileId);
            if (target == null) return false;
            obs.ActiveProfile = target.Id;
            obs.Host = target.Host;
            obs.Port = target.Port;
            obs.UseAuthentication = target.UseAuthentication;
            return true;
        }

        /// <summary>Always at least one profile; the active one exists and its values are mirrored in config.Obs.</summary>
        private static void ValidateProfiles(SaberDeckConfig config)
        {
            var obs = config.Obs;
            if (obs.Profiles == null) obs.Profiles = new List<SaberDeckConfig.ObsProfile>();
            obs.Profiles.RemoveAll(p => p == null);
            var ids = new HashSet<string>();
            foreach (var p in obs.Profiles)
            {
                if (string.IsNullOrWhiteSpace(p.Id) || !ids.Add(p.Id)) p.Id = Guid.NewGuid().ToString("N");
                p.Name = string.IsNullOrWhiteSpace(p.Name) ? "OBS" : p.Name.Trim();
                if (p.Name.Length > SaberDeckConfig.ObsProfile.MaxNameLength) p.Name = p.Name.Substring(0, SaberDeckConfig.ObsProfile.MaxNameLength);
                if (p.Port < 1 || p.Port > 65535) p.Port = ObsProtocolInfo.DefaultPort;
                if (string.IsNullOrWhiteSpace(p.Host)) p.Host = ObsProtocolInfo.DefaultHost;
            }
            if (obs.Profiles.Count > SaberDeckConfig.ObsProfile.MaxProfiles)
                obs.Profiles.RemoveRange(SaberDeckConfig.ObsProfile.MaxProfiles, obs.Profiles.Count - SaberDeckConfig.ObsProfile.MaxProfiles);
            if (obs.Profiles.Count == 0)
            {
                obs.Profiles.Add(new SaberDeckConfig.ObsProfile
                {
                    Id = SecretStore.DefaultProfileId, Name = "OBS", Host = obs.Host, Port = obs.Port, UseAuthentication = obs.UseAuthentication,
                });
            }
            var active = obs.Profiles.FirstOrDefault(p => p.Id == obs.ActiveProfile) ?? obs.Profiles[0];
            obs.ActiveProfile = active.Id;
            obs.Host = active.Host;
            obs.Port = active.Port;
            obs.UseAuthentication = active.UseAuthentication;
        }

        /// <summary>null is valid (= default); otherwise the right length, finite and within +-limit.</summary>
        private static bool ValidPose(float[]? values, int length, float limit)
        {
            if (values == null) return true;
            if (values.Length != length) return false;
            foreach (var v in values)
                if (float.IsNaN(v) || float.IsInfinity(v) || Math.Abs(v) > limit) return false;
            return true;
        }

        private static void ValidateActions(SaberDeckConfig config, List<string> notes)
        {
            if (config.QuickActions == null) config.QuickActions = new List<QuickActionConfig>();
            if (config.Privacy == null) config.Privacy = new PrivacyConfig();
            if (config.PauseMenu == null) config.PauseMenu = new PauseMenuConfig();
            if (config.Ui == null) config.Ui = new UiConfig();
            if (config.StreamerBot == null) config.StreamerBot = new StreamerBotConfig();
            if (config.Recording == null) config.Recording = new RecordingConfig();
            if (config.StreamerBot.Port < 1 || config.StreamerBot.Port > 65535) config.StreamerBot.Port = 8080;
            if (string.IsNullOrWhiteSpace(config.StreamerBot.Host)) config.StreamerBot.Host = "127.0.0.1";
            if (string.IsNullOrWhiteSpace(config.StreamerBot.Endpoint)) config.StreamerBot.Endpoint = "/";
            if (config.Hud == null) config.Hud = new HudConfig();
            if (config.Hud.Content == null) config.Hud.Content = new HudContentConfig();
            if (!ValidPose(config.Hud.MenuPosition, 3, 10f) || !ValidPose(config.Hud.MenuRotation, 4, 1.01f)) { config.Hud.MenuPosition = null; config.Hud.MenuRotation = null; }
            if (!ValidPose(config.PauseMenu.MenuPosition, 3, 10f) || !ValidPose(config.PauseMenu.MenuRotation, 4, 1.01f)) { config.PauseMenu.MenuPosition = null; config.PauseMenu.MenuRotation = null; }
            if (config.PauseMenu.Content == null) config.PauseMenu.Content = new PanelContentConfig();
            if (!((IList<string>)Visibility.All).Contains(config.Hud.Content.Visibility)) config.Hud.Content.Visibility = Visibility.HeadsetOnly;
            if (!((IList<string>)Visibility.All).Contains(config.PauseMenu.Content.Visibility)) config.PauseMenu.Content.Visibility = Visibility.HeadsetOnly;
            if (!((IList<string>)ShowWhen.All).Contains(config.PauseMenu.Content.When)) config.PauseMenu.Content.When = ShowWhen.PauseOnly;
            if (!((IList<string>)ShowWhen.All).Contains(config.Hud.Content.When)) config.Hud.Content.When = ShowWhen.Always;
            if (!ValidPose(config.Hud.Position, 3, 10f) || !ValidPose(config.Hud.Rotation, 4, 1.01f))
            {
                config.Hud.Position = null;
                config.Hud.Rotation = null;
            }
            ValidateProfiles(config);
            if (config.Automation == null) config.Automation = new AutomationConfig();
            if (config.Automation.Rules == null) config.Automation.Rules = new List<AutomationRule>();
            config.Automation.Rules.RemoveAll(r => r == null || !((IList<string>)AutomationTriggers.All).Contains(r.Trigger));
            if (config.Automation.Rules.Count > AutomationConfig.MaxRules)
                config.Automation.Rules.RemoveRange(AutomationConfig.MaxRules, config.Automation.Rules.Count - AutomationConfig.MaxRules);
            var ruleIds = new HashSet<string>();
            foreach (var rule in config.Automation.Rules)
            {
                if (string.IsNullOrWhiteSpace(rule.Id) || !ruleIds.Add(rule.Id)) rule.Id = Guid.NewGuid().ToString("N");
                if (rule.ActionId == null) rule.ActionId = string.Empty;
            }
            if (!ValidPose(config.PauseMenu.Position, 3, 10f) || !ValidPose(config.PauseMenu.Rotation, 4, 1.01f))
            {
                if (config.PauseMenu.Position != null || config.PauseMenu.Rotation != null) notes.Add("Invalid pause panel position reset.");
                config.PauseMenu.Position = null;
                config.PauseMenu.Rotation = null;
            }
            if (config.Privacy.MuteInputs == null) config.Privacy.MuteInputs = new List<InputRef>();
            if (config.Privacy.HideItems == null) config.Privacy.HideItems = new List<ItemRef>();
            config.QuickActions.RemoveAll(a => a == null);
            if (config.QuickActions.Count > MaxQuickActions)
            {
                notes.Add("Too many quick actions; only the first " + MaxQuickActions + " are kept.");
                config.QuickActions.RemoveRange(MaxQuickActions, config.QuickActions.Count - MaxQuickActions);
            }
            var ids = new HashSet<string>();
            foreach (var action in config.QuickActions)
            {
                if (string.IsNullOrWhiteSpace(action.Id) || !ids.Add(action.Id)) action.Id = Guid.NewGuid().ToString("N");
                action.Name = string.IsNullOrWhiteSpace(action.Name) ? "Action" : action.Name.Trim();
                if (action.Name.Length > QuickActionConfig.MaxNameLength) action.Name = action.Name.Substring(0, QuickActionConfig.MaxNameLength);
                if (action.Steps == null) action.Steps = new List<QuickStep>();
                var before = action.Steps.Count;
                action.Steps.RemoveAll(s => s == null || !((IList<string>)QuickStepTypes.All).Contains(s.Type));
                if (action.Steps.Count != before) notes.Add("Removed unknown steps from quick action '" + action.Name + "'.");
                if (action.Steps.Count > QuickActionConfig.MaxSteps) action.Steps.RemoveRange(QuickActionConfig.MaxSteps, action.Steps.Count - QuickActionConfig.MaxSteps);
                foreach (var step in action.Steps)
                {
                    if (step.Type == QuickStepTypes.Delay)
                    {
                        var seconds = QuickStepTypes.ParseDelay(step.Mode);
                        step.Mode = QuickStepTypes.FormatDelay(seconds ?? 1);
                        continue;
                    }
                    if (!((IList<string>)QuickStepTypes.ModesFor(step.Type)).Contains(step.Mode)) step.Mode = QuickStepTypes.ModesFor(step.Type)[0];
                }
            }
        }

        public void Save()
        {
            lock (_gate)
            {
                SyncActiveProfile(Current);
                SaveLocked();
            }
            Changed?.Invoke();
        }

        private void SaveLocked()
        {
            try
            {
                Directory.CreateDirectory(_directory);
                var tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonConvert.SerializeObject(Current, Formatting.Indented), new UTF8Encoding(false));
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(tmp, FilePath);
            }
            catch (Exception ex)
            {
                _log.Error("Could not save config.", ex);
            }
        }

        private string BackupInvalidFile()
        {
            var backup = FilePath + ".invalid-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            try
            {
                File.Copy(FilePath, backup, true);
            }
            catch (Exception ex)
            {
                _log.Warn("Could not back up invalid config: " + ex.Message);
            }
            return backup;
        }
    }
}

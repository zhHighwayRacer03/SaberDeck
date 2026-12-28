using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace SaberDeck.Core.Config
{
    /// <summary>Kinds of quick-action steps. Steps that start/stop the stream or start/stop a recording are allowed,
    /// but an action containing one always asks for confirmation before it runs.</summary>
    public static class QuickStepTypes
    {
        public const string Scene = "scene";             // switch program scene
        public const string Mute = "mute";               // modes: toggle | mute | unmute
        public const string Source = "source";           // modes: toggle | show | hide
        public const string Record = "record_pause";     // id kept from 0.3.0 configs; modes see below
        public const string Stream = "stream";           // modes: start | stop | toggle
        public const string SaveReplay = "replay_save";  // id kept from 0.3.0 configs; replay buffer: save | start | stop | toggle
        public const string VirtualCam = "vcam";         // modes: toggle | start | stop
        public const string StreamerBot = "sbaction";     // run a Streamer.bot action (mode "run")
        public const string Filter = "filter";            // source filter on/off (Source = scene/input name, FilterName)
        public const string Media = "media";              // media source play/pause/stop/restart (Input)
        public const string Delay = "delay";             // mode = seconds to wait (typed by the user, 0.1-60)

        public static readonly IReadOnlyList<string> All = new[] { Scene, Mute, Source, Record, Stream, SaveReplay, VirtualCam, StreamerBot, Filter, Media, Delay };

        public const double MinDelaySeconds = 0.1;
        public const double MaxDelaySeconds = 60;

        /// <summary>Parses a delay ("1.5" or "1,5"); null if invalid or out of range.</summary>
        public static double? ParseDelay(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var t = text!.Trim().Replace(',', '.');
            if (!double.TryParse(t, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v)) return null;
            if (double.IsNaN(v) || v < MinDelaySeconds || v > MaxDelaySeconds) return null;
            return Math.Round(v, 1);
        }

        public static string FormatDelay(double seconds) => seconds.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        public static IReadOnlyList<string> ModesFor(string type)
        {
            switch (type)
            {
                case Mute: return new[] { "toggle", "mute", "unmute" };
                case Source: return new[] { "toggle", "show", "hide" };
                case Record: return new[] { "start", "stop", "toggle", "pause", "resume", "pause_toggle" };
                case Stream: return new[] { "start", "stop", "toggle" };
                case SaveReplay: return new[] { "save", "start", "stop", "toggle" };
                case VirtualCam: return new[] { "toggle", "start", "stop" };
                case Filter: return new[] { "toggle", "on", "off" };
                case Media: return new[] { "playpause", "play", "pause", "stop", "restart" };
                default: return new[] { "run" };
            }
        }

        /// <summary>Steps that can start or end what viewers see/what is recorded: the action asks before running.</summary>
        public static bool NeedsConfirmation(QuickStep step) =>
            step.Type == Stream || (step.Type == Record && (step.Mode == "start" || step.Mode == "stop" || step.Mode == "toggle"));
    }

    public sealed class QuickStep
    {
        [JsonProperty("type")] public string Type { get; set; } = QuickStepTypes.Scene;
        [JsonProperty("mode")] public string Mode { get; set; } = "toggle";
        /// <summary>Scene name (scene step) or the scene/group that contains the item (source step).</summary>
        [JsonProperty("scene", NullValueHandling = NullValueHandling.Ignore)] public string? Scene { get; set; }
        [JsonProperty("sceneUuid", NullValueHandling = NullValueHandling.Ignore)] public string? SceneUuid { get; set; }
        [JsonProperty("input", NullValueHandling = NullValueHandling.Ignore)] public string? Input { get; set; }
        [JsonProperty("inputUuid", NullValueHandling = NullValueHandling.Ignore)] public string? InputUuid { get; set; }
        [JsonProperty("itemId", NullValueHandling = NullValueHandling.Ignore)] public int? ItemId { get; set; }
        [JsonProperty("source", NullValueHandling = NullValueHandling.Ignore)] public string? Source { get; set; }
        /// <summary>Streamer.bot action (sbaction step).</summary>
        [JsonProperty("sbActionId", NullValueHandling = NullValueHandling.Ignore)] public string? SbActionId { get; set; }
        [JsonProperty("sbActionName", NullValueHandling = NullValueHandling.Ignore)] public string? SbActionName { get; set; }
        /// <summary>Filter name (filter step); the filter's source is in <see cref="Source"/> (+ <see cref="SourceUuid"/>).</summary>
        [JsonProperty("filter", NullValueHandling = NullValueHandling.Ignore)] public string? FilterName { get; set; }
        [JsonProperty("sourceUuid", NullValueHandling = NullValueHandling.Ignore)] public string? SourceUuid { get; set; }

        public QuickStep Clone() => (QuickStep)MemberwiseClone();
    }

    public sealed class QuickActionConfig
    {
        public const int MaxSteps = 10;
        public const int MaxNameLength = 40;

        [JsonProperty("id")] public string Id { get; set; } = System.Guid.NewGuid().ToString("N");
        [JsonProperty("name")] public string Name { get; set; } = "Action";
        [JsonProperty("favorite")] public bool Favorite { get; set; }
        [JsonProperty("steps")] public List<QuickStep> Steps { get; set; } = new List<QuickStep>();

        public QuickActionConfig Clone() => new QuickActionConfig
        {
            Id = Id,
            Name = Name,
            Favorite = Favorite,
            Steps = Steps.ConvertAll(s => s.Clone()),
        };
    }

    public sealed class InputRef
    {
        [JsonProperty("name")] public string Name { get; set; } = string.Empty;
        [JsonProperty("uuid", NullValueHandling = NullValueHandling.Ignore)] public string? Uuid { get; set; }
    }

    public sealed class ItemRef
    {
        /// <summary>Scene or group containing the item.</summary>
        [JsonProperty("scene")] public string Scene { get; set; } = string.Empty;
        [JsonProperty("sceneUuid", NullValueHandling = NullValueHandling.Ignore)] public string? SceneUuid { get; set; }
        [JsonProperty("itemId")] public int ItemId { get; set; }
        [JsonProperty("source")] public string Source { get; set; } = string.Empty;
    }

    public sealed class PrivacyConfig
    {
        /// <summary>Scene to switch to. Empty by default – every user picks their own scene in the settings
        /// (scene names differ between setups). Without a scene, privacy mode only mutes/hides.</summary>
        [JsonProperty("scene")] public string? Scene { get; set; }
        [JsonProperty("sceneUuid", NullValueHandling = NullValueHandling.Ignore)] public string? SceneUuid { get; set; }
        [JsonProperty("muteInputs")] public List<InputRef> MuteInputs { get; set; } = new List<InputRef>();
        [JsonProperty("hideItems")] public List<ItemRef> HideItems { get; set; } = new List<ItemRef>();
        /// <summary>On exit, restore exactly the states that privacy mode changed.</summary>
        [JsonProperty("restoreOnExit")] public bool RestoreOnExit { get; set; } = true;
    }
}

namespace SaberDeck.Core.Config
{
    public sealed class PauseMenuConfig
    {
        /// <summary>Small SaberDeck panel next to the pause menu (privacy + favorites). Only visible while paused.</summary>
        [JsonProperty("enabled")] public bool Enabled { get; set; } = true;
        [JsonProperty("content")] public PanelContentConfig Content { get; set; } = new PanelContentConfig();
        /// <summary>Also show the panel in Beat Saber's main menu (own position there).</summary>
        [JsonProperty("showInMenu")] public bool ShowInMenu { get; set; }
        [JsonProperty("menuPosition", NullValueHandling = NullValueHandling.Ignore)] public float[]? MenuPosition { get; set; }
        [JsonProperty("menuRotation", NullValueHandling = NullValueHandling.Ignore)] public float[]? MenuRotation { get; set; }
        /// <summary>Position chosen by the user (x, y, z in metres), null = default next to the pause menu.</summary>
        [JsonProperty("position", NullValueHandling = NullValueHandling.Ignore)] public float[]? Position { get; set; }
        /// <summary>Rotation chosen by the user (quaternion x, y, z, w), null = default.</summary>
        [JsonProperty("rotation", NullValueHandling = NullValueHandling.Ignore)] public float[]? Rotation { get; set; }
    }
}

namespace SaberDeck.Core.Config
{
    public sealed class UiConfig
    {
        /// <summary>In 360°/90° maps the pause panel and HUD turn with the play direction (like Beat Saber's own HUD).</summary>
        [JsonProperty("followRotation")] public bool FollowRotation { get; set; } = true;
        /// <summary>false (default): audio inputs and sources are limited to the current program scene
        /// (plus OBS' global audio devices). true: show everything.</summary>
        [JsonProperty("showAllSources")] public bool ShowAllSources { get; set; }
    }
}

namespace SaberDeck.Core.Config
{
    /// <summary>Beat Saber events that can trigger a quick action (solo and campaign only).</summary>
    public static class AutomationTriggers
    {
        public const string SongStart = "song_start";   // level loaded and started
        public const string Pause = "pause";
        public const string Resume = "resume";
        public const string Finished = "finished";      // song cleared
        public const string Failed = "failed";
        public const string LevelExit = "level_exit";   // leaving the level (menu, restart, end screen)

        public static readonly IReadOnlyList<string> All = new[] { SongStart, Pause, Resume, Finished, Failed, LevelExit };
    }

    public sealed class AutomationRule
    {
        [JsonProperty("id")] public string Id { get; set; } = System.Guid.NewGuid().ToString("N");
        [JsonProperty("trigger")] public string Trigger { get; set; } = AutomationTriggers.SongStart;
        [JsonProperty("actionId")] public string ActionId { get; set; } = string.Empty;
        [JsonProperty("enabled")] public bool Enabled { get; set; } = true;
        /// <summary>The user explicitly confirmed that this rule may start/stop the stream or a recording.</summary>
        [JsonProperty("outputConfirmed")] public bool OutputConfirmed { get; set; }
    }

    public sealed class AutomationConfig
    {
        public const int MaxRules = 30;

        /// <summary>Master switch, off by default. Nothing runs automatically unless the user turns this on.</summary>
        [JsonProperty("enabled")] public bool Enabled { get; set; }
        /// <summary>Test mode: triggers are only logged ("would run ..."), nothing is sent to OBS.</summary>
        [JsonProperty("testMode")] public bool TestMode { get; set; }
        [JsonProperty("rules")] public List<AutomationRule> Rules { get; set; } = new List<AutomationRule>();
    }
}

namespace SaberDeck.Core.Config
{
    public sealed class HudConfig
    {
        /// <summary>Small status line (REC/LIVE/PRIVACY/OBS) during songs. Off by default.</summary>
        [JsonProperty("enabled")] public bool Enabled { get; set; }
        [JsonProperty("content")] public HudContentConfig Content { get; set; } = new HudContentConfig();
        /// <summary>Also show the HUD in Beat Saber's main menu (own position there).</summary>
        [JsonProperty("showInMenu")] public bool ShowInMenu { get; set; }
        [JsonProperty("menuPosition", NullValueHandling = NullValueHandling.Ignore)] public float[]? MenuPosition { get; set; }
        [JsonProperty("menuRotation", NullValueHandling = NullValueHandling.Ignore)] public float[]? MenuRotation { get; set; }
        [JsonProperty("position", NullValueHandling = NullValueHandling.Ignore)] public float[]? Position { get; set; }
        [JsonProperty("rotation", NullValueHandling = NullValueHandling.Ignore)] public float[]? Rotation { get; set; }
        /// <summary>Level bar of one audio input (e.g. the microphone) in the HUD. Off by default.</summary>
        [JsonProperty("showMicLevel")] public bool ShowMicLevel { get; set; }
        /// <summary>Only read from configs before version 7; moved to <see cref="SaberDeckConfig.MainMic"/>.</summary>
        [JsonProperty("micInput", NullValueHandling = NullValueHandling.Ignore)] public InputRef? MicInput { get; set; }
        /// <summary>Warn in the HUD about skipped frames, congestion and reconnects while streaming.</summary>
        [JsonProperty("streamWarnings")] public bool StreamWarnings { get; set; } = true;
        /// <summary>Also vibrate the controllers when a stream warning appears. Off by default.</summary>
        [JsonProperty("warningHaptics")] public bool WarningHaptics { get; set; }
    }

    public sealed class RecordingConfig
    {
        /// <summary>A chapter marker with the song name at every song start (only Hybrid MP4/MOV). Off by default.</summary>
        [JsonProperty("chapterPerSong")] public bool ChapterPerSong { get; set; }
    }
}

namespace SaberDeck.Core.Config
{
    /// <summary>Who may see the pause panel / HUD.</summary>
    public static class Visibility
    {
        /// <summary>Only inside the VR headset (not in the desktop window, Camera2 cameras or the stream).</summary>
        public const string HeadsetOnly = "hmd";
        /// <summary>Headset and desktop/stream cameras (Camera2 shows it if its "UI" layer is enabled).</summary>
        public const string Everywhere = "all";
        /// <summary>Only desktop window / Camera2 / stream, not in the headset (Beat Saber's DesktopOnly layer).</summary>
        public const string DesktopOnly = "desktop";
        public static readonly System.Collections.Generic.IReadOnlyList<string> All = new[] { HeadsetOnly, Everywhere, DesktopOnly };
    }

    /// <summary>When the pause panel / HUD is shown during a song.</summary>
    public static class ShowWhen
    {
        public const string PauseOnly = "pause";
        public const string Always = "always";
        public static readonly System.Collections.Generic.IReadOnlyList<string> All = new[] { PauseOnly, Always };
    }

    public sealed class PanelContentConfig
    {
        [JsonProperty("visibility")] public string Visibility { get; set; } = Config.Visibility.HeadsetOnly;
        /// <summary>"pause" (default) or "always" (also while playing; nothing to press then).</summary>
        [JsonProperty("when")] public string When { get; set; } = ShowWhen.PauseOnly;
        [JsonProperty("showStatus")] public bool ShowStatus { get; set; } = true;
        [JsonProperty("showPrivacy")] public bool ShowPrivacy { get; set; } = true;
        [JsonProperty("showFavorites")] public bool ShowFavorites { get; set; } = true;
    }

    public sealed class HudContentConfig
    {
        [JsonProperty("visibility")] public string Visibility { get; set; } = Config.Visibility.HeadsetOnly;
        /// <summary>"always" (default, whole song) or "pause" (only while paused).</summary>
        [JsonProperty("when")] public string When { get; set; } = ShowWhen.Always;
        [JsonProperty("showStream")] public bool ShowStream { get; set; } = true;
        [JsonProperty("showRecord")] public bool ShowRecord { get; set; } = true;
        [JsonProperty("showPrivacy")] public bool ShowPrivacy { get; set; } = true;
        [JsonProperty("showConnection")] public bool ShowConnection { get; set; } = true;
        // Statistics (second line). Off by default; only while one is on, OBS statistics are polled during songs.
        [JsonProperty("showFps")] public bool ShowFps { get; set; }
        [JsonProperty("showCpu")] public bool ShowCpu { get; set; }
        [JsonProperty("showFrames")] public bool ShowFrames { get; set; }
        [JsonProperty("showBitrate")] public bool ShowBitrate { get; set; }

        [JsonIgnore] public bool AnyStats => ShowFps || ShowCpu || ShowFrames || ShowBitrate;
    }
}

namespace SaberDeck.Core.Config
{
    public sealed class StreamerBotConfig
    {
        /// <summary>Connect to Streamer.bot at all. Off by default.</summary>
        [JsonProperty("enabled")] public bool Enabled { get; set; }
        [JsonProperty("host")] public string Host { get; set; } = "127.0.0.1";
        [JsonProperty("port")] public int Port { get; set; } = 8080;
        [JsonProperty("endpoint")] public string Endpoint { get; set; } = "/";
        [JsonProperty("useAuthentication")] public bool UseAuthentication { get; set; }
        /// <summary>Streamer.bot may control SaberDeck via custom events. Off by default.</summary>
        [JsonProperty("allowRemote")] public bool AllowRemote { get; set; }
        /// <summary>Remote commands may run quick actions that start/stop the stream or a recording. Off by default.</summary>
        [JsonProperty("allowRemoteOutputs")] public bool AllowRemoteOutputs { get; set; }
        /// <summary>Remote commands may turn privacy mode OFF (makes mics/sources live again). Off by default.</summary>
        [JsonProperty("allowRemotePrivacyOff")] public bool AllowRemotePrivacyOff { get; set; }
    }
}

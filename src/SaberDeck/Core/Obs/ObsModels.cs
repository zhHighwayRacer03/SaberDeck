using System.Linq;
using System;
using System.Collections.Generic;

namespace SaberDeck.Core.Obs
{
    public sealed class ObsScene
    {
        public string Name { get; }
        /// <summary>Scene UUID (obs-websocket 5.3+). Null on older servers.</summary>
        public string? Uuid { get; }
        public int Index { get; }

        public ObsScene(string name, string? uuid, int index)
        {
            Name = name;
            Uuid = uuid;
            Index = index;
        }

        public bool Matches(string? name, string? uuid)
        {
            if (!string.IsNullOrEmpty(Uuid) && !string.IsNullOrEmpty(uuid)) return Uuid == uuid;
            return name != null && Name == name;
        }
    }

    /// <summary>Stream or record output status as reported by OBS.</summary>
    public sealed class ObsOutputStatus
    {
        public static readonly ObsOutputStatus Unknown = new ObsOutputStatus(false, false, false, false, null, null);

        public bool Known { get; }
        public bool Active { get; }
        public bool Reconnecting { get; }
        public bool Paused { get; }
        /// <summary>Duration reported by OBS in milliseconds, captured at <see cref="CapturedUtc"/>.</summary>
        public long? DurationMs { get; }
        public DateTime? CapturedUtc { get; }

        public ObsOutputStatus(bool known, bool active, bool reconnecting, bool paused, long? durationMs, DateTime? capturedUtc)
        {
            Known = known;
            Active = active;
            Reconnecting = reconnecting;
            Paused = paused;
            DurationMs = durationMs;
            CapturedUtc = capturedUtc;
        }

        /// <summary>Duration extrapolated from the last OBS report by wall-clock time (not paused).</summary>
        public TimeSpan? DurationAt(DateTime utcNow)
        {
            if (!Active || DurationMs == null || CapturedUtc == null) return null;
            var extra = Paused ? TimeSpan.Zero : utcNow - CapturedUtc.Value;
            if (extra < TimeSpan.Zero) extra = TimeSpan.Zero;
            return TimeSpan.FromMilliseconds(DurationMs.Value) + extra;
        }
    }

    /// <summary>Immutable view of what SaberDeck knows about OBS. <see cref="IsStale"/> is true when the
    /// data was received before the connection was lost and may no longer be accurate.</summary>
    public sealed class ObsSnapshot
    {
        public static readonly ObsSnapshot Empty = new ObsSnapshot();

        public IReadOnlyList<ObsScene> Scenes { get; private set; } = Array.Empty<ObsScene>();
        public string? CurrentProgramScene { get; private set; }
        public string? CurrentProgramSceneUuid { get; private set; }
        public ObsOutputStatus Stream { get; private set; } = ObsOutputStatus.Unknown;
        public ObsOutputStatus Record { get; private set; } = ObsOutputStatus.Unknown;
        public ObsToggleOutput ReplayBuffer { get; private set; } = ObsToggleOutput.Unknown;
        public ObsToggleOutput VirtualCam { get; private set; } = ObsToggleOutput.Unknown;
        public IReadOnlyList<ObsAudioInput> AudioInputs { get; private set; } = Array.Empty<ObsAudioInput>();
        public bool AudioLoaded { get; private set; }
        /// <summary>Scene whose items are shown in the Sources tab (null = current program scene).</summary>
        public string? SourcesSceneName { get; private set; }
        public string? SourcesSceneUuid { get; private set; }
        public IReadOnlyList<ObsSceneItem> SceneItems { get; private set; } = Array.Empty<ObsSceneItem>();
        public bool SceneItemsLoaded { get; private set; }
        public ObsStats? Stats { get; private set; }
        /// <summary>Names of all sources used by the program scene (incl. groups and nested scenes). null = unknown.</summary>
        public IReadOnlyCollection<string>? ProgramSceneSources { get; private set; }
        /// <summary>OBS' global audio devices (Settings → Audio: desktop/mic). They are heard in every scene.</summary>
        public IReadOnlyCollection<string> GlobalAudioInputs { get; private set; } = Array.Empty<string>();

        public ObsSnapshot WithProgramSources(IReadOnlyCollection<string>? sources, IReadOnlyCollection<string>? globalAudio)
        {
            var c = Clone();
            c.ProgramSceneSources = sources;
            if (globalAudio != null) c.GlobalAudioInputs = globalAudio;
            return c;
        }

        /// <summary>true if the input is heard in the current program scene (global device or used in the scene).
        /// Unknown data counts as "yes" so nothing disappears by mistake.</summary>
        public bool IsInProgramScene(string inputName) =>
            ProgramSceneSources == null || GlobalAudioInputs.Contains(inputName) || ProgramSceneSources.Contains(inputName);

        /// <summary>null = unknown.</summary>
        public bool? StudioMode { get; private set; }
        public string? PreviewScene { get; private set; }
        public string? PreviewSceneUuid { get; private set; }
        public string? LastReplayPath { get; private set; }
        public string? ObsVersion { get; private set; }
        public bool HasData { get; private set; }
        public bool IsStale { get; private set; }

        private ObsSnapshot() { }

        private ObsSnapshot Clone() => (ObsSnapshot)MemberwiseClone();

        public ObsSnapshot With(IReadOnlyList<ObsScene>? scenes = null, string? currentScene = null, string? currentSceneUuid = null,
            bool setCurrent = false, ObsOutputStatus? stream = null, ObsOutputStatus? record = null,
            string? obsVersion = null, bool? hasData = null, bool? isStale = null)
        {
            var c = Clone();
            if (scenes != null) c.Scenes = scenes;
            if (setCurrent)
            {
                c.CurrentProgramScene = currentScene;
                c.CurrentProgramSceneUuid = currentSceneUuid;
            }
            if (stream != null) c.Stream = stream;
            if (record != null) c.Record = record;
            if (obsVersion != null) c.ObsVersion = obsVersion;
            if (hasData != null) c.HasData = hasData.Value;
            if (isStale != null) c.IsStale = isStale.Value;
            return c;
        }

        public ObsSnapshot WithAudio(IReadOnlyList<ObsAudioInput> inputs)
        {
            var c = Clone();
            c.AudioInputs = inputs;
            c.AudioLoaded = true;
            return c;
        }

        public ObsSnapshot WithSceneItems(string? sceneName, string? sceneUuid, IReadOnlyList<ObsSceneItem> items, bool loaded)
        {
            var c = Clone();
            c.SourcesSceneName = sceneName;
            c.SourcesSceneUuid = sceneUuid;
            c.SceneItems = items;
            c.SceneItemsLoaded = loaded;
            return c;
        }

        public ObsSnapshot WithReplayBuffer(ObsToggleOutput status, string? lastReplayPath = null)
        {
            var c = Clone();
            c.ReplayBuffer = status;
            if (lastReplayPath != null) c.LastReplayPath = lastReplayPath;
            return c;
        }

        public ObsSnapshot WithVirtualCam(ObsToggleOutput status)
        {
            var c = Clone();
            c.VirtualCam = status;
            return c;
        }

        public ObsSnapshot WithStats(ObsStats? stats)
        {
            var c = Clone();
            c.Stats = stats;
            return c;
        }

        public ObsSnapshot WithStudio(bool? enabled, string? previewScene, string? previewUuid)
        {
            var c = Clone();
            c.StudioMode = enabled;
            c.PreviewScene = enabled == true ? previewScene : null;
            c.PreviewSceneUuid = enabled == true ? previewUuid : null;
            return c;
        }

        public bool IsCurrent(ObsScene scene) => scene.Matches(CurrentProgramScene, CurrentProgramSceneUuid);
        public bool IsPreview(ObsScene scene) => StudioMode == true && scene.Matches(PreviewScene, PreviewSceneUuid);
    }
}

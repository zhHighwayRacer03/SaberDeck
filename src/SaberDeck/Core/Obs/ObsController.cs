using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using SaberDeck.Core.Logging;

namespace SaberDeck.Core.Obs
{
    public sealed class ObsActionResult
    {
        public bool Success { get; }
        public string? ErrorKey { get; }
        private ObsActionResult(bool success, string? errorKey) { Success = success; ErrorKey = errorKey; }
        public static readonly ObsActionResult Ok = new ObsActionResult(true, null);
        public static ObsActionResult Fail(string key) => new ObsActionResult(false, key);
    }

    public enum ObsOutputAction
    {
        StartStream, StopStream,
        StartRecord, StopRecord, PauseRecord, ResumeRecord,
        StartReplayBuffer, StopReplayBuffer, SaveReplayBuffer,
        StartVirtualCam, StopVirtualCam,
    }

    /// <summary>Keeps an up-to-date <see cref="ObsSnapshot"/> from requests and events and offers OBS actions.
    /// Raises its events on background threads; UI code must marshal to the main thread.
    /// Never sends output commands (stream/record/...) on its own – only when an action method is called.</summary>
    public sealed class ObsController : IDisposable
    {
        /// <summary>Status poll interval while streaming/recording (duration resync). No polling otherwise.</summary>
        public static TimeSpan StatusPollInterval = TimeSpan.FromSeconds(5);
        /// <summary>Statistics poll interval; only while the UI asked for statistics (dashboard visible).</summary>
        public static readonly TimeSpan StatsPollInterval = TimeSpan.FromSeconds(2);
        public const int MaxAudioInputs = 100;

        private readonly ObsConnectionManager _connection;
        private readonly ILog _log;
        private readonly object _gate = new object();
        private readonly BitrateCalculator _bitrate = new BitrateCalculator();
        private ObsSnapshot _snapshot = ObsSnapshot.Empty;
        private CancellationTokenSource? _sessionCts;
        private int _sceneRefreshQueued;
        private int _audioRefreshQueued;
        private int _itemsRefreshQueued;
        private volatile bool _statsWanted;
        private string? _sourcesSceneName;
        private string? _sourcesSceneUuid;
        private bool _sourcesFollowProgram = true;

        public ObsSnapshot Snapshot { get { lock (_gate) return _snapshot; } }
        public ObsConnectionManager Connection => _connection;

        public event Action? SnapshotChanged;
        /// <summary>OBS confirmed a saved replay (path from the ReplayBufferSaved event).</summary>
        public event Action<string>? ReplaySaved;

        public ObsController(ObsConnectionManager connection, ILog log)
        {
            _connection = connection;
            _log = log;
            _connection.SessionReady += OnSessionReady;
            _connection.EventReceived += OnEvent;
            _connection.StateChanged += OnConnectionStateChanged;
        }

        private void Update(Func<ObsSnapshot, ObsSnapshot> change)
        {
            lock (_gate) _snapshot = change(_snapshot);
            try
            {
                SnapshotChanged?.Invoke();
            }
            catch (Exception ex)
            {
                _log.Error("SnapshotChanged handler threw.", ex);
            }
        }

        private void OnConnectionStateChanged()
        {
            if (_connection.State != ObsConnectionState.Connected)
            {
                CancelSessionWork();
                _bitrate.Reset();
                if (Snapshot.HasData && !Snapshot.IsStale) Update(s => s.With(isStale: true).WithStats(null));
            }
        }

        private void CancelSessionWork()
        {
            CancellationTokenSource? cts;
            lock (_gate)
            {
                cts = _sessionCts;
                _sessionCts = null;
            }
            if (cts != null)
            {
                cts.Cancel();
                cts.Dispose();
            }
        }

        private CancellationToken SessionToken
        {
            get { lock (_gate) return _sessionCts?.Token ?? new CancellationToken(true); }
        }

        private void OnSessionReady(ObsSession session)
        {
            CancelSessionWork();
            _streamStoppedByEvent = false;
            _recordStoppedByEvent = false;
            var cts = new CancellationTokenSource();
            lock (_gate) _sessionCts = cts;
            var token = cts.Token;
            _bitrate.Reset();
            _ = Task.Run(async () =>
            {
                try
                {
                    await RefreshAllAsync(session, token).ConfigureAwait(false);
                    await Task.WhenAll(PollStatusLoopAsync(session, token), PollStatsLoopAsync(session, token)).ConfigureAwait(false);
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    _log.Warn("Initial OBS refresh failed: " + ex.GetType().Name + ": " + Redactor.Redact(ex.Message));
                }
            });
        }

        private async Task RefreshAllAsync(ObsSession session, CancellationToken ct)
        {
            var version = await session.RequestAsync("GetVersion", null, null, ct).ConfigureAwait(false);
            var obsVersion = (string?)version["obsVersion"];
            await RefreshScenesAsync(session, ct).ConfigureAwait(false);
            var stream = await GetStreamStatusAsync(session, ct).ConfigureAwait(false);
            var record = await GetRecordStatusAsync(session, ct).ConfigureAwait(false);
            Update(s => s.With(stream: stream, record: record, obsVersion: obsVersion, hasData: true, isStale: false));
            await RefreshToggleOutputsAsync(session, ct).ConfigureAwait(false);
            await RefreshStudioModeAsync(session, ct).ConfigureAwait(false);
            await RefreshAudioAsync(session, ct).ConfigureAwait(false);
            await RefreshSceneItemsAsync(session, ct).ConfigureAwait(false);
            await RefreshProgramSourcesAsync(session, ct).ConfigureAwait(false);
        }

        // ---------------- program scene contents (for "current scene only" filters) ----------------

        private const int MaxNestedSceneDepth = 3;
        private int _programSourcesQueued;

        private async Task RefreshProgramSourcesAsync(ObsSession session, CancellationToken ct)
        {
            var snap = Snapshot;
            HashSet<string>? global = null;
            try
            {
                var special = await session.RequestAsync("GetSpecialInputs", null, null, ct).ConfigureAwait(false);
                global = new HashSet<string>();
                foreach (var p in special.Properties())
                    if (p.Value.Type == JTokenType.String && !string.IsNullOrEmpty((string?)p.Value)) global.Add((string)p.Value!);
            }
            catch (ObsRequestFailedException ex)
            {
                _log.Debug("GetSpecialInputs unavailable: " + ex.Message);
            }

            if (snap.CurrentProgramScene == null && snap.CurrentProgramSceneUuid == null)
            {
                Update(s => s.WithProgramSources(null, global));
                return;
            }
            var names = new HashSet<string>();
            var visited = new HashSet<string>();
            try
            {
                await CollectSourcesAsync(session, snap.CurrentProgramScene, snap.CurrentProgramSceneUuid, false, 0, names, visited, ct).ConfigureAwait(false);
                Update(s => s.WithProgramSources(names, global));
            }
            catch (ObsRequestFailedException ex)
            {
                _log.Debug("Program scene contents unavailable: " + ex.Message);
                Update(s => s.WithProgramSources(null, global)); // unknown -> filters show everything
            }
        }

        private async Task CollectSourcesAsync(ObsSession session, string? scene, string? uuid, bool isGroup, int depth,
            HashSet<string> names, HashSet<string> visited, CancellationToken ct)
        {
            var key = uuid ?? scene ?? string.Empty;
            if (depth > MaxNestedSceneDepth || !visited.Add(key)) return;
            var target = new JObject();
            if (!isGroup && !string.IsNullOrEmpty(uuid)) target["sceneUuid"] = uuid;
            else target["sceneName"] = scene;
            var data = await session.RequestAsync(isGroup ? "GetGroupSceneItemList" : "GetSceneItemList", target, null, ct).ConfigureAwait(false);
            foreach (var item in (data["sceneItems"] as JArray ?? new JArray()).OfType<JObject>())
            {
                var name = (string?)item["sourceName"];
                if (string.IsNullOrEmpty(name)) continue;
                names.Add(name!);
                var group = (bool?)item["isGroup"] ?? false;
                var nestedScene = !group && (string?)item["sourceType"] == "OBS_SOURCE_TYPE_SCENE";
                if (group || nestedScene)
                {
                    try
                    {
                        await CollectSourcesAsync(session, name, (string?)item["sourceUuid"], group, depth + 1, names, visited, ct).ConfigureAwait(false);
                    }
                    catch (ObsRequestFailedException) { }
                }
            }
        }

        private void QueueProgramSourcesRefresh() => QueueRefresh(ref _programSourcesQueued, RefreshProgramSourcesAsync, "Program");

        // ---------------- scenes ----------------

        private async Task RefreshScenesAsync(ObsSession session, CancellationToken ct)
        {
            var data = await session.RequestAsync("GetSceneList", null, null, ct).ConfigureAwait(false);
            var scenes = ParseSceneList(data["scenes"] as JArray);
            var current = (string?)data["currentProgramSceneName"];
            var currentUuid = (string?)data["currentProgramSceneUuid"];
            var preview = (string?)data["currentPreviewSceneName"];
            var previewUuid = (string?)data["currentPreviewSceneUuid"];
            Update(s =>
            {
                var next = s.With(scenes: scenes, currentScene: current, currentSceneUuid: currentUuid, setCurrent: true);
                return next.StudioMode == true ? next.WithStudio(true, preview, previewUuid) : next;
            });
        }

        /// <summary>OBS lists scenes bottom-to-top (sceneIndex 0 = last in the OBS UI).
        /// We sort by sceneIndex descending so the order matches the OBS scene dock.</summary>
        public static IReadOnlyList<ObsScene> ParseSceneList(JArray? array)
        {
            if (array == null) return Array.Empty<ObsScene>();
            var list = new List<ObsScene>();
            foreach (var token in array.OfType<JObject>())
            {
                var name = (string?)token["sceneName"];
                if (string.IsNullOrEmpty(name)) continue;
                list.Add(new ObsScene(name!, (string?)token["sceneUuid"], (int?)token["sceneIndex"] ?? list.Count));
            }
            return list.OrderByDescending(s => s.Index).ToList();
        }

        // ---------------- studio mode ----------------

        private async Task RefreshStudioModeAsync(ObsSession session, CancellationToken ct)
        {
            try
            {
                var d = await session.RequestAsync("GetStudioModeEnabled", null, null, ct).ConfigureAwait(false);
                var enabled = (bool?)d["studioModeEnabled"] ?? false;
                string? preview = null, previewUuid = null;
                if (enabled)
                {
                    var p = await session.RequestAsync("GetCurrentPreviewScene", null, null, ct).ConfigureAwait(false);
                    preview = (string?)p["currentPreviewSceneName"] ?? (string?)p["sceneName"];
                    previewUuid = (string?)p["currentPreviewSceneUuid"] ?? (string?)p["sceneUuid"];
                }
                Update(s => s.WithStudio(enabled, preview, previewUuid));
            }
            catch (ObsRequestFailedException ex)
            {
                _log.Debug("Studio mode state unavailable: " + ex.Message);
            }
        }

        /// <summary>Any scene item's visibility changed (scene name, scene uuid, item id, enabled). Background thread.</summary>
        public event Action<string?, string?, int, bool>? SceneItemEnableChanged;

        public Task<ObsActionResult> SetStudioModeAsync(bool enabled) =>
            RunAsync("SetStudioModeEnabled", new JObject { ["studioModeEnabled"] = enabled });

        public Task<ObsActionResult> SetPreviewSceneAsync(ObsScene scene)
        {
            var data = new JObject();
            if (!string.IsNullOrEmpty(scene.Uuid)) data["sceneUuid"] = scene.Uuid;
            else data["sceneName"] = scene.Name;
            return RunAsync("SetCurrentPreviewScene", data);
        }

        public Task<ObsActionResult> TriggerTransitionAsync() => RunAsync("TriggerStudioModeTransition", null);

        // ---------------- low-level access for quick actions / privacy mode ----------------

        /// <summary>Sends a request on the current session. Throws <see cref="ObsNotConnectedException"/> when not
        /// connected or while data is stale.</summary>
        public Task<JObject> RequestAsync(string requestType, JObject? data = null, TimeSpan? timeout = null)
        {
            var session = _connection.CurrentSession;
            if (session == null || Snapshot.IsStale) throw new ObsNotConnectedException("Not connected to OBS.");
            return session.RequestAsync(requestType, data, timeout);
        }

        /// <summary>Waits until <paramref name="condition"/> holds for the snapshot (checked on every change).</summary>
        public async Task<bool> WaitForAsync(Func<ObsSnapshot, bool> condition, TimeSpan timeout)
        {
            if (condition(Snapshot)) return true;
            var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Action handler = () => { if (condition(Snapshot)) tcs.TrySetResult(true); };
            SnapshotChanged += handler;
            try
            {
                if (condition(Snapshot)) return true;
                var done = await Task.WhenAny(tcs.Task, Task.Delay(timeout)).ConfigureAwait(false);
                return done == tcs.Task || condition(Snapshot);
            }
            finally
            {
                SnapshotChanged -= handler;
            }
        }

        /// <summary>Items of any scene (for editors). Includes group children like the Sources tab.</summary>
        public async Task<IReadOnlyList<ObsSceneItem>> GetSceneItemsAsync(ObsScene scene)
        {
            var target = new JObject();
            if (!string.IsNullOrEmpty(scene.Uuid)) target["sceneUuid"] = scene.Uuid;
            else target["sceneName"] = scene.Name;
            var data = await RequestAsync("GetSceneItemList", target).ConfigureAwait(false);
            var items = new List<ObsSceneItem>();
            foreach (var item in ParseSceneItems(data["sceneItems"] as JArray, scene.Name, scene.Uuid, 0))
            {
                items.Add(item);
                if (!item.IsGroup) continue;
                try
                {
                    var group = await RequestAsync("GetGroupSceneItemList", new JObject { ["sceneName"] = item.SourceName }).ConfigureAwait(false);
                    items.AddRange(ParseSceneItems(group["sceneItems"] as JArray, item.SourceName, item.SourceUuid, 1));
                }
                catch (ObsRequestFailedException) { }
            }
            return items;
        }

        // ---------------- outputs ----------------

        private static async Task<ObsOutputStatus> GetStreamStatusAsync(ObsSession session, CancellationToken ct)
        {
            var d = await session.RequestAsync("GetStreamStatus", null, null, ct).ConfigureAwait(false);
            return ParseOutputStatus(d, DateTime.UtcNow);
        }

        private static async Task<ObsOutputStatus> GetRecordStatusAsync(ObsSession session, CancellationToken ct)
        {
            var d = await session.RequestAsync("GetRecordStatus", null, null, ct).ConfigureAwait(false);
            return ParseOutputStatus(d, DateTime.UtcNow);
        }

        public static ObsOutputStatus ParseOutputStatus(JObject d, DateTime capturedUtc)
        {
            // A paused recording counts as active even if OBS reports outputActive=false for it.
            var active = ((bool?)d["outputActive"] ?? false) || ((bool?)d["outputPaused"] ?? false);
            return new ObsOutputStatus(
                known: true,
                active: active,
                reconnecting: (bool?)d["outputReconnecting"] ?? false,
                paused: (bool?)d["outputPaused"] ?? false,
                durationMs: active ? (long?)d["outputDuration"] : null,
                capturedUtc: active ? capturedUtc : (DateTime?)null);
        }

        private async Task RefreshToggleOutputsAsync(ObsSession session, CancellationToken ct)
        {
            var replay = await GetToggleStatusAsync(session, "GetReplayBufferStatus", ct).ConfigureAwait(false);
            var vcam = await GetToggleStatusAsync(session, "GetVirtualCamStatus", ct).ConfigureAwait(false);
            Update(s => s.WithReplayBuffer(replay).WithVirtualCam(vcam));
        }

        /// <summary>Replay buffer / virtual camera status. If OBS says the output is not available
        /// (e.g. replay buffer disabled in OBS settings) it is marked as such instead of failing.</summary>
        private static async Task<ObsToggleOutput> GetToggleStatusAsync(ObsSession session, string request, CancellationToken ct)
        {
            try
            {
                var d = await session.RequestAsync(request, null, null, ct).ConfigureAwait(false);
                return new ObsToggleOutput(true, (bool?)d["outputActive"] ?? false, false);
            }
            catch (ObsRequestFailedException)
            {
                return ObsToggleOutput.Unavailable;
            }
        }

        private async Task PollStatusLoopAsync(ObsSession session, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(StatusPollInterval, ct).ConfigureAwait(false);
                var snap = Snapshot;
                if (!session.IsOpen) return;
                if (!snap.Stream.Active && !snap.Record.Active) continue;
                try
                {
                    var stream = snap.Stream.Active ? await GetStreamStatusAsync(session, ct).ConfigureAwait(false) : snap.Stream;
                    var record = snap.Record.Active ? await GetRecordStatusAsync(session, ct).ConfigureAwait(false) : snap.Record;
                    Update(s => s.With(stream: GateStopped(stream, true, s.Stream), record: GateStopped(record, false, s.Record)));
                }
                catch (ObsNotConnectedException) { return; }
                catch (ObsTimeoutException ex) { _log.Debug(ex.Message); }
            }
        }

        // ---------------- filters / media (loaded on demand for the action editor) ----------------

        public const int MaxFilterSources = 150;
        private static readonly string[] MediaKinds = { "ffmpeg_source", "vlc_source" };

        /// <summary>All filters on scenes and inputs (scene names first). Loaded on demand, not kept up to date.</summary>
        public async Task<IReadOnlyList<ObsFilterTarget>> LoadFilterTargetsAsync()
        {
            var sources = new List<(string Name, string? Uuid)>();
            foreach (var scene in Snapshot.Scenes) sources.Add((scene.Name, scene.Uuid));
            var inputs = await RequestAsync("GetInputList").ConfigureAwait(false);
            foreach (var input in (inputs["inputs"] as JArray ?? new JArray()).OfType<JObject>())
            {
                var name = (string?)input["inputName"];
                if (!string.IsNullOrEmpty(name)) sources.Add((name!, (string?)input["inputUuid"]));
            }
            var result = new List<ObsFilterTarget>();
            foreach (var (name, uuid) in sources.Take(MaxFilterSources))
            {
                var target = new JObject();
                if (!string.IsNullOrEmpty(uuid)) target["sourceUuid"] = uuid;
                else target["sourceName"] = name;
                JObject list;
                try { list = await RequestAsync("GetSourceFilterList", target).ConfigureAwait(false); }
                catch (ObsRequestFailedException) { continue; }
                foreach (var f in (list["filters"] as JArray ?? new JArray()).OfType<JObject>())
                {
                    var filter = (string?)f["filterName"];
                    if (!string.IsNullOrEmpty(filter)) result.Add(new ObsFilterTarget(name, uuid, filter!, (bool?)f["filterEnabled"] ?? false));
                }
            }
            return result;
        }

        /// <summary>Media sources (video/audio file, VLC). Loaded on demand.</summary>
        public async Task<IReadOnlyList<ObsMediaInput>> LoadMediaInputsAsync()
        {
            var inputs = await RequestAsync("GetInputList").ConfigureAwait(false);
            return (inputs["inputs"] as JArray ?? new JArray()).OfType<JObject>()
                .Where(i => MediaKinds.Contains((string?)i["inputKind"] ?? (string?)i["unversionedInputKind"]))
                .Select(i => new ObsMediaInput((string?)i["inputName"] ?? string.Empty, (string?)i["inputUuid"]))
                .Where(m => m.Name.Length > 0)
                .OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        // ---------------- statistics ----------------

        private readonly HashSet<string> _statsOwners = new HashSet<string>();

        /// <summary>Statistics are polled only while somebody needs them (dashboard visible, HUD showing stats).</summary>
        public void SetStatisticsWanted(bool wanted) => SetStatisticsWanted("dashboard", wanted);

        public void SetStatisticsWanted(string owner, bool wanted)
        {
            lock (_statsOwners)
            {
                if (wanted) _statsOwners.Add(owner);
                else _statsOwners.Remove(owner);
                _statsWanted = _statsOwners.Count > 0;
            }
            if (!_statsWanted) _bitrate.Reset();
        }

        private async Task PollStatsLoopAsync(ObsSession session, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                if (_statsWanted && session.IsOpen)
                {
                    try
                    {
                        var stats = await GetStatsAsync(session, ct).ConfigureAwait(false);
                        Update(s => s.WithStats(stats));
                    }
                    catch (ObsNotConnectedException) { return; }
                    catch (ObsTimeoutException ex) { _log.Debug(ex.Message); }
                    catch (ObsRequestFailedException ex) { _log.Debug("GetStats failed: " + ex.Message); }
                }
                await Task.Delay(StatsPollInterval, ct).ConfigureAwait(false);
            }
        }

        private async Task<ObsStats> GetStatsAsync(ObsSession session, CancellationToken ct)
        {
            var d = await session.RequestAsync("GetStats", null, null, ct).ConfigureAwait(false);
            long? streamSkipped = null, streamTotal = null;
            double? kbps = null;
            if (Snapshot.Stream.Active)
            {
                var s = await session.RequestAsync("GetStreamStatus", null, null, ct).ConfigureAwait(false);
                streamSkipped = (long?)s["outputSkippedFrames"];
                streamTotal = (long?)s["outputTotalFrames"];
                var bytes = (long?)s["outputBytes"];
                var duration = (long?)s["outputDuration"];
                if (bytes != null && duration != null) kbps = _bitrate.Add(bytes.Value, duration.Value);
            }
            else
            {
                _bitrate.Reset();
            }
            return ParseStats(d, streamSkipped, streamTotal, kbps, DateTime.UtcNow);
        }

        public static ObsStats ParseStats(JObject d, long? streamSkipped, long? streamTotal, double? kbps, DateTime capturedUtc) =>
            new ObsStats(
                (double?)d["activeFps"], (double?)d["cpuUsage"], (double?)d["memoryUsage"],
                (long?)d["renderSkippedFrames"], (long?)d["renderTotalFrames"],
                (long?)d["outputSkippedFrames"], (long?)d["outputTotalFrames"],
                streamSkipped, streamTotal, kbps, capturedUtc);

        // ---------------- audio ----------------

        private const int InputCapsAudio = 0x2; // OBS_SOURCE_AUDIO

        private async Task RefreshAudioAsync(ObsSession session, CancellationToken ct)
        {
            var list = await session.RequestAsync("GetInputList", null, null, ct).ConfigureAwait(false);
            var result = new List<ObsAudioInput>();
            foreach (var input in (list["inputs"] as JArray ?? new JArray()).OfType<JObject>())
            {
                if (result.Count >= MaxAudioInputs) break;
                var name = (string?)input["inputName"];
                if (string.IsNullOrEmpty(name)) continue;
                var uuid = (string?)input["inputUuid"];
                var caps = (int?)input["inputKindCaps"];
                if (caps != null && (caps.Value & InputCapsAudio) == 0) continue; // known: no audio
                var target = InputTarget(name!, uuid);
                bool muted;
                double db;
                try
                {
                    muted = (bool?)(await session.RequestAsync("GetInputMute", target, null, ct).ConfigureAwait(false))["inputMuted"] ?? false;
                    db = (double?)(await session.RequestAsync("GetInputVolume", (JObject)target.DeepClone(), null, ct).ConfigureAwait(false))["inputVolumeDb"] ?? -100;
                }
                catch (ObsRequestFailedException)
                {
                    continue; // input has no audio (older OBS without inputKindCaps)
                }
                result.Add(new ObsAudioInput(name!, uuid, (string?)input["inputKind"], muted, db));
            }
            Update(s => s.WithAudio(result));
        }

        private static JObject InputTarget(string name, string? uuid)
        {
            var o = new JObject();
            if (!string.IsNullOrEmpty(uuid)) o["inputUuid"] = uuid;
            else o["inputName"] = name;
            return o;
        }

        private void UpdateAudio(string? name, string? uuid, Func<ObsAudioInput, ObsAudioInput> change)
        {
            Update(s => s.AudioLoaded
                ? s.WithAudio(s.AudioInputs.Select(i => i.Matches(name, uuid) ? change(i) : i).ToList())
                : s);
        }

        public Task<ObsActionResult> ToggleMuteAsync(ObsAudioInput input) =>
            RunAsync("ToggleInputMute", InputTarget(input.Name, input.Uuid));

        /// <summary>Sets the volume in dB (clamped to OBS' range -100..26).</summary>
        public Task<ObsActionResult> SetVolumeDbAsync(ObsAudioInput input, double db)
        {
            var data = InputTarget(input.Name, input.Uuid);
            data["inputVolumeDb"] = Math.Max(-100, Math.Min(26, db));
            return RunAsync("SetInputVolume", data);
        }

        // ---------------- scene items (sources) ----------------

        /// <summary>Selects the scene shown in the Sources tab. null = follow the current program scene.</summary>
        public void SelectSourcesScene(ObsScene? scene)
        {
            lock (_gate)
            {
                _sourcesFollowProgram = scene == null;
                _sourcesSceneName = scene?.Name;
                _sourcesSceneUuid = scene?.Uuid;
            }
            QueueItemsRefresh();
        }

        private (string? Name, string? Uuid) SourcesTarget()
        {
            lock (_gate)
            {
                if (_sourcesFollowProgram) return (_snapshot.CurrentProgramScene, _snapshot.CurrentProgramSceneUuid);
                return (_sourcesSceneName, _sourcesSceneUuid);
            }
        }

        private async Task RefreshSceneItemsAsync(ObsSession session, CancellationToken ct)
        {
            var (sceneName, sceneUuid) = SourcesTarget();
            if (sceneName == null)
            {
                Update(s => s.WithSceneItems(null, null, Array.Empty<ObsSceneItem>(), false));
                return;
            }
            var items = new List<ObsSceneItem>();
            var target = new JObject();
            if (!string.IsNullOrEmpty(sceneUuid)) target["sceneUuid"] = sceneUuid;
            else target["sceneName"] = sceneName;
            JObject data;
            try
            {
                data = await session.RequestAsync("GetSceneItemList", target, null, ct).ConfigureAwait(false);
            }
            catch (ObsRequestFailedException)
            {
                Update(s => s.WithSceneItems(sceneName, sceneUuid, Array.Empty<ObsSceneItem>(), false));
                return; // scene removed meanwhile
            }
            foreach (var item in ParseSceneItems(data["sceneItems"] as JArray, sceneName, sceneUuid, 0))
            {
                items.Add(item);
                if (!item.IsGroup) continue;
                try
                {
                    var group = await session.RequestAsync("GetGroupSceneItemList",
                        new JObject { ["sceneName"] = item.SourceName }, null, ct).ConfigureAwait(false);
                    items.AddRange(ParseSceneItems(group["sceneItems"] as JArray, item.SourceName, item.SourceUuid, 1));
                }
                catch (ObsRequestFailedException ex)
                {
                    _log.Debug("Group items unavailable: " + ex.Message);
                }
            }
            Update(s => s.WithSceneItems(sceneName, sceneUuid, items, true));
        }

        /// <summary>OBS lists scene items bottom-to-top (index 0 = bottom); reversed to match the OBS sources dock.</summary>
        public static IReadOnlyList<ObsSceneItem> ParseSceneItems(JArray? array, string containerName, string? containerUuid, int depth)
        {
            if (array == null) return Array.Empty<ObsSceneItem>();
            var list = new List<(int Index, ObsSceneItem Item)>();
            foreach (var t in array.OfType<JObject>())
            {
                var id = (int?)t["sceneItemId"];
                var name = (string?)t["sourceName"];
                if (id == null || string.IsNullOrEmpty(name)) continue;
                var sourceType = (string?)t["sourceType"];
                list.Add(((int?)t["sceneItemIndex"] ?? list.Count, new ObsSceneItem(
                    id.Value, name!, (string?)t["sourceUuid"], (string?)t["inputKind"],
                    (bool?)t["sceneItemEnabled"] ?? false, (bool?)t["isGroup"] ?? false,
                    sourceType == "OBS_SOURCE_TYPE_SCENE", depth, containerName, containerUuid)));
            }
            return list.OrderByDescending(x => x.Index).Select(x => x.Item).ToList();
        }

        public Task<ObsActionResult> SetSceneItemEnabledAsync(ObsSceneItem item, bool enabled)
        {
            var data = new JObject
            {
                ["sceneItemId"] = item.Id,
                ["sceneItemEnabled"] = enabled,
            };
            // Items inside groups are addressed through the group name.
            if (item.Depth == 0 && !string.IsNullOrEmpty(item.ContainerUuid)) data["sceneUuid"] = item.ContainerUuid;
            else data["sceneName"] = item.ContainerName;
            return RunAsync("SetSceneItemEnabled", data);
        }

        private bool AffectsShownItems(JObject data)
        {
            var snap = Snapshot;
            var scene = (string?)data["sceneName"];
            var uuid = (string?)data["sceneUuid"];
            if (scene == null && uuid == null) return false;
            if ((uuid != null && uuid == snap.SourcesSceneUuid) || (scene != null && scene == snap.SourcesSceneName)) return true;
            return snap.SceneItems.Any(i => i.ContainerName == scene || (uuid != null && i.ContainerUuid == uuid));
        }

        // ---------------- events ----------------

        private void OnEvent(string type, JObject data)
        {
            switch (type)
            {
                case "CurrentProgramSceneChanged":
                    Update(s => s.With(currentScene: (string?)data["sceneName"], currentSceneUuid: (string?)data["sceneUuid"], setCurrent: true));
                    bool follow;
                    lock (_gate) follow = _sourcesFollowProgram;
                    if (follow) QueueItemsRefresh();
                    QueueProgramSourcesRefresh();
                    break;
                case "SceneListChanged":
                    var scenes = ParseSceneList(data["scenes"] as JArray);
                    Update(s => s.With(scenes: scenes));
                    break;
                case "SceneCreated":
                case "SceneRemoved":
                case "SceneNameChanged":
                case "CurrentSceneCollectionChanged":
                    QueueSceneRefresh();
                    QueueAudioRefresh();
                    QueueItemsRefresh();
                    QueueProgramSourcesRefresh();
                    break;
                case "StreamStateChanged":
                    ApplyOutputStateEvent(data, isStream: true);
                    break;
                case "RecordStateChanged":
                    ApplyOutputStateEvent(data, isStream: false);
                    break;
                case "ReplayBufferStateChanged":
                    Update(s => s.WithReplayBuffer(new ObsToggleOutput(true, (bool?)data["outputActive"] ?? false, false)));
                    break;
                case "ReplayBufferSaved":
                    var path = (string?)data["savedReplayPath"] ?? string.Empty;
                    Update(s => s.WithReplayBuffer(s.ReplayBuffer, path));
                    try { ReplaySaved?.Invoke(path); } catch (Exception ex) { _log.Error("ReplaySaved handler threw.", ex); }
                    break;
                case "StudioModeStateChanged":
                    var studio = (bool?)data["studioModeEnabled"] ?? false;
                    Update(s => s.WithStudio(studio, null, null));
                    if (studio) QueueSceneRefresh(); // reads the preview scene
                    break;
                case "CurrentPreviewSceneChanged":
                    var pv = (string?)data["sceneName"];
                    var pvUuid = (string?)data["sceneUuid"];
                    Update(s => s.StudioMode == true ? s.WithStudio(true, pv, pvUuid) : s);
                    break;
                case "VirtualcamStateChanged":
                    Update(s => s.WithVirtualCam(new ObsToggleOutput(true, (bool?)data["outputActive"] ?? false, false)));
                    break;
                case "InputMuteStateChanged":
                    var muted = (bool?)data["inputMuted"] ?? false;
                    UpdateAudio((string?)data["inputName"], (string?)data["inputUuid"], i => i.WithMuted(muted));
                    break;
                case "InputVolumeChanged":
                    var db = (double?)data["inputVolumeDb"] ?? -100;
                    UpdateAudio((string?)data["inputName"], (string?)data["inputUuid"], i => i.WithVolume(db));
                    break;
                case "InputNameChanged":
                    var newName = (string?)data["inputName"];
                    if (newName != null) UpdateAudio((string?)data["oldInputName"], (string?)data["inputUuid"], i => i.WithName(newName));
                    QueueItemsRefresh(); // source names in the Sources tab
                    QueueProgramSourcesRefresh();
                    break;
                case "InputCreated":
                case "InputRemoved":
                    QueueAudioRefresh();
                    QueueProgramSourcesRefresh();
                    break;
                case "SceneItemEnableStateChanged":
                    var sceneName = (string?)data["sceneName"];
                    var sceneUuid = (string?)data["sceneUuid"];
                    var itemId = (int?)data["sceneItemId"];
                    var enabled = (bool?)data["sceneItemEnabled"] ?? false;
                    if (itemId != null)
                    {
                        try { SceneItemEnableChanged?.Invoke(sceneName, sceneUuid, itemId.Value, enabled); }
                        catch (Exception ex) { _log.Error("SceneItemEnableChanged handler threw.", ex); }
                        Update(s => s.WithSceneItems(s.SourcesSceneName, s.SourcesSceneUuid,
                            s.SceneItems.Select(i => i.Id == itemId.Value &&
                                (i.ContainerName == sceneName || (sceneUuid != null && i.ContainerUuid == sceneUuid))
                                ? i.WithEnabled(enabled) : i).ToList(), s.SceneItemsLoaded));
                    }
                    break;
                case "SceneItemCreated":
                case "SceneItemRemoved":
                case "SceneItemListReindexed":
                    if (AffectsShownItems(data)) QueueItemsRefresh();
                    if (type != "SceneItemListReindexed") QueueProgramSourcesRefresh();
                    break;
            }
        }

        private volatile bool _streamStoppedByEvent;
        private volatile bool _recordStoppedByEvent;

        private void SetStoppedByEvent(bool isStream, bool value)
        {
            if (isStream) _streamStoppedByEvent = value; else _recordStoppedByEvent = value;
        }

        /// <summary>A poll result that says "active" after a STOPPING/STOPPED event is outdated.</summary>
        private ObsOutputStatus GateStopped(ObsOutputStatus polled, bool isStream, ObsOutputStatus current)
        {
            var stopped = isStream ? _streamStoppedByEvent : _recordStoppedByEvent;
            if (!stopped || !polled.Active) return polled;
            return current.Active ? new ObsOutputStatus(true, false, false, false, null, null) : current;
        }

        private void ApplyOutputStateEvent(JObject data, bool isStream)
        {
            var state = (string?)data["outputState"] ?? string.Empty;
            var paused = state == "OBS_WEBSOCKET_OUTPUT_PAUSED";
            var resumed = state == "OBS_WEBSOCKET_OUTPUT_RESUMED";
            // Real OBS (33.x) sends outputActive=false together with OUTPUT_PAUSED. A paused recording is still running,
            // so PAUSED/RESUMED always mean "active" – otherwise the UI would show "not recording" while paused.
            var active = paused || resumed || ((bool?)data["outputActive"] ?? false);
            var reconnecting = state == "OBS_WEBSOCKET_OUTPUT_RECONNECTING";
            var started = state == "OBS_WEBSOCKET_OUTPUT_STARTED";
            // OBS can keep reporting outputActive=true (with a frozen duration) while it finalises a file after
            // STOPPING. The state events are authoritative: once stopping/stopped, the output counts as stopped
            // until OBS reports it starting again, and status polls cannot bring the old timer back.
            if (state == "OBS_WEBSOCKET_OUTPUT_STOPPING" || state == "OBS_WEBSOCKET_OUTPUT_STOPPED")
            {
                SetStoppedByEvent(isStream, true);
                active = false;
            }
            else if (state == "OBS_WEBSOCKET_OUTPUT_STARTING" || started) SetStoppedByEvent(isStream, false);
            if (isStream && !active) _bitrate.Reset();
            Update(s =>
            {
                var previous = isStream ? s.Stream : s.Record;
                long? duration = active ? (started ? 0L : previous.DurationAt(DateTime.UtcNow)?.Ticks / TimeSpan.TicksPerMillisecond) : null;
                var status = new ObsOutputStatus(true, active, reconnecting, paused, duration, active ? DateTime.UtcNow : (DateTime?)null);
                return isStream ? s.With(stream: status) : s.With(record: status);
            });
        }

        private void QueueSceneRefresh() => QueueRefresh(ref _sceneRefreshQueued, RefreshScenesAsync, "Scene");
        private void QueueAudioRefresh() => QueueRefresh(ref _audioRefreshQueued, RefreshAudioAsync, "Audio");
        private void QueueItemsRefresh() => QueueRefresh(ref _itemsRefreshQueued, RefreshSceneItemsAsync, "Sources");

        /// <summary>Coalesces bursts of events into one refresh (250 ms).</summary>
        private void QueueRefresh(ref int flag, Func<ObsSession, CancellationToken, Task> refresh, string what)
        {
            if (Interlocked.Exchange(ref flag, 1) == 1) return;
            var token = SessionToken;
            var session = _connection.CurrentSession;
            var flagHolder = new FlagRef(this, what);
            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(250, token).ConfigureAwait(false);
                    flagHolder.Clear();
                    if (session != null) await refresh(session, token).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is OperationCanceledException || ex is ObsNotConnectedException)
                {
                    flagHolder.Clear();
                }
                catch (Exception ex)
                {
                    flagHolder.Clear();
                    _log.Warn(what + " refresh failed: " + Redactor.Redact(ex.Message));
                }
            });
        }

        /// <summary>Resets the matching "refresh queued" flag (ref locals cannot be captured by lambdas).</summary>
        private sealed class FlagRef
        {
            private readonly ObsController _owner;
            private readonly string _what;
            public FlagRef(ObsController owner, string what) { _owner = owner; _what = what; }
            public void Clear()
            {
                switch (_what)
                {
                    case "Scene": Interlocked.Exchange(ref _owner._sceneRefreshQueued, 0); break;
                    case "Audio": Interlocked.Exchange(ref _owner._audioRefreshQueued, 0); break;
                    case "Program": Interlocked.Exchange(ref _owner._programSourcesQueued, 0); break;
                    default: Interlocked.Exchange(ref _owner._itemsRefreshQueued, 0); break;
                }
            }
        }

        // ---------------- actions ----------------

        private async Task<ObsActionResult> RunAsync(string requestType, JObject? data)
        {
            var session = _connection.CurrentSession;
            if (session == null || Snapshot.IsStale) return ObsActionResult.Fail("error.not_connected");
            try
            {
                await session.RequestAsync(requestType, data).ConfigureAwait(false);
                return ObsActionResult.Ok;
            }
            catch (Exception ex)
            {
                _log.Warn(requestType + " failed: " + Redactor.Redact(ex.Message));
                return ObsActionResult.Fail(ObsErrorKeys.FromException(ex));
            }
        }

        /// <summary>Requests a program scene switch. Success means OBS accepted the request; the UI shows the
        /// new active scene only once OBS confirms it with CurrentProgramSceneChanged.</summary>
        public async Task<ObsActionResult> SwitchSceneAsync(ObsScene scene)
        {
            var data = new JObject();
            if (!string.IsNullOrEmpty(scene.Uuid)) data["sceneUuid"] = scene.Uuid;
            else data["sceneName"] = scene.Name;
            var result = await RunAsync("SetCurrentProgramScene", data).ConfigureAwait(false);
            if (!result.Success && result.ErrorKey != "error.not_connected") QueueSceneRefresh(); // renamed/removed?
            return result;
        }

        /// <summary>Executes an output command. The UI must ask for confirmation first for stream start/stop and
        /// record stop. Success = OBS accepted; state changes arrive through OBS events.</summary>
        public Task<ObsActionResult> RunOutputActionAsync(ObsOutputAction action)
        {
            switch (action)
            {
                case ObsOutputAction.StartStream: return RunAsync("StartStream", null);
                case ObsOutputAction.StopStream: return RunAsync("StopStream", null);
                case ObsOutputAction.StartRecord: return RunAsync("StartRecord", null);
                case ObsOutputAction.StopRecord: return RunAsync("StopRecord", null);
                case ObsOutputAction.PauseRecord: return RunPauseVerifiedAsync(pause: true);
                case ObsOutputAction.ResumeRecord: return RunPauseVerifiedAsync(pause: false);
                case ObsOutputAction.StartReplayBuffer: return RunAsync("StartReplayBuffer", null);
                case ObsOutputAction.StopReplayBuffer: return RunAsync("StopReplayBuffer", null);
                case ObsOutputAction.SaveReplayBuffer: return RunAsync("SaveReplayBuffer", null);
                case ObsOutputAction.StartVirtualCam: return RunAsync("StartVirtualCam", null);
                case ObsOutputAction.StopVirtualCam: return RunAsync("StopVirtualCam", null);
                default: return Task.FromResult(ObsActionResult.Fail("error.request_failed"));
            }
        }

        /// <summary>Time OBS gets to report a pause/resume before SaberDeck checks the recording status itself.</summary>
        public static TimeSpan PauseVerifyTimeout = TimeSpan.FromSeconds(2);

        /// <summary>OBS accepts PauseRecord even when the recording cannot be paused (e.g. the recording shares the
        /// stream's encoder: Recording Quality "Same as stream"); it then silently does nothing. So the result is checked
        /// against the real recording status instead of reporting a success that did not happen.</summary>
        private async Task<ObsActionResult> RunPauseVerifiedAsync(bool pause)
        {
            var result = await RunAsync(pause ? "PauseRecord" : "ResumeRecord", null).ConfigureAwait(false);
            if (!result.Success) return result;
            var session = _connection.CurrentSession;
            if (session == null) return ObsActionResult.Fail("error.not_connected");
            var deadline = DateTime.UtcNow + PauseVerifyTimeout;
            while (DateTime.UtcNow < deadline)
            {
                if (Snapshot.Record.Paused == pause) return ObsActionResult.Ok; // confirmed by the OBS event
                await Task.Delay(200).ConfigureAwait(false);
            }
            try
            {
                var status = await GetRecordStatusAsync(session, SessionToken).ConfigureAwait(false);
                Update(s => s.With(record: status));
                if (status.Paused == pause) return ObsActionResult.Ok;
            }
            catch (Exception ex)
            {
                _log.Debug("Record status check failed: " + ex.Message);
            }
            _log.Info((pause ? "PauseRecord" : "ResumeRecord") + " was accepted by OBS but the recording state did not change.");
            return ObsActionResult.Fail(pause ? "error.pause_not_applied" : "error.resume_not_applied");
        }

        public async Task<ObsActionResult> RefreshAsync()
        {
            var session = _connection.CurrentSession;
            if (session == null) return ObsActionResult.Fail("error.not_connected");
            try
            {
                await RefreshAllAsync(session, SessionToken).ConfigureAwait(false);
                return ObsActionResult.Ok;
            }
            catch (Exception ex)
            {
                return ObsActionResult.Fail(ObsErrorKeys.FromException(ex));
            }
        }

        public void Dispose()
        {
            _connection.SessionReady -= OnSessionReady;
            _connection.EventReceived -= OnEvent;
            _connection.StateChanged -= OnConnectionStateChanged;
            CancelSessionWork();
            SnapshotChanged = null;
            ReplaySaved = null;
        }
    }
}

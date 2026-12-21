using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SaberDeck.Tests
{
    /// <summary>Simulated obs-websocket 5 server (NOT real OBS). Implements Hello/Identify with
    /// authentication, a handful of requests and the matching events.</summary>
    internal sealed class MockObsServer : IDisposable
    {
        private readonly HttpListener _listener = new HttpListener();
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private readonly ConcurrentDictionary<WebSocket, SemaphoreSlim> _clients = new ConcurrentDictionary<WebSocket, SemaphoreSlim>();
        private readonly ConcurrentDictionary<WebSocket, HttpListenerContext> _contexts = new ConcurrentDictionary<WebSocket, HttpListenerContext>();
        private readonly object _gate = new object();

        public int Port { get; }
        public string? Password { get; set; }
        public string ObsVersion { get; set; } = "31.0.0-mock";
        public bool SendUuids { get; set; } = true;
        /// <summary>Requests that are never answered (to test timeouts).</summary>
        public HashSet<string> SwallowRequests { get; } = new HashSet<string>();
        public List<(string Name, string Uuid)> Scenes { get; } = new List<(string, string)>
        {
            ("Starting", "uuid-start"), ("Gameplay", "uuid-game"), ("BRB", "uuid-brb"),
        };
        public string CurrentScene { get; set; } = "Starting";
        public bool StreamActive { get; set; }
        public bool RecordActive { get; set; }
        public bool RecordPaused { get; set; }
        /// <summary>Simulates OBS still reporting the recording as active (frozen duration) after it stopped.</summary>
        public bool RecordStatusLagsAfterStop { get; set; }
        private bool _recordStopped;
        /// <summary>false = like OBS with Recording Quality "Same as stream": PauseRecord succeeds but nothing happens.</summary>
        public bool PauseSupported { get; set; } = true;
        public bool ReplayEnabled { get; set; } = true;
        public bool ReplayActive { get; set; }
        public bool VirtualCamActive { get; set; }
        public long StreamBytes { get; set; }
        public long StreamDurationMs { get; set; }
        /// <summary>Audio-capable inputs: name -> (muted, dB). "Camera" is a video-only input.</summary>
        public List<(string Name, string Uuid, bool Muted, double Db, bool Audio)> Inputs { get; } = new List<(string, string, bool, double, bool)>
        {
            ("Mic/Aux", "in-mic", false, -3.0, true),
            ("Desktop Audio", "in-desk", false, -10.0, true),
            ("Camera", "in-cam", false, 0, false),
        };
        /// <summary>Scene -> items (id, source, enabled, isGroup). Group "Overlays" has its own items.</summary>
        public Dictionary<string, List<(int Id, string Source, bool Enabled, bool IsGroup)>> SceneItems { get; } =
            new Dictionary<string, List<(int, string, bool, bool)>>
            {
                ["Starting"] = new List<(int, string, bool, bool)> { (1, "Camera", true, false), (2, "Overlays", true, true), (3, "Camera", false, false) },
                ["Overlays"] = new List<(int, string, bool, bool)> { (1, "Alerts", true, false), (2, "Chat", false, false) },
                ["Gameplay"] = new List<(int, string, bool, bool)> { (5, "Game Capture", true, false) },
                ["BRB"] = new List<(int, string, bool, bool)>(),
            };
        public bool SendInputCaps { get; set; } = true;
        /// <summary>SetInputMute answers OK but changes nothing (to test read-back verification).</summary>
        public bool IgnoreMuteSets { get; set; }
        public bool StudioMode { get; set; }
        public string PreviewScene { get; set; } = "Gameplay";
        public int IdentifyCount;
        /// <summary>Last eventSubscriptions value from Identify / Reidentify.</summary>
        public int Subscriptions;
        public int ReidentifyCount;
        public long StreamSkipped { get; set; }
        public long StreamTotal { get; set; } = 100;
        public double StreamCongestion { get; set; }
        public bool StreamReconnecting { get; set; }
        public bool ChapterRequestAvailable { get; set; } = true;
        public string OutputMode { get; set; } = "Simple";
        public string RecordFormat { get; set; } = "hybrid_mp4";
        public string AdvRecType { get; set; } = "Standard";
        public ConcurrentQueue<string> Chapters { get; } = new ConcurrentQueue<string>();
        /// <summary>(source, filter) → enabled.</summary>
        public Dictionary<(string, string), bool> Filters { get; } = new Dictionary<(string, string), bool>
        {
            [("Camera", "Blur")] = false,
            [("Gameplay", "Color Correction")] = true,
        };
        /// <summary>Media inputs (name → state).</summary>
        public bool InputListWithoutMedia { get; set; }
        public Dictionary<string, string> Media { get; } = new Dictionary<string, string> { ["Intro Video"] = "OBS_MEDIA_STATE_STOPPED" };
        public int ConnectionCount;
        public ConcurrentQueue<string> ReceivedRequestTypes { get; } = new ConcurrentQueue<string>();
        public ConcurrentQueue<JObject> ReceivedRequestData { get; } = new ConcurrentQueue<JObject>();

        public MockObsServer()
        {
            Port = FreePort();
            _listener.Prefixes.Add("http://127.0.0.1:" + Port + "/");
            _listener.Start();
            _ = Task.Run(AcceptLoopAsync);
        }

        public static int FreePort()
        {
            var l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            var port = ((IPEndPoint)l.LocalEndpoint).Port;
            l.Stop();
            return port;
        }

        private async Task AcceptLoopAsync()
        {
            while (!_cts.IsCancellationRequested)
            {
                HttpListenerContext ctx;
                try { ctx = await _listener.GetContextAsync(); }
                catch { return; }
                if (!ctx.Request.IsWebSocketRequest)
                {
                    ctx.Response.StatusCode = 400;
                    ctx.Response.Close();
                    continue;
                }
                _ = Task.Run(() => HandleClientAsync(ctx));
            }
        }

        private async Task HandleClientAsync(HttpListenerContext ctx)
        {
            var protocol = ctx.Request.Headers["Sec-WebSocket-Protocol"]?.Contains("obswebsocket.json") == true ? "obswebsocket.json" : null;
            var wsCtx = await ctx.AcceptWebSocketAsync(protocol);
            var ws = wsCtx.WebSocket;
            var sendLock = new SemaphoreSlim(1, 1);
            _clients[ws] = sendLock;
            _contexts[ws] = ctx;
            Interlocked.Increment(ref ConnectionCount);
            try
            {
                string salt = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
                string challenge = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
                var hello = new JObject { ["obsWebSocketVersion"] = "5.5.0", ["rpcVersion"] = 1 };
                if (Password != null) hello["authentication"] = new JObject { ["challenge"] = challenge, ["salt"] = salt };
                await SendAsync(ws, 0, hello);

                var identify = await ReceiveAsync(ws);
                if (identify == null || (int)identify["op"]! != 1) { await CloseAsync(ws, 4007); return; }
                if (Password != null)
                {
                    var expected = Expected(Password, salt, challenge);
                    if ((string?)identify["d"]!["authentication"] != expected) { await CloseAsync(ws, 4009, "Authentication failed."); return; }
                }
                Interlocked.Increment(ref IdentifyCount);
                Subscriptions = (int?)identify["d"]!["eventSubscriptions"] ?? 0;
                await SendAsync(ws, 2, new JObject { ["negotiatedRpcVersion"] = 1 });

                while (ws.State == WebSocketState.Open && !_cts.IsCancellationRequested)
                {
                    var msg = await ReceiveAsync(ws);
                    if (msg == null) break;
                    if ((int)msg["op"]! == 6) await HandleRequestAsync(ws, (JObject)msg["d"]!);
                    else if ((int)msg["op"]! == 3)
                    {
                        Subscriptions = (int?)msg["d"]!["eventSubscriptions"] ?? 0;
                        Interlocked.Increment(ref ReidentifyCount);
                        await SendAsync(ws, 2, new JObject { ["negotiatedRpcVersion"] = 1 });
                    }
                }
            }
            catch (Exception) { /* client went away */ }
            finally
            {
                _clients.TryRemove(ws, out _);
                _contexts.TryRemove(ws, out _);
                ws.Dispose();
            }
        }

        private static string Expected(string password, string salt, string challenge)
        {
            using var sha = SHA256.Create();
            var secret = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(password + salt)));
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(secret + challenge)));
        }

        private async Task HandleRequestAsync(WebSocket ws, JObject d)
        {
            var type = (string)d["requestType"]!;
            var id = (string)d["requestId"]!;
            var data = d["requestData"] as JObject ?? new JObject();
            ReceivedRequestTypes.Enqueue(type);
            ReceivedRequestData.Enqueue(data);
            if (SwallowRequests.Contains(type)) return;

            JObject? response = null;
            bool ok = true;
            int code = 100;
            string? comment = null;
            switch (type)
            {
                case "GetVersion":
                    response = new JObject { ["obsVersion"] = ObsVersion, ["obsWebSocketVersion"] = "5.5.0", ["rpcVersion"] = 1,
                        ["availableRequests"] = ChapterRequestAvailable ? new JArray("GetVersion", "CreateRecordChapter") : new JArray("GetVersion") };
                    break;
                case "GetSceneList":
                    response = SceneListJson();
                    break;
                case "GetStreamStatus":
                    response = new JObject { ["outputActive"] = StreamActive, ["outputReconnecting"] = StreamReconnecting, ["outputDuration"] = StreamActive ? (StreamDurationMs > 0 ? StreamDurationMs : 65000) : 0,
                        ["outputBytes"] = StreamBytes, ["outputSkippedFrames"] = StreamSkipped, ["outputTotalFrames"] = StreamTotal, ["outputCongestion"] = StreamCongestion };
                    break;
                case "GetRecordStatus":
                    var lagging = RecordStatusLagsAfterStop && _recordStopped;
                    response = new JObject { ["outputActive"] = RecordActive || lagging, ["outputPaused"] = RecordPaused, ["outputDuration"] = lagging ? 41000 : (RecordActive ? 1000 : 0) };
                    break;
                case "SetCurrentProgramScene":
                    var name = (string?)data["sceneName"];
                    var uuid = (string?)data["sceneUuid"];
                    var scene = Scenes.FirstOrDefault(s => (uuid != null && s.Uuid == uuid) || (uuid == null && s.Name == name));
                    if (scene.Name == null) { ok = false; code = 600; comment = "No source was found by the name/uuid."; break; }
                    response = new JObject();
                    CurrentScene = scene.Name;
                    _ = Task.Run(async () =>
                    {
                        await Task.Delay(30);
                        await BroadcastEventAsync("CurrentProgramSceneChanged", new JObject { ["sceneName"] = scene.Name, ["sceneUuid"] = scene.Uuid });
                    });
                    break;
                case "GetInputList":
                    var arr = new JArray();
                    foreach (var i in Inputs)
                    {
                        var o = new JObject { ["inputName"] = i.Name, ["inputUuid"] = i.Uuid, ["inputKind"] = i.Audio ? "wasapi_input_capture" : "dshow_input" };
                        if (SendInputCaps) o["inputKindCaps"] = i.Audio ? 0x2 | 0x1 : 0x1;
                        arr.Add(o);
                    }
                    if (!InputListWithoutMedia)
                        foreach (var m in Media.Keys)
                            arr.Add(new JObject { ["inputName"] = m, ["inputUuid"] = "media-" + m, ["inputKind"] = "ffmpeg_source", ["inputKindCaps"] = 0x2 | 0x1 });
                    response = new JObject { ["inputs"] = arr };
                    break;
                case "GetInputMute":
                case "GetInputVolume":
                case "ToggleInputMute":
                case "SetInputVolume":
                {
                    var idx = Inputs.FindIndex(x => x.Uuid == (string?)data["inputUuid"] || x.Name == (string?)data["inputName"]);
                    if (idx < 0) { ok = false; code = 600; comment = "No source was found."; break; }
                    var inp = Inputs[idx];
                    if (!inp.Audio) { ok = false; code = 604; comment = "The specified input does not support audio."; break; }
                    if (type == "GetInputMute") response = new JObject { ["inputMuted"] = inp.Muted };
                    else if (type == "GetInputVolume") response = new JObject { ["inputVolumeDb"] = inp.Db, ["inputVolumeMul"] = Math.Pow(10, inp.Db / 20) };
                    else if (type == "ToggleInputMute")
                    {
                        inp.Muted = !inp.Muted; Inputs[idx] = inp;
                        response = new JObject { ["inputMuted"] = inp.Muted };
                        var ev = new JObject { ["inputName"] = inp.Name, ["inputUuid"] = inp.Uuid, ["inputMuted"] = inp.Muted };
                        _ = Task.Run(() => BroadcastEventAsync("InputMuteStateChanged", ev));
                    }
                    else
                    {
                        inp.Db = (double?)data["inputVolumeDb"] ?? inp.Db; Inputs[idx] = inp;
                        response = new JObject();
                        var ev = new JObject { ["inputName"] = inp.Name, ["inputUuid"] = inp.Uuid, ["inputVolumeDb"] = inp.Db, ["inputVolumeMul"] = Math.Pow(10, inp.Db / 20) };
                        _ = Task.Run(() => BroadcastEventAsync("InputVolumeChanged", ev));
                    }
                    break;
                }
                case "SetInputMute":
                {
                    var idx = Inputs.FindIndex(x => x.Uuid == (string?)data["inputUuid"] || x.Name == (string?)data["inputName"]);
                    if (idx < 0) { ok = false; code = 600; break; }
                    var inp = Inputs[idx];
                    if (!inp.Audio) { ok = false; code = 604; break; }
                    response = new JObject();
                    if (IgnoreMuteSets) break;
                    inp.Muted = (bool?)data["inputMuted"] ?? inp.Muted; Inputs[idx] = inp;
                    var ev = new JObject { ["inputName"] = inp.Name, ["inputUuid"] = inp.Uuid, ["inputMuted"] = inp.Muted };
                    _ = Task.Run(() => BroadcastEventAsync("InputMuteStateChanged", ev));
                    break;
                }
                case "GetSceneItemEnabled":
                case "GetSceneItemId":
                {
                    var sceneName = (string?)data["sceneName"] ?? Scenes.FirstOrDefault(x => x.Uuid == (string?)data["sceneUuid"]).Name;
                    if (sceneName == null || !SceneItems.TryGetValue(sceneName, out var items)) { ok = false; code = 600; break; }
                    if (type == "GetSceneItemId")
                    {
                        var found = items.FindIndex(x => x.Source == (string?)data["sourceName"]);
                        if (found < 0) { ok = false; code = 600; break; }
                        response = new JObject { ["sceneItemId"] = items[found].Id };
                        break;
                    }
                    var idx = items.FindIndex(x => x.Id == (int?)data["sceneItemId"]);
                    if (idx < 0) { ok = false; code = 600; break; }
                    response = new JObject { ["sceneItemEnabled"] = items[idx].Enabled };
                    break;
                }
                case "GetSpecialInputs":
                    response = new JObject { ["desktop1"] = "Desktop Audio", ["desktop2"] = null, ["mic1"] = "Mic/Aux", ["mic2"] = null, ["mic3"] = null, ["mic4"] = null };
                    break;
                case "GetStudioModeEnabled":
                    response = new JObject { ["studioModeEnabled"] = StudioMode };
                    break;
                case "SetStudioModeEnabled":
                {
                    var on = (bool?)data["studioModeEnabled"] ?? false;
                    response = new JObject();
                    if (on == StudioMode) break;
                    StudioMode = on;
                    _ = Task.Run(() => BroadcastEventAsync("StudioModeStateChanged", new JObject { ["studioModeEnabled"] = on }));
                    break;
                }
                case "GetCurrentPreviewScene":
                    if (!StudioMode) { ok = false; code = 506; break; }
                    response = new JObject { ["sceneName"] = PreviewScene, ["sceneUuid"] = Scenes.First(x => x.Name == PreviewScene).Uuid,
                        ["currentPreviewSceneName"] = PreviewScene, ["currentPreviewSceneUuid"] = Scenes.First(x => x.Name == PreviewScene).Uuid };
                    break;
                case "SetCurrentPreviewScene":
                {
                    if (!StudioMode) { ok = false; code = 506; break; }
                    var pscene = Scenes.FirstOrDefault(x => x.Uuid == (string?)data["sceneUuid"] || x.Name == (string?)data["sceneName"]);
                    if (pscene.Name == null) { ok = false; code = 600; break; }
                    PreviewScene = pscene.Name;
                    response = new JObject();
                    _ = Task.Run(() => BroadcastEventAsync("CurrentPreviewSceneChanged", new JObject { ["sceneName"] = pscene.Name, ["sceneUuid"] = pscene.Uuid }));
                    break;
                }
                case "TriggerStudioModeTransition":
                {
                    if (!StudioMode) { ok = false; code = 506; break; }
                    var oldProgram = CurrentScene;
                    CurrentScene = PreviewScene;
                    PreviewScene = oldProgram; // OBS swaps program and preview by default
                    var prog = Scenes.First(x => x.Name == CurrentScene);
                    var prev = Scenes.First(x => x.Name == PreviewScene);
                    response = new JObject();
                    _ = Task.Run(async () =>
                    {
                        await Task.Delay(30);
                        await BroadcastEventAsync("CurrentProgramSceneChanged", new JObject { ["sceneName"] = prog.Name, ["sceneUuid"] = prog.Uuid });
                        await BroadcastEventAsync("CurrentPreviewSceneChanged", new JObject { ["sceneName"] = prev.Name, ["sceneUuid"] = prev.Uuid });
                    });
                    break;
                }
                case "GetSceneItemList":
                case "GetGroupSceneItemList":
                {
                    var sceneName = (string?)data["sceneName"] ?? Scenes.FirstOrDefault(x => x.Uuid == (string?)data["sceneUuid"]).Name;
                    if (sceneName == null || !SceneItems.TryGetValue(sceneName, out var items)) { ok = false; code = 600; comment = "No scene"; break; }
                    var list = new JArray();
                    for (int i = 0; i < items.Count; i++)
                    {
                        var it = items[i];
                        list.Add(new JObject
                        {
                            ["sceneItemId"] = it.Id, ["sceneItemIndex"] = items.Count - 1 - i, ["sourceName"] = it.Source,
                            // like OBS: a scene used as a source has the scene's own uuid
                            ["sourceUuid"] = Scenes.Any(x => x.Name == it.Source) ? Scenes.First(x => x.Name == it.Source).Uuid : "src-" + it.Source,
                            ["sceneItemEnabled"] = it.Enabled, ["isGroup"] = it.IsGroup,
                            ["sourceType"] = it.IsGroup || Scenes.Any(x => x.Name == it.Source) ? "OBS_SOURCE_TYPE_SCENE" : "OBS_SOURCE_TYPE_INPUT",
                        });
                    }
                    response = new JObject { ["sceneItems"] = list };
                    break;
                }
                case "SetSceneItemEnabled":
                {
                    var sceneName = (string?)data["sceneName"] ?? Scenes.FirstOrDefault(x => x.Uuid == (string?)data["sceneUuid"]).Name;
                    var itemId = (int?)data["sceneItemId"];
                    if (sceneName == null || itemId == null || !SceneItems.TryGetValue(sceneName, out var items)) { ok = false; code = 600; break; }
                    var idx = items.FindIndex(x => x.Id == itemId);
                    if (idx < 0) { ok = false; code = 600; break; }
                    var it = items[idx]; it.Enabled = (bool?)data["sceneItemEnabled"] ?? it.Enabled; items[idx] = it;
                    response = new JObject();
                    var ev = new JObject { ["sceneName"] = sceneName, ["sceneItemId"] = itemId, ["sceneItemEnabled"] = it.Enabled };
                    if (Scenes.Any(x => x.Name == sceneName)) ev["sceneUuid"] = Scenes.First(x => x.Name == sceneName).Uuid;
                    _ = Task.Run(() => BroadcastEventAsync("SceneItemEnableStateChanged", ev));
                    break;
                }
                case "StartStream": case "StopStream": case "StartRecord": case "StopRecord": case "PauseRecord": case "ResumeRecord":
                {
                    var isStream = type.EndsWith("Stream");
                    bool running = isStream ? StreamActive : RecordActive;
                    if (type.StartsWith("Start") && running) { ok = false; code = 500; break; }
                    if ((type.StartsWith("Stop") || type == "PauseRecord" || type == "ResumeRecord") && !running) { ok = false; code = 501; break; }
                    if (type == "PauseRecord" && RecordPaused) { ok = false; code = 502; break; }
                    if (type == "ResumeRecord" && !RecordPaused) { ok = false; code = 503; break; }
                    string state;
                    if ((type == "PauseRecord" || type == "ResumeRecord") && !PauseSupported) { response = new JObject(); break; }
                    if (type == "PauseRecord") { RecordPaused = true; state = "OBS_WEBSOCKET_OUTPUT_PAUSED"; }
                    else if (type == "ResumeRecord") { RecordPaused = false; state = "OBS_WEBSOCKET_OUTPUT_RESUMED"; }
                    else if (type.StartsWith("Start")) { if (isStream) StreamActive = true; else { RecordActive = true; _recordStopped = false; } state = "OBS_WEBSOCKET_OUTPUT_STARTED"; }
                    else { if (isStream) StreamActive = false; else { RecordActive = false; RecordPaused = false; _recordStopped = true; } state = "OBS_WEBSOCKET_OUTPUT_STOPPED"; }
                    response = type == "StopRecord" ? new JObject { ["outputPath"] = "C:/Videos/test.mkv" } : new JObject();
                    var active = isStream ? StreamActive : RecordActive;
                    // Like real OBS 33: the PAUSED event carries outputActive=false although the recording keeps running.
                    if (state == "OBS_WEBSOCKET_OUTPUT_PAUSED") active = false;
                    var ev = new JObject { ["outputActive"] = active, ["outputState"] = state };
                    _ = Task.Run(() => BroadcastEventAsync(isStream ? "StreamStateChanged" : "RecordStateChanged", ev));
                    break;
                }
                case "GetReplayBufferStatus":
                    if (!ReplayEnabled) { ok = false; code = 604; comment = "Replay buffer is not available."; break; }
                    response = new JObject { ["outputActive"] = ReplayActive };
                    break;
                case "StartReplayBuffer": case "StopReplayBuffer": case "SaveReplayBuffer":
                    if (!ReplayEnabled) { ok = false; code = 604; comment = "Replay buffer is not available."; break; }
                    if (type == "SaveReplayBuffer")
                    {
                        if (!ReplayActive) { ok = false; code = 501; break; }
                        response = new JObject();
                        _ = Task.Run(() => BroadcastEventAsync("ReplayBufferSaved", new JObject { ["savedReplayPath"] = "C:/Videos/Replay 1.mkv" }));
                        break;
                    }
                    var start = type == "StartReplayBuffer";
                    if (start == ReplayActive) { ok = false; code = start ? 500 : 501; break; }
                    ReplayActive = start;
                    response = new JObject();
                    _ = Task.Run(() => BroadcastEventAsync("ReplayBufferStateChanged", new JObject { ["outputActive"] = start, ["outputState"] = start ? "OBS_WEBSOCKET_OUTPUT_STARTED" : "OBS_WEBSOCKET_OUTPUT_STOPPED" }));
                    break;
                case "GetVirtualCamStatus":
                    response = new JObject { ["outputActive"] = VirtualCamActive };
                    break;
                case "StartVirtualCam": case "StopVirtualCam":
                {
                    var vstart = type == "StartVirtualCam";
                    if (vstart == VirtualCamActive) { ok = false; code = vstart ? 500 : 501; break; }
                    VirtualCamActive = vstart;
                    response = new JObject();
                    _ = Task.Run(() => BroadcastEventAsync("VirtualcamStateChanged", new JObject { ["outputActive"] = vstart, ["outputState"] = vstart ? "OBS_WEBSOCKET_OUTPUT_STARTED" : "OBS_WEBSOCKET_OUTPUT_STOPPED" }));
                    break;
                }
                case "GetStats":
                    response = new JObject { ["activeFps"] = 60.0, ["cpuUsage"] = 3.5, ["memoryUsage"] = 512.0, ["renderSkippedFrames"] = 1, ["renderTotalFrames"] = 1000,
                        ["outputSkippedFrames"] = 2, ["outputTotalFrames"] = 900 };
                    break;
                case "GetProfileParameter":
                {
                    var key = (string?)data["parameterCategory"] + "/" + (string?)data["parameterName"];
                    string? value = key switch
                    {
                        "Output/Mode" => OutputMode,
                        "SimpleOutput/RecFormat2" => OutputMode == "Simple" ? RecordFormat : "mkv",
                        "AdvOut/RecFormat2" => OutputMode == "Advanced" ? RecordFormat : "mkv",
                        "AdvOut/RecType" => AdvRecType,
                        _ => null,
                    };
                    response = new JObject { ["parameterValue"] = value, ["defaultParameterValue"] = null };
                    break;
                }
                case "CreateRecordChapter":
                    if (!ChapterRequestAvailable) { ok = false; code = 204; break; }
                    if (!RecordActive) { ok = false; code = 501; break; }
                    if (!RecordFormat.StartsWith("hybrid")) { ok = false; code = 604; comment = "Output does not support chapters"; break; }
                    Chapters.Enqueue((string?)data["chapterName"] ?? "");
                    response = new JObject();
                    break;
                case "GetSourceFilterList":
                {
                    var src = (string?)data["sourceName"] ?? Scenes.Concat(Inputs.Select(i => (i.Name, i.Uuid))).FirstOrDefault(x => x.Item2 == (string?)data["sourceUuid"]).Item1;
                    var filterArr = new JArray();
                    var index = 0;
                    foreach (var kv in Filters.Where(f => f.Key.Item1 == src))
                        filterArr.Add(new JObject { ["filterName"] = kv.Key.Item2, ["filterEnabled"] = kv.Value, ["filterIndex"] = index++, ["filterKind"] = "mock_filter", ["filterSettings"] = new JObject() });
                    response = new JObject { ["filters"] = filterArr };
                    break;
                }
                case "GetSourceFilter":
                case "SetSourceFilterEnabled":
                {
                    var src = (string?)data["sourceName"] ?? Scenes.Concat(Inputs.Select(i => (i.Name, i.Uuid))).FirstOrDefault(x => x.Item2 == (string?)data["sourceUuid"]).Item1 ?? "";
                    var key = (src, (string?)data["filterName"] ?? "");
                    if (!Filters.ContainsKey(key)) { ok = false; code = 600; break; }
                    if (type == "SetSourceFilterEnabled") Filters[key] = (bool?)data["filterEnabled"] ?? false;
                    response = new JObject { ["filterEnabled"] = Filters[key], ["filterIndex"] = 0, ["filterKind"] = "mock_filter", ["filterSettings"] = new JObject() };
                    break;
                }
                case "GetMediaInputStatus":
                case "TriggerMediaInputAction":
                {
                    var mediaName = (string?)data["inputName"] ?? ((string?)data["inputUuid"])?.Replace("media-", "") ?? "";
                    if (!Media.ContainsKey(mediaName)) { ok = false; code = 600; break; }
                    if (type == "TriggerMediaInputAction")
                    {
                        switch ((string?)data["mediaAction"])
                        {
                            case "OBS_WEBSOCKET_MEDIA_INPUT_ACTION_PLAY":
                            case "OBS_WEBSOCKET_MEDIA_INPUT_ACTION_RESTART": Media[mediaName] = "OBS_MEDIA_STATE_PLAYING"; break;
                            case "OBS_WEBSOCKET_MEDIA_INPUT_ACTION_PAUSE": Media[mediaName] = "OBS_MEDIA_STATE_PAUSED"; break;
                            case "OBS_WEBSOCKET_MEDIA_INPUT_ACTION_STOP": Media[mediaName] = "OBS_MEDIA_STATE_STOPPED"; break;
                            default: ok = false; code = 400; break;
                        }
                        response = new JObject();
                    }
                    else response = new JObject { ["mediaState"] = Media[mediaName], ["mediaDuration"] = null, ["mediaCursor"] = null };
                    break;
                }
                default:
                    ok = false; code = 204; comment = "Unknown request type";
                    break;
            }
            var reply = new JObject
            {
                ["requestType"] = type,
                ["requestId"] = id,
                ["requestStatus"] = new JObject { ["result"] = ok, ["code"] = code },
            };
            if (comment != null) ((JObject)reply["requestStatus"]!)["comment"] = comment;
            if (response != null) reply["responseData"] = response;
            await SendAsync(ws, 7, reply);
        }

        public JObject SceneListJson()
        {
            var arr = new JArray();
            // OBS reports scenes bottom-to-top: index 0 = last scene in the UI dock.
            for (int i = Scenes.Count - 1, idx = 0; i >= 0; i--, idx++)
            {
                var s = new JObject { ["sceneName"] = Scenes[i].Name, ["sceneIndex"] = idx };
                if (SendUuids) s["sceneUuid"] = Scenes[i].Uuid;
                arr.Add(s);
            }
            var cur = Scenes.First(s => s.Name == CurrentScene);
            var result = new JObject { ["currentProgramSceneName"] = CurrentScene, ["scenes"] = arr };
            if (SendUuids) result["currentProgramSceneUuid"] = cur.Uuid;
            result["currentPreviewSceneName"] = StudioMode ? PreviewScene : null;
            return result;
        }

        public async Task BroadcastEventAsync(string type, JObject data)
        {
            foreach (var ws in _clients.Keys.ToList())
            {
                try { await SendAsync(ws, 5, new JObject { ["eventType"] = type, ["eventIntent"] = 4, ["eventData"] = data }); }
                catch { }
            }
        }

        /// <summary>Simulates OBS crashing / network loss: abort every connection.</summary>
        public void DropAll()
        {
            foreach (var ws in _clients.Keys.ToList())
            {
                ws.Abort();
                if (_contexts.TryGetValue(ws, out var ctx)) { try { ctx.Response.Abort(); } catch { } }
            }
        }

        private async Task SendAsync(WebSocket ws, int op, JObject d)
        {
            var bytes = Encoding.UTF8.GetBytes(new JObject { ["op"] = op, ["d"] = d }.ToString(Formatting.None));
            var gate = _clients.TryGetValue(ws, out var g) ? g : null;
            if (gate != null) await gate.WaitAsync();
            try { await ws.SendAsync(bytes, WebSocketMessageType.Text, true, _cts.Token); }
            finally { gate?.Release(); }
        }

        private async Task<JObject?> ReceiveAsync(WebSocket ws)
        {
            var buffer = new byte[64 * 1024];
            var sb = new StringBuilder();
            while (true)
            {
                var r = await ws.ReceiveAsync(buffer, _cts.Token);
                if (r.MessageType == WebSocketMessageType.Close) return null;
                sb.Append(Encoding.UTF8.GetString(buffer, 0, r.Count));
                if (r.EndOfMessage) break;
            }
            return JObject.Parse(sb.ToString());
        }

        private static async Task CloseAsync(WebSocket ws, int code, string? reason = null)
        {
            try { await ws.CloseAsync((WebSocketCloseStatus)code, reason ?? "", CancellationToken.None); } catch { }
        }

        public void Dispose()
        {
            _cts.Cancel();
            DropAll();
            try { _listener.Stop(); _listener.Close(); } catch { }
        }
    }
}

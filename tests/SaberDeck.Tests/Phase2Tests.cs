using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using SaberDeck.Core.Logging;
using SaberDeck.Core.Obs;

namespace SaberDeck.Tests
{
    /// <summary>Phase 2: audio, sources, outputs, statistics. Integration tests use the simulated server, not real OBS.</summary>
    internal static class Phase2Tests
    {
        private static (ObsConnectionManager Conn, ObsController Ctl) Create(MockObsServer server)
        {
            var conn = new ObsConnectionManager(() => new ObsConnectionSettings { Host = "127.0.0.1", Port = server.Port }, NullLog.Instance);
            return (conn, new ObsController(conn, NullLog.Instance));
        }

        private static async Task<(ObsConnectionManager, ObsController)> ConnectedAsync(MockObsServer server)
        {
            var (conn, ctl) = Create(server);
            conn.Connect();
            await Assert.EventuallyAsync(() => ctl.Snapshot.HasData && ctl.Snapshot.AudioLoaded && ctl.Snapshot.SceneItemsLoaded, "fully loaded");
            return (conn, ctl);
        }

        public static void Register()
        {
            Program.Add("Bitrate: computed from measured bytes and duration", () =>
            {
                var b = new BitrateCalculator();
                Assert.Equal<double?>(null, b.Add(0, 0), "first sample");
                Assert.Equal<double?>(6000, b.Add(1_500_000, 2000), "1.5 MB in 2 s = 6000 kbit/s");
                Assert.Equal<double?>(null, b.Add(100, 2500), "counter reset -> no value instead of a wrong one");
                Assert.Equal<double?>(null, b.Add(200, 2500), "no time progress -> no value");
            });

            Program.Add("Throttler: dragging sends few requests, the last value always wins", async () =>
            {
                var sent = new ConcurrentQueue<int>();
                var t = new ValueThrottler<int>(TimeSpan.FromMilliseconds(100), v => { sent.Enqueue(v); return Task.CompletedTask; });
                for (int i = 1; i <= 50; i++) { t.Submit(i); await Task.Delay(5); }
                await Assert.EventuallyAsync(() => sent.LastOrDefault() == 50, "last value sent");
                Assert.True(sent.Count <= 6, "sent " + sent.Count + " requests for 50 changes");
            });

            Program.Add("SceneItems: OBS order (top first), duplicates kept apart by id", () =>
            {
                var arr = JArray.Parse("[{\"sceneItemId\":3,\"sceneItemIndex\":0,\"sourceName\":\"Cam\",\"sceneItemEnabled\":false}," +
                                       "{\"sceneItemId\":1,\"sceneItemIndex\":1,\"sourceName\":\"Cam\",\"sceneItemEnabled\":true}]");
                var items = ObsController.ParseSceneItems(arr, "Main", "u-main", 0);
                Assert.Equal("1,3", string.Join(",", items.Select(i => i.Id)), "top first");
                Assert.True(items[0].Key != items[1].Key, "unique keys for same-named sources");
            });

            Program.Add("ErrorKeys: output status codes are explained", () =>
            {
                Assert.Equal("error.output_running", ObsErrorKeys.FromException(new ObsRequestFailedException("StartStream", 500, null)), "500");
                Assert.Equal("error.output_not_running", ObsErrorKeys.FromException(new ObsRequestFailedException("StopStream", 501, null)), "501");
                Assert.Equal("error.invalid_state", ObsErrorKeys.FromException(new ObsRequestFailedException("StartReplayBuffer", 604, null)), "604");
            });

            Program.Add("Mock: audio inputs loaded (video-only input excluded), mute + volume round trip", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl) = await ConnectedAsync(server);
                using (conn) using (ctl)
                {
                    Assert.Equal("Mic/Aux,Desktop Audio", string.Join(",", ctl.Snapshot.AudioInputs.Select(i => i.Name)), "audio inputs");
                    var mic = ctl.Snapshot.AudioInputs[0];
                    Assert.True((await ctl.ToggleMuteAsync(mic)).Success, "toggle accepted");
                    await Assert.EventuallyAsync(() => ctl.Snapshot.AudioInputs[0].Muted, "muted via OBS event");
                    Assert.True((await ctl.SetVolumeDbAsync(mic, -12.5)).Success, "volume accepted");
                    await Assert.EventuallyAsync(() => Math.Abs(ctl.Snapshot.AudioInputs[0].VolumeDb + 12.5) < 0.01, "volume via OBS event");
                }
            });

            Program.Add("Mock: older OBS without inputKindCaps still finds audio inputs", async () =>
            {
                using var server = new MockObsServer { SendInputCaps = false };
                var (conn, ctl) = await ConnectedAsync(server);
                using (conn) using (ctl)
                    Assert.Equal(2, ctl.Snapshot.AudioInputs.Count, "audio inputs");
            });

            Program.Add("Mock: mute changed in OBS is shown immediately", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl) = await ConnectedAsync(server);
                using (conn) using (ctl)
                {
                    await server.BroadcastEventAsync("InputMuteStateChanged", new JObject { ["inputName"] = "Desktop Audio", ["inputUuid"] = "in-desk", ["inputMuted"] = true });
                    await Assert.EventuallyAsync(() => ctl.Snapshot.AudioInputs[1].Muted, "desktop muted");
                }
            });

            Program.Add("Mock: sources of the program scene incl. group children, toggle by item id", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl) = await ConnectedAsync(server);
                using (conn) using (ctl)
                {
                    var items = ctl.Snapshot.SceneItems;
                    Assert.Equal("Starting", ctl.Snapshot.SourcesSceneName, "follows program scene");
                    Assert.Equal("Camera,Overlays,Alerts,Chat,Camera", string.Join(",", items.Select(i => i.SourceName)), "items incl. group children");
                    var hiddenCam = items.Last();
                    Assert.True(!hiddenCam.Enabled && hiddenCam.Id == 3, "second Camera item is the hidden one");
                    Assert.True((await ctl.SetSceneItemEnabledAsync(hiddenCam, true)).Success, "accepted");
                    await Assert.EventuallyAsync(() => ctl.Snapshot.SceneItems.Last().Enabled, "enabled via event");
                    Assert.True(ctl.Snapshot.SceneItems.First().Enabled, "other Camera item unchanged");
                    var chat = items.First(i => i.SourceName == "Chat");
                    Assert.True((await ctl.SetSceneItemEnabledAsync(chat, true)).Success, "group child accepted");
                    await Assert.EventuallyAsync(() => ctl.Snapshot.SceneItems.First(i => i.SourceName == "Chat").Enabled, "group child enabled");
                    var sent = server.ReceivedRequestData.Last(d => (int?)d["sceneItemId"] == 2 && d["sceneItemEnabled"] != null);
                    Assert.Equal("Overlays", (string?)sent["sceneName"], "group items addressed via group name");
                }
            });

            Program.Add("Mock: sources follow a manually selected scene and program scene changes", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl) = await ConnectedAsync(server);
                using (conn) using (ctl)
                {
                    ctl.SelectSourcesScene(ctl.Snapshot.Scenes.First(s => s.Name == "Gameplay"));
                    await Assert.EventuallyAsync(() => ctl.Snapshot.SourcesSceneName == "Gameplay" && ctl.Snapshot.SceneItems.Count == 1, "gameplay items");
                    ctl.SelectSourcesScene(null);
                    await Assert.EventuallyAsync(() => ctl.Snapshot.SourcesSceneName == "Starting", "back to program scene");
                    await ctl.SwitchSceneAsync(ctl.Snapshot.Scenes.First(s => s.Name == "BRB"));
                    await Assert.EventuallyAsync(() => ctl.Snapshot.SourcesSceneName == "BRB", "follows program scene switch");
                }
            });

            Program.Add("Mock: stream start/stop and record pause/resume only on request, state from OBS events", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl) = await ConnectedAsync(server);
                using (conn) using (ctl)
                {
                    Assert.True(!server.ReceivedRequestTypes.Any(t => t.StartsWith("Start") || t.StartsWith("Stop") || t.StartsWith("Save")), "nothing sent on connect");
                    Assert.True((await ctl.RunOutputActionAsync(ObsOutputAction.StartStream)).Success, "start");
                    await Assert.EventuallyAsync(() => ctl.Snapshot.Stream.Active, "live");
                    var again = await ctl.RunOutputActionAsync(ObsOutputAction.StartStream);
                    Assert.Equal("error.output_running", again.ErrorKey, "already running is explained");
                    Assert.True((await ctl.RunOutputActionAsync(ObsOutputAction.StopStream)).Success, "stop");
                    await Assert.EventuallyAsync(() => !ctl.Snapshot.Stream.Active, "offline");

                    await ctl.RunOutputActionAsync(ObsOutputAction.StartRecord);
                    await Assert.EventuallyAsync(() => ctl.Snapshot.Record.Active, "recording");
                    Assert.True((await ctl.RunOutputActionAsync(ObsOutputAction.PauseRecord)).Success, "pause confirmed");
                    await Assert.EventuallyAsync(() => ctl.Snapshot.Record.Paused, "paused");
                    Assert.True(ctl.Snapshot.Record.Active, "a paused recording is still active (OBS sends outputActive=false)");
                    await ctl.RunOutputActionAsync(ObsOutputAction.ResumeRecord);
                    await Assert.EventuallyAsync(() => !ctl.Snapshot.Record.Paused && ctl.Snapshot.Record.Active, "resumed");
                    await ctl.RunOutputActionAsync(ObsOutputAction.StopRecord);
                    await Assert.EventuallyAsync(() => !ctl.Snapshot.Record.Active, "stopped");
                }
            });

            Program.Add("Mock: pause that OBS silently ignores is reported, not shown as success", async () =>
            {
                using var server = new MockObsServer { PauseSupported = false };
                var (conn, ctl) = await ConnectedAsync(server);
                using (conn) using (ctl)
                {
                    await ctl.RunOutputActionAsync(ObsOutputAction.StartRecord);
                    await Assert.EventuallyAsync(() => ctl.Snapshot.Record.Active, "recording");
                    var r = await ctl.RunOutputActionAsync(ObsOutputAction.PauseRecord);
                    Assert.Equal("error.pause_not_applied", r.ErrorKey, "explained instead of fake success");
                    Assert.True(!ctl.Snapshot.Record.Paused, "not shown as paused");
                }
            });

            Program.Add("Mock: replay saved is confirmed only by the OBS event", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl) = await ConnectedAsync(server);
                using (conn) using (ctl)
                {
                    string? saved = null;
                    ctl.ReplaySaved += p => saved = p;
                    var notRunning = await ctl.RunOutputActionAsync(ObsOutputAction.SaveReplayBuffer);
                    Assert.Equal("error.output_not_running", notRunning.ErrorKey, "save without running buffer explained");
                    await ctl.RunOutputActionAsync(ObsOutputAction.StartReplayBuffer);
                    await Assert.EventuallyAsync(() => ctl.Snapshot.ReplayBuffer.Active, "buffer running");
                    Assert.True((await ctl.RunOutputActionAsync(ObsOutputAction.SaveReplayBuffer)).Success, "save accepted");
                    await Assert.EventuallyAsync(() => saved != null, "saved event");
                    Assert.Equal("C:/Videos/Replay 1.mkv", ctl.Snapshot.LastReplayPath, "path");
                }
            });

            Program.Add("Mock: replay buffer disabled in OBS is reported as unavailable", async () =>
            {
                using var server = new MockObsServer { ReplayEnabled = false };
                var (conn, ctl) = await ConnectedAsync(server);
                using (conn) using (ctl)
                {
                    await Assert.EventuallyAsync(() => ctl.Snapshot.ReplayBuffer.NotAvailable, "unavailable");
                    var r = await ctl.RunOutputActionAsync(ObsOutputAction.StartReplayBuffer);
                    Assert.Equal("error.invalid_state", r.ErrorKey, "explained");
                }
            });

            Program.Add("Mock: virtual camera start/stop", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl) = await ConnectedAsync(server);
                using (conn) using (ctl)
                {
                    await ctl.RunOutputActionAsync(ObsOutputAction.StartVirtualCam);
                    await Assert.EventuallyAsync(() => ctl.Snapshot.VirtualCam.Active, "vcam on");
                    await ctl.RunOutputActionAsync(ObsOutputAction.StopVirtualCam);
                    await Assert.EventuallyAsync(() => !ctl.Snapshot.VirtualCam.Active, "vcam off");
                }
            });

            Program.Add("Mock: statistics only while wanted, bitrate from real counters", async () =>
            {
                using var server = new MockObsServer { StreamActive = true, StreamBytes = 0, StreamDurationMs = 1000 };
                var (conn, ctl) = await ConnectedAsync(server);
                using (conn) using (ctl)
                {
                    await Task.Delay(2500);
                    Assert.True(!server.ReceivedRequestTypes.Contains("GetStats"), "no stats polling while not wanted");
                    ctl.SetStatisticsWanted(true);
                    await Assert.EventuallyAsync(() => ctl.Snapshot.Stats != null, "stats arrive");
                    Assert.Equal<double?>(60.0, ctl.Snapshot.Stats!.ActiveFps, "fps from OBS");
                    server.StreamBytes = 1_500_000; server.StreamDurationMs = 3000;
                    await Assert.EventuallyAsync(() => ctl.Snapshot.Stats?.StreamKbps != null, "bitrate", 8000);
                    Assert.Equal<double?>(6000, ctl.Snapshot.Stats!.StreamKbps, "kbit/s");
                    ctl.SetStatisticsWanted(false);
                }
            });

            Program.Add("Mock: actions are blocked while data is stale (disconnected)", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl) = await ConnectedAsync(server);
                using (conn) using (ctl)
                {
                    var mic = ctl.Snapshot.AudioInputs[0];
                    server.DropAll();
                    await Assert.EventuallyAsync(() => ctl.Snapshot.IsStale, "stale");
                    Assert.Equal("error.not_connected", (await ctl.ToggleMuteAsync(mic)).ErrorKey, "mute blocked");
                    Assert.Equal("error.not_connected", (await ctl.RunOutputActionAsync(ObsOutputAction.StartStream)).ErrorKey, "stream blocked");
                }
            });
        }
    }
}

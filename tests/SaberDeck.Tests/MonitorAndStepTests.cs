using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using SaberDeck.Core.Actions;
using SaberDeck.Core.Config;
using SaberDeck.Core.Logging;
using SaberDeck.Core.Obs;

namespace SaberDeck.Tests
{
    /// <summary>1.1 features: mic level, stream warnings, chapters, filter and media steps
    /// (against the simulated OBS server, not real OBS).</summary>
    internal static class MonitorAndStepTests
    {
        private sealed class Rig : IDisposable
        {
            public MockObsServer Server { get; }
            public ObsConnectionManager Conn { get; }
            public ObsController Obs { get; }
            public ConfigStore Store { get; }
            public ObsMonitor Monitor { get; }
            public ActionsService Actions { get; }

            public Rig(Action<MockObsServer>? setup = null, Action<SaberDeckConfig>? config = null)
            {
                Server = new MockObsServer();
                setup?.Invoke(Server);
                Conn = new ObsConnectionManager(() => new ObsConnectionSettings { Host = "127.0.0.1", Port = Server.Port }, NullLog.Instance);
                Obs = new ObsController(Conn, NullLog.Instance);
                var dir = Path.Combine(Path.GetTempPath(), "saberdeck-mon-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);
                Store = new ConfigStore(dir, NullLog.Instance);
                config?.Invoke(Store.Load());
                Monitor = new ObsMonitor(Conn, Obs, Store, NullLog.Instance);
                Actions = new ActionsService(Store, Obs, NullLog.Instance);
            }

            public async Task ConnectAsync()
            {
                Conn.Connect();
                await Assert.EventuallyAsync(() => Obs.Snapshot.HasData && Conn.State == ObsConnectionState.Connected, "connected");
            }

            public void Dispose()
            {
                Monitor.Dispose();
                Obs.Dispose();
                Conn.Dispose();
                Server.Dispose();
            }
        }

        private static QuickActionConfig Single(QuickStep step) => new QuickActionConfig { Name = "t", Steps = { step } };

        public static void Register()
        {
            // ---------------- pure logic ----------------

            Program.Add("1.1: volume meter parsing takes the loudest channel and converts to dBFS", () =>
            {
                var data = JObject.Parse("{\"inputs\":[{\"inputName\":\"Mic/Aux\",\"inputUuid\":\"in-mic\",\"inputLevelsMul\":[[0.1,0.5,0.5],[0.2,0.25,0.3]]},{\"inputName\":\"Silent\",\"inputLevelsMul\":[]}]}");
                var list = ObsMonitor.ParseMeters(data, DateTime.UtcNow).ToList();
                Assert.Equal(2, list.Count, "two inputs");
                Assert.Equal("in-mic", list[0].Uuid, "uuid");
                Assert.True(Math.Abs(list[0].Level.PeakDb - (-6.02f)) < 0.05, "peak 0.5 = -6 dB: " + list[0].Level.PeakDb);
                Assert.True(Math.Abs(list[0].Level.MagnitudeDb - (-13.98f)) < 0.05, "magnitude 0.2 = -14 dB");
                Assert.Equal(ObsMonitor.SilenceDb, list[1].Level.PeakDb, "no channels = silence");
                Assert.Equal(0f, ObsMonitor.ToDb(1.5), "clipped at 0 dB");
            });

            Program.Add("1.1: REC timer disappears after stopping even if OBS still reports the recording", async () =>
            {
                var old = ObsController.StatusPollInterval;
                ObsController.StatusPollInterval = TimeSpan.FromMilliseconds(150);
                try
                {
                    using var rig = new Rig(s => s.RecordStatusLagsAfterStop = true);
                    await rig.ConnectAsync();
                    Assert.True((await rig.Obs.RunOutputActionAsync(ObsOutputAction.StartRecord)).Success, "start");
                    await Assert.EventuallyAsync(() => rig.Obs.Snapshot.Record.Active, "recording");
                    Assert.True((await rig.Obs.RunOutputActionAsync(ObsOutputAction.StopRecord)).Success, "stop");
                    await Assert.EventuallyAsync(() => !rig.Obs.Snapshot.Record.Active, "stopped");
                    await Task.Delay(600);
                    Assert.Equal(false, rig.Obs.Snapshot.Record.Active, "poll must not bring the timer back");
                    Assert.True((await rig.Obs.RunOutputActionAsync(ObsOutputAction.StartRecord)).Success, "start again");
                    await Assert.EventuallyAsync(() => rig.Obs.Snapshot.Record.Active, "recording again");
                }
                finally { ObsController.StatusPollInterval = old; }
            });

            Program.Add("1.1: stream warning rules (frames, congestion, reconnect)", () =>
            {
                var a = new StreamSample(0, 1000, 0.1, false);
                Assert.Equal(StreamWarning.None, ObsMonitor.Evaluate(null, a, false), "first sample, healthy");
                Assert.Equal(StreamWarning.None, ObsMonitor.Evaluate(a, new StreamSample(3, 1120, 0.1, false), false), "3 frames: below minimum");
                Assert.Equal(StreamWarning.None, ObsMonitor.Evaluate(a, new StreamSample(6, 2000, 0.1, false), false), "6 of 1000 = 0.6 %: below 1 %");
                Assert.Equal(StreamWarning.SkippedFrames, ObsMonitor.Evaluate(a, new StreamSample(20, 1120, 0.1, false), false), "20 of 120");
                Assert.Equal(StreamWarning.Congestion, ObsMonitor.Evaluate(a, new StreamSample(0, 1120, 0.7, false), false), "congestion");
                Assert.Equal(StreamWarning.Reconnecting, ObsMonitor.Evaluate(a, new StreamSample(0, 1120, 0, true), false), "status reconnecting");
                Assert.Equal(StreamWarning.Reconnecting, ObsMonitor.Evaluate(a, new StreamSample(0, 1120, 0, false), true), "event reconnecting");
            });

            Program.Add("1.1: chapter format check accepts only Hybrid MP4/MOV", () =>
            {
                Assert.Equal(ChapterSupport.Supported, ObsMonitor.Classify("hybrid_mp4"), "hybrid mp4");
                Assert.Equal(ChapterSupport.Supported, ObsMonitor.Classify("Hybrid_MOV"), "hybrid mov");
                Assert.Equal(ChapterSupport.WrongFormat, ObsMonitor.Classify("mkv"), "mkv");
                Assert.Equal(ChapterSupport.WrongFormat, ObsMonitor.Classify("mp4"), "plain mp4");
                Assert.Equal(ChapterSupport.NotReadable, ObsMonitor.Classify(""), "empty");
                Assert.Equal(ChapterSupport.NotReadable, ObsMonitor.Classify(null), "null");
            });

            Program.Add("1.1: chapter names", () =>
            {
                Assert.Equal("Bad Apple!! – Ado (Mapper) [Expert+]", ChapterNames.Format("Bad Apple!!", "", "Ado", "Mapper", "Expert+"), "full");
                Assert.Equal("Song feat. X – Artist", ChapterNames.Format(" Song ", "feat. X", "Artist", null, null), "sub, no mapper");
                Assert.Equal("Beat Saber", ChapterNames.Format(null, null, null, null, null), "fallback");
                Assert.Equal("Song – Artist (Mapper) [360° · Expert+]", ChapterNames.Format("Song", null, "Artist", "Mapper", "Expert+", "360Degree"), "360 mode");
                Assert.Equal("Song – Artist [Standard · Hard]", ChapterNames.Format("Song", null, "Artist", null, "Hard", "Standard"), "standard mode");
                Assert.Equal("90°", ChapterNames.ModeName("90Degree"), "90");
                Assert.Equal("One Saber", ChapterNames.ModeName("OneSaber"), "one saber");
                Assert.Equal("Lawless", ChapterNames.ModeName("Lawless"), "custom stays");
                Assert.Equal("Song – Artist [360° · Expert+ · 3:12]", ChapterNames.Format("Song", null, "Artist", null, "Expert+", "360Degree", 192f), "with length");
                Assert.Equal("■ Song (1:45 / 3:12)", ChapterNames.End("Song", 105.2f, 192f), "end: played / length");
                Assert.Equal("■ Song (3:12 / 3:12)", ChapterNames.End("Song", 195f, 192f), "played clamped to length");
                Assert.Equal("■ Beat Saber (0:00 / 3:12)", ChapterNames.End(null, -1f, 192f), "fallback name");
                Assert.Equal("1:02:05", ChapterNames.Time(3725f), "hours");
            });

            Program.Add("1.1: new options are off/safe by default; config v5 migrates to v6", () =>
            {
                var fresh = new SaberDeckConfig();
                Assert.Equal(false, fresh.Hud.ShowMicLevel, "mic level off");
                Assert.Equal(true, fresh.Hud.StreamWarnings, "warnings on (only visible with the HUD)");
                Assert.Equal(false, fresh.Hud.WarningHaptics, "vibration off");
                Assert.Equal(false, fresh.Recording.ChapterPerSong, "chapters off");
                Assert.Equal(true, fresh.Ui.FollowRotation, "panel/HUD follow 360° rotation");
                var dir = Path.Combine(Path.GetTempPath(), "saberdeck-v6-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, ConfigStore.FileName), "{\"configVersion\":5,\"hud\":{\"enabled\":true}}");
                var store = new ConfigStore(dir, NullLog.Instance);
                var cfg = store.Load();
                Assert.Equal(SaberDeckConfig.CurrentVersion, cfg.ConfigVersion, "migrated");
                Assert.Equal(true, cfg.Hud.Enabled, "kept");
                Assert.Equal(false, cfg.Hud.WarningHaptics, "vibration still off");
                Assert.True(cfg.Recording != null && !cfg.Recording.ChapterPerSong, "recording section");
            });

            Program.Add("1.2: the HUD microphone moves to the main microphone setting (config v7)", () =>
            {
                var dir = Path.Combine(Path.GetTempPath(), "saberdeck-v7-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, ConfigStore.FileName),
                    "{\"configVersion\":6,\"hud\":{\"showMicLevel\":true,\"micInput\":{\"name\":\"Mikrofon\",\"uuid\":\"mic-1\"}}}");
                var cfg = new ConfigStore(dir, NullLog.Instance).Load();
                Assert.Equal(7, cfg.ConfigVersion, "migrated to 7");
                Assert.True(cfg.MainMic != null && cfg.MainMic.Name == "Mikrofon" && cfg.MainMic.Uuid == "mic-1", "main mic taken over");
                Assert.True(cfg.Hud.MicInput == null, "old HUD field cleared");
                Assert.Equal(true, cfg.Hud.ShowMicLevel, "level bar setting kept");
                Assert.True(new SaberDeckConfig().MainMic == null, "new config: automatic");
            });

            Program.Add("1.2: main microphone resolves the chosen input, else the first microphone", () =>
            {
                var snap = ObsSnapshot.Empty.WithAudio(new[]
                {
                    new ObsAudioInput("Desktop", "d", "wasapi_output_capture", false, 0),
                    new ObsAudioInput("Steam mic", "s", "wasapi_input_capture", false, 0),
                    new ObsAudioInput("Mikrofon", "m", "wasapi_input_capture", true, 0),
                });
                var cfg = new SaberDeckConfig();
                Assert.Equal("Steam mic", MainMic.Resolve(cfg, snap)!.Name, "automatic = first microphone");
                cfg.MainMic = new InputRef { Name = "Mikrofon (old name)", Uuid = "m" };
                Assert.Equal(true, MainMic.Find(cfg, snap)!.Muted, "chosen mic found by uuid, muted state");
                Assert.True(MainMic.Resolve(cfg, ObsSnapshot.Empty.WithAudio(new ObsAudioInput[0])) != null, "chosen mic stays chosen while OBS is empty");
            });

            Program.Add("1.1: filter and media are step types with their modes; neither asks for confirmation", () =>
            {
                Assert.True(QuickStepTypes.All.Contains(QuickStepTypes.Filter) && QuickStepTypes.All.Contains(QuickStepTypes.Media), "listed");
                Assert.Equal("toggle,on,off", string.Join(",", QuickStepTypes.ModesFor(QuickStepTypes.Filter)), "filter modes");
                Assert.Equal("playpause,play,pause,stop,restart", string.Join(",", QuickStepTypes.ModesFor(QuickStepTypes.Media)), "media modes");
                Assert.True(!QuickStepTypes.NeedsConfirmation(new QuickStep { Type = QuickStepTypes.Filter, Mode = "on" }), "filter no confirm");
                Assert.True(ActionsService.NeedsObs(Single(new QuickStep { Type = QuickStepTypes.Media, Mode = "play" })), "media needs OBS");
            });

            // ---------------- mock OBS ----------------

            Program.Add("1.1 (mock): audio levels are only subscribed while wanted", async () =>
            {
                using var rig = new Rig();
                await rig.ConnectAsync();
                const int meters = 1 << 16;
                await Assert.EventuallyAsync(() => rig.Server.IdentifyCount == 1, "identified");
                Assert.True((rig.Server.Subscriptions & meters) == 0, "not subscribed at start");
                Assert.True((rig.Server.Subscriptions & (1 << 5)) != 0 && (rig.Server.Subscriptions & (1 << 8)) != 0, "filter + media events subscribed");
                rig.Monitor.SetMetersWanted("hud", true);
                await Assert.EventuallyAsync(() => (rig.Server.Subscriptions & meters) != 0, "subscribed");
                await rig.Server.BroadcastEventAsync("InputVolumeMeters", JObject.Parse("{\"inputs\":[{\"inputName\":\"Mic/Aux\",\"inputUuid\":\"in-mic\",\"inputLevelsMul\":[[0.1,0.1,0.1]]}]}"));
                await Assert.EventuallyAsync(() => rig.Monitor.TryGetLevel("Mic/Aux", "in-mic", out _), "level received");
                rig.Monitor.TryGetLevel(null, "in-mic", out var level);
                Assert.True(Math.Abs(level.PeakDb + 20f) < 0.1, "-20 dB");
                rig.Monitor.SetMetersWanted("hud", false);
                await Assert.EventuallyAsync(() => (rig.Server.Subscriptions & meters) == 0, "unsubscribed again");
                Assert.True(!rig.Monitor.TryGetLevel("Mic/Aux", null, out _), "levels cleared");
            });

            Program.Add("1.1 (mock): stream warnings from OBS status and reconnect events", async () =>
            {
                var old = ObsMonitor.HealthPollInterval;
                ObsMonitor.HealthPollInterval = TimeSpan.FromMilliseconds(100);
                try
                {
                    using var rig = new Rig(s => s.StreamActive = true);
                    var changes = 0;
                    rig.Monitor.WarningsChanged += (_, __) => System.Threading.Interlocked.Increment(ref changes);
                    await rig.ConnectAsync();
                    await Task.Delay(300);
                    Assert.Equal(StreamWarning.None, rig.Monitor.Warnings, "healthy");
                    rig.Server.StreamSkipped = 50;
                    rig.Server.StreamTotal = 400;
                    await Assert.EventuallyAsync(() => (rig.Monitor.Warnings & StreamWarning.SkippedFrames) != 0, "frames warning");
                    rig.Server.StreamCongestion = 0.9;
                    await Assert.EventuallyAsync(() => (rig.Monitor.Warnings & StreamWarning.Congestion) != 0, "congestion warning");
                    await rig.Server.BroadcastEventAsync("StreamStateChanged", new JObject { ["outputActive"] = true, ["outputState"] = "OBS_WEBSOCKET_OUTPUT_RECONNECTING" });
                    await Assert.EventuallyAsync(() => (rig.Monitor.Warnings & StreamWarning.Reconnecting) != 0, "reconnect warning");
                    Assert.True(changes >= 3, "WarningsChanged raised");
                    rig.Server.StreamActive = false;
                    await rig.Server.BroadcastEventAsync("StreamStateChanged", new JObject { ["outputActive"] = false, ["outputState"] = "OBS_WEBSOCKET_OUTPUT_STOPPED" });
                    await Assert.EventuallyAsync(() => rig.Monitor.Warnings == StreamWarning.None, "cleared when the stream ends");
                }
                finally { ObsMonitor.HealthPollInterval = old; }
            });

            Program.Add("1.1 (mock): chapter support is checked before use", async () =>
            {
                using (var rig = new Rig())
                {
                    await rig.ConnectAsync();
                    Assert.Equal(ChapterSupport.Supported, await rig.Monitor.CheckChapterSupportAsync(), "simple + hybrid mp4");
                    Assert.Equal("hybrid_mp4", rig.Monitor.RecordFormat, "format");
                    rig.Server.RecordFormat = "mkv";
                    Assert.Equal(ChapterSupport.WrongFormat, await rig.Monitor.CheckChapterSupportAsync(), "mkv");
                    rig.Server.OutputMode = "Advanced";
                    rig.Server.RecordFormat = "hybrid_mov";
                    Assert.Equal(ChapterSupport.Supported, await rig.Monitor.CheckChapterSupportAsync(), "advanced + hybrid mov");
                    rig.Server.AdvRecType = "FFmpeg";
                    Assert.Equal(ChapterSupport.WrongFormat, await rig.Monitor.CheckChapterSupportAsync(), "custom FFmpeg output");
                }
                using (var rig = new Rig(s => s.ChapterRequestAvailable = false))
                {
                    await rig.ConnectAsync();
                    Assert.Equal(ChapterSupport.ObsTooOld, await rig.Monitor.CheckChapterSupportAsync(), "old OBS");
                }
            });

            Program.Add("1.1 (mock): chapters only while on and recording; refused format switches them off", async () =>
            {
                using var rig = new Rig();
                await rig.ConnectAsync();
                Assert.Equal("chapters.off", await rig.Monitor.CreateChapterAsync("Song"), "option off");
                rig.Store.Current.Recording.ChapterPerSong = true;
                Assert.Equal("chapters.not_recording", await rig.Monitor.CreateChapterAsync("Song"), "no recording");
                Assert.True(rig.Server.Chapters.IsEmpty, "nothing sent");
                rig.Server.RecordActive = true;
                await rig.Server.BroadcastEventAsync("RecordStateChanged", new JObject { ["outputActive"] = true, ["outputState"] = "OBS_WEBSOCKET_OUTPUT_STARTED" });
                await Assert.EventuallyAsync(() => rig.Obs.Snapshot.Record.Active, "recording");
                Assert.Equal(null, await rig.Monitor.CreateChapterAsync("Bad Apple!! – Ado"), "added");
                Assert.True(rig.Server.Chapters.TryDequeue(out var chapter) && chapter == "Bad Apple!! – Ado", "chapter name");
                rig.Server.RecordFormat = "mkv"; // changed in OBS after the check
                Assert.Equal("chapters.unsupported", await rig.Monitor.CreateChapterAsync("Next"), "refused");
                Assert.Equal(ChapterSupport.WrongFormat, rig.Monitor.ChapterSupport, "marked unsupported");
                Assert.True(rig.Server.Chapters.IsEmpty, "no chapter");
            });

            Program.Add("1.1 (mock): filter step on/off/toggle, verified", async () =>
            {
                using var rig = new Rig();
                await rig.ConnectAsync();
                var targets = await rig.Obs.LoadFilterTargetsAsync();
                Assert.True(targets.Any(t => t.Source == "Camera" && t.Filter == "Blur" && !t.Enabled), "Camera / Blur listed");
                Assert.True(targets.Any(t => t.Source == "Gameplay" && t.Filter == "Color Correction" && t.Enabled), "scene filter listed");
                var blur = targets.First(t => t.Filter == "Blur");
                var step = new QuickStep { Type = QuickStepTypes.Filter, Mode = "on", Source = blur.Source, SourceUuid = blur.SourceUuid, FilterName = blur.Filter };
                Assert.True((await rig.Actions.RunAsync(Single(step))).Success, "on");
                Assert.Equal(true, rig.Server.Filters[("Camera", "Blur")], "enabled");
                step.Mode = "toggle";
                Assert.True((await rig.Actions.RunAsync(Single(step))).Success, "toggle");
                Assert.Equal(false, rig.Server.Filters[("Camera", "Blur")], "toggled off");
                step.FilterName = "Missing";
                var missing = await rig.Actions.RunAsync(Single(step));
                Assert.True(!missing.Success && missing.ErrorKey == "error.not_found", "missing filter reported: " + missing.ErrorKey);
            });

            Program.Add("1.1 (mock): media step play/pause/stop/restart, verified", async () =>
            {
                using var rig = new Rig();
                await rig.ConnectAsync();
                var media = await rig.Obs.LoadMediaInputsAsync();
                Assert.Equal("Intro Video", string.Join(",", media.Select(m => m.Name)), "only media sources");
                var step = new QuickStep { Type = QuickStepTypes.Media, Mode = "playpause", Input = media[0].Name, InputUuid = media[0].Uuid };
                Assert.True((await rig.Actions.RunAsync(Single(step))).Success, "play");
                Assert.Equal("OBS_MEDIA_STATE_PLAYING", rig.Server.Media["Intro Video"], "playing");
                Assert.True((await rig.Actions.RunAsync(Single(step))).Success, "pause");
                Assert.Equal("OBS_MEDIA_STATE_PAUSED", rig.Server.Media["Intro Video"], "paused");
                step.Mode = "restart";
                Assert.True((await rig.Actions.RunAsync(Single(step))).Success, "restart");
                step.Mode = "stop";
                Assert.True((await rig.Actions.RunAsync(Single(step))).Success, "stop");
                Assert.Equal("OBS_MEDIA_STATE_STOPPED", rig.Server.Media["Intro Video"], "stopped");
            });
        }
    }
}

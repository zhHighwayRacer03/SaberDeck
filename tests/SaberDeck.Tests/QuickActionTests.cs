using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SaberDeck.Core.Actions;
using SaberDeck.Core.Config;
using SaberDeck.Core.Logging;
using SaberDeck.Core.Obs;

namespace SaberDeck.Tests
{
    /// <summary>Config migration, quick actions, privacy mode, studio mode (against the simulated server, not real OBS).</summary>
    internal static class QuickActionTests
    {
        private static async Task<(ObsConnectionManager Conn, ObsController Ctl, ObsPrimitives P)> ConnectedAsync(MockObsServer server)
        {
            var conn = new ObsConnectionManager(() => new ObsConnectionSettings { Host = "127.0.0.1", Port = server.Port }, NullLog.Instance);
            var ctl = new ObsController(conn, NullLog.Instance);
            conn.Connect();
            await Assert.EventuallyAsync(() => ctl.Snapshot.HasData && ctl.Snapshot.AudioLoaded && ctl.Snapshot.SceneItemsLoaded, "fully loaded");
            return (conn, ctl, new ObsPrimitives(ctl));
        }

        private static string TempDir()
        {
            var dir = Path.Combine(Path.GetTempPath(), "saberdeck-p3-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static void Register()
        {
            Program.Add("BSML: padding values are whole numbers (BSML parses them as int)", () =>
            {
                var dir = AppContext.BaseDirectory;
                while (dir != null && !File.Exists(Path.Combine(dir, "Directory.Build.props"))) dir = Path.GetDirectoryName(dir);
                var views = Path.Combine(dir!, "src", "SaberDeck", "UI", "Views");
                foreach (var file in Directory.GetFiles(views, "*.bsml"))
                {
                    var bad = System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(file), "pad(-[a-z]+)?='[^']*\\.[^']*'");
                    Assert.True(bad.Count == 0, Path.GetFileName(file) + ": " + string.Join(", ", bad.Cast<System.Text.RegularExpressions.Match>().Select(m => m.Value)));
                }
            });

            Program.Add("Config v2: v1 file is migrated, existing settings kept, privacy scene empty", () =>
            {
                var dir = TempDir();
                File.WriteAllText(Path.Combine(dir, ConfigStore.FileName),
                    "{\"configVersion\":1,\"obs\":{\"host\":\"192.168.1.9\",\"port\":4456}}");
                var cfg = new ConfigStore(dir, NullLog.Instance).Load();
                Assert.Equal(SaberDeckConfig.CurrentVersion, cfg.ConfigVersion, "version");
                Assert.Equal("192.168.1.9", cfg.Obs.Host, "host kept");
                Assert.Equal(0, cfg.QuickActions.Count, "no actions");
                Assert.Equal<string?>(null, cfg.Privacy.Scene, "no default privacy scene (users choose their own)");
                Assert.Equal(true, cfg.Privacy.RestoreOnExit, "restore on by default");
                Assert.Equal(true, cfg.PauseMenu.Enabled, "pause panel default");
                Assert.Equal(true, cfg.Enabled, "mod enabled by default");
                Assert.Equal(false, cfg.Ui.ShowAllSources, "scene filter by default");
            });

            Program.Add("Config v2: quick actions survive a restart; broken entries are cleaned", () =>
            {
                var dir = TempDir();
                File.WriteAllText(Path.Combine(dir, ConfigStore.FileName),
                    "{\"configVersion\":2,\"quickActions\":[" +
                    "{\"id\":\"a\",\"name\":\"  Mic  \",\"favorite\":true,\"steps\":[{\"type\":\"mute\",\"mode\":\"bogus\",\"input\":\"Mic/Aux\"},{\"type\":\"shell\",\"mode\":\"run\"}]}," +
                    "{\"id\":\"a\",\"name\":\"\",\"steps\":null}, null]}");
                var store = new ConfigStore(dir, NullLog.Instance);
                var cfg = store.Load();
                Assert.Equal(2, cfg.QuickActions.Count, "null entry removed");
                Assert.Equal("Mic", cfg.QuickActions[0].Name, "trimmed");
                Assert.Equal(1, cfg.QuickActions[0].Steps.Count, "unknown step type removed (no shell commands)");
                Assert.Equal("toggle", cfg.QuickActions[0].Steps[0].Mode, "invalid mode reset");
                Assert.True(cfg.QuickActions[1].Id != "a", "duplicate id replaced");
                Assert.Equal("Action", cfg.QuickActions[1].Name, "empty name replaced");
                store.Save();
                var again = new ConfigStore(dir, NullLog.Instance).Load();
                Assert.Equal(true, again.QuickActions[0].Favorite, "favorite kept");
                Assert.Equal("Mic/Aux", again.QuickActions[0].Steps[0].Input, "input kept");
            });

            Program.Add("Config v2: pause panel position is saved; broken values fall back to default", () =>
            {
                var dir = TempDir();
                var a = new ConfigStore(dir, NullLog.Instance);
                a.Load();
                a.Current.PauseMenu.Position = new[] { -1.2f, 1.5f, 2.1f };
                a.Current.PauseMenu.Rotation = new[] { 0f, -0.3f, 0f, 0.95f };
                a.Save();
                var b = new ConfigStore(dir, NullLog.Instance).Load();
                Assert.Equal(-1.2f, b.PauseMenu.Position![0], "x kept");
                File.WriteAllText(Path.Combine(dir, ConfigStore.FileName),
                    "{\"configVersion\":2,\"pauseMenu\":{\"enabled\":true,\"position\":[1,2],\"rotation\":[0,0,0,1]}}");
                var c = new ConfigStore(dir, NullLog.Instance).Load();
                Assert.True(c.PauseMenu.Position == null && c.PauseMenu.Rotation == null, "invalid -> default");
            });

            Program.Add("Config v3: old recording 'toggle' (pause) and replay 'run' are migrated", () =>
            {
                var dir = TempDir();
                File.WriteAllText(Path.Combine(dir, ConfigStore.FileName),
                    "{\"configVersion\":2,\"quickActions\":[{\"id\":\"x\",\"name\":\"P\",\"steps\":[" +
                    "{\"type\":\"record_pause\",\"mode\":\"toggle\"},{\"type\":\"replay_save\",\"mode\":\"run\"}]}]}");
                var cfg = new ConfigStore(dir, NullLog.Instance).Load();
                Assert.Equal("pause_toggle", cfg.QuickActions[0].Steps[0].Mode, "pause semantics kept");
                Assert.Equal("save", cfg.QuickActions[0].Steps[1].Mode, "replay save kept");
            });

            Program.Add("Delay: free input parsed, limited to 0.1-60 s; invalid config values reset", () =>
            {
                Assert.Equal<double?>(1.5, QuickStepTypes.ParseDelay("1,5"), "comma");
                Assert.Equal<double?>(12, QuickStepTypes.ParseDelay(" 12 "), "spaces");
                Assert.Equal<double?>(null, QuickStepTypes.ParseDelay("0"), "too small");
                Assert.Equal<double?>(null, QuickStepTypes.ParseDelay("61"), "too large");
                Assert.Equal<double?>(null, QuickStepTypes.ParseDelay("abc"), "text");
                var dir = TempDir();
                File.WriteAllText(Path.Combine(dir, ConfigStore.FileName),
                    "{\"configVersion\":3,\"quickActions\":[{\"id\":\"x\",\"name\":\"D\",\"steps\":[{\"type\":\"delay\",\"mode\":\"999\"},{\"type\":\"delay\",\"mode\":\"2.5\"},{\"type\":\"stream\",\"mode\":\"toggle\"}]}]}");
                var cfg = new ConfigStore(dir, NullLog.Instance).Load();
                Assert.Equal("1", cfg.QuickActions[0].Steps[0].Mode, "invalid -> 1 s");
                Assert.Equal("2.5", cfg.QuickActions[0].Steps[1].Mode, "kept");
                Assert.Equal("toggle", cfg.QuickActions[0].Steps[2].Mode, "stream toggle allowed again");
            });

            Program.Add("QuickAction: stream/recording start-stop need confirmation, others do not", () =>
            {
                Assert.True(ActionsService.NeedsConfirmation(new QuickActionConfig { Steps = { new QuickStep { Type = QuickStepTypes.Stream, Mode = "start" } } }), "stream");
                Assert.True(ActionsService.NeedsConfirmation(new QuickActionConfig { Steps = { new QuickStep { Type = QuickStepTypes.Record, Mode = "toggle" } } }), "record toggle");
                Assert.True(!ActionsService.NeedsConfirmation(new QuickActionConfig { Steps = { new QuickStep { Type = QuickStepTypes.Record, Mode = "pause_toggle" } } }), "pause only");
                Assert.True(!ActionsService.NeedsConfirmation(new QuickActionConfig { Steps = { new QuickStep { Type = QuickStepTypes.Mute, Mode = "toggle" } } }), "mute");
            });

            Program.Add("QuickAction: recording start/stop/toggle, stream, replay buffer and delay steps", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl, p) = await ConnectedAsync(server);
                try
                {
                    var runner = new QuickActionRunner(p, NullLog.Instance);
                    QuickActionConfig A(string type, string mode) => new QuickActionConfig { Steps = { new QuickStep { Type = type, Mode = mode } } };
                    Assert.True((await runner.RunAsync(A(QuickStepTypes.Record, "toggle"))).Success, "rec toggle on");
                    Assert.True(server.RecordActive, "recording");
                    Assert.True((await runner.RunAsync(A(QuickStepTypes.Record, "pause_toggle"))).Success, "pause");
                    await Assert.EventuallyAsync(() => ctl.Snapshot.Record.Paused, "paused");
                    Assert.True((await runner.RunAsync(A(QuickStepTypes.Record, "stop"))).Success, "stop");
                    Assert.True(!server.RecordActive, "stopped");
                    Assert.True((await runner.RunAsync(A(QuickStepTypes.Stream, "start"))).Success, "stream start");
                    Assert.True(server.StreamActive, "streaming");
                    Assert.True((await runner.RunAsync(A(QuickStepTypes.Stream, "start"))).Success, "already running = fine");
                    Assert.True((await runner.RunAsync(A(QuickStepTypes.Stream, "stop"))).Success, "stream stop");
                    Assert.True(!server.StreamActive, "stream off");
                    Assert.True((await runner.RunAsync(A(QuickStepTypes.Stream, "toggle"))).Success, "stream toggle on");
                    Assert.True(server.StreamActive, "toggle must start the stream when it is off");
                    Assert.True((await runner.RunAsync(A(QuickStepTypes.Stream, "toggle"))).Success, "stream toggle off");
                    Assert.True(!server.StreamActive, "toggle must stop the stream when it is live");
                    Assert.True((await runner.RunAsync(A(QuickStepTypes.SaveReplay, "start"))).Success, "replay start");
                    Assert.True(server.ReplayActive, "replay on");
                    Assert.True((await runner.RunAsync(A(QuickStepTypes.SaveReplay, "save"))).Success, "save");
                    Assert.True((await runner.RunAsync(A(QuickStepTypes.SaveReplay, "stop"))).Success, "replay stop");
                    Assert.True(!server.ReplayActive, "replay off");
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    Assert.True((await runner.RunAsync(A(QuickStepTypes.Delay, "0.5"))).Success, "delay");
                    Assert.True(sw.ElapsedMilliseconds >= 450, "waited " + sw.ElapsedMilliseconds + " ms");
                    server.ReplayEnabled = false;
                    await ctl.RefreshAsync();
                    Assert.Equal("error.replay_disabled", (await runner.RunAsync(A(QuickStepTypes.SaveReplay, "start"))).ErrorKey, "disabled in OBS");
                }
                finally { await conn.DisconnectAsync(); }
            });

            Program.Add("QuickAction: multi-step action runs in order and each step is verified", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl, p) = await ConnectedAsync(server);
                try
                {
                    var runner = new QuickActionRunner(p, NullLog.Instance);
                    var action = new QuickActionConfig
                    {
                        Name = "BRB",
                        Steps =
                        {
                            new QuickStep { Type = QuickStepTypes.Scene, Mode = "run", Scene = "BRB", SceneUuid = "uuid-brb" },
                            new QuickStep { Type = QuickStepTypes.Mute, Mode = "mute", Input = "Mic/Aux", InputUuid = "in-mic" },
                            new QuickStep { Type = QuickStepTypes.Source, Mode = "hide", Scene = "Starting", SceneUuid = "uuid-start", ItemId = 1, Source = "Camera" },
                        },
                    };
                    var r = await runner.RunAsync(action);
                    Assert.True(r.Success, "success: " + r.ErrorKey);
                    Assert.Equal("BRB", server.CurrentScene, "scene");
                    Assert.Equal(true, server.Inputs.First(i => i.Name == "Mic/Aux").Muted, "muted");
                    Assert.Equal(false, server.SceneItems["Starting"].First(i => i.Id == 1).Enabled, "hidden");
                    // mute mode is idempotent: running again keeps it muted
                    r = await runner.RunAsync(action);
                    Assert.True(r.Success, "second run");
                    Assert.Equal(true, server.Inputs.First(i => i.Name == "Mic/Aux").Muted, "still muted");
                }
                finally { await conn.DisconnectAsync(); }
            });

            Program.Add("QuickAction: different actions run in parallel, the same action only once", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl, p) = await ConnectedAsync(server);
                try
                {
                    var runner = new QuickActionRunner(p, NullLog.Instance);
                    var slow = new QuickActionConfig { Name = "slow", Steps = { new QuickStep { Type = QuickStepTypes.Delay, Mode = "1" } } };
                    var fast = new QuickActionConfig { Name = "fast", Steps = { new QuickStep { Type = QuickStepTypes.Mute, Mode = "mute", Input = "Mic/Aux" } } };
                    var slowTask = runner.RunAsync(slow);
                    await Task.Delay(50);
                    Assert.True(runner.IsRunning(slow), "slow running");
                    Assert.Equal("error.action_busy", (await runner.RunAsync(slow)).ErrorKey, "same action twice");
                    Assert.True((await runner.RunAsync(fast)).Success, "other action runs meanwhile");
                    Assert.True((await slowTask).Success, "slow finished");
                    Assert.True(!runner.IsRunning(slow), "released");
                }
                finally { await conn.DisconnectAsync(); }
            });

            Program.Add("QuickAction: toggle flips the current state", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl, p) = await ConnectedAsync(server);
                try
                {
                    var runner = new QuickActionRunner(p, NullLog.Instance);
                    var a = new QuickActionConfig { Steps = { new QuickStep { Type = QuickStepTypes.Source, Mode = "toggle", Scene = "Overlays", ItemId = 2, Source = "Chat" } } };
                    Assert.True((await runner.RunAsync(a)).Success, "toggle 1");
                    Assert.Equal(true, server.SceneItems["Overlays"].First(i => i.Id == 2).Enabled, "group child shown");
                    Assert.True((await runner.RunAsync(a)).Success, "toggle 2");
                    Assert.Equal(false, server.SceneItems["Overlays"].First(i => i.Id == 2).Enabled, "hidden again");
                }
                finally { await conn.DisconnectAsync(); }
            });

            Program.Add("QuickAction: stops at the first failing step and reports which one", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl, p) = await ConnectedAsync(server);
                try
                {
                    var runner = new QuickActionRunner(p, NullLog.Instance);
                    var a = new QuickActionConfig
                    {
                        Steps =
                        {
                            new QuickStep { Type = QuickStepTypes.Mute, Mode = "mute", Input = "Mic/Aux" },
                            new QuickStep { Type = QuickStepTypes.Scene, Scene = "Deleted scene" },
                            new QuickStep { Type = QuickStepTypes.Mute, Mode = "mute", Input = "Desktop Audio" },
                        },
                    };
                    var r = await runner.RunAsync(a);
                    Assert.Equal(false, r.Success, "failed");
                    Assert.Equal(1, r.FailedStep, "second step");
                    Assert.Equal("error.not_found", r.ErrorKey, "reason");
                    Assert.Equal(false, server.Inputs.First(i => i.Name == "Desktop Audio").Muted, "later steps not run");
                }
                finally { await conn.DisconnectAsync(); }
            });

            Program.Add("QuickAction: OBS answering OK without changing anything is not reported as success", async () =>
            {
                using var server = new MockObsServer { IgnoreMuteSets = true };
                var (conn, ctl, p) = await ConnectedAsync(server);
                try
                {
                    var r = await new QuickActionRunner(p, NullLog.Instance).RunAsync(
                        new QuickActionConfig { Steps = { new QuickStep { Type = QuickStepTypes.Mute, Mode = "mute", Input = "Mic/Aux" } } });
                    Assert.Equal(false, r.Success, "not confirmed");
                    Assert.Equal("error.not_confirmed", r.ErrorKey, "reason");
                }
                finally { await conn.DisconnectAsync(); }
            });

            Program.Add("QuickAction: replay save only succeeds after OBS reports the file", async () =>
            {
                using var server = new MockObsServer { ReplayActive = true };
                var (conn, ctl, p) = await ConnectedAsync(server);
                try
                {
                    await Assert.EventuallyAsync(() => ctl.Snapshot.ReplayBuffer.Active, "replay active");
                    var runner = new QuickActionRunner(p, NullLog.Instance);
                    var a = new QuickActionConfig { Steps = { new QuickStep { Type = QuickStepTypes.SaveReplay, Mode = "run" } } };
                    Assert.True((await runner.RunAsync(a)).Success, "saved");
                    server.ReplayEnabled = false;
                    await ctl.RefreshAsync();
                    var r = await runner.RunAsync(a);
                    Assert.Equal(false, r.Success, "disabled buffer -> error");
                }
                finally { await conn.DisconnectAsync(); }
            });

            Program.Add("QuickAction: not connected -> clear error, nothing sent", async () =>
            {
                using var server = new MockObsServer();
                var conn = new ObsConnectionManager(() => new ObsConnectionSettings { Host = "127.0.0.1", Port = server.Port }, NullLog.Instance);
                var ctl = new ObsController(conn, NullLog.Instance);
                var dir = TempDir();
                var store = new ConfigStore(dir, NullLog.Instance);
                store.Load();
                var service = new ActionsService(store, ctl, NullLog.Instance);
                var r = await service.RunAsync(new QuickActionConfig { Steps = { new QuickStep { Type = QuickStepTypes.Scene, Scene = "BRB" } } });
                Assert.Equal("error.not_connected", r.ErrorKey, "error");
                Assert.True(!server.ReceivedRequestTypes.Contains("SetCurrentProgramScene"), "nothing sent");
            });

            Program.Add("Privacy: enter switches scene, mutes, hides; exit restores exactly what was changed", async () =>
            {
                using var server = new MockObsServer();
                // Desktop Audio already muted before privacy mode -> must stay muted after exit.
                var d = server.Inputs.FindIndex(i => i.Name == "Desktop Audio");
                var desk = server.Inputs[d]; desk.Muted = true; server.Inputs[d] = desk;
                var (conn, ctl, p) = await ConnectedAsync(server);
                try
                {
                    var cfg = new PrivacyConfig
                    {
                        Scene = "BRB",
                        MuteInputs = { new InputRef { Name = "Mic/Aux", Uuid = "in-mic" }, new InputRef { Name = "Desktop Audio", Uuid = "in-desk" } },
                        HideItems = { new ItemRef { Scene = "Starting", SceneUuid = "uuid-start", ItemId = 1, Source = "Camera" },
                                      new ItemRef { Scene = "Starting", SceneUuid = "uuid-start", ItemId = 3, Source = "Camera" } },
                    };
                    var privacy = new PrivacyService(p, () => cfg, NullLog.Instance);
                    var enter = await privacy.EnterAsync();
                    Assert.True(enter.Success, "enter: " + enter.FirstErrorKey);
                    Assert.True(privacy.Active, "active");
                    Assert.Equal("BRB", server.CurrentScene, "scene");
                    Assert.Equal(true, server.Inputs.First(i => i.Name == "Mic/Aux").Muted, "mic muted");
                    Assert.Equal(false, server.SceneItems["Starting"].First(i => i.Id == 1).Enabled, "camera hidden");

                    var exit = await privacy.ExitAsync();
                    Assert.True(exit.Success, "exit: " + exit.FirstErrorKey);
                    Assert.True(!privacy.Active, "inactive");
                    Assert.Equal("Starting", server.CurrentScene, "previous scene back");
                    Assert.Equal(false, server.Inputs.First(i => i.Name == "Mic/Aux").Muted, "mic unmuted");
                    Assert.Equal(true, server.Inputs.First(i => i.Name == "Desktop Audio").Muted, "was muted before -> stays muted");
                    Assert.Equal(true, server.SceneItems["Starting"].First(i => i.Id == 1).Enabled, "camera visible again");
                    Assert.Equal(false, server.SceneItems["Starting"].First(i => i.Id == 3).Enabled, "was hidden before -> stays hidden");
                }
                finally { await conn.DisconnectAsync(); }
            });

            Program.Add("Privacy: exit does not switch back if the user changed the scene meanwhile", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl, p) = await ConnectedAsync(server);
                try
                {
                    var cfg = new PrivacyConfig { Scene = "BRB" };
                    var privacy = new PrivacyService(p, () => cfg, NullLog.Instance);
                    Assert.True((await privacy.EnterAsync()).Success, "enter");
                    await ctl.SwitchSceneAsync(ctl.Snapshot.Scenes.First(s => s.Name == "Gameplay"));
                    await Assert.EventuallyAsync(() => ctl.Snapshot.CurrentProgramScene == "Gameplay", "user switched");
                    Assert.True((await privacy.ExitAsync()).Success, "exit");
                    Assert.Equal("Gameplay", server.CurrentScene, "user's choice kept");
                }
                finally { await conn.DisconnectAsync(); }
            });

            Program.Add("Privacy: missing scene is reported, other parts still applied", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl, p) = await ConnectedAsync(server);
                try
                {
                    var cfg = new PrivacyConfig { Scene = "Does not exist", MuteInputs = { new InputRef { Name = "Mic/Aux" } } };
                    var privacy = new PrivacyService(p, () => cfg, NullLog.Instance);
                    var r = await privacy.EnterAsync();
                    Assert.Equal(false, r.Success, "partial");
                    Assert.Equal("error.privacy_scene_missing", r.FirstErrorKey, "reason");
                    Assert.True(privacy.Active, "mute applied -> active so it can be undone");
                    Assert.Equal("Starting", server.CurrentScene, "scene unchanged");
                    Assert.Equal(true, server.Inputs.First(i => i.Name == "Mic/Aux").Muted, "muted");
                }
                finally { await conn.DisconnectAsync(); }
            });

            Program.Add("Privacy: without configuration nothing happens", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl, p) = await ConnectedAsync(server);
                try
                {
                    var privacy = new PrivacyService(p, () => new PrivacyConfig(), NullLog.Instance);
                    Assert.True(!privacy.IsConfigured, "not configured");
                    var r = await privacy.EnterAsync();
                    Assert.Equal(0, r.Done, "nothing done");
                    Assert.True(!privacy.Active, "not active");
                }
                finally { await conn.DisconnectAsync(); }
            });

            Program.Add("Program scene filter: sources of the current scene incl. groups, global audio, follows scene switches", async () =>
            {
                using var server = new MockObsServer();
                // a scene used as a source inside "Gameplay"
                server.SceneItems["Gameplay"].Add((7, "Starting", true, false));
                var (conn, ctl, p) = await ConnectedAsync(server);
                try
                {
                    await Assert.EventuallyAsync(() => ctl.Snapshot.ProgramSceneSources != null, "loaded");
                    var snap = ctl.Snapshot;
                    Assert.True(snap.ProgramSceneSources!.Contains("Camera") && snap.ProgramSceneSources.Contains("Chat"), "items + group children");
                    Assert.True(!snap.ProgramSceneSources.Contains("Game Capture"), "other scene excluded");
                    Assert.True(snap.GlobalAudioInputs.Contains("Desktop Audio") && snap.IsInProgramScene("Mic/Aux"), "global audio devices");
                    await ctl.SwitchSceneAsync(snap.Scenes.First(s => s.Name == "Gameplay"));
                    await Assert.EventuallyAsync(() => ctl.Snapshot.ProgramSceneSources?.Contains("Game Capture") == true, "follows switch");
                    Assert.True(ctl.Snapshot.ProgramSceneSources!.Contains("Alerts"), "nested scene contents included");
                }
                finally { await conn.DisconnectAsync(); }
            });

            Program.Add("Studio mode: state, preview selection and transition", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl, p) = await ConnectedAsync(server);
                try
                {
                    await Assert.EventuallyAsync(() => ctl.Snapshot.StudioMode == false, "studio off known");
                    var r = await ctl.SetPreviewSceneAsync(ctl.Snapshot.Scenes.First(s => s.Name == "BRB"));
                    Assert.Equal("error.studio_mode_off", r.ErrorKey, "preview needs studio mode");

                    Assert.True((await ctl.SetStudioModeAsync(true)).Success, "enable");
                    await Assert.EventuallyAsync(() => ctl.Snapshot.StudioMode == true && ctl.Snapshot.PreviewScene == "Gameplay", "studio on + preview");
                    Assert.True((await ctl.SetPreviewSceneAsync(ctl.Snapshot.Scenes.First(s => s.Name == "BRB"))).Success, "preview");
                    await Assert.EventuallyAsync(() => ctl.Snapshot.PreviewScene == "BRB", "preview event");
                    Assert.Equal("Starting", server.CurrentScene, "program untouched by preview");
                    Assert.True((await ctl.TriggerTransitionAsync()).Success, "transition");
                    await Assert.EventuallyAsync(() => ctl.Snapshot.CurrentProgramScene == "BRB", "program = old preview");
                    Assert.True((await ctl.SetStudioModeAsync(false)).Success, "disable");
                    await Assert.EventuallyAsync(() => ctl.Snapshot.StudioMode == false && ctl.Snapshot.PreviewScene == null, "off");
                }
                finally { await conn.DisconnectAsync(); }
            });
        }
    }
}

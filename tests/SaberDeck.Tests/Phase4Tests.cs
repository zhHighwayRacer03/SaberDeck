using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using SaberDeck.Core.Actions;
using SaberDeck.Core.Automation;
using SaberDeck.Core.Config;
using SaberDeck.Core.Logging;
using SaberDeck.Core.Obs;

namespace SaberDeck.Tests
{
    /// <summary>Phase 4 (slim automations) against the simulated server.</summary>
    internal static class Phase4Tests
    {
        private static string TempDir()
        {
            var dir = Path.Combine(Path.GetTempPath(), "saberdeck-p4-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static async Task<(ObsConnectionManager, ObsController, ConfigStore, AutomationEngine)> SetupAsync(MockObsServer server)
        {
            var conn = new ObsConnectionManager(() => new ObsConnectionSettings { Host = "127.0.0.1", Port = server.Port }, NullLog.Instance);
            var ctl = new ObsController(conn, NullLog.Instance);
            var store = new ConfigStore(TempDir(), NullLog.Instance);
            store.Load();
            var actions = new ActionsService(store, ctl, NullLog.Instance);
            var engine = new AutomationEngine(store, actions, NullLog.Instance);
            conn.Connect();
            await Assert.EventuallyAsync(() => ctl.Snapshot.HasData && ctl.Snapshot.AudioLoaded, "connected");
            return (conn, ctl, store, engine);
        }

        private static QuickActionConfig AddAction(ConfigStore store, string name, QuickStep step)
        {
            var a = new QuickActionConfig { Name = name, Steps = { step } };
            store.Current.QuickActions.Add(a);
            return a;
        }

        public static void Register()
        {
            Program.Add("Automation: off by default - nothing runs", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl, store, engine) = await SetupAsync(server);
                try
                {
                    Assert.Equal(false, store.Current.Automation.Enabled, "default off");
                    var a = AddAction(store, "BRB", new QuickStep { Type = QuickStepTypes.Scene, Scene = "BRB" });
                    store.Current.Automation.Rules.Add(new AutomationRule { Trigger = AutomationTriggers.Pause, ActionId = a.Id });
                    engine.Fire(AutomationTriggers.Pause);
                    await Task.Delay(300);
                    Assert.Equal("Starting", server.CurrentScene, "not switched");
                    Assert.Equal(0, engine.Log.Count, "nothing logged");
                }
                finally { await conn.DisconnectAsync(); }
            });

            Program.Add("Automation: matching rule runs its action, other triggers do not", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl, store, engine) = await SetupAsync(server);
                try
                {
                    store.Current.Automation.Enabled = true;
                    var a = AddAction(store, "BRB", new QuickStep { Type = QuickStepTypes.Scene, Scene = "BRB" });
                    store.Current.Automation.Rules.Add(new AutomationRule { Trigger = AutomationTriggers.Pause, ActionId = a.Id });
                    engine.Fire(AutomationTriggers.Resume);
                    await Task.Delay(200);
                    Assert.Equal("Starting", server.CurrentScene, "other trigger ignored");
                    engine.Fire(AutomationTriggers.Pause);
                    await Assert.EventuallyAsync(() => engine.Log.Count == 1, "logged");
                    Assert.Equal("BRB", server.CurrentScene, "switched");
                    Assert.True(engine.Log[0].Success, "success");
                }
                finally { await conn.DisconnectAsync(); }
            });

            Program.Add("Automation: test mode never sends anything to OBS", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl, store, engine) = await SetupAsync(server);
                try
                {
                    store.Current.Automation.Enabled = true;
                    store.Current.Automation.TestMode = true;
                    var a = AddAction(store, "BRB", new QuickStep { Type = QuickStepTypes.Scene, Scene = "BRB" });
                    store.Current.Automation.Rules.Add(new AutomationRule { Trigger = AutomationTriggers.SongStart, ActionId = a.Id });
                    engine.Fire(AutomationTriggers.SongStart);
                    await Assert.EventuallyAsync(() => engine.Log.Count == 1, "logged");
                    Assert.Equal("automation.result_test", engine.Log[0].ResultKey, "test entry");
                    Assert.True(!server.ReceivedRequestTypes.Contains("SetCurrentProgramScene"), "nothing sent");
                }
                finally { await conn.DisconnectAsync(); }
            });

            Program.Add("Automation: stream/recording rules only run when confirmed at setup", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl, store, engine) = await SetupAsync(server);
                try
                {
                    store.Current.Automation.Enabled = true;
                    var rec = AddAction(store, "Rec", new QuickStep { Type = QuickStepTypes.Record, Mode = "start" });
                    store.Current.Automation.Rules.Add(new AutomationRule { Trigger = AutomationTriggers.SongStart, ActionId = rec.Id });
                    engine.Fire(AutomationTriggers.SongStart);
                    await Assert.EventuallyAsync(() => engine.Log.Count == 1, "logged");
                    Assert.Equal("automation.result_not_confirmed", engine.Log[0].ResultKey, "blocked");
                    Assert.True(!server.RecordActive, "not recording");
                    store.Current.Automation.Rules[0].OutputConfirmed = true;
                    engine.Fire(AutomationTriggers.SongStart);
                    await Assert.EventuallyAsync(() => server.RecordActive, "recording after confirmation");
                }
                finally { await conn.DisconnectAsync(); }
            });

            Program.Add("Automation: disconnected -> skipped and logged, never queued for later", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl, store, engine) = await SetupAsync(server);
                store.Current.Automation.Enabled = true;
                var a = AddAction(store, "BRB", new QuickStep { Type = QuickStepTypes.Scene, Scene = "BRB" });
                store.Current.Automation.Rules.Add(new AutomationRule { Trigger = AutomationTriggers.Pause, ActionId = a.Id });
                await conn.DisconnectAsync();
                await Assert.EventuallyAsync(() => ctl.Snapshot.IsStale || !ctl.Snapshot.HasData, "stale");
                engine.Fire(AutomationTriggers.Pause);
                await Assert.EventuallyAsync(() => engine.Log.Count == 1, "logged");
                Assert.Equal("error.not_connected", engine.Log[0].ResultKey, "skipped");
                conn.Connect();
                await Assert.EventuallyAsync(() => ctl.Snapshot.HasData && !ctl.Snapshot.IsStale, "reconnected");
                await Task.Delay(300);
                Assert.Equal("Starting", server.CurrentScene, "not replayed after reconnect");
                await conn.DisconnectAsync();
            });

            Program.Add("Automation: deleted action is reported, mod switched off blocks everything", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl, store, engine) = await SetupAsync(server);
                try
                {
                    store.Current.Automation.Enabled = true;
                    store.Current.Automation.Rules.Add(new AutomationRule { Trigger = AutomationTriggers.Failed, ActionId = "gone" });
                    engine.Fire(AutomationTriggers.Failed);
                    await Assert.EventuallyAsync(() => engine.Log.Count == 1, "logged");
                    Assert.Equal("automation.result_missing_action", engine.Log[0].ResultKey, "missing");
                    store.Current.Enabled = false;
                    engine.Fire(AutomationTriggers.Failed);
                    await Task.Delay(200);
                    Assert.Equal(1, engine.Log.Count, "mod off -> nothing");
                }
                finally { await conn.DisconnectAsync(); }
            });

            Program.Add("Config v4: automation section created, off by default; bad rules removed", () =>
            {
                var dir = TempDir();
                File.WriteAllText(Path.Combine(dir, ConfigStore.FileName),
                    "{\"configVersion\":4,\"automation\":{\"enabled\":true,\"rules\":[{\"trigger\":\"nope\",\"actionId\":\"a\"},{\"trigger\":\"pause\",\"actionId\":\"a\"}]}}");
                var cfg = new ConfigStore(dir, NullLog.Instance).Load();
                Assert.Equal(1, cfg.Automation.Rules.Count, "unknown trigger removed");
                var fresh = new ConfigStore(TempDir(), NullLog.Instance).Load();
                Assert.Equal(false, fresh.Automation.Enabled, "off by default");
                Assert.Equal(false, fresh.Automation.TestMode, "test mode off");
            });
        }
    }
}

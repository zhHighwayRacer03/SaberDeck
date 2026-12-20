using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using SaberDeck.Core.Config;
using SaberDeck.Core.Logging;

namespace SaberDeck.Tests
{
    /// <summary>Phase 5: OBS profiles with one password each, HUD settings.</summary>
    internal static class Phase5Tests
    {
        private static string TempDir()
        {
            var dir = Path.Combine(Path.GetTempPath(), "saberdeck-p5-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static void Register()
        {
            Program.Add("Profiles: existing connection becomes the default profile (v4 -> v5)", () =>
            {
                var dir = TempDir();
                File.WriteAllText(Path.Combine(dir, ConfigStore.FileName),
                    "{\"configVersion\":4,\"obs\":{\"host\":\"192.168.1.41\",\"port\":4456,\"useAuthentication\":true}}");
                var cfg = new ConfigStore(dir, NullLog.Instance).Load();
                Assert.Equal(SaberDeckConfig.CurrentVersion, cfg.ConfigVersion, "version");
                Assert.Equal(1, cfg.Obs.Profiles.Count, "one profile");
                Assert.Equal(SecretStore.DefaultProfileId, cfg.Obs.ActiveProfile, "active = default");
                Assert.Equal("192.168.1.41", cfg.Obs.Profiles[0].Host, "host kept");
                Assert.Equal(4456, cfg.Obs.Port, "port kept");
                Assert.Equal(false, cfg.Hud.Enabled, "HUD off by default");
            });

            Program.Add("Profiles: switching swaps host/port/auth, edits stay in their profile", () =>
            {
                var dir = TempDir();
                var store = new ConfigStore(dir, NullLog.Instance);
                var cfg = store.Load();
                cfg.Obs.Host = "127.0.0.1";
                var laptop = new SaberDeckConfig.ObsProfile { Name = "Laptop", Host = "192.168.1.41", Port = 4455, UseAuthentication = true };
                cfg.Obs.Profiles.Add(laptop);
                Assert.True(ConfigStore.ActivateProfile(cfg, laptop.Id), "activate laptop");
                Assert.Equal("192.168.1.41", cfg.Obs.Host, "laptop host");
                cfg.Obs.Port = 4460; // user edits the laptop port
                store.Save();
                Assert.True(ConfigStore.ActivateProfile(cfg, SecretStore.DefaultProfileId), "back to default");
                Assert.Equal("127.0.0.1", cfg.Obs.Host, "default host");
                Assert.Equal(4455, cfg.Obs.Port, "default port untouched");
                var again = new ConfigStore(dir, NullLog.Instance).Load();
                Assert.Equal(4460, again.Obs.Profiles.First(p => p.Name == "Laptop").Port, "laptop edit saved");
            });

            Program.Add("Profiles: broken active id / empty list are repaired", () =>
            {
                var dir = TempDir();
                File.WriteAllText(Path.Combine(dir, ConfigStore.FileName),
                    "{\"configVersion\":5,\"obs\":{\"activeProfile\":\"missing\",\"profiles\":[{\"id\":\"a\",\"name\":\"\",\"host\":\"\",\"port\":99999}]}}");
                var cfg = new ConfigStore(dir, NullLog.Instance).Load();
                Assert.Equal("a", cfg.Obs.ActiveProfile, "falls back to first");
                Assert.Equal("OBS", cfg.Obs.Profiles[0].Name, "name");
                Assert.Equal(4455, cfg.Obs.Port, "invalid port reset");
                Assert.Equal("127.0.0.1", cfg.Obs.Host, "empty host reset");
            });

            Program.Add("Secrets: one password per profile; old single password is migrated to the default profile", () =>
            {
                var dir = TempDir();
                var protector = new FakeProtector();
                File.WriteAllText(Path.Combine(dir, SecretStore.FileName),
                    "{\"obsPassword\":\"dpapi:" + protector.Protect("old-secret") + "\"}");
                var secrets = new SecretStore(dir, protector, NullLog.Instance);
                secrets.Load();
                Assert.Equal("old-secret", secrets.GetObsPassword(), "migrated");
                secrets.SetActiveProfile("laptop");
                Assert.True(!secrets.HasObsPassword, "laptop has none yet");
                secrets.SetObsPassword("laptop-secret");
                var reloaded = new SecretStore(dir, protector, NullLog.Instance);
                reloaded.Load();
                Assert.Equal("old-secret", reloaded.GetObsPassword(), "default");
                reloaded.SetActiveProfile("laptop");
                Assert.Equal("laptop-secret", reloaded.GetObsPassword(), "laptop");
                var text = File.ReadAllText(Path.Combine(dir, SecretStore.FileName));
                Assert.True(!text.Contains("old-secret") && !text.Contains("laptop-secret"), "no plain text on disk");
                Assert.True(JObject.Parse(text)["obsPassword"] == null, "legacy field removed");
                reloaded.RemoveProfile("laptop");
                Assert.True(!reloaded.HasObsPassword, "deleted with profile");
            });

            Program.Add("Display: headset-only by default, everything shown; invalid visibility reset", () =>
            {
                var cfg = new ConfigStore(TempDir(), NullLog.Instance).Load();
                Assert.Equal(Visibility.HeadsetOnly, cfg.Hud.Content.Visibility, "HUD headset only");
                Assert.Equal(Visibility.HeadsetOnly, cfg.PauseMenu.Content.Visibility, "panel headset only");
                Assert.True(cfg.Hud.Content.ShowRecord && cfg.PauseMenu.Content.ShowFavorites, "content on");
                Assert.Equal(ShowWhen.PauseOnly, cfg.PauseMenu.Content.When, "panel only in pause by default");
                Assert.Equal(ShowWhen.Always, cfg.Hud.Content.When, "HUD whole song by default");
                var dir = TempDir();
                File.WriteAllText(Path.Combine(dir, ConfigStore.FileName),
                    "{\"configVersion\":5,\"hud\":{\"content\":{\"visibility\":\"everyone\",\"showRecord\":false}}}");
                var c2 = new ConfigStore(dir, NullLog.Instance).Load();
                Assert.Equal(Visibility.HeadsetOnly, c2.Hud.Content.Visibility, "unknown -> headset only");
                Assert.Equal(false, c2.Hud.Content.ShowRecord, "kept");
            });

            Program.Add("Statistics: HUD and dashboard request polling independently", async () =>
            {
                using var server = new MockObsServer();
                var conn = new SaberDeck.Core.Obs.ObsConnectionManager(() => new SaberDeck.Core.Obs.ObsConnectionSettings { Host = "127.0.0.1", Port = server.Port }, NullLog.Instance);
                var ctl = new SaberDeck.Core.Obs.ObsController(conn, NullLog.Instance);
                conn.Connect();
                try
                {
                    await Assert.EventuallyAsync(() => ctl.Snapshot.HasData, "connected");
                    ctl.SetStatisticsWanted("hud", true);
                    ctl.SetStatisticsWanted(false); // dashboard closes
                    await Assert.EventuallyAsync(() => ctl.Snapshot.Stats != null, "still polled for the HUD");
                    ctl.SetStatisticsWanted("hud", false);
                    var before = server.ReceivedRequestTypes.Count(t => t == "GetStats");
                    await System.Threading.Tasks.Task.Delay(2600);
                    var after = server.ReceivedRequestTypes.Count(t => t == "GetStats");
                    Assert.True(after - before <= 1, "polling stopped (" + (after - before) + " more requests)");
                }
                finally { await conn.DisconnectAsync(); }
            });

            Program.Add("Config: HUD position is validated like the pause panel", () =>
            {
                var dir = TempDir();
                File.WriteAllText(Path.Combine(dir, ConfigStore.FileName),
                    "{\"configVersion\":5,\"hud\":{\"enabled\":true,\"position\":[0,1],\"rotation\":[0,0,0,1]}}");
                var cfg = new ConfigStore(dir, NullLog.Instance).Load();
                Assert.Equal(true, cfg.Hud.Enabled, "kept");
                Assert.True(cfg.Hud.Position == null && cfg.Hud.Rotation == null, "invalid pose reset");
            });
        }
    }
}

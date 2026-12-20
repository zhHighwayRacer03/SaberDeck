using System;
using System.IO;
using System.Linq;
using System.Text;
using SaberDeck.Core.Config;
using SaberDeck.Core.Logging;

namespace SaberDeck.Tests
{
    /// <summary>Reversible fake used instead of Windows DPAPI in tests.</summary>
    internal sealed class FakeProtector : ISecretProtector
    {
        public bool FailUnprotect;
        public string Scheme => "dpapi";
        public string Protect(string plaintext) => Convert.ToBase64String(Encoding.UTF8.GetBytes(new string(plaintext.Reverse().ToArray())));
        public string? Unprotect(string data) => FailUnprotect ? null : new string(Encoding.UTF8.GetString(Convert.FromBase64String(data)).Reverse().ToArray());
    }

    internal sealed class RecordingLog : ILog
    {
        public readonly System.Collections.Generic.List<string> Errors = new System.Collections.Generic.List<string>();
        public void Debug(string message) { }
        public void Info(string message) { }
        public void Warn(string message) { }
        public void Error(string message, Exception? exception = null) => Errors.Add(message + " " + exception);
    }

    internal static class ConfigAndSecretTests
    {
        private static string TempDir()
        {
            var dir = Path.Combine(Path.GetTempPath(), "saberdeck-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static void Register()
        {
            Program.Add("Config: defaults are created and persisted", () =>
            {
                var dir = TempDir();
                var log = new RecordingLog();
                var store = new ConfigStore(dir, log);
                var cfg = store.Load();
                Assert.True(log.Errors.Count == 0, "errors: " + string.Join(" | ", log.Errors));
                Assert.Equal("127.0.0.1", cfg.Obs.Host, "host");
                Assert.Equal(4455, cfg.Obs.Port, "port");
                Assert.Equal(false, cfg.Obs.AutoConnect, "auto connect off by default");
                Assert.Equal(LanguageModes.FollowGame, cfg.Language.Mode, "language follows game");
                Assert.True(File.Exists(store.FilePath), "file written");
                Assert.True(!File.ReadAllText(store.FilePath).ToLowerInvariant().Contains("password\""), "no password in config");
            });

            Program.Add("Config: settings survive a restart", () =>
            {
                var dir = TempDir();
                var a = new ConfigStore(dir, NullLog.Instance);
                a.Load();
                a.Current.Obs.Host = "192.168.1.50";
                a.Current.Obs.AutoConnect = true;
                a.Current.Language.Mode = LanguageModes.Manual;
                a.Current.Language.Manual = "de";
                a.Save();
                var b = new ConfigStore(dir, NullLog.Instance).Load();
                Assert.Equal("192.168.1.50", b.Obs.Host, "host");
                Assert.Equal(true, b.Obs.AutoConnect, "auto connect");
                Assert.Equal("de", b.Language.Manual, "manual language");
            });

            Program.Add("Config: invalid JSON is backed up and replaced by defaults", () =>
            {
                var dir = TempDir();
                File.WriteAllText(Path.Combine(dir, ConfigStore.FileName), "{ this is not json");
                var store = new ConfigStore(dir, NullLog.Instance);
                var cfg = store.Load();
                Assert.Equal(4455, cfg.Obs.Port, "defaults");
                Assert.True(Directory.GetFiles(dir, "SaberDeck.json.invalid-*").Length == 1, "backup exists");
            });

            Program.Add("Config: invalid values are repaired, unsupported language falls back", () =>
            {
                var dir = TempDir();
                File.WriteAllText(Path.Combine(dir, ConfigStore.FileName),
                    "{\"configVersion\":1,\"obs\":{\"host\":\"ws://x\",\"port\":99999},\"language\":{\"mode\":\"Weird\",\"manual\":\"it\"}}");
                var store = new ConfigStore(dir, NullLog.Instance);
                var cfg = store.Load();
                Assert.Equal("127.0.0.1", cfg.Obs.Host, "host repaired");
                Assert.Equal(4455, cfg.Obs.Port, "port repaired");
                Assert.Equal(LanguageModes.FollowGame, cfg.Language.Mode, "mode repaired");
                Assert.Equal("en", cfg.Language.Manual, "Italian is not a Beat Saber 1.40.8 language");
                Assert.True(store.LoadNotes.Count >= 3, "notes recorded");
            });

            Program.Add("Config: unversioned file is migrated to the current version", () =>
            {
                var dir = TempDir();
                File.WriteAllText(Path.Combine(dir, ConfigStore.FileName), "{\"obs\":{\"host\":\"10.0.0.2\",\"port\":4456}}");
                var cfg = new ConfigStore(dir, NullLog.Instance).Load();
                Assert.Equal(SaberDeckConfig.CurrentVersion, cfg.ConfigVersion, "version");
                Assert.Equal("10.0.0.2", cfg.Obs.Host, "host kept");
                Assert.Equal(4456, cfg.Obs.Port, "port kept");
            });

            Program.Add("Secrets: password stored encrypted, never in plain text", () =>
            {
                var dir = TempDir();
                var s = new SecretStore(dir, new FakeProtector(), NullLog.Instance);
                s.SetObsPassword("hunter2-secret");
                var text = File.ReadAllText(s.FilePath);
                Assert.True(!text.Contains("hunter2-secret"), "plain password must not be on disk");
                Assert.True(text.Contains("\"default\": \"dpapi:"), "scheme prefix (per-profile map)");
                var s2 = new SecretStore(dir, new FakeProtector(), NullLog.Instance);
                s2.Load();
                Assert.Equal("hunter2-secret", s2.GetObsPassword(), "round trip");
            });

            Program.Add("Secrets: desktop plain-text entry is encrypted on load", () =>
            {
                var dir = TempDir();
                File.WriteAllText(Path.Combine(dir, SecretStore.FileName), "{\"obsPasswordPlain\":\"typed-on-desktop\"}");
                var s = new SecretStore(dir, new FakeProtector(), NullLog.Instance);
                s.Load();
                Assert.Equal("typed-on-desktop", s.GetObsPassword(), "loaded");
                Assert.True(!File.ReadAllText(s.FilePath).Contains("typed-on-desktop"), "plain text removed from disk");
            });

            Program.Add("Secrets: undecryptable password is reported, not used", () =>
            {
                var dir = TempDir();
                new SecretStore(dir, new FakeProtector(), NullLog.Instance).SetObsPassword("pw");
                var s = new SecretStore(dir, new FakeProtector { FailUnprotect = true }, NullLog.Instance);
                s.Load();
                Assert.True(s.DecryptionFailed && !s.HasObsPassword, "flagged");
            });

            Program.Add("Secrets: clearing removes the password", () =>
            {
                var dir = TempDir();
                var s = new SecretStore(dir, new FakeProtector(), NullLog.Instance);
                s.SetObsPassword("pw");
                s.SetObsPassword(null);
                var s2 = new SecretStore(dir, new FakeProtector(), NullLog.Instance);
                s2.Load();
                Assert.True(!s2.HasObsPassword, "cleared");
            });
        }
    }
}

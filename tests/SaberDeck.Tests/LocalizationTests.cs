using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using SaberDeck.Core.Localization;
using SaberDeck.Core.Logging;

namespace SaberDeck.Tests
{
    internal static class LocalizationTests
    {
        private static string RepoRoot()
        {
            var dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "Directory.Build.props"))) dir = Path.GetDirectoryName(dir);
            return dir ?? throw new InvalidOperationException("repo root not found");
        }

        private static string LocDir => Path.Combine(RepoRoot(), "src", "SaberDeck", "Resources", "Localization");
        private static string? Table(string code) { var p = Path.Combine(LocDir, code + ".json"); return File.Exists(p) ? File.ReadAllText(p) : null; }

        private static int Placeholders(string s) => Regex.Matches(s, @"\{\d+\}").Cast<Match>().Select(m => m.Value).Distinct().Count();

        public static void Register()
        {
            Program.Add("Localization: exactly the six Beat Saber languages plus the two joke languages", () =>
            {
                Assert.Equal("en,fr,es,de,ja,ko", string.Join(",", SupportedLanguages.Codes), "codes");
                foreach (var code in SupportedLanguages.Codes)
                    Assert.True(File.Exists(Path.Combine(LocDir, code + ".json")), "table for " + code);
                foreach (var code in SupportedLanguages.FunCodes)
                    Assert.True(File.Exists(Path.Combine(LocDir, code + ".json")), "table for " + code);
                Assert.Equal(8, Directory.GetFiles(LocDir, "*.json").Length, "no extra tables");
                Assert.Equal(null, SupportedLanguages.FromPolyglotName("Italian"), "mod-added languages unsupported");
            });

            Program.Add("Localization: every key used in code exists in English", () =>
            {
                var en = new Localizer(Table, NullLog.Instance).KeysFor("en");
                var src = Path.Combine(RepoRoot(), "src", "SaberDeck");
                var used = new HashSet<string>();
                foreach (var file in Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories))
                {
                    var text = File.ReadAllText(file);
                    foreach (Match m in Regex.Matches(text, "\"((?:menu|flow|tab|state|dash|pause|filter|quick|astate|automation|trigger|profiles|hud|display|scenes|settings|error|keyboard|audio|sources|outputs|stats|confirm|actions|privacy|studio)\\.[a-z_]+)\"")) used.Add(m.Groups[1].Value);
                }
                var missing = used.Where(k => !en.Contains(k)).ToList();
                Assert.True(missing.Count == 0, "missing in en.json: " + string.Join(", ", missing));
                Assert.True(used.Count > 40, "sanity: found " + used.Count + " keys");
            });

            Program.Add("Localization: every quick-action step type and mode has a label", () =>
            {
                var en = new Localizer(Table, NullLog.Instance).KeysFor("en");
                foreach (var type in SaberDeck.Core.Config.QuickStepTypes.All)
                {
                    Assert.True(en.Contains("step." + type), "step." + type);
                    if (type == SaberDeck.Core.Config.QuickStepTypes.Delay) continue; // shown as "{0} s"
                    foreach (var mode in SaberDeck.Core.Config.QuickStepTypes.ModesFor(type))
                        Assert.True(en.Contains("mode." + mode), "mode." + mode);
                }
            });

            Program.Add("Localization: every automation trigger has a label", () =>
            {
                var en = new Localizer(Table, NullLog.Instance).KeysFor("en");
                foreach (var t in SaberDeck.Core.Config.AutomationTriggers.All) Assert.True(en.Contains("trigger." + t), "trigger." + t);
            });

            Program.Add("README: six language versions, same version number, language bar links all of them", () =>
            {
                var root = RepoRoot();
                var props = File.ReadAllText(Path.Combine(root, "Directory.Build.props"));
                var version = Regex.Match(props, "<SaberDeckVersion>([^<]+)</SaberDeckVersion>").Groups[1].Value;
                var files = new[] { "README.md", "README.de.md", "README.fr.md", "README.es.md", "README.ja.md", "README.ko.md" };
                foreach (var f in files)
                {
                    var path = Path.Combine(root, f);
                    Assert.True(File.Exists(path), f + " exists");
                    var text = File.ReadAllText(path);
                    Assert.True(text.Contains(version), f + " mentions " + version);
                    var firstLine = text.Split('\n')[0];
                    foreach (var other in files.Where(o => o != f)) Assert.True(firstLine.Contains("(" + other + ")"), f + " links " + other);
                    Assert.True(!text.Contains("🚧"), f + " has no under-construction notice any more");
                    Assert.True(text.Contains("releases/latest"), f + " links the latest release");
                    Assert.True(text.Contains("SaberDeck-" + version + "-bs1.40.0-to-1.40.8.zip"), f + " names the 1.40 release ZIP");
                    Assert.True(text.Contains("SaberDeck-" + version + "-bs1.42.0-to-1.42.3.zip"), f + " names the 1.42 release ZIP");
                    var sections = Regex.Matches(text, "^## ", RegexOptions.Multiline).Count;
                    var english = Regex.Matches(File.ReadAllText(Path.Combine(root, "README.md")), "^## ", RegexOptions.Multiline).Count;
                    Assert.Equal(english, sections, f + " has the same sections as the English README");
                }
            });

            Program.Add("Localization: all six languages and the joke languages are complete and placeholders match", () =>
            {
                var en = JObject.Parse(Table("en")!);
                foreach (var code in SupportedLanguages.AllCodes)
                {
                    var t = JObject.Parse(Table(code)!);
                    foreach (var p in en.Properties().Where(p => !p.Name.StartsWith("_")))
                    {
                        Assert.True(t[p.Name] != null && ((string)t[p.Name]!).Length > 0, code + " missing " + p.Name);
                        Assert.Equal(Placeholders((string)p.Value!), Placeholders((string)t[p.Name]!), code + " placeholders of " + p.Name);
                    }
                }
            });

            Program.Add("Localization: joke languages keep tags, OBS names and are never chosen by following the game", () =>
            {
                var en = JObject.Parse(Table("en")!);
                Assert.Equal("en-uwu,en-pirate", string.Join(",", SupportedLanguages.FunCodes), "joke codes");
                foreach (var code in SupportedLanguages.FunCodes)
                {
                    Assert.True(SupportedLanguages.IsSupported(code), code + " selectable");
                    Assert.True(SupportedLanguages.NativeNames.ContainsKey(code), code + " has a name");
                    Assert.Equal("en", SupportedLanguages.CultureFor(code), code + " uses English numbers");
                    var t = JObject.Parse(Table(code)!);
                    foreach (var p in en.Properties().Where(p => !p.Name.StartsWith("_")))
                    {
                        var a = (string)p.Value!; var b = (string)t[p.Name]!;
                        Assert.Equal(Regex.Matches(a, "<[^>]*>").Count, Regex.Matches(b, "<[^>]*>").Count, code + " tags of " + p.Name);
                        Assert.Equal(Regex.Matches(a, @"\bOBS\b").Count, Regex.Matches(b, @"\bOBS\b").Count, code + " OBS in " + p.Name);
                    }
                }
                foreach (var name in new[] { "English", "French", "Spanish", "German", "Japanese", "Korean", "Polish", "" })
                    Assert.True(!SupportedLanguages.IsFun(SupportedLanguages.FromPolyglotName(name)), "game never maps to a joke language: " + name);
                var loc = new Localizer(Table, NullLog.Instance);
                Assert.True(loc.SetLanguage("en-pirate"), "switch to pirate");
                Assert.Equal("Ship's orders", loc.Get("tab.settings"), "pirate text");
                Assert.Equal("en", loc.Culture.Name, "pirate culture");
            });

            Program.Add("Localization: placeholders consistent in all partial tables", () =>
            {
                var en = JObject.Parse(Table("en")!);
                foreach (var code in SupportedLanguages.AllCodes)
                {
                    var t = JObject.Parse(Table(code)!);
                    foreach (var p in t.Properties().Where(p => !p.Name.StartsWith("_")))
                    {
                        Assert.True(en[p.Name] != null, code + " has unknown key " + p.Name);
                        Assert.Equal(Placeholders((string)en[p.Name]!), Placeholders((string)p.Value!), code + " placeholders of " + p.Name);
                    }
                }
            });

            Program.Add("Localization: fallback to English and visible marker for unknown keys", () =>
            {
                var loc = new Localizer(Table, NullLog.Instance);
                loc.SetLanguage("fr");
                Assert.Equal("Connecté", loc.Get("state.connected"), "fr");
                loc.SetLanguage("ja");
                Assert.Equal("接続済み", loc.Get("state.connected"), "ja");
                loc.SetLanguage("de");
                Assert.Equal("Verbunden", loc.Get("state.connected"), "de");
                Assert.Equal("Neuer Versuch in 5 s", loc.Format("state.reconnecting_in", 5), "format");
                loc.SetLanguage("it");
                Assert.Equal("en", loc.CurrentLanguage, "unsupported -> en");
                Assert.Equal("[does.not_exist]", loc.Get("does.not_exist"), "marker");
            });

            Program.Add("Version: Directory.Build.props, manifest, Plugin, CHANGELOG and README agree", () =>
            {
                var root = RepoRoot();
                var props = File.ReadAllText(Path.Combine(root, "Directory.Build.props"));
                var version = Regex.Match(props, "<SaberDeckVersion>([^<]+)</SaberDeckVersion>").Groups[1].Value;
                var manifest = JObject.Parse(File.ReadAllText(Path.Combine(root, "src", "SaberDeck", "manifest.json")));
                Assert.Equal(version, (string?)manifest["version"], "manifest.json version");
                Assert.Equal("1.40.8", (string?)manifest["gameVersion"], "gameVersion");
                var m142 = JObject.Parse(File.ReadAllText(Path.Combine(root, "src", "SaberDeck", "manifest.bs1.42.json")));
                Assert.Equal(version, (string?)m142["version"], "manifest.bs1.42.json version");
                Assert.Equal("1.42.3", (string?)m142["gameVersion"], "1.42 gameVersion");
                Assert.Equal((string?)manifest["id"], (string?)m142["id"], "same mod id in both manifests");
                Assert.True(File.ReadAllText(Path.Combine(root, "src", "SaberDeck", "Plugin.cs")).Contains("\"" + version + "\""), "Plugin.Version");
                Assert.True(File.ReadAllText(Path.Combine(root, "CHANGELOG.md")).Contains(version), "CHANGELOG");
                Assert.True(File.ReadAllText(Path.Combine(root, "README.md")).Contains(version), "README");
            });
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SaberDeck.Core.Logging;

namespace SaberDeck.Core.Localization
{
    /// <summary>Central translation lookup with stable keys and English fallback.
    /// Tables are flat JSON objects { "key": "text" } per language.</summary>
    public sealed class Localizer
    {
        private readonly Dictionary<string, Dictionary<string, string>> _tables = new Dictionary<string, Dictionary<string, string>>();
        private readonly HashSet<string> _reportedMissing = new HashSet<string>();
        private readonly ILog _log;
        private readonly object _gate = new object();

        public string CurrentLanguage { get; private set; } = SupportedLanguages.Fallback;
        public CultureInfo Culture { get; private set; } = CultureInfo.InvariantCulture;

        public Localizer(Func<string, string?> loadTableJson, ILog log)
        {
            _log = log;
            foreach (var code in SupportedLanguages.AllCodes)
            {
                var json = loadTableJson(code);
                _tables[code] = json == null ? new Dictionary<string, string>() : ParseTable(json, code, log);
            }
        }

        public static Dictionary<string, string> ParseTable(string json, string code, ILog log)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                foreach (var prop in JObject.Parse(json).Properties())
                {
                    if (prop.Name.StartsWith("_", StringComparison.Ordinal)) continue; // metadata / comments
                    if (prop.Value.Type == JTokenType.String) result[prop.Name] = (string)prop.Value!;
                }
            }
            catch (JsonException ex)
            {
                log.Error("Localization table '" + code + "' is invalid JSON.", ex);
            }
            return result;
        }

        public IReadOnlyCollection<string> KeysFor(string code) =>
            _tables.TryGetValue(code, out var t) ? (IReadOnlyCollection<string>)t.Keys : Array.Empty<string>();

        public bool SetLanguage(string? code)
        {
            var resolved = SupportedLanguages.IsSupported(code) ? code! : SupportedLanguages.Fallback;
            if (resolved == CurrentLanguage) return false;
            CurrentLanguage = resolved;
            try { Culture = new CultureInfo(SupportedLanguages.CultureFor(resolved)); } catch (CultureNotFoundException) { Culture = CultureInfo.InvariantCulture; }
            return true;
        }

        /// <summary>Returns the text for <paramref name="key"/> in the current language, else English.
        /// A key missing everywhere is shown as [key] so it is visible instead of silently empty.</summary>
        public string Get(string key)
        {
            if (_tables.TryGetValue(CurrentLanguage, out var table) && table.TryGetValue(key, out var text)) return text;
            if (_tables[SupportedLanguages.Fallback].TryGetValue(key, out var fallback))
            {
                ReportMissing(CurrentLanguage, key);
                return fallback;
            }
            ReportMissing(SupportedLanguages.Fallback, key);
            return "[" + key + "]";
        }

        /// <summary>Text in a given language (e.g. the game language), regardless of the SaberDeck UI language;
        /// falls back to English.</summary>
        public string GetIn(string? code, string key)
        {
            var lang = SupportedLanguages.IsSupported(code) ? code! : SupportedLanguages.Fallback;
            if (_tables.TryGetValue(lang, out var table) && table.TryGetValue(key, out var text)) return text;
            return Get(key);
        }

        public string Format(string key, params object[] args)
        {
            var pattern = Get(key);
            try
            {
                return string.Format(Culture, pattern, args);
            }
            catch (FormatException)
            {
                _log.Warn("Bad placeholder in translation '" + key + "' (" + CurrentLanguage + ").");
                return string.Format(CultureInfo.InvariantCulture, _tables[SupportedLanguages.Fallback].TryGetValue(key, out var en) ? en : pattern, args);
            }
        }

        private void ReportMissing(string code, string key)
        {
            lock (_gate)
            {
                if (_reportedMissing.Add(code + "|" + key))
                    _log.Debug("Missing translation: " + code + " / " + key);
            }
        }
    }
}

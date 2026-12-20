using System;
using System.Collections.Generic;

namespace SaberDeck.Core.Localization
{
    /// <summary>
    /// Exactly the languages Beat Saber 1.40.8 itself offers.
    /// Source: the game's Polyglot asset "LocalizationMain" (supportedLanguages = [0,1,2,3,16,19] of
    /// BGLib.Polyglot.Language = English, French, Spanish, German, Japanese, Korean). See docs/LANGUAGES.md.
    /// Languages added by other mods (e.g. SiraLocalizer) are NOT supported and fall back to English.
    /// </summary>
    public static class SupportedLanguages
    {
        public const string Fallback = "en";

        public static readonly IReadOnlyList<string> Codes = new[] { "en", "fr", "es", "de", "ja", "ko" };

        /// <summary>Native names, as Beat Saber shows them (LANGUAGE_THIS in the game's Localization.csv).</summary>
        public static readonly IReadOnlyDictionary<string, string> NativeNames = new Dictionary<string, string>
        {
            ["en"] = "English",
            ["fr"] = "Français",
            ["es"] = "Español",
            ["de"] = "Deutsch",
            ["ja"] = "日本語",
            ["ko"] = "한국어",
        };

        public static bool IsSupported(string? code) => code != null && ((IList<string>)Codes).Contains(code);

        /// <summary>Maps the name of a BGLib.Polyglot.Language enum value to our code (null if unsupported).</summary>
        public static string? FromPolyglotName(string? languageEnumName)
        {
            switch (languageEnumName)
            {
                case "English": return "en";
                case "French": return "fr";
                case "Spanish": return "es";
                case "German": return "de";
                case "Japanese": return "ja";
                case "Korean": return "ko";
                default: return null;
            }
        }
    }
}

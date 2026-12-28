using System;
using System.Collections.Generic;

namespace SaberDeck.Core.Localization
{
    /// <summary>
    /// Exactly the languages Beat Saber itself offers, plus two joke languages that can only be chosen by hand.
    /// Source: the game's Polyglot asset "LocalizationMain" (supportedLanguages = [0,1,2,3,16,19] of
    /// BGLib.Polyglot.Language = English, French, Spanish, German, Japanese, Korean). See docs/LANGUAGES.md.
    /// Languages added by other mods (e.g. SiraLocalizer) are NOT supported and fall back to English.
    /// </summary>
    public static class SupportedLanguages
    {
        public const string Fallback = "en";

        /// <summary>The game's languages; "follow game" picks one of these.</summary>
        public static readonly IReadOnlyList<string> Codes = new[] { "en", "fr", "es", "de", "ja", "ko" };

        /// <summary>Joke languages (GitHub issue #1, like ChroMapper): only chosen by hand, never by following the
        /// game. Missing texts fall back to English.</summary>
        public static readonly IReadOnlyList<string> FunCodes = new[] { "en-uwu", "en-pirate" };

        /// <summary>Everything that can be chosen in the settings.</summary>
        public static readonly IReadOnlyList<string> AllCodes = new[] { "en", "fr", "es", "de", "ja", "ko", "en-uwu", "en-pirate" };

        public static bool IsFun(string? code) => code != null && ((IList<string>)FunCodes).Contains(code);

        /// <summary>Culture for numbers and dates (joke languages use English).</summary>
        public static string CultureFor(string code) => IsFun(code) ? "en" : code;

        /// <summary>Native names, as Beat Saber shows them (LANGUAGE_THIS in the game's Localization.csv).</summary>
        public static readonly IReadOnlyDictionary<string, string> NativeNames = new Dictionary<string, string>
        {
            ["en"] = "English",
            ["fr"] = "Français",
            ["es"] = "Español",
            ["de"] = "Deutsch",
            ["ja"] = "日本語",
            ["ko"] = "한국어",
            ["en-uwu"] = "UwU English",
            ["en-pirate"] = "Pirate English",
        };

        public static bool IsSupported(string? code) => code != null && ((IList<string>)AllCodes).Contains(code);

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

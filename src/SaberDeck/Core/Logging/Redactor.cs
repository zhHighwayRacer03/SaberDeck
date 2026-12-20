using System;
using System.Text.RegularExpressions;

namespace SaberDeck.Core.Logging
{
    /// <summary>Removes secrets and personal paths from text before it is logged.</summary>
    public static class Redactor
    {
        private static readonly Regex AuthField = new Regex(
            "(\"(authentication|password|obsPassword|obsPasswordPlain|challenge|salt|token)\"\\s*:\\s*)\"[^\"]*\"",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex UserPath = new Regex(
            @"([A-Za-z]:\\Users\\)[^\\/""\s]+", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static string Redact(string? text)
        {
            if (string.IsNullOrEmpty(text)) return text ?? string.Empty;
            var result = AuthField.Replace(text, "$1\"<redacted>\"");
            result = UserPath.Replace(result, "$1<user>");
            return result;
        }

        /// <summary>Redacts a known secret value wherever it appears.</summary>
        public static string RedactValue(string text, string? secret)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(secret)) return text;
            return text.Replace(secret, "<redacted>");
        }
    }
}

using System;
using SaberDeck.Core.Logging;
using SaberDeck.Core.Localization;

namespace SaberDeck.Platform
{
    /// <summary>Reads the language currently selected in Beat Saber (BGLib.Polyglot).
    /// Never uses the Windows or OBS language.</summary>
    internal static class GameLanguage
    {
        /// <summary>Returns (supported code or null, raw Polyglot language name or null).</summary>
        public static (string? Code, string? RawName) Detect(ILog log)
        {
            try
            {
                var model = BGLib.Polyglot.Localization.Instance;
                if (model == null) return (null, null);
                var raw = model.SelectedLanguage.ToString();
                return (SupportedLanguages.FromPolyglotName(raw), raw);
            }
            catch (Exception ex)
            {
                log.Debug("Game language not available yet: " + ex.GetType().Name);
                return (null, null);
            }
        }
    }
}

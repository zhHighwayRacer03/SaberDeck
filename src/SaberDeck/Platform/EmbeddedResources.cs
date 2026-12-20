using System.IO;
using System.Reflection;
using System.Text;

namespace SaberDeck.Platform
{
    internal static class EmbeddedResources
    {
        public static string? ReadText(string logicalName)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(logicalName))
            {
                if (stream == null) return null;
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                    return reader.ReadToEnd();
            }
        }

        public static string? LocalizationTable(string code) => ReadText("SaberDeck.Localization." + code + ".json");
    }
}

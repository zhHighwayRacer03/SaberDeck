namespace SaberDeck.Core.Obs
{
    public static class ChapterNames
    {
        /// <summary>"Song Sub – Artist (Mapper) [Expert+]"; never empty.</summary>
        public static string Format(string? song, string? sub, string? artist, string? mapper, string? difficulty)
        {
            var text = (song ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(sub)) text += " " + sub!.Trim();
            if (!string.IsNullOrWhiteSpace(artist)) text += " – " + artist!.Trim();
            if (!string.IsNullOrWhiteSpace(mapper)) text += " (" + mapper!.Trim() + ")";
            if (!string.IsNullOrWhiteSpace(difficulty)) text += " [" + difficulty + "]";
            return text.Trim().Length == 0 ? "Beat Saber" : text.Trim();
        }
    }
}

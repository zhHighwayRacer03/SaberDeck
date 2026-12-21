using System;
using System.Globalization;

namespace SaberDeck.Core.Obs
{
    public static class ChapterNames
    {
        /// <summary>"Song Sub – Artist (Mapper) [360° · Expert+ · 3:12]"; never empty.</summary>
        public static string Format(string? song, string? sub, string? artist, string? mapper, string? difficulty, string? mode = null, float? lengthSeconds = null)
        {
            var text = (song ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(sub)) text += " " + sub!.Trim();
            if (!string.IsNullOrWhiteSpace(artist)) text += " – " + artist!.Trim();
            if (!string.IsNullOrWhiteSpace(mapper)) text += " (" + mapper!.Trim() + ")";
            var tag = ModeName(mode);
            if (!string.IsNullOrWhiteSpace(difficulty)) tag = tag.Length == 0 ? difficulty!.Trim() : tag + " · " + difficulty!.Trim();
            if (lengthSeconds != null && lengthSeconds > 0) tag = tag.Length == 0 ? Time(lengthSeconds.Value) : tag + " · " + Time(lengthSeconds.Value);
            if (tag.Length > 0) text += " [" + tag + "]";
            return text.Trim().Length == 0 ? "Beat Saber" : text.Trim();
        }

        /// <summary>Chapter at the end of a song: "■ Song (played 1:45 / 3:12)" shows how long it was played.</summary>
        public static string End(string? song, float playedSeconds, float lengthSeconds)
        {
            var name = string.IsNullOrWhiteSpace(song) ? "Beat Saber" : song!.Trim();
            var played = Time(Math.Max(0f, lengthSeconds > 0 ? Math.Min(playedSeconds, lengthSeconds) : playedSeconds));
            return "■ " + name + " (" + played + (lengthSeconds > 0 ? " / " + Time(lengthSeconds) : string.Empty) + ")";
        }

        /// <summary>m:ss (h:mm:ss from one hour).</summary>
        public static string Time(float seconds)
        {
            var t = TimeSpan.FromSeconds(Math.Max(0, Math.Round(seconds)));
            return t.TotalHours >= 1
                ? ((int)t.TotalHours).ToString(CultureInfo.InvariantCulture) + ":" + t.Minutes.ToString("00", CultureInfo.InvariantCulture) + ":" + t.Seconds.ToString("00", CultureInfo.InvariantCulture)
                : ((int)t.TotalMinutes).ToString(CultureInfo.InvariantCulture) + ":" + t.Seconds.ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>Game mode (beatmap characteristic) as shown to people; unknown/custom modes stay as they are.</summary>
        public static string ModeName(string? serializedName)
        {
            switch ((serializedName ?? string.Empty).Trim())
            {
                case "": return string.Empty;
                case "360Degree": return "360°";
                case "90Degree": return "90°";
                case "OneSaber": return "One Saber";
                case "NoArrows": return "No Arrows";
                default: return serializedName!.Trim();
            }
        }
    }
}

using System;
using UnityEngine;

namespace SaberDeck.Platform
{
    /// <summary>Small icons stored as raw 48x48 RGBA (no image decoder needed).</summary>
    internal static class Icons
    {
        private const int Size = 48;
        private static Sprite? _locked;
        private static Sprite? _unlocked;

        public static Sprite? Locked => _locked != null ? _locked : (_locked = Load("lock-closed"));
        public static Sprite? Unlocked => _unlocked != null ? _unlocked : (_unlocked = Load("lock-open"));

        private static Sprite? Load(string name)
        {
            try
            {
                using var stream = typeof(Icons).Assembly.GetManifestResourceStream("SaberDeck.Icons." + name + ".rgba");
                if (stream == null) return null;
                var bytes = new byte[Size * Size * 4];
                var read = 0;
                while (read < bytes.Length)
                {
                    var n = stream.Read(bytes, read, bytes.Length - read);
                    if (n <= 0) return null;
                    read += n;
                }
                var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
                tex.LoadRawTextureData(bytes);
                tex.Apply(false, true);
                return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}

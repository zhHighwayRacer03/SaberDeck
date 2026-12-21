using System;
using SaberDeck.Core.Logging;
using UnityEngine;

namespace SaberDeck.UI
{
    /// <summary>The fixed project links shown in the About window and in Mod Settings. Nothing else is ever opened.</summary>
    internal static class AboutLinks
    {
        public const string Author = "zhHighwayRacer03";
        public const string GitHub = "https://github.com/zhHighwayRacer03/SaberDeck";
        public const string Discord = "https://discord.gg/SN7ZnYY952";
        public const string Twitch = "https://www.twitch.tv/zhhighwayracer03";
        public const string Kofi = "https://ko-fi.com/zhhighwayracer03";
        public const string Linktree = "https://linktr.ee/zhhighwayracer03";

        /// <summary>Opens the link in the browser on the desktop. Returns false if that failed.</summary>
        public static bool Open(string url, ILog log)
        {
            try
            {
                Application.OpenURL(url);
                return true;
            }
            catch (Exception ex)
            {
                log.Error("Could not open the link.", ex);
                return false;
            }
        }
    }
}

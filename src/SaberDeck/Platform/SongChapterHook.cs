using System;
using System.Linq;
using SaberDeck.Core.Config;
using SaberDeck.Core.Logging;
using SaberDeck.Core.Obs;
using Zenject;

namespace SaberDeck.Platform
{
    /// <summary>At every song start: a chapter marker with the song name in the running recording (if switched on and
    /// OBS records in Hybrid MP4/MOV). Only reads the level data; never changes the game.</summary>
    internal sealed class SongChapterHook : IInitializable
    {
        private readonly ObsMonitor _monitor;
        private readonly ConfigStore _config;
        private readonly ILog _log;
        private readonly GameplayCoreSceneSetupData? _setup;

        public SongChapterHook(ObsMonitor monitor, ConfigStore config, ILog log, [InjectOptional] GameplayCoreSceneSetupData? setup)
        {
            _monitor = monitor;
            _config = config;
            _log = log;
            _setup = setup;
        }

        public void Initialize()
        {
            var c = _config.Current;
            if (!c.Enabled || !c.Recording.ChapterPerSong) return;
            var name = ChapterName();
            _ = CreateAsync(name);
        }

        private async System.Threading.Tasks.Task CreateAsync(string name)
        {
            var error = await _monitor.CreateChapterAsync(name).ConfigureAwait(false);
            if (error == null) _log.Info("Chapter marker added.");
            else _log.Debug("No chapter marker: " + error);
        }

        /// <summary>"Song – Artist (Mapper) [Expert+]"; falls back to a neutral name.</summary>
        private string ChapterName()
        {
            try
            {
                var level = _setup?.beatmapLevel;
                if (level == null) return "Beat Saber";
                return ChapterNames.Format(level.songName, level.songSubName, level.songAuthorName,
                    level.allMappers?.FirstOrDefault(), DifficultyName(_setup!.beatmapKey));
            }
            catch (Exception ex)
            {
                _log.Debug("Song name not readable: " + ex.Message);
                return "Beat Saber";
            }
        }

        /// <summary>Difficulty via reflection (its enum lives in an assembly SaberDeck does not reference).</summary>
        private static string? DifficultyName(BeatmapKey key)
        {
            object boxed = key;
            var value = boxed.GetType().GetField("difficulty")?.GetValue(boxed)?.ToString();
            return value == "ExpertPlus" ? "Expert+" : value;
        }
    }
}

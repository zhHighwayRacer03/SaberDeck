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
    internal sealed class SongChapterHook : IInitializable, ITickable, IDisposable
    {
        private readonly AudioTimeSyncController? _audio;
        private bool _started;
        private float _playedSeconds;
        private readonly ObsMonitor _monitor;
        private readonly ConfigStore _config;
        private readonly ILog _log;
        private readonly GameplayCoreSceneSetupData? _setup;

        public SongChapterHook(ObsMonitor monitor, ConfigStore config, ILog log, [InjectOptional] GameplayCoreSceneSetupData? setup,
            [InjectOptional] AudioTimeSyncController? audio)
        {
            _audio = audio;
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
            _started = true;
            _ = CreateAsync(name);
        }

        /// <summary>Remembers how far the song got (read-only; the scene may be gone when the level ends).</summary>
        public void Tick()
        {
            if (!_started || _audio == null) return;
            try { _playedSeconds = Math.Max(_playedSeconds, _audio.songTime - _audio.startSongTime); }
            catch (Exception) { /* audio not ready */ }
        }

        /// <summary>Level ends (finished, failed, quit or restarted): second chapter with played time / song length.</summary>
        public void Dispose()
        {
            if (!_started) return;
            _started = false;
            try
            {
                var level = _setup?.beatmapLevel;
                _ = CreateAsync(ChapterNames.End(level?.songName, _playedSeconds, SongLength()));
            }
            catch (Exception ex) { _log.Debug("End chapter not created: " + ex.Message); }
        }

        private float SongLength()
        {
            var length = _setup?.beatmapLevel?.songDuration ?? 0f;
            if (length <= 0 && _audio != null)
            {
                try { length = _audio.songLength; } catch (Exception) { /* not available */ }
            }
            return length;
        }

        private async System.Threading.Tasks.Task CreateAsync(string name)
        {
            var error = await _monitor.CreateChapterAsync(name).ConfigureAwait(false);
            if (error == null) _log.Info("Chapter marker added.");
            else _log.Debug("No chapter marker: " + error);
        }

        /// <summary>"Song – Artist (Mapper) [360° · Expert+]"; falls back to a neutral name.</summary>
        private string ChapterName()
        {
            try
            {
                var level = _setup?.beatmapLevel;
                if (level == null) return "Beat Saber";
                return ChapterNames.Format(level.songName, level.songSubName, level.songAuthorName,
                    level.allMappers?.FirstOrDefault(), DifficultyName(_setup!.beatmapKey), ModeName(_setup!.beatmapKey), SongLength());
            }
            catch (Exception ex)
            {
                _log.Debug("Song name not readable: " + ex.Message);
                return "Beat Saber";
            }
        }

        /// <summary>Game mode (e.g. "360Degree") via reflection: BeatmapKey.beatmapCharacteristic.serializedName.</summary>
        private static string? ModeName(BeatmapKey key)
        {
            object boxed = key;
            var characteristic = boxed.GetType().GetField("beatmapCharacteristic")?.GetValue(boxed);
            return characteristic?.GetType().GetProperty("serializedName")?.GetValue(characteristic) as string;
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

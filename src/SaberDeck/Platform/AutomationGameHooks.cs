using System;
using SaberDeck.Core.Automation;
using SaberDeck.Core.Config;
using SaberDeck.Core.Logging;
using Zenject;

namespace SaberDeck.Platform
{
    /// <summary>Forwards Beat Saber gameplay events to the automation engine. Only listens; never changes the game.</summary>
    internal sealed class AutomationGameHooks : IInitializable, IDisposable
    {
        private readonly AutomationEngine _engine;
        private readonly PauseController? _pause;
        private readonly ILevelEndActions? _levelEnd;
        private readonly ILog _log;

        public AutomationGameHooks(AutomationEngine engine, ILog log, [InjectOptional] PauseController? pause, [InjectOptional] ILevelEndActions? levelEnd)
        {
            _log = log;
            _engine = engine;
            _pause = pause;
            _levelEnd = levelEnd;
        }

        public void Initialize()
        {
            if (_pause == null || _levelEnd == null)
                _log.Info("Automation hooks: pause events " + (_pause != null ? "available" : "not available") +
                          ", song end events " + (_levelEnd != null ? "available" : "not available") + " in this scene.");
            if (_pause != null)
            {
                _pause.didPauseEvent += OnPause;
                _pause.didResumeEvent += OnResume;
            }
            if (_levelEnd != null)
            {
                _levelEnd.levelFinishedEvent += OnFinished;
                _levelEnd.levelFailedEvent += OnFailed;
            }
            _engine.Fire(AutomationTriggers.SongStart);
        }

        public void Dispose()
        {
            if (_pause != null)
            {
                _pause.didPauseEvent -= OnPause;
                _pause.didResumeEvent -= OnResume;
            }
            if (_levelEnd != null)
            {
                _levelEnd.levelFinishedEvent -= OnFinished;
                _levelEnd.levelFailedEvent -= OnFailed;
            }
            _engine.Fire(AutomationTriggers.LevelExit);
        }

        private void OnPause() => _engine.Fire(AutomationTriggers.Pause);
        private void OnResume() => _engine.Fire(AutomationTriggers.Resume);
        private void OnFinished() => _engine.Fire(AutomationTriggers.Finished);
        private void OnFailed() => _engine.Fire(AutomationTriggers.Failed);
    }
}

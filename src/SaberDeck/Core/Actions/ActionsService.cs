using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using SaberDeck.Core.Config;
using SaberDeck.Core.Logging;
using SaberDeck.Core.Obs;

namespace SaberDeck.Core.Actions
{
    /// <summary>App-wide entry point for quick actions and privacy mode, shared by the main menu screen and the
    /// pause-menu panel so both always show the same state.</summary>
    public sealed class ActionsService
    {
        private readonly ConfigStore _config;
        private readonly ObsController _obs;

        public QuickActionRunner Runner { get; }
        public PrivacyService Privacy { get; }

        /// <summary>Raised (background thread) when a quick action finished.</summary>
        public event Action<QuickActionConfig, QuickActionResult>? ActionFinished;

        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> _itemStates =
            new System.Collections.Concurrent.ConcurrentDictionary<string, bool>();
        private readonly ObsPrimitives _primitives;

        /// <summary>Raised (background thread) when a remembered source visibility changed.</summary>
        public event Action? StatesChanged;

        public ActionsService(ConfigStore config, ObsController obs, ILog log)
        {
            _config = config;
            _obs = obs;
            obs.SceneItemEnableChanged += OnItemEnableChanged;
            var primitives = new ObsPrimitives(obs);
            _primitives = primitives;
            Runner = new QuickActionRunner(primitives, log);
            Privacy = new PrivacyService(primitives, () => _config.Current.Privacy, log);
        }

        public IReadOnlyList<QuickActionConfig> Actions => _config.Current.QuickActions;
        public IEnumerable<QuickActionConfig> Favorites => _config.Current.QuickActions.Where(a => a.Favorite);

        public bool CanRun => _obs.Snapshot.HasData && !_obs.Snapshot.IsStale;

        public async Task<QuickActionResult> RunAsync(QuickActionConfig action)
        {
            if (NeedsObs(action) && !CanRun) return new QuickActionResult(false, 0, action.Steps.Count, -1, "error.not_connected");
            var result = await Runner.RunAsync(action).ConfigureAwait(false);
            ActionFinished?.Invoke(action, result);
            return result;
        }

        public Task<PrivacyResult> TogglePrivacyAsync()
        {
            if (!CanRun) return Task.FromResult(new PrivacyResult(0, 1, "error.not_connected"));
            return Privacy.Active ? Privacy.ExitAsync() : Privacy.EnterAsync();
        }

        public void Save() => _config.Save();

        /// <summary>Success text key: only claims "confirmed by OBS" for steps that went to OBS.</summary>
        public static string DoneKey(QuickActionConfig action)
        {
            var sb = action.Steps.Any(s => s.Type == QuickStepTypes.StreamerBot);
            if (!sb) return "actions.done";
            return NeedsObs(action) ? "actions.done_mixed" : "actions.done_sb";
        }

        /// <summary>Actions made only of Streamer.bot steps and pauses also run while OBS is not connected.</summary>
        public static bool NeedsObs(QuickActionConfig action) =>
            action.Steps.Count == 0 || action.Steps.Any(s => s.Type != QuickStepTypes.StreamerBot && s.Type != QuickStepTypes.Delay);

        public static bool NeedsConfirmation(QuickActionConfig action) => action.Steps.Any(QuickStepTypes.NeedsConfirmation);

        private static string ItemKey(string? scene, int id) => (scene ?? string.Empty) + "\u0001" + id;

        private void OnItemEnableChanged(string? scene, string? uuid, int id, bool enabled)
        {
            var key = ItemKey(scene, id);
            if (!_itemStates.ContainsKey(key)) return;
            _itemStates[key] = enabled;
            StatesChanged?.Invoke();
        }

        /// <summary>Visibility of a source step's item, if known.</summary>
        public bool? ItemEnabled(QuickStep step)
        {
            if (step.ItemId == null) return null;
            return _itemStates.TryGetValue(ItemKey(step.Scene, step.ItemId.Value), out var v) ? v : (bool?)null;
        }

        /// <summary>Reads the current visibility of every source used by a quick action (for the state shown on buttons).</summary>
        public async Task RefreshItemStatesAsync()
        {
            if (!CanRun) return;
            var steps = _config.Current.QuickActions.SelectMany(a => a.Steps).Where(s => s.Type == QuickStepTypes.Source && s.Scene != null).ToList();
            foreach (var step in steps)
            {
                try
                {
                    var id = await _primitives.ResolveItemIdAsync(step.Scene!, step.SceneUuid, step.ItemId, step.Source).ConfigureAwait(false);
                    var enabled = await _primitives.GetItemEnabledAsync(step.Scene!, step.SceneUuid, id).ConfigureAwait(false);
                    _itemStates[ItemKey(step.Scene, id)] = enabled;
                    if (step.ItemId != id) _itemStates[ItemKey(step.Scene, step.ItemId ?? id)] = enabled;
                }
                catch (Exception)
                {
                    // unknown state is simply not shown
                }
            }
            StatesChanged?.Invoke();
        }
    }
}

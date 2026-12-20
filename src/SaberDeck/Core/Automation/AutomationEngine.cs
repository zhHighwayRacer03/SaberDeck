using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using SaberDeck.Core.Actions;
using SaberDeck.Core.Config;
using SaberDeck.Core.Logging;

namespace SaberDeck.Core.Automation
{
    public sealed class AutomationLogEntry
    {
        public DateTime TimeUtc { get; }
        public string Trigger { get; }
        public string ActionName { get; }
        /// <summary>Localization key of the outcome (automation.result_*) or an error key.</summary>
        public string ResultKey { get; }
        public bool Success { get; }

        public AutomationLogEntry(DateTime timeUtc, string trigger, string actionName, string resultKey, bool success)
        {
            TimeUtc = timeUtc;
            Trigger = trigger;
            ActionName = actionName;
            ResultKey = resultKey;
            Success = success;
        }
    }

    /// <summary>
    /// Runs the quick action of every enabled rule whose trigger fired. Off by default; nothing is queued or retried:
    /// if OBS is not connected the rule is skipped and logged. Rules that start/stop the stream or a recording only run
    /// if the user confirmed exactly that when setting the rule up.
    /// </summary>
    public sealed class AutomationEngine
    {
        public const int MaxLog = 20;

        private readonly ConfigStore _config;
        private readonly ActionsService _actions;
        private readonly ILog _log;
        private readonly object _gate = new object();
        private readonly List<AutomationLogEntry> _entries = new List<AutomationLogEntry>();

        public event Action? LogChanged;

        public AutomationEngine(ConfigStore config, ActionsService actions, ILog log)
        {
            _config = config;
            _actions = actions;
            _log = log;
        }

        public IReadOnlyList<AutomationLogEntry> Log
        {
            get { lock (_gate) return _entries.ToList(); }
        }

        public static bool RuleNeedsConfirmation(AutomationRule rule, QuickActionConfig? action) =>
            action != null && ActionsService.NeedsConfirmation(action) && !rule.OutputConfirmed;

        /// <summary>Called by the game hooks (main thread). Returns immediately; actions run in the background.</summary>
        public void Fire(string trigger)
        {
            var cfg = _config.Current;
            if (!cfg.Enabled || !cfg.Automation.Enabled) return;
            var rules = cfg.Automation.Rules.Where(r => r.Enabled && r.Trigger == trigger).ToList();
            if (rules.Count == 0) return;
            _ = RunRulesAsync(trigger, rules, cfg.Automation.TestMode);
        }

        private async Task RunRulesAsync(string trigger, List<AutomationRule> rules, bool testMode)
        {
            foreach (var rule in rules)
            {
                var action = _config.Current.QuickActions.FirstOrDefault(a => a.Id == rule.ActionId);
                if (action == null)
                {
                    Add(trigger, "?", "automation.result_missing_action", false);
                    continue;
                }
                if (RuleNeedsConfirmation(rule, action))
                {
                    Add(trigger, action.Name, "automation.result_not_confirmed", false);
                    continue;
                }
                if (testMode)
                {
                    Add(trigger, action.Name, "automation.result_test", true);
                    continue;
                }
                if (ActionsService.NeedsObs(action) && !_actions.CanRun)
                {
                    Add(trigger, action.Name, "error.not_connected", false); // skipped, never queued for later
                    continue;
                }
                try
                {
                    var result = await _actions.RunAsync(action).ConfigureAwait(false);
                    Add(trigger, action.Name, result.Success ? "automation.result_ok" : result.ErrorKey ?? "error.request_failed", result.Success);
                }
                catch (Exception ex)
                {
                    _log.Error("Automation rule failed.", ex);
                    Add(trigger, action.Name, "error.request_failed", false);
                }
            }
        }

        private void Add(string trigger, string actionName, string resultKey, bool success)
        {
            lock (_gate)
            {
                _entries.Insert(0, new AutomationLogEntry(DateTime.UtcNow, trigger, actionName, resultKey, success));
                if (_entries.Count > MaxLog) _entries.RemoveRange(MaxLog, _entries.Count - MaxLog);
            }
            _log.Info("Automation " + trigger + " -> '" + actionName + "': " + resultKey);
            try { LogChanged?.Invoke(); } catch (Exception ex) { _log.Error("Automation LogChanged handler threw.", ex); }
        }

        public void ClearLog()
        {
            lock (_gate) _entries.Clear();
            LogChanged?.Invoke();
        }
    }
}

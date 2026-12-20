using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Components;
using HMUI;
using SaberDeck.Core.Actions;
using SaberDeck.Core.Automation;
using SaberDeck.Core.Config;
using UnityEngine;
using Zenject;

namespace SaberDeck.UI
{
    /// <summary>Phase 4 (slim): automations "Beat Saber event → quick action". Off by default, with test mode.</summary>
    internal sealed partial class SaberDeckViewController
    {
        private AutomationEngine _automation = null!;

        [Inject]
        public void ConstructAutomation(AutomationEngine automation)
        {
            _automation = automation;
        }

        [UIObject("tabAutomation")] private GameObject? _tabAutomation = null;
        [UIComponent("ruleList")] private CustomListTableData? _ruleList = null;
        [UIObject("btnAutoEnabled")] private GameObject? _btnAutoEnabled = null;
        [UIObject("btnAutoTest")] private GameObject? _btnAutoTest = null;
        [UIObject("btnAddRule")] private GameObject? _btnAddRule = null;
        [UIObject("btnRuleToggle")] private GameObject? _btnRuleToggle = null;
        [UIObject("btnRuleRemove")] private GameObject? _btnRuleRemove = null;

        private int _autoTriggerIndex;
        private int _autoActionIndex;
        private int _selectedRule = -1;
        private string _shownRulesSignature = string.Empty;
        private string _autoMessage = string.Empty;

        private AutomationConfig AutoCfg => _config.Current.Automation;

        private void OnActivateAutomation() => _automation.LogChanged += OnBackgroundChange;
        private void OnDeactivateAutomation() => _automation.LogChanged -= OnBackgroundChange;

        [UIValue("TabAutomation")] private string TabAutomation => _loc.Get("tab.automation");

        private string TriggerLabel(string trigger) => _loc.Get("trigger." + trigger);

        private string CurrentTrigger => AutomationTriggers.All[Mod(_autoTriggerIndex, AutomationTriggers.All.Count)];

        private QuickActionConfig? CurrentRuleAction
        {
            get
            {
                var list = _config.Current.QuickActions;
                return list.Count == 0 ? null : list[Mod(_autoActionIndex, list.Count)];
            }
        }

        private void RefreshAutomation()
        {
            RefreshRuleList();
            var cfg = AutoCfg;
            SetButtonLabel(_btnAutoEnabled, _loc.Get(cfg.Enabled ? "automation.enabled_on" : "automation.enabled_off"));
            SetButtonLabel(_btnAutoTest, _loc.Get(cfg.TestMode ? "automation.test_on" : "automation.test_off"));
            SetInteractable(_btnAddRule, CurrentRuleAction != null && cfg.Rules.Count < AutomationConfig.MaxRules);
            var rule = SelectedRule;
            SetInteractable(_btnRuleToggle, rule != null);
            SetInteractable(_btnRuleRemove, rule != null);
            SetButtonLabel(_btnRuleToggle, rule != null && !rule.Enabled ? _loc.Get("automation.rule_enable") : _loc.Get("automation.rule_disable"));
            foreach (var name in new[] { nameof(AutoStatus), nameof(AutoTriggerValue), nameof(AutoActionValue), nameof(AutoLog) })
                NotifyPropertyChanged(name);
        }

        private void ApplyLanguageAutomation()
        {
            SetButtonLabel(_btnAddRule, LblAddRule);
            SetButtonLabel(_btnRuleRemove, LblRemove);
            NotifyPropertyChanged(nameof(LblTrigger));
            NotifyPropertyChanged(nameof(LblAutoAction));
            _shownRulesSignature = string.Empty;
            _autoMessage = string.Empty;
        }

        private AutomationRule? SelectedRule =>
            _selectedRule >= 0 && _selectedRule < AutoCfg.Rules.Count ? AutoCfg.Rules[_selectedRule] : null;

        private string ActionName(string id) => _config.Current.QuickActions.FirstOrDefault(a => a.Id == id)?.Name ?? _loc.Get("automation.action_missing");

        private void RefreshRuleList()
        {
            if (_ruleList == null) return;
            var data = new List<CustomListTableData.CustomCellInfo>();
            foreach (var r in AutoCfg.Rules)
            {
                var title = TriggerLabel(r.Trigger);
                if (!r.Enabled) title = Color(Grey, title + " (" + _loc.Get("automation.rule_off") + ")");
                data.Add(new CustomListTableData.CustomCellInfo(title, "-> " + ActionName(r.ActionId), null));
            }
            var signature = string.Join("\u0001", data.Select(d => d.Text + d.Subtext)) + "|" + _selectedRule;
            if (signature == _shownRulesSignature) return;
            _shownRulesSignature = signature;
            _ruleList.Data = data;
            _ruleList.TableView.ReloadDataKeepingPosition();
            if (_selectedRule >= 0 && _selectedRule < data.Count) _ruleList.TableView.SelectCellWithIdx(_selectedRule);
            else _ruleList.TableView.ClearSelection();
        }

        [UIValue("AutoStatus")]
        private string AutoStatus
        {
            get
            {
                if (_autoMessage.Length > 0) return _autoMessage;
                if (!AutoCfg.Enabled) return Color(Grey, _loc.Get("automation.status_off"));
                if (AutoCfg.TestMode) return Color(Yellow, _loc.Get("automation.status_test"));
                return Color(Green, _loc.Get("automation.status_on"));
            }
        }

        [UIValue("AutoTriggerValue")] private string AutoTriggerValue => TriggerLabel(CurrentTrigger);

        [UIValue("AutoActionValue")]
        private string AutoActionValue => CurrentRuleAction is QuickActionConfig a ? Escape(a.Name) : Color(Grey, _loc.Get("automation.no_actions"));

        [UIValue("AutoLog")]
        private string AutoLog
        {
            get
            {
                var entries = _automation.Log.Take(3).ToList();
                if (entries.Count == 0) return Color(Grey, _loc.Get("automation.log_empty"));
                var sb = new StringBuilder();
                foreach (var e in entries)
                {
                    var time = e.TimeUtc.ToLocalTime().ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
                    sb.Append(Color(Grey, time)).Append("  ").Append(TriggerLabel(e.Trigger)).Append(" -> ").Append(Escape(e.ActionName)).Append(": ")
                      .Append(Color(e.Success ? (e.ResultKey == "automation.result_test" ? Yellow : Green) : Red, _loc.Get(e.ResultKey))).Append('\n');
                }
                return sb.ToString().TrimEnd('\n');
            }
        }

        [UIAction("AutoEnabledClicked")]
        private void AutoEnabledClicked()
        {
            AutoCfg.Enabled = !AutoCfg.Enabled;
            _config.Save();
            _autoMessage = string.Empty;
            RefreshAutomation();
        }

        [UIAction("AutoTestClicked")]
        private void AutoTestClicked()
        {
            AutoCfg.TestMode = !AutoCfg.TestMode;
            _config.Save();
            _autoMessage = string.Empty;
            RefreshAutomation();
        }

        [UIAction("AutoTriggerPrev")] private void AutoTriggerPrev() { _autoTriggerIndex--; RefreshAutomation(); }
        [UIAction("AutoTriggerNext")] private void AutoTriggerNext() { _autoTriggerIndex++; RefreshAutomation(); }
        [UIAction("AutoActionPrev")] private void AutoActionPrev() { _autoActionIndex--; RefreshAutomation(); }
        [UIAction("AutoActionNext")] private void AutoActionNext() { _autoActionIndex++; RefreshAutomation(); }

        [UIAction("AddRuleClicked")]
        private void AddRuleClicked()
        {
            var action = CurrentRuleAction;
            if (action == null || AutoCfg.Rules.Count >= AutomationConfig.MaxRules) return;
            var rule = new AutomationRule { Trigger = CurrentTrigger, ActionId = action.Id, Enabled = true };
            if (ActionsService.NeedsConfirmation(action))
            {
                // The rule would start/stop the stream or a recording without asking during the song: confirm now, explicitly.
                AskCustom(_loc.Get("automation.confirm_title"),
                    _loc.Format("automation.confirm_text", TriggerLabel(rule.Trigger), Escape(action.Name)), () =>
                    {
                        rule.OutputConfirmed = true;
                        AddRule(rule);
                    });
                return;
            }
            AddRule(rule);
        }

        private void AddRule(AutomationRule rule)
        {
            AutoCfg.Rules.Add(rule);
            _selectedRule = AutoCfg.Rules.Count - 1;
            _config.Save();
            _autoMessage = AutoCfg.Enabled ? string.Empty : Warn(_loc.Get("automation.added_but_off"));
            RefreshAutomation();
        }

        [UIAction("RuleSelected")]
        private void RuleSelected(TableView tableView, int row)
        {
            _selectedRule = row;
            RefreshAutomation();
        }

        [UIAction("RuleToggleClicked")]
        private void RuleToggleClicked()
        {
            var rule = SelectedRule;
            if (rule == null) return;
            rule.Enabled = !rule.Enabled;
            _config.Save();
            RefreshAutomation();
        }

        [UIAction("RuleRemoveClicked")]
        private void RuleRemoveClicked()
        {
            var rule = SelectedRule;
            if (rule == null) return;
            AutoCfg.Rules.Remove(rule);
            _selectedRule = -1;
            _config.Save();
            RefreshAutomation();
        }

        [UIValue("LblTrigger")] private string LblTrigger => _loc.Get("automation.field_trigger");
        [UIValue("LblAutoAction")] private string LblAutoAction => _loc.Get("automation.field_action");
        [UIValue("LblAddRule")] private string LblAddRule => _loc.Get("automation.add_rule");
        [UIValue("HintAutoEnabled")] private string HintAutoEnabled => _loc.Get("automation.hint_enabled");
        [UIValue("HintAutoTest")] private string HintAutoTest => _loc.Get("automation.hint_test");
    }
}

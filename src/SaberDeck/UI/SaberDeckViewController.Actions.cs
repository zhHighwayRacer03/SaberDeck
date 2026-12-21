using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Components;
using HMUI;
using SaberDeck.Core.Actions;
using SaberDeck.Core.Config;
using SaberDeck.Core.Obs;
using SaberDeck.Platform;
using UnityEngine;
using Zenject;

namespace SaberDeck.UI
{
    /// <summary>Quick actions (list + editor), favorites on the dashboard, privacy mode and studio mode.</summary>
    internal sealed partial class SaberDeckViewController
    {
        private ActionsService _actions = null!;

        [Inject]
        public void ConstructActions(ActionsService actions)
        {
            _actions = actions;
        }

        [UIObject("tabActions")] private GameObject? _tabActions = null;
        [UIObject("actionsListPanel")] private GameObject? _actionsListPanel = null;
        [UIObject("actionEditorPanel")] private GameObject? _actionEditorPanel = null;
        [UIObject("privacyPanel")] private GameObject? _privacyPanel = null;
        [UIComponent("actionList")] private CustomListTableData? _actionList = null;
        [UIComponent("stepList")] private CustomListTableData? _stepList = null;
        [UIComponent("privacyList")] private CustomListTableData? _privacyList = null;
        [UIObject("rowStepMode")] private GameObject? _rowStepMode = null;
        [UIObject("rowStepTarget")] private GameObject? _rowStepTarget = null;
        [UIObject("rowStepItem")] private GameObject? _rowStepItem = null;
        [UIObject("rowStepDelay")] private GameObject? _rowStepDelay = null;
        [UIObject("btnEditDelay")] private GameObject? _btnEditDelay = null;
        private double _stepDelay = 1;
        [UIObject("tglPauseMenu")] private GameObject? _tglPauseMenu = null;

        [UIObject("btnPrivacy")] private GameObject? _btnPrivacy = null;
        [UIObject("btnDashPrivacy")] private GameObject? _btnDashPrivacy = null;
        [UIObject("btnPrivacySetup")] private GameObject? _btnPrivacySetup = null;
        [UIObject("btnRunAction")] private GameObject? _btnRunAction = null;
        [UIObject("btnFavorite")] private GameObject? _btnFavorite = null;
        [UIObject("btnActionUp")] private GameObject? _btnActionUp = null;
        [UIObject("btnActionDown")] private GameObject? _btnActionDown = null;
        [UIObject("btnEditAction")] private GameObject? _btnEditAction = null;
        [UIObject("btnDeleteAction")] private GameObject? _btnDeleteAction = null;
        [UIObject("btnNewAction")] private GameObject? _btnNewAction = null;
        [UIObject("btnEditName")] private GameObject? _btnEditName = null;
        [UIObject("btnStepUp")] private GameObject? _btnStepUp = null;
        [UIObject("btnStepDown")] private GameObject? _btnStepDown = null;
        [UIObject("btnStepRemove")] private GameObject? _btnStepRemove = null;
        [UIObject("btnAddStep")] private GameObject? _btnAddStep = null;
        [UIObject("btnEditorCancel")] private GameObject? _btnEditorCancel = null;
        [UIObject("btnEditorSave")] private GameObject? _btnEditorSave = null;
        [UIObject("btnPrivacyRestore")] private GameObject? _btnPrivacyRestore = null;
        [UIObject("btnPrivacyRemove")] private GameObject? _btnPrivacyRemove = null;
        [UIObject("btnPrivAddInput")] private GameObject? _btnPrivAddInput = null;
        [UIObject("btnPrivAddItem")] private GameObject? _btnPrivAddItem = null;
        [UIObject("btnPrivacyBack")] private GameObject? _btnPrivacyBack = null;
        [UIObject("tabQuick")] private GameObject? _tabQuick = null;
        [UIObject("btnQ1")] private GameObject? _btnQ1 = null;
        [UIObject("btnQ2")] private GameObject? _btnQ2 = null;
        [UIObject("btnQ3")] private GameObject? _btnQ3 = null;
        [UIObject("btnQ4")] private GameObject? _btnQ4 = null;
        [UIObject("btnQ5")] private GameObject? _btnQ5 = null;
        [UIObject("btnQ6")] private GameObject? _btnQ6 = null;
        [UIObject("btnQ7")] private GameObject? _btnQ7 = null;
        [UIObject("btnQ8")] private GameObject? _btnQ8 = null;
        [UIObject("btnQ9")] private GameObject? _btnQ9 = null;
        [UIObject("btnQPrev")] private GameObject? _btnQPrev = null;
        [UIObject("btnQNext")] private GameObject? _btnQNext = null;
        [UIObject("btnStudio")] private GameObject? _btnStudio = null;
        [UIObject("btnTransition")] private GameObject? _btnTransition = null;

        private const int QuickPerPage = 9;
        private int _quickPage;
        private string _quickMessage = string.Empty;

        private int _selectedAction = -1;
        private string _actionsMessage = string.Empty;
        private string _shownActionsSignature = string.Empty;
        private string _shownStepsSignature = string.Empty;
        private string _shownPrivacySignature = string.Empty;

        // editor state (works on a copy; nothing is saved before "Save")
        private QuickActionConfig? _editing;
        private int _editingIndex = -1;
        private int _selectedStep = -1;
        private string _editorMessage = string.Empty;
        private int _stepTypeIndex;
        private int _stepModeIndex;
        private int _stepTargetIndex;
        private int _stepItemIndex;

        // privacy setup state
        private int _privInputIndex;
        private int _privItemSceneIndex;
        private int _privItemIndex;
        private int _privEntrySelected = -1;
        private string _privacySetupMessage = string.Empty;

        // scene items of other scenes, loaded on demand for the pickers
        private readonly Dictionary<string, IReadOnlyList<ObsSceneItem>> _itemCache = new Dictionary<string, IReadOnlyList<ObsSceneItem>>();
        private readonly HashSet<string> _itemLoading = new HashSet<string>();

        private void OnActivateActions()
        {
            _actions.Privacy.Changed += OnBackgroundChange;
            _actions.StatesChanged += OnBackgroundChange;
            OnActivateAutomation();
            _itemCache.Clear();
            _ = _actions.RefreshItemStatesAsync();
        }

        private void OnDeactivateActions()
        {
            _actions.Privacy.Changed -= OnBackgroundChange;
            _actions.StatesChanged -= OnBackgroundChange;
            OnDeactivateAutomation();
        }

        private void RefreshActions()
        {
            RefreshAutomation();
            RefreshActionList();
            RefreshStepList();
            RefreshPrivacyList();
            RefreshActionButtons();
            RefreshActionTexts();
        }

        private void RefreshActionTexts()
        {
            foreach (var name in new[]
                     {
                         nameof(PrivacyStatus), nameof(ActionSelectedName), nameof(ActionsMessage), nameof(EditorName), nameof(EditorMessage),
                         nameof(StepTypeValue), nameof(StepModeValue), nameof(StepTargetValue), nameof(StepItemValue), nameof(LblStepTarget),
                         nameof(PrivacySceneValue), nameof(PrivInputValue), nameof(PrivItemSceneValue), nameof(PrivItemValue), nameof(PrivacySetupMessage),
                         nameof(QuickPage), nameof(QuickMessage), nameof(StepDelayValue),
                     })
                NotifyPropertyChanged(name);
        }

        private void ApplyLanguageActions()
        {
            SetButtonLabel(_btnPrivacySetup, LblSetup);
            SetButtonLabel(_btnRunAction, LblRun);
            SetButtonLabel(_btnActionUp, LblUp);
            SetButtonLabel(_btnActionDown, LblDown);
            SetButtonLabel(_btnEditAction, LblEdit);
            SetButtonLabel(_btnDeleteAction, LblDelete);
            SetButtonLabel(_btnNewAction, LblNewAction);
            SetButtonLabel(_btnEditName, LblEdit);
            SetButtonLabel(_btnStepUp, LblUp);
            SetButtonLabel(_btnStepDown, LblDown);
            SetButtonLabel(_btnStepRemove, LblRemove);
            SetButtonLabel(_btnAddStep, LblAddStep);
            SetButtonLabel(_btnEditorCancel, LblCancel);
            SetButtonLabel(_btnEditorSave, LblSave);
            SetButtonLabel(_btnPrivacyRemove, LblRemove);
            SetButtonLabel(_btnPrivAddInput, LblPrivAddInput);
            SetButtonLabel(_btnPrivAddItem, LblPrivAddItem);
            SetButtonLabel(_btnPrivacyBack, LblBack);
            SetButtonLabel(_btnTransition, LblTransition);
            SetSettingLabel(_tglPauseMenu, LblPauseMenu);
            SetSettingLabel(_tglModEnabled, LblModEnabled);
            SetButtonLabel(_btnPauseReset, LblReset);
            SetButtonLabel(_btnEditDelay, LblEdit);
            NotifyPropertyChanged(nameof(LblStepDelay));
            RefreshFilterButtons();
            NotifyPropertyChanged(nameof(LblObsWebSocket));
            NotifyPropertyChanged(nameof(LblPausePosition));
            foreach (var name in new[] { nameof(LblName), nameof(LblStepType), nameof(LblStepMode), nameof(LblStepItem), nameof(LblPrivacyScene),
                         nameof(LblPrivInput), nameof(LblPrivItemScene) })
                NotifyPropertyChanged(name);
            _shownActionsSignature = _shownStepsSignature = _shownPrivacySignature = string.Empty;
            ApplyLanguageAutomation();
            ApplyLanguageProfiles();
            ApplyLanguageDisplay();
            _actionsMessage = _editorMessage = _privacySetupMessage = string.Empty;
        }

        private void RefreshActionButtons()
        {
            var can = CanAct;
            if (!can && _itemCache.Count > 0) _itemCache.Clear(); // may be another OBS after reconnecting
            var privacy = _actions.Privacy;
            var privacyLabel = privacy.Busy ? "..." : privacy.Active ? _loc.Get("privacy.button_off") : _loc.Get("privacy.button_on");
            foreach (var b in new[] { _btnPrivacy, _btnDashPrivacy })
            {
                SetButtonLabel(b, privacyLabel);
                SetInteractable(b, can && !privacy.Busy);
            }

            var selected = SelectedAction;
            SetButtonLabel(_btnFavorite, selected != null && selected.Favorite ? _loc.Get("actions.unfavorite") : _loc.Get("actions.favorite"));
            SetInteractable(_btnRunAction, can && selected != null && !_actions.Runner.IsRunning(selected));
            SetInteractable(_btnFavorite, selected != null);
            SetInteractable(_btnEditAction, selected != null);
            SetInteractable(_btnDeleteAction, selected != null);
            SetInteractable(_btnActionUp, selected != null && _selectedAction > 0);
            SetInteractable(_btnActionDown, selected != null && _selectedAction < _actions.Actions.Count - 1);
            SetInteractable(_btnNewAction, _actions.Actions.Count < ConfigStore.MaxQuickActions);

            // editor
            var steps = _editing?.Steps;
            SetInteractable(_btnStepUp, steps != null && _selectedStep > 0);
            SetInteractable(_btnStepDown, steps != null && _selectedStep >= 0 && _selectedStep < steps.Count - 1);
            SetInteractable(_btnStepRemove, steps != null && _selectedStep >= 0 && _selectedStep < steps.Count);
            SetInteractable(_btnAddStep, steps != null && steps.Count < QuickActionConfig.MaxSteps && BuildStep() != null);
            var type = CurrentStepType;
            // Only rows that matter for the chosen type are shown; they stack directly under each other.
            SetRowShown(_rowStepMode, QuickStepTypes.ModesFor(type).Count > 1);
            SetRowShown(_rowStepTarget, type == QuickStepTypes.Scene || type == QuickStepTypes.Mute || type == QuickStepTypes.Source || type == QuickStepTypes.StreamerBot
                || type == QuickStepTypes.Filter || type == QuickStepTypes.Media);
            SetRowShown(_rowStepItem, type == QuickStepTypes.Source);
            SetRowShown(_rowStepDelay, type == QuickStepTypes.Delay);
            RefreshStepPickButton();

            // privacy setup
            var cfg = _config.Current.Privacy;
            SetButtonLabel(_btnPrivacyRestore, _loc.Get(cfg.RestoreOnExit ? "privacy.restore_on" : "privacy.restore_off"));
            SetInteractable(_btnPrivacyRemove, _privEntrySelected >= 0 && _privEntrySelected < cfg.MuteInputs.Count + cfg.HideItems.Count);
            SetInteractable(_btnPrivAddInput, PrivInput != null);
            SetInteractable(_btnPrivAddItem, PrivItem != null);

            // quick actions tab (favourites)
            var favorites = _actions.Favorites.ToList();
            var pages = Math.Max(1, (favorites.Count + QuickPerPage - 1) / QuickPerPage);
            if (_quickPage >= pages) _quickPage = pages - 1;
            var quickButtons = new[] { _btnQ1, _btnQ2, _btnQ3, _btnQ4, _btnQ5, _btnQ6, _btnQ7, _btnQ8, _btnQ9 };
            var snapForState = _obs.Snapshot;
            for (int i = 0; i < quickButtons.Length; i++)
            {
                var b = quickButtons[i];
                if (b == null) continue;
                var index = _quickPage * QuickPerPage + i;
                var has = index < favorites.Count;
                SetButtonLabel(b, has ? ActionStateText.ButtonLabel(favorites[index], snapForState, _actions, _loc) : string.Empty);
                SetInteractable(b, has && can && !_actions.Runner.IsRunning(favorites[index]));
                b.SetActive(has || favorites.Count == 0 && i == 0);
                if (!has && favorites.Count == 0 && i == 0) SetButtonLabel(b, Color(Grey, _loc.Get("quick.empty")));
            }
            if (_btnQPrev != null) _btnQPrev.SetActive(pages > 1);
            if (_btnQNext != null) _btnQNext.SetActive(pages > 1);

            RefreshConnectButtons();
            RefreshFilterButtons();
            RefreshProfileButtons();

            // studio mode
            var snap = _obs.Snapshot;
            SetButtonLabel(_btnStudio, snap.StudioMode == true ? _loc.Get("studio.off") : _loc.Get("studio.on"));
            SetInteractable(_btnStudio, can && snap.StudioMode != null);
            SetInteractable(_btnTransition, can && snap.StudioMode == true);
        }

        // ================= quick action list =================

        [UIValue("TabActions")] private string TabActions => _loc.Get("tab.actions");

        private QuickActionConfig? SelectedAction =>
            _selectedAction >= 0 && _selectedAction < _actions.Actions.Count ? _actions.Actions[_selectedAction] : null;

        [UIValue("ActionsMessage")] private string ActionsMessage => _actionsMessage;

        private void SetActionsMessage(string text)
        {
            _actionsMessage = text;
            NotifyPropertyChanged(nameof(ActionsMessage));
        }

        [UIValue("ActionSelectedName")]
        private string ActionSelectedName
        {
            get
            {
                var a = SelectedAction;
                if (a == null) return Color(Grey, _actions.Actions.Count == 0 ? _loc.Get("actions.empty") : _loc.Get("actions.select_hint"));
                return "<b>" + Escape(a.Name) + "</b>  " + Color(Grey, _loc.Format("actions.step_count", a.Steps.Count));
            }
        }

        private void RefreshActionList()
        {
            if (_actionList == null) return;
            var list = _actions.Actions;
            var snapshot = _obs.Snapshot;
            var states = list.Select(a => ActionStateText.For(a, snapshot, _actions, _loc)).ToList();
            var signature = string.Join("\u0001", list.Select(a => a.Id + a.Name + a.Favorite + a.Steps.Count)) + "|" + string.Join(",", states) + "|" + _selectedAction + "|" + _loc.CurrentLanguage;
            if (signature == _shownActionsSignature) return;
            _shownActionsSignature = signature;
            var data = new List<CustomListTableData.CustomCellInfo>(list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                var a = list[i];
                var text = (a.Favorite ? Color(Yellow, "* ") : "  ") + Escape(a.Name);
                if (states[i].Length > 0) text += "  <size=80%>" + states[i] + "</size>";
                data.Add(new CustomListTableData.CustomCellInfo(text, null, null));
            }
            _actionList.Data = data;
            _actionList.TableView.ReloadDataKeepingPosition();
            if (_selectedAction >= 0 && _selectedAction < list.Count) _actionList.TableView.SelectCellWithIdx(_selectedAction);
            else _actionList.TableView.ClearSelection();
        }

        [UIAction("ActionSelected")]
        private void ActionSelected(TableView tableView, int row)
        {
            _selectedAction = row;
            SetActionsMessage(string.Empty);
            RefreshActions();
        }

        [UIAction("RunActionClicked")]
        private void RunActionClicked()
        {
            var a = SelectedAction;
            if (a != null) RunQuickAction(a, SetActionsMessage);
        }

        private void RunQuickAction(QuickActionConfig action, Action<string> setMessage)
        {
            if (!CanAct)
            {
                setMessage(Error(_loc.Get("error.not_connected")));
                return;
            }
            if (_actions.Runner.IsRunning(action))
            {
                setMessage(Warn(_loc.Get("error.action_busy")));
                return;
            }
            if (ActionsService.NeedsConfirmation(action))
            {
                // Starting/stopping the stream or a recording: always ask first.
                AskCustom(_loc.Get("actions.confirm_title"), _loc.Format("actions.confirm_text", Escape(action.Name)), () => StartQuickAction(action, setMessage));
                return;
            }
            StartQuickAction(action, setMessage);
        }

        private void StartQuickAction(QuickActionConfig action, Action<string> setMessage)
        {
            if (!CanAct)
            {
                setMessage(Error(_loc.Get("error.not_connected")));
                return;
            }
            setMessage(Color(Yellow, _loc.Format("actions.running", Escape(action.Name))));
            RefreshActionButtons();
            _ = RunQuickActionAsync(action, setMessage);
        }

        private async Task RunQuickActionAsync(QuickActionConfig action, Action<string> setMessage)
        {
            var result = await _actions.RunAsync(action).ConfigureAwait(false);
            await MainThread.Run(() =>
            {
                if (result.Success) setMessage(Color(Green, _loc.Format(ActionsService.DoneKey(action), Escape(action.Name))));
                else if (result.FailedStep >= 0)
                    setMessage(Error(_loc.Format("actions.failed_step", result.FailedStep + 1, result.StepCount, _loc.Get(result.ErrorKey ?? "error.request_failed"))));
                else setMessage(Error(_loc.Get(result.ErrorKey ?? "error.request_failed")));
                RefreshAll();
            }).ConfigureAwait(false);
        }

        [UIAction("FavoriteClicked")]
        private void FavoriteClicked()
        {
            var a = SelectedAction;
            if (a == null) return;
            a.Favorite = !a.Favorite;
            _actions.Save();
            SetActionsMessage(a.Favorite ? Color(Green, _loc.Get("actions.favorite_added")) : string.Empty);
            RefreshActions();
        }

        [UIAction("ActionUpClicked")] private void ActionUpClicked() => MoveAction(-1);
        [UIAction("ActionDownClicked")] private void ActionDownClicked() => MoveAction(1);

        private void MoveAction(int delta)
        {
            var list = _config.Current.QuickActions;
            var target = _selectedAction + delta;
            if (_selectedAction < 0 || target < 0 || target >= list.Count) return;
            (list[_selectedAction], list[target]) = (list[target], list[_selectedAction]);
            _selectedAction = target;
            _actions.Save();
            RefreshActions();
        }

        [UIAction("DeleteActionClicked")]
        private void DeleteActionClicked()
        {
            var a = SelectedAction;
            if (a == null) return;
            AskCustom(_loc.Get("actions.delete_title"), _loc.Format("actions.delete_text", Escape(a.Name)), () =>
            {
                _config.Current.QuickActions.Remove(a);
                _selectedAction = -1;
                _actions.Save();
                SetActionsMessage(Color(Green, _loc.Get("actions.deleted")));
                RefreshActions();
            });
        }

        [UIAction("NewActionClicked")]
        private void NewActionClicked()
        {
            if (_actions.Actions.Count >= ConfigStore.MaxQuickActions)
            {
                SetActionsMessage(Error(_loc.Format("actions.too_many", ConfigStore.MaxQuickActions)));
                return;
            }
            OpenEditor(new QuickActionConfig { Name = _loc.Format("actions.default_name", _actions.Actions.Count + 1) }, -1);
        }

        [UIAction("EditActionClicked")]
        private void EditActionClicked()
        {
            var a = SelectedAction;
            if (a != null) OpenEditor(a.Clone(), _selectedAction);
        }

        // ================= panels =================

        private void ShowActionsPanel(int panel)
        {
            if (_actionsListPanel != null) _actionsListPanel.SetActive(panel == 0);
            if (_actionEditorPanel != null) _actionEditorPanel.SetActive(panel == 1);
            if (_privacyPanel != null) _privacyPanel.SetActive(panel == 2);
        }

        // ================= editor =================

        private void OpenEditor(QuickActionConfig copy, int index)
        {
            _editing = copy;
            _editingIndex = index;
            _selectedStep = -1;
            _editorMessage = string.Empty;
            _stepTypeIndex = _stepModeIndex = _stepTargetIndex = _stepItemIndex = 0;
            _filterTargets = null;
            _mediaInputs = null;
            ShowActionsPanel(1);
            RefreshActions();
        }

        private void CloseEditor()
        {
            _editing = null;
            _editingIndex = -1;
            ShowActionsPanel(0);
            RefreshActions();
        }

        [UIValue("EditorName")] private string EditorName => _editing != null ? "<b>" + Escape(_editing.Name) + "</b>" : string.Empty;
        [UIValue("EditorMessage")] private string EditorMessage => _editorMessage;

        private void SetEditorMessage(string text)
        {
            _editorMessage = text;
            NotifyPropertyChanged(nameof(EditorMessage));
        }

        [UIAction("EditNameClicked")]
        private void EditNameClicked()
        {
            if (_editing == null) return;
            _keyboard.Open(_loc.Get("actions.name"), _editing.Name, false, value =>
            {
                if (_editing == null) return;
                var name = (value ?? string.Empty).Trim();
                if (name.Length == 0)
                {
                    SetEditorMessage(Error(_loc.Get("actions.name_empty")));
                    return;
                }
                if (name.Length > QuickActionConfig.MaxNameLength) name = name.Substring(0, QuickActionConfig.MaxNameLength);
                _editing.Name = name;
                NotifyPropertyChanged(nameof(EditorName));
            });
        }

        private void RefreshStepList()
        {
            if (_stepList == null) return;
            var data = new List<CustomListTableData.CustomCellInfo>();
            if (_editing != null)
            {
                for (int i = 0; i < _editing.Steps.Count; i++)
                {
                    var (title, target) = DescribeStep(_editing.Steps[i]);
                    data.Add(new CustomListTableData.CustomCellInfo((i + 1) + ". " + title, target, null));
                }
            }
            var signature = string.Join("\u0001", data.Select(d => d.Text + d.Subtext)) + "|" + _selectedStep;
            if (signature == _shownStepsSignature) return;
            _shownStepsSignature = signature;
            _stepList.Data = data;
            _stepList.TableView.ReloadDataKeepingPosition();
            if (_selectedStep >= 0 && _selectedStep < data.Count) _stepList.TableView.SelectCellWithIdx(_selectedStep);
            else _stepList.TableView.ClearSelection();
        }

        private string ModeLabel(string mode) => _loc.Get("mode." + mode);
        private string TypeLabel(string type) => _loc.Get("step." + type);

        /// <summary>First line: what the step does; second line: its target (full name, never translated).</summary>
        private (string Title, string Target) DescribeStep(QuickStep step)
        {
            var title = TypeLabel(step.Type);
            if (step.Type == QuickStepTypes.Delay)
                return (title, _loc.Format("mode.seconds", step.Mode));
            if (QuickStepTypes.ModesFor(step.Type).Count > 1) title += " (" + _loc.Get("mode." + step.Mode) + ")";
            string target;
            switch (step.Type)
            {
                case QuickStepTypes.Scene: target = step.Scene ?? "?"; break;
                case QuickStepTypes.Mute: target = step.Input ?? "?"; break;
                case QuickStepTypes.Source: target = (step.Scene ?? "?") + " / " + (step.Source ?? "?"); break;
                case QuickStepTypes.StreamerBot: target = step.SbActionName ?? "?"; break;
                case QuickStepTypes.Filter: target = (step.Source ?? "?") + " / " + (step.FilterName ?? "?"); break;
                case QuickStepTypes.Media: target = step.Input ?? "?"; break;
                default: target = string.Empty; break;
            }
            return (title, target); // subtext is shown without rich text, so names appear literally
        }

        /// <summary>List cells have one line; long names would wrap and overlap the next cell.</summary>
        private static string Shorten(string text, int max) => text.Length <= max ? text : text.Substring(0, max - 2) + "..";

        [UIAction("StepSelected")]
        private void StepSelected(TableView tableView, int row)
        {
            _selectedStep = row;
            RefreshActionButtons();
        }

        [UIAction("StepUpClicked")] private void StepUpClicked() => MoveStep(-1);
        [UIAction("StepDownClicked")] private void StepDownClicked() => MoveStep(1);

        private void MoveStep(int delta)
        {
            if (_editing == null) return;
            var steps = _editing.Steps;
            var target = _selectedStep + delta;
            if (_selectedStep < 0 || target < 0 || target >= steps.Count) return;
            (steps[_selectedStep], steps[target]) = (steps[target], steps[_selectedStep]);
            _selectedStep = target;
            RefreshActions();
        }

        [UIAction("StepRemoveClicked")]
        private void StepRemoveClicked()
        {
            if (_editing == null || _selectedStep < 0 || _selectedStep >= _editing.Steps.Count) return;
            _editing.Steps.RemoveAt(_selectedStep);
            _selectedStep = Math.Min(_selectedStep, _editing.Steps.Count - 1);
            RefreshActions();
        }

        // ---- step builder (cyclers) ----

        private string CurrentStepType => QuickStepTypes.All[Mod(_stepTypeIndex, QuickStepTypes.All.Count)];
        private string CurrentStepMode => CurrentStepType == QuickStepTypes.Delay
            ? QuickStepTypes.FormatDelay(_stepDelay)
            : QuickStepTypes.ModesFor(CurrentStepType)[Mod(_stepModeIndex, QuickStepTypes.ModesFor(CurrentStepType).Count)];

        [UIValue("StepDelayValue")]
        private string StepDelayValue => CurrentStepType == QuickStepTypes.Delay ? _loc.Format("mode.seconds", QuickStepTypes.FormatDelay(_stepDelay)) : "-";
        [UIValue("LblStepDelay")] private string LblStepDelay => _loc.Get("actions.field_duration");

        [UIAction("EditDelayClicked")]
        private void EditDelayClicked()
        {
            _keyboard.Open(_loc.Get("actions.field_duration"), QuickStepTypes.FormatDelay(_stepDelay), false, value =>
            {
                var seconds = QuickStepTypes.ParseDelay(value);
                if (seconds == null)
                {
                    SetEditorMessage(Error(_loc.Format("actions.delay_invalid",
                        QuickStepTypes.FormatDelay(QuickStepTypes.MinDelaySeconds), QuickStepTypes.FormatDelay(QuickStepTypes.MaxDelaySeconds))));
                    return;
                }
                _stepDelay = seconds.Value;
                RefreshBuilder();
            });
        }

        private static int Mod(int value, int count) => count <= 0 ? 0 : ((value % count) + count) % count;

        private IReadOnlyList<ObsScene> Scenes => _obs.Snapshot.Scenes;
        private IReadOnlyList<ObsAudioInput> Inputs => VisibleAudioInputs;

        // ---- "current scene / all" filter (shared by Audio, Sources, editor and privacy setup) ----

        private bool ShowAll => _config.Current.Ui.ShowAllSources;

        /// <summary>Audio inputs heard in the program scene (global devices + inputs used in the scene), or all.</summary>
        private IReadOnlyList<ObsAudioInput> VisibleAudioInputs
        {
            get
            {
                var snap = _obs.Snapshot;
                if (ShowAll) return snap.AudioInputs;
                return snap.AudioInputs.Where(i => snap.IsInProgramScene(i.Name)).ToList();
            }
        }

        /// <summary>Scenes offered when picking a source: only the program scene, or all.</summary>
        private IReadOnlyList<ObsScene> ItemScenes
        {
            get
            {
                var snap = _obs.Snapshot;
                if (ShowAll) return snap.Scenes;
                var program = snap.Scenes.FirstOrDefault(s => snap.IsCurrent(s));
                return program != null ? new[] { program } : snap.Scenes;
            }
        }

        [UIObject("btnFilterAudio")] private GameObject? _btnFilterAudio = null;
        [UIObject("btnFilterSources")] private GameObject? _btnFilterSources = null;
        [UIObject("btnFilterEditor")] private GameObject? _btnFilterEditor = null;
        [UIObject("btnFilterPrivacy")] private GameObject? _btnFilterPrivacy = null;
        [UIObject("btnScenePrev")] private GameObject? _btnScenePrev = null;
        [UIObject("btnSceneNext")] private GameObject? _btnSceneNext = null;

        [UIValue("LblFilter")] private string LblFilter => _loc.Get(ShowAll ? "filter.all" : "filter.scene");
        [UIValue("HintFilter")] private string HintFilter => _loc.Get("filter.hint");

        [UIAction("FilterClicked")]
        private void FilterClicked()
        {
            _config.Current.Ui.ShowAllSources = !ShowAll;
            _config.Save();
            if (!ShowAll && _sourcesSceneIndex != -1)
            {
                _sourcesSceneIndex = -1; // back to the program scene
                _selectedSourceKey = null;
                _obs.SelectSourcesScene(null);
            }
            _stepTargetIndex = _stepItemIndex = _privInputIndex = _privItemSceneIndex = _privItemIndex = 0;
            _shownAudioSignature = _shownSourcesSignature = string.Empty;
            RefreshAll();
        }

        private void RefreshFilterButtons()
        {
            foreach (var b in new[] { _btnFilterAudio, _btnFilterSources, _btnFilterEditor, _btnFilterPrivacy })
                SetButtonLabel(b, LblFilter);
            SetInteractable(_btnScenePrev, ShowAll);
            SetInteractable(_btnSceneNext, ShowAll);
        }

        private ObsScene? StepScene
        {
            get
            {
                // "Switch scene" may target any scene; source steps follow the filter.
                var scenes = CurrentStepType == QuickStepTypes.Source ? ItemScenes : Scenes;
                return scenes.Count == 0 ? null : scenes[Mod(_stepTargetIndex, scenes.Count)];
            }
        }
        private ObsAudioInput? StepInput => Inputs.Count == 0 ? null : Inputs[Mod(_stepTargetIndex, Inputs.Count)];

        private ObsSceneItem? StepItem
        {
            get
            {
                var items = ItemsFor(StepScene);
                return items == null || items.Count == 0 ? null : items[Mod(_stepItemIndex, items.Count)];
            }
        }

        [UIValue("StepTypeValue")] private string StepTypeValue => TypeLabel(CurrentStepType);
        [UIValue("StepModeValue")]
        private string StepModeValue => QuickStepTypes.ModesFor(CurrentStepType).Count > 1 ? ModeLabel(CurrentStepMode) : "-";

        [UIValue("LblStepTarget")]
        private string LblStepTarget => _loc.Get(CurrentStepType == QuickStepTypes.Mute ? "actions.field_input"
            : CurrentStepType == QuickStepTypes.StreamerBot ? "sb.field_action"
            : CurrentStepType == QuickStepTypes.Filter ? "filters.field"
            : CurrentStepType == QuickStepTypes.Media ? "media.field" : "actions.field_scene");

        [UIValue("StepTargetValue")]
        private string StepTargetValue
        {
            get
            {
                var t = CurrentStepType;
                if (t == QuickStepTypes.StreamerBot) return SbStepTargetText();
                if (t == QuickStepTypes.Filter || t == QuickStepTypes.Media) return StepObsTargetText();
                if (t != QuickStepTypes.Scene && t != QuickStepTypes.Mute && t != QuickStepTypes.Source) return "-";
                if (t == QuickStepTypes.Mute)
                    return StepInput is ObsAudioInput i ? Escape(i.Name) : Color(Grey, _loc.Get("dash.none"));
                return StepScene is ObsScene s ? Escape(s.Name) : Color(Grey, _loc.Get("dash.none"));
            }
        }

        [UIValue("StepItemValue")] private string StepItemValue => CurrentStepType == QuickStepTypes.Source ? ItemText(StepScene, StepItem) : "-";

        private string ItemText(ObsScene? scene, ObsSceneItem? item)
        {
            if (scene == null) return Color(Grey, _loc.Get("dash.none"));
            var items = ItemsFor(scene);
            if (items == null) return Color(Grey, _loc.Get("actions.loading"));
            if (item == null) return Color(Grey, _loc.Get("actions.no_sources"));
            var name = item.Depth > 0 ? item.ContainerName + " / " + item.SourceName : item.SourceName;
            return Escape(name);
        }

        [UIAction("StepTypePrev")] private void StepTypePrev() { _stepTypeIndex--; ResetBuilderSub(); EnsureObsLists(); }
        [UIAction("StepTypeNext")] private void StepTypeNext() { _stepTypeIndex++; ResetBuilderSub(); EnsureObsLists(); }
        [UIAction("StepModePrev")] private void StepModePrev() { _stepModeIndex--; RefreshBuilder(); }
        [UIAction("StepModeNext")] private void StepModeNext() { _stepModeIndex++; RefreshBuilder(); }
        [UIAction("StepTargetPrev")] private void StepTargetPrev() { _stepTargetIndex--; _stepItemIndex = 0; RefreshBuilder(); FilterHintForSources(); }
        [UIAction("StepTargetNext")] private void StepTargetNext() { _stepTargetIndex++; _stepItemIndex = 0; RefreshBuilder(); FilterHintForSources(); }

        private void FilterHintForSources()
        {
            if (CurrentStepType == QuickStepTypes.Source && !ShowAll) SetEditorMessage(Warn(_loc.Get("filter.scene_only_hint")));
        }
        [UIAction("StepItemPrev")] private void StepItemPrev() { _stepItemIndex--; RefreshBuilder(); }
        [UIAction("StepItemNext")] private void StepItemNext() { _stepItemIndex++; RefreshBuilder(); }

        private static void SetRowShown(GameObject? row, bool shown)
        {
            if (row != null && row.activeSelf != shown) row.SetActive(shown);
        }

        private void ResetBuilderSub()
        {
            _stepModeIndex = _stepTargetIndex = _stepItemIndex = 0;
            RefreshBuilder();
        }

        private void RefreshBuilder()
        {
            SetEditorMessage(string.Empty);
            RefreshActionButtons();
            RefreshActionTexts();
        }

        /// <summary>The step currently described by the builder, or null when its target is missing.</summary>
        private QuickStep? BuildStep()
        {
            var type = CurrentStepType;
            var step = new QuickStep { Type = type, Mode = CurrentStepMode };
            switch (type)
            {
                case QuickStepTypes.Scene:
                    if (StepScene == null) return null;
                    step.Scene = StepScene.Name;
                    step.SceneUuid = StepScene.Uuid;
                    break;
                case QuickStepTypes.Mute:
                    if (StepInput == null) return null;
                    step.Input = StepInput.Name;
                    step.InputUuid = StepInput.Uuid;
                    break;
                case QuickStepTypes.Source:
                    var item = StepItem;
                    if (StepScene == null || item == null) return null;
                    step.Scene = item.ContainerName;
                    step.SceneUuid = item.ContainerUuid;
                    step.ItemId = item.Id;
                    step.Source = item.SourceName;
                    break;
                case QuickStepTypes.Filter:
                case QuickStepTypes.Media:
                    if (!BuildObsStep(step)) return null;
                    break;
                case QuickStepTypes.StreamerBot:
                    var sbAction = _sb.Client.State == Core.StreamerBot.StreamerBotState.Connected ? SbStepAction : null;
                    if (sbAction == null) return null;
                    step.SbActionId = sbAction.Id;
                    step.SbActionName = sbAction.Name;
                    break;
            }
            return step;
        }

        [UIAction("AddStepClicked")]
        private void AddStepClicked()
        {
            if (_editing == null) return;
            if (_editing.Steps.Count >= QuickActionConfig.MaxSteps)
            {
                SetEditorMessage(Error(_loc.Format("actions.too_many_steps", QuickActionConfig.MaxSteps)));
                return;
            }
            if (CurrentStepType == QuickStepTypes.SaveReplay)
            {
                // Only offer replay steps if the replay buffer is actually enabled in OBS' output settings.
                var replay = _obs.Snapshot.ReplayBuffer;
                if (!CanAct || !replay.Known)
                {
                    SetEditorMessage(Error(_loc.Get("actions.replay_unknown")));
                    return;
                }
                if (replay.NotAvailable)
                {
                    SetEditorMessage(Error(_loc.Get("error.replay_disabled")));
                    return;
                }
            }
            var step = BuildStep();
            if (step == null && CurrentStepType == QuickStepTypes.StreamerBot)
            {
                SetEditorMessage(Error(_loc.Get(_sb.Client.State == Core.StreamerBot.StreamerBotState.Connected ? "sb.no_actions" : "sb.error_not_connected")));
                return;
            }
            if (step == null && (CurrentStepType == QuickStepTypes.Filter || CurrentStepType == QuickStepTypes.Media) && CanAct)
            {
                SetEditorMessage(Warn(_loc.Get(CurrentStepType == QuickStepTypes.Filter ? "filters.none" : "media.none")));
                return;
            }
            if (step == null)
            {
                SetEditorMessage(Error(_loc.Get(CanAct ? "actions.target_missing" : "error.not_connected")));
                return;
            }
            _editing.Steps.Add(step);
            _selectedStep = _editing.Steps.Count - 1;
            SetEditorMessage(string.Empty);
            RefreshActions();
        }

        [UIAction("EditorCancelClicked")]
        private void EditorCancelClicked() => CloseEditor();

        [UIAction("EditorSaveClicked")]
        private void EditorSaveClicked()
        {
            if (_editing == null) return;
            if (_editing.Steps.Count == 0)
            {
                SetEditorMessage(Error(_loc.Get("error.action_empty")));
                return;
            }
            var list = _config.Current.QuickActions;
            if (_editingIndex >= 0 && _editingIndex < list.Count && list[_editingIndex].Id == _editing.Id)
            {
                list[_editingIndex] = _editing;
                _selectedAction = _editingIndex;
            }
            else
            {
                list.Add(_editing);
                _selectedAction = list.Count - 1;
            }
            _actions.Save();
            CloseEditor();
            SetActionsMessage(Color(Green, _loc.Get("actions.saved")));
            _ = _actions.RefreshItemStatesAsync();
        }

        // ================= scene item cache =================

        private static string SceneKey(ObsScene scene) => scene.Uuid ?? scene.Name;

        /// <summary>Items of a scene for the pickers, or null while loading (a load is started).</summary>
        private IReadOnlyList<ObsSceneItem>? ItemsFor(ObsScene? scene)
        {
            if (scene == null) return Array.Empty<ObsSceneItem>();
            var key = SceneKey(scene);
            if (_itemCache.TryGetValue(key, out var items)) return items;
            if (CanAct && _itemLoading.Add(key)) _ = LoadItemsAsync(scene, key);
            return null;
        }

        private async Task LoadItemsAsync(ObsScene scene, string key)
        {
            IReadOnlyList<ObsSceneItem> items;
            try
            {
                items = await _obs.GetSceneItemsAsync(scene).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _log.Debug("Loading scene items for a picker failed: " + ex.Message);
                items = Array.Empty<ObsSceneItem>();
            }
            await MainThread.Run(() =>
            {
                _itemLoading.Remove(key);
                _itemCache[key] = items;
                if (!_active) return;
                RefreshActionButtons();
                RefreshActionTexts();
            }).ConfigureAwait(false);
        }

        // ================= privacy mode =================

        [UIValue("PrivacyStatus")]
        private string PrivacyStatus
        {
            get
            {
                var p = _actions.Privacy;
                var label = "<b>" + _loc.Get("privacy.title") + ":</b> ";
                if (p.Busy) return label + Color(Yellow, _loc.Get("privacy.working"));
                if (p.Active) return label + Color(Red, "<b>" + _loc.Get("privacy.active") + "</b>");
                if (!p.IsConfigured) return label + Color(Grey, _loc.Get("privacy.not_configured"));
                return label + Color(Grey, _loc.Get("privacy.inactive"));
            }
        }

        [UIAction("PrivacyClicked")]
        private void PrivacyClicked()
        {
            var p = _actions.Privacy;
            Action<string> show = text =>
            {
                SetActionsMessage(text);
                SetQuickMessage(text);
            };
            if (!CanAct)
            {
                show(Error(_loc.Get("error.not_connected")));
                return;
            }
            if (!p.Active && !p.IsConfigured)
            {
                show(Warn(_loc.Get("privacy.setup_first")));
                return;
            }
            if (p.Active)
            {
                // Leaving privacy mode makes microphones/sources live again: ask first.
                AskCustom(_loc.Get("privacy.exit_title"), _loc.Get("privacy.exit_text"), () => _ = TogglePrivacyAsync(show));
                return;
            }
            _ = TogglePrivacyAsync(show);
        }

        private async Task TogglePrivacyAsync(Action<string> show)
        {
            var wasActive = _actions.Privacy.Active;
            var result = await _actions.TogglePrivacyAsync().ConfigureAwait(false);
            await MainThread.Run(() =>
            {
                if (result.Success)
                    show(Color(Green, _loc.Get(wasActive ? "privacy.exited" : "privacy.entered")));
                else
                    show(Error(_loc.Format("privacy.partial", result.Failures, _loc.Get(result.FirstErrorKey ?? "error.request_failed"))));
                RefreshAll();
            }).ConfigureAwait(false);
        }

        [UIAction("PrivacySetupClicked")]
        private void PrivacySetupClicked()
        {
            _privEntrySelected = -1;
            _privacySetupMessage = string.Empty;
            ShowActionsPanel(2);
            RefreshActions();
        }

        [UIAction("PrivacyBackClicked")]
        private void PrivacyBackClicked()
        {
            ShowActionsPanel(0);
            RefreshActions();
        }

        [UIValue("PrivacySetupMessage")]
        private string PrivacySetupMessage => _privacySetupMessage.Length > 0 ? _privacySetupMessage : Color(Grey, _loc.Get("privacy.hint"));

        private void SetPrivacySetupMessage(string text)
        {
            _privacySetupMessage = text;
            NotifyPropertyChanged(nameof(PrivacySetupMessage));
        }

        [UIValue("PrivacySceneValue")]
        private string PrivacySceneValue
        {
            get
            {
                var name = _config.Current.Privacy.Scene;
                if (string.IsNullOrEmpty(name)) return Color(Grey, _loc.Get("privacy.no_scene"));
                if (_obs.Snapshot.HasData && !Scenes.Any(s => s.Name == name))
                    return Color(Yellow, Escape(name!) + " " + _loc.Get("privacy.scene_missing"));
                return Escape(name!);
            }
        }

        [UIAction("PrivacyScenePrev")] private void PrivacyScenePrev() => CyclePrivacyScene(-1);
        [UIAction("PrivacySceneNext")] private void PrivacySceneNext() => CyclePrivacyScene(1);

        /// <summary>Options: "(no scene)" followed by the OBS scenes. Saved immediately.</summary>
        private void CyclePrivacyScene(int delta)
        {
            var cfg = _config.Current.Privacy;
            var options = new List<ObsScene?> { null };
            options.AddRange(Scenes);
            var current = string.IsNullOrEmpty(cfg.Scene) ? 0 : options.FindIndex(s => s != null && s.Name == cfg.Scene);
            if (current < 0) current = 0;
            var next = options[Mod(current + delta, options.Count)];
            cfg.Scene = next?.Name;
            cfg.SceneUuid = next?.Uuid;
            _actions.Save();
            SetPrivacySetupMessage(string.Empty);
            RefreshActions();
        }

        [UIAction("PrivacyRestoreClicked")]
        private void PrivacyRestoreClicked()
        {
            var cfg = _config.Current.Privacy;
            cfg.RestoreOnExit = !cfg.RestoreOnExit;
            _actions.Save();
            RefreshActionButtons();
        }

        private ObsAudioInput? PrivInput => Inputs.Count == 0 ? null : Inputs[Mod(_privInputIndex, Inputs.Count)];
        private ObsScene? PrivItemScene => ItemScenes.Count == 0 ? null : ItemScenes[Mod(_privItemSceneIndex, ItemScenes.Count)];

        private ObsSceneItem? PrivItem
        {
            get
            {
                var items = ItemsFor(PrivItemScene);
                return items == null || items.Count == 0 ? null : items[Mod(_privItemIndex, items.Count)];
            }
        }

        [UIValue("PrivInputValue")] private string PrivInputValue => PrivInput is ObsAudioInput i ? Escape(i.Name) : Color(Grey, _loc.Get("dash.none"));
        [UIValue("PrivItemSceneValue")] private string PrivItemSceneValue => PrivItemScene is ObsScene s ? Escape(s.Name) : Color(Grey, _loc.Get("dash.none"));
        [UIValue("PrivItemValue")] private string PrivItemValue => ItemText(PrivItemScene, PrivItem);

        [UIAction("PrivInputPrev")] private void PrivInputPrev() { _privInputIndex--; RefreshPrivacyPickers(); }
        [UIAction("PrivInputNext")] private void PrivInputNext() { _privInputIndex++; RefreshPrivacyPickers(); }
        [UIAction("PrivItemScenePrev")] private void PrivItemScenePrev() { _privItemSceneIndex--; _privItemIndex = 0; RefreshPrivacyPickers(); PrivFilterHint(); }
        [UIAction("PrivItemSceneNext")] private void PrivItemSceneNext() { _privItemSceneIndex++; _privItemIndex = 0; RefreshPrivacyPickers(); PrivFilterHint(); }

        private void PrivFilterHint()
        {
            if (!ShowAll) SetPrivacySetupMessage(Warn(_loc.Get("filter.scene_only_hint")));
        }
        [UIAction("PrivItemPrev")] private void PrivItemPrev() { _privItemIndex--; RefreshPrivacyPickers(); }
        [UIAction("PrivItemNext")] private void PrivItemNext() { _privItemIndex++; RefreshPrivacyPickers(); }

        private void RefreshPrivacyPickers()
        {
            SetPrivacySetupMessage(string.Empty);
            RefreshActionButtons();
            RefreshActionTexts();
        }

        [UIAction("PrivAddInputClicked")]
        private void PrivAddInputClicked()
        {
            var input = PrivInput;
            if (input == null) return;
            var cfg = _config.Current.Privacy;
            if (cfg.MuteInputs.Any(i => i.Name == input.Name))
            {
                SetPrivacySetupMessage(Warn(_loc.Get("privacy.already_added")));
                return;
            }
            cfg.MuteInputs.Add(new InputRef { Name = input.Name, Uuid = input.Uuid });
            _actions.Save();
            RefreshActions();
        }

        [UIAction("PrivAddItemClicked")]
        private void PrivAddItemClicked()
        {
            var item = PrivItem;
            if (item == null) return;
            var cfg = _config.Current.Privacy;
            if (cfg.HideItems.Any(i => i.Scene == item.ContainerName && i.ItemId == item.Id))
            {
                SetPrivacySetupMessage(Warn(_loc.Get("privacy.already_added")));
                return;
            }
            cfg.HideItems.Add(new ItemRef { Scene = item.ContainerName, SceneUuid = item.ContainerUuid, ItemId = item.Id, Source = item.SourceName });
            _actions.Save();
            RefreshActions();
        }

        private void RefreshPrivacyList()
        {
            if (_privacyList == null) return;
            var cfg = _config.Current.Privacy;
            var data = new List<CustomListTableData.CustomCellInfo>();
            foreach (var i in cfg.MuteInputs)
                data.Add(new CustomListTableData.CustomCellInfo(Color(Grey, _loc.Get("privacy.entry_mute") + ": ") + Escape(Shorten(i.Name, 26)), null, null));
            foreach (var i in cfg.HideItems)
                data.Add(new CustomListTableData.CustomCellInfo(Color(Grey, _loc.Get("privacy.entry_hide") + ": ") + Escape(Shorten(i.Source, 26)), null, null));
            var signature = string.Join("\u0001", data.Select(d => d.Text)) + "|" + _privEntrySelected;
            if (signature == _shownPrivacySignature) return;
            _shownPrivacySignature = signature;
            _privacyList.Data = data;
            _privacyList.TableView.ReloadDataKeepingPosition();
            if (_privEntrySelected >= 0 && _privEntrySelected < data.Count) _privacyList.TableView.SelectCellWithIdx(_privEntrySelected);
            else _privacyList.TableView.ClearSelection();
        }

        [UIAction("PrivacyEntrySelected")]
        private void PrivacyEntrySelected(TableView tableView, int row)
        {
            _privEntrySelected = row;
            RefreshActionButtons();
        }

        [UIAction("PrivacyRemoveClicked")]
        private void PrivacyRemoveClicked()
        {
            var cfg = _config.Current.Privacy;
            var row = _privEntrySelected;
            if (row < 0) return;
            if (row < cfg.MuteInputs.Count) cfg.MuteInputs.RemoveAt(row);
            else if (row - cfg.MuteInputs.Count < cfg.HideItems.Count) cfg.HideItems.RemoveAt(row - cfg.MuteInputs.Count);
            else return;
            _privEntrySelected = -1;
            _actions.Save();
            RefreshActions();
        }

        // ================= quick actions tab =================

        [UIValue("TabQuick")] private string TabQuick => _loc.Get("tab.quick");

        [UIValue("QuickPage")]
        private string QuickPage
        {
            get
            {
                var count = _actions.Favorites.Count();
                var pages = Math.Max(1, (count + QuickPerPage - 1) / QuickPerPage);
                return pages > 1 ? (_quickPage + 1) + "/" + pages : string.Empty;
            }
        }

        [UIValue("QuickMessage")]
        private string QuickMessage => _quickMessage.Length > 0 || _actions.Favorites.Any() ? _quickMessage : Color(Grey, _loc.Get("quick.hint"));

        private void SetQuickMessage(string text)
        {
            _quickMessage = text;
            NotifyPropertyChanged(nameof(QuickMessage));
        }

        [UIAction("QuickPrev")] private void QuickPrev() { _quickPage = Math.Max(0, _quickPage - 1); RefreshActions(); }
        [UIAction("QuickNext")] private void QuickNext() { _quickPage++; RefreshActions(); }

        [UIAction("Q1")] private void Q1() => RunFavorite(0);
        [UIAction("Q2")] private void Q2() => RunFavorite(1);
        [UIAction("Q3")] private void Q3() => RunFavorite(2);
        [UIAction("Q4")] private void Q4() => RunFavorite(3);
        [UIAction("Q5")] private void Q5() => RunFavorite(4);
        [UIAction("Q6")] private void Q6() => RunFavorite(5);
        [UIAction("Q7")] private void Q7() => RunFavorite(6);
        [UIAction("Q8")] private void Q8() => RunFavorite(7);
        [UIAction("Q9")] private void Q9() => RunFavorite(8);

        private void RunFavorite(int slot)
        {
            var favorite = _actions.Favorites.Skip(_quickPage * QuickPerPage + slot).FirstOrDefault();
            if (favorite != null) RunQuickAction(favorite, SetQuickMessage);
        }

        // ================= studio mode =================

        [UIAction("StudioClicked")]
        private void StudioClicked()
        {
            if (!CanAct)
            {
                SetScenesMessage(Error(_loc.Get("error.not_connected")));
                return;
            }
            var enable = _obs.Snapshot.StudioMode != true;
            SetScenesMessage(string.Empty);
            _ = ReportScenes(_obs.SetStudioModeAsync(enable));
        }

        [UIAction("TransitionClicked")]
        private void TransitionClicked()
        {
            if (!CanAct || _obs.Snapshot.StudioMode != true) return;
            SetScenesMessage(string.Empty);
            _ = ReportScenes(_obs.TriggerTransitionAsync());
        }

        private async Task ReportScenes(Task<ObsActionResult> task)
        {
            var result = await task.ConfigureAwait(false);
            if (result.Success) return; // the new state arrives via OBS events
            await MainThread.Run(() => SetScenesMessage(Error(_loc.Get(result.ErrorKey ?? "error.request_failed")))).ConfigureAwait(false);
        }

        private void SetPreviewScene(ObsScene scene)
        {
            SetScenesMessage(string.Empty);
            _ = ReportScenes(_obs.SetPreviewSceneAsync(scene));
        }

        // ================= settings =================

        [UIValue("PauseMenuEnabled")]
        private bool PauseMenuEnabled
        {
            get => _config.Current.PauseMenu.Enabled;
            set
            {
                _config.Current.PauseMenu.Enabled = value;
                SaveDisplay();
            }
        }

        [UIObject("tglModEnabled")] private GameObject? _tglModEnabled = null;

        private bool ModOn => _config.Current.Enabled;

        [UIValue("ModEnabled")]
        private bool ModEnabled
        {
            get => _config.Current.Enabled;
            set
            {
                if (value == _config.Current.Enabled) return;
                _config.Current.Enabled = value;
                _config.Save();
                if (!value)
                {
                    // Only the connection is closed; nothing is changed in OBS (stream/recording keep running).
                    _ = _connection.DisconnectAsync();
                    _ = _sb.ApplyEnabledAsync();
                    SetSettingsMessage(Warn(_loc.Get("settings.mod_off")));
                }
                else
                {
                    SetSettingsMessage(Color(Green, _loc.Get("settings.mod_on")));
                    if (_config.Current.Obs.AutoConnect) _connection.Connect();
                    _ = _sb.ApplyEnabledAsync();
                }
                RefreshAll();
            }
        }

        [UIObject("btnPauseReset")] private GameObject? _btnPauseReset = null;

        [UIAction("PauseResetClicked")]
        private void PauseResetClicked()
        {
            _config.Current.PauseMenu.Position = null;
            _config.Current.PauseMenu.Rotation = null;
            _config.Current.Hud.Position = null;
            _config.Current.Hud.Rotation = null;
            _config.Current.PauseMenu.MenuPosition = null;
            _config.Current.PauseMenu.MenuRotation = null;
            _config.Current.Hud.MenuPosition = null;
            _config.Current.Hud.MenuRotation = null;
            _config.Save();
            MenuOverlays.ResetPositions();
            _config.Save();
            _displayMessage = Color(Green, _loc.Get("settings.pause_position_reset"));
            NotifyPropertyChanged(nameof(DisplayMessage));
        }

        /// <summary>Connect buttons say "Connected"/"Connecting..." and are locked while that is the case.</summary>
        private void RefreshConnectButtons()
        {
            var state = _connection.State;
            string label;
            bool enabled;
            if (!ModOn) state = ObsConnectionState.Disconnected;
            switch (state)
            {
                case ObsConnectionState.Connected: label = _loc.Get("settings.connected_button"); enabled = false; break;
                case ObsConnectionState.Connecting: label = _loc.Get("state.connecting"); enabled = false; break;
                default: label = ModOn ? LblConnect : _loc.Get("settings.mod_off_short"); enabled = ModOn; break;
            }
            foreach (var b in new[] { _btnConnect1, _btnConnect2 })
            {
                SetButtonLabel(b, label);
                SetInteractable(b, enabled);
            }
        }

        // ================= labels =================

        [UIValue("LblPrivacyOn")] private string LblPrivacyOn => _loc.Get("privacy.button_on");
        [UIValue("LblSetup")] private string LblSetup => _loc.Get("privacy.setup");
        [UIValue("LblRun")] private string LblRun => _loc.Get("actions.run");
        [UIValue("LblFavorite")] private string LblFavorite => _loc.Get("actions.favorite");
        [UIValue("LblUp")] private string LblUp => _loc.Get("actions.up");
        [UIValue("LblDown")] private string LblDown => _loc.Get("actions.down");
        [UIValue("LblDelete")] private string LblDelete => _loc.Get("actions.delete");
        [UIValue("LblNewAction")] private string LblNewAction => _loc.Get("actions.new");
        [UIValue("LblName")] private string LblName => _loc.Get("actions.name");
        [UIValue("LblRemove")] private string LblRemove => _loc.Get("actions.remove");
        [UIValue("LblStepType")] private string LblStepType => _loc.Get("actions.field_type");
        [UIValue("LblStepMode")] private string LblStepMode => _loc.Get("actions.field_mode");
        [UIValue("LblStepItem")] private string LblStepItem => _loc.Get("actions.field_source");
        [UIValue("LblAddStep")] private string LblAddStep => _loc.Get("actions.add_step");
        [UIValue("LblSave")] private string LblSave => _loc.Get("actions.save");
        [UIValue("LblBack")] private string LblBack => _loc.Get("actions.back");
        [UIValue("LblPrivacyScene")] private string LblPrivacyScene => _loc.Get("actions.field_scene");
        [UIValue("LblPrivacyRestore")] private string LblPrivacyRestore => _loc.Get("privacy.restore_on");
        [UIValue("LblPrivInput")] private string LblPrivInput => _loc.Get("actions.field_input");
        [UIValue("LblPrivItemScene")] private string LblPrivItemScene => _loc.Get("actions.field_scene");
        [UIValue("LblPrivAddInput")] private string LblPrivAddInput => _loc.Get("privacy.add_input");
        [UIValue("LblPrivAddItem")] private string LblPrivAddItem => _loc.Get("privacy.add_item");
        [UIValue("LblStudioOn")] private string LblStudioOn => _loc.Get("studio.on");
        [UIValue("LblTransition")] private string LblTransition => _loc.Get("studio.transition");
        [UIValue("LblPauseMenu")] private string LblPauseMenu => _loc.Get("settings.pause_menu");
        [UIValue("LblModEnabled")] private string LblModEnabled => _loc.Get("settings.mod_enabled");
        [UIValue("HintModEnabled")] private string HintModEnabled => _loc.Get("settings.mod_enabled_hint");
        [UIValue("LblObsWebSocket")] private string LblObsWebSocket => _loc.Get("dash.obs_websocket");
        [UIValue("LblPausePosition")] private string LblPausePosition => _loc.Get("settings.pause_position");
        [UIValue("LblReset")] private string LblReset => _loc.Get("settings.reset");
        [UIValue("HintPauseMenu")] private string HintPauseMenu => _loc.Get("settings.pause_menu_hint");
    }
}

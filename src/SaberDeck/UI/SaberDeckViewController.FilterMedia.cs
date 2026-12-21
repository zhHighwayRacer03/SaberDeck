using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BeatSaberMarkupLanguage.Components;
using SaberDeck.Core.Config;
using SaberDeck.Core.Obs;
using SaberDeck.Platform;

namespace SaberDeck.UI
{
    /// <summary>Action editor: filter steps (filter on/off) and media steps (play/pause/stop/restart).
    /// The lists are loaded from OBS when the step type is chosen (and again with "Reload").</summary>
    internal partial class SaberDeckViewController
    {
        private IReadOnlyList<ObsFilterTarget>? _filterTargets;
        private IReadOnlyList<ObsMediaInput>? _mediaInputs;
        private bool _loadingObsLists;

        private ObsFilterTarget? StepFilter => _filterTargets == null || _filterTargets.Count == 0 ? null : _filterTargets[Mod(_stepTargetIndex, _filterTargets.Count)];
        private ObsMediaInput? StepMedia => _mediaInputs == null || _mediaInputs.Count == 0 ? null : _mediaInputs[Mod(_stepTargetIndex, _mediaInputs.Count)];

        /// <summary>Called when the step type changes: loads the filter / media list once per editor session.</summary>
        private void EnsureObsLists()
        {
            var t = CurrentStepType;
            if (t == QuickStepTypes.Filter && _filterTargets == null) _ = LoadObsListsAsync(filters: true);
            if (t == QuickStepTypes.Media && _mediaInputs == null) _ = LoadObsListsAsync(filters: false);
        }

        private async Task LoadObsListsAsync(bool filters)
        {
            if (_loadingObsLists || !CanAct) return;
            _loadingObsLists = true;
            await MainThread.Run(() => SetEditorMessage(Color(Yellow, _loc.Get(filters ? "filters.loading" : "media.loading"))));
            string? error = null;
            try
            {
                if (filters) _filterTargets = await _obs.LoadFilterTargetsAsync().ConfigureAwait(false);
                else _mediaInputs = await _obs.LoadMediaInputsAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _log.Debug("Loading " + (filters ? "filters" : "media sources") + " failed: " + ex.Message);
                error = ObsErrorKeys.FromException(ex);
            }
            finally
            {
                _loadingObsLists = false;
            }
            await MainThread.Run(() =>
            {
                RefreshBuilder();
                if (error != null) SetEditorMessage(Error(_loc.Get(error)));
                else if (filters && _filterTargets!.Count == 0) SetEditorMessage(Warn(_loc.Get("filters.none")));
                else if (!filters && _mediaInputs!.Count == 0) SetEditorMessage(Warn(_loc.Get("media.none")));
            });
        }

        private string StepObsTargetText()
        {
            if (CurrentStepType == QuickStepTypes.Filter)
            {
                if (_filterTargets == null) return Color(Grey, _loc.Get(CanAct ? "filters.loading" : "error.not_connected"));
                var f = StepFilter;
                return f == null ? Color(Grey, _loc.Get("filters.none")) : Escape(f.Source) + Color(Grey, " / ") + Escape(f.Filter);
            }
            if (_mediaInputs == null) return Color(Grey, _loc.Get(CanAct ? "media.loading" : "error.not_connected"));
            var m = StepMedia;
            return m == null ? Color(Grey, _loc.Get("media.none")) : Escape(m.Name);
        }

        private string StepObsTargetFull()
        {
            if (CurrentStepType == QuickStepTypes.Filter)
                return StepFilter is ObsFilterTarget f ? _loc.Get("filters.field") + ": " + Escape(f.Source) + " / " + Escape(f.Filter) : string.Empty;
            return StepMedia is ObsMediaInput m ? _loc.Get("media.field") + ": " + Escape(m.Name) : string.Empty;
        }

        /// <summary>Fills the builder step; false if the target is missing.</summary>
        private bool BuildObsStep(QuickStep step)
        {
            if (step.Type == QuickStepTypes.Filter)
            {
                var f = StepFilter;
                if (f == null) return false;
                step.Source = f.Source;
                step.SourceUuid = f.SourceUuid;
                step.FilterName = f.Filter;
                return true;
            }
            var m = StepMedia;
            if (m == null) return false;
            step.Input = m.Name;
            step.InputUuid = m.Uuid;
            return true;
        }

        private void OpenObsPickList()
        {
            var filters = CurrentStepType == QuickStepTypes.Filter;
            if (!CanAct)
            {
                SetEditorMessage(Error(_loc.Get("error.not_connected")));
                return;
            }
            if ((filters && _filterTargets == null) || (!filters && _mediaInputs == null))
            {
                _ = LoadObsListsAsync(filters);
                return;
            }
            var rows = new List<CustomListTableData.CustomCellInfo>();
            if (filters)
                foreach (var f in _filterTargets!)
                    rows.Add(new CustomListTableData.CustomCellInfo(Color(Grey, Escape(f.Source) + " / ") + Escape(f.Filter) +
                        (f.Enabled ? string.Empty : Color(Grey, " (" + _loc.Get("filters.currently_off") + ")")), null, null));
            else
                foreach (var m in _mediaInputs!)
                    rows.Add(new CustomListTableData.CustomCellInfo(Escape(m.Name), null, null));
            if (rows.Count == 0)
            {
                SetEditorMessage(Warn(_loc.Get(filters ? "filters.none" : "media.none")));
                return;
            }
            ShowPickList(_loc.Get(filters ? "filters.pick_title" : "media.pick_title"), rows, Mod(_stepTargetIndex, rows.Count));
        }
    }
}

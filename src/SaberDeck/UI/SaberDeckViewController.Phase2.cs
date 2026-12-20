using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Components;
using BeatSaberMarkupLanguage.Components.Settings;
using BeatSaberMarkupLanguage.Parser;
using HMUI;
using SaberDeck.Core.Obs;
using SaberDeck.Platform;
using UnityEngine;
using UnityEngine.UI;

namespace SaberDeck.UI
{
    /// <summary>Phase 2 screens: Audio, Sources, Outputs, dashboard statistics and confirmations.</summary>
    internal sealed partial class SaberDeckViewController
    {
        [UIParams] private BSMLParserParams? _parserParams = null;

        [UIObject("tabAudio")] private GameObject? _tabAudio = null;
        [UIObject("tabSources")] private GameObject? _tabSources = null;
        [UIObject("tabOutputs")] private GameObject? _tabOutputs = null;
        [UIComponent("audioList")] private CustomListTableData? _audioList = null;
        [UIComponent("sourcesList")] private CustomListTableData? _sourcesList = null;
        [UIComponent("sldVolume")] private SliderSetting? _sldVolume = null;
        [UIObject("btnMute")] private GameObject? _btnMute = null;
        [UIObject("btnToggleSource")] private GameObject? _btnToggleSource = null;
        [UIObject("btnStream")] private GameObject? _btnStream = null;
        [UIObject("btnRecord")] private GameObject? _btnRecord = null;
        [UIObject("btnRecordPause")] private GameObject? _btnRecordPause = null;
        [UIObject("btnReplay")] private GameObject? _btnReplay = null;
        [UIObject("btnReplaySave")] private GameObject? _btnReplaySave = null;
        [UIObject("btnVirtualCam")] private GameObject? _btnVirtualCam = null;
        [UIObject("btnConfirmNo")] private GameObject? _btnConfirmNo = null;
        [UIObject("btnConfirmYes")] private GameObject? _btnConfirmYes = null;

        private string? _selectedAudioUuid;
        private string? _selectedAudioName;
        private List<ObsAudioInput> _shownAudio = new List<ObsAudioInput>();
        private string _shownAudioSignature = string.Empty;
        private string _audioMessage = string.Empty;
        private ValueThrottler<(ObsAudioInput Input, double Db)>? _volumeThrottler;
        private string? _sliderShownFor;
        private double _sliderShownDb = double.NaN;
        private DateTime _lastUserVolumeChangeUtc = DateTime.MinValue;

        private int _sourcesSceneIndex = -1; // -1 = follow the program scene
        private string? _selectedSourceKey;
        private List<ObsSceneItem> _shownSources = new List<ObsSceneItem>();
        private string _shownSourcesSignature = string.Empty;
        private string _sourcesMessage = string.Empty;

        private string _outputsMessage = string.Empty;

        /// <summary>Output actions sent to OBS but not yet confirmed: key -> (target state, sent at).
        /// While pending, the button is locked and "Starting..."/"Stopping..." is shown.</summary>
        private readonly Dictionary<string, (bool Target, DateTime SinceUtc)> _pending = new Dictionary<string, (bool, DateTime)>();
        public static readonly TimeSpan PendingTimeout = TimeSpan.FromSeconds(20);
        private ObsOutputAction? _pendingConfirm;
        private string _confirmTitle = string.Empty;
        private string _confirmText = string.Empty;

        // ---------------- shared ----------------

        private void RefreshPhase2()
        {
            RefreshAudioList();
            RefreshSourcesList();
            RefreshOutputButtons();
            RefreshPhase2Texts();
        }

        private void RefreshPhase2Texts()
        {
            RefreshOutputButtons();
            foreach (var name in new[]
                     {
                         nameof(AudioHeader), nameof(AudioSelectedName), nameof(AudioSelectedState), nameof(AudioMessage),
                         nameof(SourcesSceneLabel), nameof(SourceSelectedName), nameof(SourceSelectedState), nameof(SourcesMessage),
                         nameof(OutStreamState), nameof(OutRecordState), nameof(OutReplayState), nameof(OutVirtualCamState), nameof(OutputsMessage),
                     })
                NotifyPropertyChanged(name);
        }

        private void ApplyLanguagePhase2()
        {
            SetButtonLabel(_btnConfirmNo, LblCancel);
            SetButtonLabel(_btnConfirmYes, LblConfirmYes);
            foreach (var name in new[] { nameof(LblOutStream), nameof(LblOutRecord), nameof(LblOutReplay), nameof(LblOutVirtualCam), nameof(LblVolume) })
                NotifyPropertyChanged(name);
            _shownAudioSignature = string.Empty;
            _shownSourcesSignature = string.Empty;
            _audioMessage = _sourcesMessage = _outputsMessage = string.Empty;
            if (_sldVolume != null) _sldVolume.ReceiveValue(); // re-run the dB formatter
        }

        private bool CanAct => _connection.State == ObsConnectionState.Connected && !_obs.Snapshot.IsStale;

        private static void SetInteractable(GameObject? go, bool value)
        {
            if (go == null) return;
            var button = go.GetComponent<Button>() ?? go.GetComponentInChildren<Button>(true);
            if (button != null) button.interactable = value;
        }

        // ---------------- dashboard statistics ----------------

        private string StatsText(ObsSnapshot snap)
        {
            var s = snap.Stats;
            var na = _loc.Get("dash.none");
            if (s == null || snap.IsStale) return Color(Grey, _loc.Get("stats.header") + ": " + na);
            var ci = _loc.Culture;
            var fps = s.ActiveFps?.ToString("0.0", ci) ?? na;
            var cpu = s.CpuUsage != null ? s.CpuUsage.Value.ToString("0.0", ci) + " %" : na;
            var kbps = s.StreamKbps != null ? s.StreamKbps.Value.ToString("0", ci) + " kbit/s" : na;
            var sb = new StringBuilder();
            sb.Append(Color(Grey, _loc.Get("stats.header") + ": "))
              .Append("FPS ").Append(fps).Append("  |  CPU ").Append(cpu).Append("  |  ").Append(_loc.Get("stats.bitrate")).Append(' ').Append(kbps)
              .Append('\n')
              .Append(Color(Grey, _loc.Get("stats.skipped") + ": "))
              .Append(_loc.Get("stats.render")).Append(' ').Append(Frames(s.RenderSkippedFrames, s.RenderTotalFrames))
              .Append("  |  ").Append(_loc.Get("stats.encoding")).Append(' ').Append(Frames(s.OutputSkippedFrames, s.OutputTotalFrames));
            if (s.StreamTotalFrames != null)
                sb.Append("  |  ").Append(_loc.Get("dash.stream")).Append(' ').Append(Frames(s.StreamSkippedFrames, s.StreamTotalFrames));
            return sb.ToString();
        }

        private string Frames(long? skipped, long? total)
        {
            if (skipped == null || total == null) return _loc.Get("dash.none");
            var pct = total.Value > 0 ? skipped.Value * 100.0 / total.Value : 0;
            var text = skipped.Value.ToString(CultureInfo.InvariantCulture) + " (" + pct.ToString("0.0", _loc.Culture) + " %)";
            return skipped.Value > 0 ? Color(Yellow, text) : text;
        }

        // ---------------- audio ----------------

        [UIValue("AudioHeader")]
        private string AudioHeader
        {
            get
            {
                var snap = _obs.Snapshot;
                var header = "<b>" + _loc.Get("audio.header") + "</b>";
                if (snap.IsStale) return header + "  " + Warn(_loc.Get("dash.stale"));
                if (snap.AudioLoaded && snap.AudioInputs.Count == 0) return header + "  " + Color(Grey, _loc.Get("audio.empty"));
                if (!ShowAll && snap.AudioLoaded && VisibleAudioInputs.Count == 0) return header + "  " + Color(Grey, _loc.Get("filter.none_in_scene"));
                return header;
            }
        }

        private ObsAudioInput? SelectedAudio =>
            _obs.Snapshot.AudioInputs.FirstOrDefault(i => i.Matches(_selectedAudioName, _selectedAudioUuid));

        private static string FormatDbValue(double db, CultureInfo ci) =>
            db <= -59.95 ? "-inf dB" : db.ToString("0.0", ci) + " dB";

        private void RefreshAudioList()
        {
            if (_audioList == null) return;
            var snap = _obs.Snapshot;
            var visible = VisibleAudioInputs;
            var sig = ShowAll + "|" + string.Join("\u0001", visible.Select(i => i.Name + (i.Muted ? "M" : "") + i.VolumeDb.ToString("0.0", CultureInfo.InvariantCulture)))
                      + "|" + snap.IsStale + "|" + _selectedAudioName + "|" + _loc.CurrentLanguage;
            if (sig != _shownAudioSignature)
            {
                _shownAudioSignature = sig;
                _shownAudio = visible.ToList();
                var data = new List<CustomListTableData.CustomCellInfo>(_shownAudio.Count);
                foreach (var input in _shownAudio)
                {
                    var name = Escape(input.Name);
                    var state = input.Muted ? Color(Red, "[" + _loc.Get("audio.muted_short") + "] ") : string.Empty;
                    var text = state + name + "  " + Color(Grey, FormatDbValue(input.VolumeDb, _loc.Culture));
                    if (input.Matches(_selectedAudioName, _selectedAudioUuid)) text = "<b>> </b>" + text;
                    if (snap.IsStale) text = Color(Grey, text);
                    data.Add(new CustomListTableData.CustomCellInfo(text, null, null));
                }
                _audioList.Data = data;
                _audioList.TableView.ReloadDataKeepingPosition();
            }
            var selected = SelectedAudio;
            SetButtonLabel(_btnMute, selected != null && selected.Muted ? _loc.Get("audio.unmute") : _loc.Get("audio.mute"));
            SetInteractable(_btnMute, selected != null && CanAct);
            if (_sldVolume != null)
            {
                _sldVolume.Interactable = selected != null && CanAct;
                // Reflect changes made in OBS, but never fight the user while they are dragging the slider.
                var key = selected == null ? null : selected.Uuid ?? selected.Name;
                var db = selected?.VolumeDb ?? double.NaN;
                var userDragging = (DateTime.UtcNow - _lastUserVolumeChangeUtc).TotalMilliseconds < 600;
                if (key != _sliderShownFor || (!userDragging && !(Math.Abs(db - _sliderShownDb) < 0.05)))
                {
                    _sliderShownFor = key;
                    _sliderShownDb = db;
                    _sldVolume.ReceiveValue();
                }
            }
        }

        [UIAction("AudioSelected")]
        private void AudioSelected(TableView tableView, int row)
        {
            tableView.ClearSelection();
            if (row < 0 || row >= _shownAudio.Count) return;
            _selectedAudioName = _shownAudio[row].Name;
            _selectedAudioUuid = _shownAudio[row].Uuid;
            _audioMessage = string.Empty;
            RefreshPhase2();
        }

        [UIValue("AudioSelectedName")]
        private string AudioSelectedName => SelectedAudio is ObsAudioInput i ? "<b>" + Escape(i.Name) + "</b>" : Color(Grey, _loc.Get("audio.select_hint"));

        [UIValue("AudioSelectedState")]
        private string AudioSelectedState
        {
            get
            {
                var i = SelectedAudio;
                if (i == null) return string.Empty;
                return i.Muted ? Color(Red, _loc.Get("audio.state_muted")) : Color(Green, _loc.Get("audio.state_live"));
            }
        }

        [UIValue("AudioMessage")] private string AudioMessage => _audioMessage;
        [UIValue("LblMute")] private string LblMute => _loc.Get("audio.mute");
        [UIValue("LblVolume")] private string LblVolume => _loc.Get("audio.volume");

        [UIAction("MuteClicked")]
        private void MuteClicked()
        {
            var input = SelectedAudio;
            if (input == null) return;
            if (!CanAct)
            {
                _audioMessage = Error(_loc.Get("error.not_connected"));
                NotifyPropertyChanged(nameof(AudioMessage));
                return;
            }
            _ = RunAndReport(_obs.ToggleMuteAsync(input), m => { _audioMessage = m; NotifyPropertyChanged(nameof(AudioMessage)); });
        }

        /// <summary>Slider position in dB (-60 = -inf). Reading follows OBS; writing is throttled.</summary>
        [UIValue("VolumeSlider")]
        private float VolumeSlider
        {
            get
            {
                var i = SelectedAudio;
                if (i == null) return -60f;
                return (float)Math.Max(-60, Math.Min(6, i.VolumeDb));
            }
            set
            {
                var i = SelectedAudio;
                if (i == null || !CanAct) return;
                var current = Math.Max(-60, Math.Min(6, i.VolumeDb));
                if (Math.Abs(value - current) < 0.05) return; // echo of an OBS update, not a user change
                var db = value <= -59.95f ? -100.0 : value;
                _lastUserVolumeChangeUtc = DateTime.UtcNow;
                _sliderShownDb = value;
                _volumeThrottler ??= new ValueThrottler<(ObsAudioInput, double)>(TimeSpan.FromMilliseconds(100), async x =>
                {
                    var result = await _obs.SetVolumeDbAsync(x.Item1, x.Item2).ConfigureAwait(false);
                    if (!result.Success)
                        await MainThread.Run(() => { _audioMessage = Error(_loc.Get(result.ErrorKey ?? "error.request_failed")); NotifyPropertyChanged(nameof(AudioMessage)); }).ConfigureAwait(false);
                });
                _volumeThrottler.Submit((i, db));
            }
        }

        [UIAction("FormatDb")]
        private string FormatDb(float value) => FormatDbValue(value, _loc.Culture);

        // ---------------- sources ----------------

        private ObsScene? SourcesChosenScene
        {
            get
            {
                var scenes = _obs.Snapshot.Scenes;
                return _sourcesSceneIndex >= 0 && _sourcesSceneIndex < scenes.Count ? scenes[_sourcesSceneIndex] : null;
            }
        }

        [UIAction("SourcesScenePrev")] private void SourcesScenePrev() => CycleSourcesScene(-1);
        [UIAction("SourcesSceneNext")] private void SourcesSceneNext() => CycleSourcesScene(+1);

        private void CycleSourcesScene(int direction)
        {
            if (!ShowAll) return; // "current scene" filter: always the program scene
            var count = _obs.Snapshot.Scenes.Count;
            // positions: -1 (program scene), 0..count-1
            var pos = _sourcesSceneIndex + direction;
            if (pos < -1) pos = count - 1;
            if (pos >= count) pos = -1;
            _sourcesSceneIndex = pos;
            _selectedSourceKey = null;
            _sourcesMessage = string.Empty;
            _obs.SelectSourcesScene(SourcesChosenScene);
            RefreshPhase2();
        }

        [UIValue("SourcesSceneLabel")]
        private string SourcesSceneLabel
        {
            get
            {
                var snap = _obs.Snapshot;
                var chosen = SourcesChosenScene;
                var name = chosen != null
                    ? Escape(chosen.Name)
                    : _loc.Format("sources.program_scene", Escape(snap.CurrentProgramScene ?? _loc.Get("dash.none")));
                var stale = snap.IsStale ? "  " + Warn("!") : string.Empty;
                return "<b>" + _loc.Get("sources.scene") + ":</b> " + name + stale;
            }
        }

        private ObsSceneItem? SelectedSource => _obs.Snapshot.SceneItems.FirstOrDefault(i => i.Key == _selectedSourceKey);

        private void RefreshSourcesList()
        {
            if (_sourcesList == null) return;
            var snap = _obs.Snapshot;
            var sig = (snap.SourcesSceneName ?? "") + "|" + string.Join("\u0001", snap.SceneItems.Select(i => i.Key + i.SourceName + (i.Enabled ? "1" : "0")))
                      + "|" + snap.IsStale + "|" + _selectedSourceKey + "|" + _loc.CurrentLanguage;
            if (sig != _shownSourcesSignature)
            {
                _shownSourcesSignature = sig;
                _shownSources = snap.SceneItems.ToList();
                var data = new List<CustomListTableData.CustomCellInfo>(_shownSources.Count);
                foreach (var item in _shownSources)
                {
                    var state = item.Enabled ? Color(Green, "[" + _loc.Get("sources.on") + "]") : Color(Grey, "[" + _loc.Get("sources.off") + "]");
                    var indent = item.Depth > 0 ? "    " : string.Empty;
                    var kind = item.IsGroup ? Color(Grey, " (" + _loc.Get("sources.group") + ")") : item.IsScene ? Color(Grey, " (" + _loc.Get("sources.nested_scene") + ")") : string.Empty;
                    var text = indent + state + " " + Escape(item.SourceName) + kind;
                    if (item.Key == _selectedSourceKey) text = "<b>> </b>" + text;
                    if (snap.IsStale) text = Color(Grey, text);
                    data.Add(new CustomListTableData.CustomCellInfo(text, null, null));
                }
                _sourcesList.Data = data;
                _sourcesList.TableView.ReloadDataKeepingPosition();
            }
            var selected = SelectedSource;
            SetButtonLabel(_btnToggleSource, selected != null && selected.Enabled ? _loc.Get("sources.hide") : _loc.Get("sources.show"));
            SetInteractable(_btnToggleSource, selected != null && CanAct);
        }

        [UIAction("SourceSelected")]
        private void SourceSelected(TableView tableView, int row)
        {
            tableView.ClearSelection();
            if (row < 0 || row >= _shownSources.Count) return;
            _selectedSourceKey = _shownSources[row].Key;
            _sourcesMessage = string.Empty;
            RefreshPhase2();
        }

        [UIValue("SourceSelectedName")]
        private string SourceSelectedName => SelectedSource is ObsSceneItem i ? "<b>" + Escape(i.SourceName) + "</b>" : Color(Grey, _loc.Get("sources.select_hint"));

        [UIValue("SourceSelectedState")]
        private string SourceSelectedState
        {
            get
            {
                var i = SelectedSource;
                if (i == null) return string.Empty;
                return i.Enabled ? Color(Green, _loc.Get("sources.visible")) : Color(Grey, _loc.Get("sources.hidden"));
            }
        }

        [UIValue("SourcesMessage")] private string SourcesMessage => _sourcesMessage;
        [UIValue("LblToggleSource")] private string LblToggleSource => _loc.Get("sources.show");

        [UIAction("ToggleSourceClicked")]
        private void ToggleSourceClicked()
        {
            var item = SelectedSource;
            if (item == null) return;
            if (!CanAct)
            {
                _sourcesMessage = Error(_loc.Get("error.not_connected"));
                NotifyPropertyChanged(nameof(SourcesMessage));
                return;
            }
            _ = RunAndReport(_obs.SetSceneItemEnabledAsync(item, !item.Enabled), m => { _sourcesMessage = m; NotifyPropertyChanged(nameof(SourcesMessage)); });
        }

        // ---------------- outputs ----------------

        [UIValue("LblOutStream")] private string LblOutStream => _loc.Get("dash.stream");
        [UIValue("LblOutRecord")] private string LblOutRecord => _loc.Get("dash.record");
        [UIValue("LblOutReplay")] private string LblOutReplay => _loc.Get("outputs.replay");
        [UIValue("LblOutVirtualCam")] private string LblOutVirtualCam => _loc.Get("outputs.virtualcam");
        [UIValue("LblStart")] private string LblStart => _loc.Get("outputs.start");
        [UIValue("LblPause")] private string LblPause => _loc.Get("outputs.pause");
        [UIValue("LblSaveReplay")] private string LblSaveReplay => _loc.Get("outputs.save_replay");
        [UIValue("OutputsMessage")] private string OutputsMessage => _outputsMessage;

        [UIValue("OutStreamState")] private string OutStreamState => _obs.Snapshot.IsStale ? Warn(_loc.Get("dash.unknown")) : StreamText(_obs.Snapshot);
        [UIValue("OutRecordState")] private string OutRecordState => _obs.Snapshot.IsStale ? Warn(_loc.Get("dash.unknown")) : RecordText(_obs.Snapshot);
        [UIValue("OutReplayState")] private string OutReplayState => PendingText("replay") ?? ToggleText(_obs.Snapshot.ReplayBuffer, "outputs.replay_unavailable");
        [UIValue("OutVirtualCamState")] private string OutVirtualCamState => PendingText("vcam") ?? ToggleText(_obs.Snapshot.VirtualCam, "outputs.virtualcam_unavailable");

        private string ToggleText(ObsToggleOutput status, string unavailableKey)
        {
            if (_obs.Snapshot.IsStale || !status.Known) return Warn(_loc.Get("dash.unknown"));
            if (status.NotAvailable) return Color(Grey, _loc.Get(unavailableKey));
            return status.Active ? Color(Green, _loc.Get("outputs.active")) : Color(Grey, _loc.Get("outputs.inactive"));
        }

        private static (string Key, bool Target) PendingFor(ObsOutputAction action) => action switch
        {
            ObsOutputAction.StartStream => ("stream", true),
            ObsOutputAction.StopStream => ("stream", false),
            ObsOutputAction.StartRecord => ("record", true),
            ObsOutputAction.StopRecord => ("record", false),
            ObsOutputAction.PauseRecord => ("pause", true),
            ObsOutputAction.ResumeRecord => ("pause", false),
            ObsOutputAction.StartReplayBuffer => ("replay", true),
            ObsOutputAction.StopReplayBuffer => ("replay", false),
            ObsOutputAction.SaveReplayBuffer => ("replaySave", true),
            ObsOutputAction.StartVirtualCam => ("vcam", true),
            ObsOutputAction.StopVirtualCam => ("vcam", false),
            _ => ("other", true),
        };

        private static bool Reached(string key, bool target, ObsSnapshot snap) => key switch
        {
            "stream" => snap.Stream.Active == target,
            "record" => snap.Record.Active == target,
            "pause" => snap.Record.Paused == target || !snap.Record.Active,
            "replay" => snap.ReplayBuffer.Active == target,
            "vcam" => snap.VirtualCam.Active == target,
            _ => false, // replaySave: cleared by the ReplayBufferSaved event
        };

        /// <summary>Removes confirmed entries; entries OBS never confirmed time out with a hint.</summary>
        private void UpdatePending()
        {
            if (_pending.Count == 0) return;
            var snap = _obs.Snapshot;
            foreach (var key in _pending.Keys.ToList())
            {
                var (target, since) = _pending[key];
                if (Reached(key, target, snap))
                {
                    _pending.Remove(key);
                }
                else if (DateTime.UtcNow - since > PendingTimeout || snap.IsStale)
                {
                    _pending.Remove(key);
                    if (!snap.IsStale)
                        SetOutputsMessage(Warn(_loc.Format("outputs.no_confirmation", (int)PendingTimeout.TotalSeconds)));
                }
            }
        }

        private bool IsPending(string key) => _pending.ContainsKey(key);

        /// <summary>Text shown instead of the state while an action waits for OBS.</summary>
        private string? PendingText(string key)
        {
            if (!_pending.TryGetValue(key, out var p)) return null;
            var textKey = key switch
            {
                "pause" => p.Target ? "outputs.pausing" : "outputs.resuming",
                _ => p.Target ? "outputs.starting" : "outputs.stopping",
            };
            return Color(Yellow, _loc.Get(textKey));
        }

        private void RefreshOutputButtons()
        {
            UpdatePending();
            var snap = _obs.Snapshot;
            var can = CanAct;
            const string Wait = "...";
            SetButtonLabel(_btnStream, IsPending("stream") ? Wait : snap.Stream.Active ? _loc.Get("outputs.stop") : _loc.Get("outputs.start"));
            SetInteractable(_btnStream, can && snap.Stream.Known && !IsPending("stream"));
            SetButtonLabel(_btnRecord, IsPending("record") ? Wait : snap.Record.Active ? _loc.Get("outputs.stop") : _loc.Get("outputs.start"));
            SetInteractable(_btnRecord, can && snap.Record.Known && !IsPending("record") && !IsPending("pause"));
            SetButtonLabel(_btnRecordPause, IsPending("pause") ? Wait : snap.Record.Paused ? _loc.Get("outputs.resume") : _loc.Get("outputs.pause"));
            SetInteractable(_btnRecordPause, can && snap.Record.Active && !IsPending("pause") && !IsPending("record"));
            SetButtonLabel(_btnReplay, IsPending("replay") ? Wait : snap.ReplayBuffer.Active ? _loc.Get("outputs.stop") : _loc.Get("outputs.start"));
            SetInteractable(_btnReplay, can && snap.ReplayBuffer.Known && !snap.ReplayBuffer.NotAvailable && !IsPending("replay"));
            SetButtonLabel(_btnReplaySave, IsPending("replaySave") ? Wait : _loc.Get("outputs.save_replay"));
            SetInteractable(_btnReplaySave, can && snap.ReplayBuffer.Active && !IsPending("replaySave"));
            SetButtonLabel(_btnVirtualCam, IsPending("vcam") ? Wait : snap.VirtualCam.Active ? _loc.Get("outputs.stop") : _loc.Get("outputs.start"));
            SetInteractable(_btnVirtualCam, can && snap.VirtualCam.Known && !snap.VirtualCam.NotAvailable && !IsPending("vcam"));
        }

        [UIAction("StreamClicked")]
        private void StreamClicked() =>
            Ask(_obs.Snapshot.Stream.Active ? ObsOutputAction.StopStream : ObsOutputAction.StartStream);

        [UIAction("RecordClicked")]
        private void RecordClicked()
        {
            if (_obs.Snapshot.Record.Active) Ask(ObsOutputAction.StopRecord);
            else RunOutput(ObsOutputAction.StartRecord);
        }

        [UIAction("RecordPauseClicked")]
        private void RecordPauseClicked() =>
            RunOutput(_obs.Snapshot.Record.Paused ? ObsOutputAction.ResumeRecord : ObsOutputAction.PauseRecord);

        [UIAction("ReplayClicked")]
        private void ReplayClicked() =>
            RunOutput(_obs.Snapshot.ReplayBuffer.Active ? ObsOutputAction.StopReplayBuffer : ObsOutputAction.StartReplayBuffer);

        [UIAction("ReplaySaveClicked")]
        private void ReplaySaveClicked()
        {
            SetOutputsMessage(Color(Yellow, _loc.Get("outputs.saving_replay")));
            RunOutput(ObsOutputAction.SaveReplayBuffer, keepMessageOnSuccess: true);
        }

        [UIAction("VirtualCamClicked")]
        private void VirtualCamClicked() =>
            RunOutput(_obs.Snapshot.VirtualCam.Active ? ObsOutputAction.StopVirtualCam : ObsOutputAction.StartVirtualCam);

        private void OnReplaySaved(string path)
        {
            // Confirmed by OBS. The path is not shown, so nothing private ends up in the stream view.
            _ = MainThread.Run(() =>
            {
                _pending.Remove("replaySave");
                SetOutputsMessage(Color(Green, _loc.Get("outputs.replay_saved")));
                RefreshOutputButtons();
            });
        }

        private void SetOutputsMessage(string text)
        {
            _outputsMessage = text;
            NotifyPropertyChanged(nameof(OutputsMessage));
        }

        private void RunOutput(ObsOutputAction action, bool keepMessageOnSuccess = false)
        {
            if (!CanAct)
            {
                SetOutputsMessage(Error(_loc.Get("error.not_connected")));
                return;
            }
            var (key, target) = PendingFor(action);
            if (IsPending(key)) return; // already waiting for OBS – ignore double clicks
            _pending[key] = (target, DateTime.UtcNow);
            if (!keepMessageOnSuccess) SetOutputsMessage(string.Empty);
            RefreshOutputButtons();
            RefreshPhase2Texts();
            NotifyPropertyChanged(nameof(StatusLine));
            _ = RunOutputAsync(action, key, keepMessageOnSuccess);
        }

        private async Task RunOutputAsync(ObsOutputAction action, string key, bool keepMessageOnSuccess)
        {
            var result = await _obs.RunOutputActionAsync(action).ConfigureAwait(false);
            await MainThread.Run(() =>
            {
                if (!result.Success)
                {
                    _pending.Remove(key);
                    SetOutputsMessage(Error(_loc.Get(result.ErrorKey ?? "error.request_failed")));
                }
                else if (!keepMessageOnSuccess)
                {
                    SetOutputsMessage(string.Empty);
                }
                RefreshPhase2();
            }).ConfigureAwait(false);
        }

        // ---------------- confirmation ----------------

        [UIValue("ConfirmTitle")] private string ConfirmTitle => _confirmTitle;
        [UIValue("ConfirmText")] private string ConfirmText => _confirmText;
        [UIValue("LblCancel")] private string LblCancel => _loc.Get("keyboard.cancel");
        [UIValue("LblConfirmYes")] private string LblConfirmYes => _loc.Get("confirm.yes");

        private void Ask(ObsOutputAction action)
        {
            if (!CanAct)
            {
                SetOutputsMessage(Error(_loc.Get("error.not_connected")));
                return;
            }
            _pendingConfirm = action;
            _pendingConfirmCallback = null;
            var key = action switch
            {
                ObsOutputAction.StartStream => "confirm.start_stream",
                ObsOutputAction.StopStream => "confirm.stop_stream",
                ObsOutputAction.StopRecord => "confirm.stop_record",
                _ => "confirm.generic",
            };
            _confirmTitle = "<b>" + _loc.Get(key) + "</b>";
            _confirmText = _loc.Get(key + "_text");
            NotifyPropertyChanged(nameof(ConfirmTitle));
            NotifyPropertyChanged(nameof(ConfirmText));
            _parserParams?.EmitEvent("confirm-show");
        }

        /// <summary>Same confirmation dialog for non-output actions (delete quick action, leave privacy mode).</summary>
        private void AskCustom(string title, string text, Action onYes)
        {
            _pendingConfirm = null;
            _pendingConfirmCallback = onYes;
            _confirmTitle = "<b>" + title + "</b>";
            _confirmText = text;
            NotifyPropertyChanged(nameof(ConfirmTitle));
            NotifyPropertyChanged(nameof(ConfirmText));
            _parserParams?.EmitEvent("confirm-show");
        }

        private Action? _pendingConfirmCallback;

        [UIAction("ConfirmNo")]
        private void ConfirmNo()
        {
            _pendingConfirm = null;
            _pendingConfirmCallback = null;
            _parserParams?.EmitEvent("confirm-hide");
        }

        [UIAction("ConfirmYes")]
        private void ConfirmYes()
        {
            var action = _pendingConfirm;
            var callback = _pendingConfirmCallback;
            _pendingConfirm = null;
            _pendingConfirmCallback = null;
            _parserParams?.EmitEvent("confirm-hide");
            if (action != null) RunOutput(action.Value);
            else callback?.Invoke();
        }

        // ---------------- helpers ----------------

        /// <summary>Runs an OBS action and shows an error if it fails. Success is not announced here: the new state is
        /// shown once OBS confirms it via its events.</summary>
        private async Task RunAndReport(Task<ObsActionResult> action, Action<string> setMessage, bool keepMessageOnSuccess = false)
        {
            var result = await action.ConfigureAwait(false);
            if (result.Success && keepMessageOnSuccess) return;
            await MainThread.Run(() =>
            {
                setMessage(result.Success ? string.Empty : Error(_loc.Get(result.ErrorKey ?? "error.request_failed")));
                RefreshPhase2();
            }).ConfigureAwait(false);
        }
    }
}

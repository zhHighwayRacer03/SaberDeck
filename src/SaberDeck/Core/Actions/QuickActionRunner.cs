using System;
using System.Threading;
using System.Threading.Tasks;
using SaberDeck.Core.Config;
using SaberDeck.Core.Logging;
using SaberDeck.Core.Obs;

namespace SaberDeck.Core.Actions
{
    public sealed class QuickActionResult
    {
        public bool Success { get; }
        public int StepsDone { get; }
        public int StepCount { get; }
        /// <summary>0-based index of the failed step, -1 if none.</summary>
        public int FailedStep { get; }
        public string? ErrorKey { get; }

        public QuickActionResult(bool success, int stepsDone, int stepCount, int failedStep, string? errorKey)
        {
            Success = success;
            StepsDone = stepsDone;
            StepCount = stepCount;
            FailedStep = failedStep;
            ErrorKey = errorKey;
        }
    }

    /// <summary>Runs the steps of a quick action one after another. Each step must be confirmed by OBS
    /// (read-back or event) within a time limit; the action stops at the first failing step.</summary>
    public sealed class QuickActionRunner
    {
        public static TimeSpan ReplayConfirmTimeout = TimeSpan.FromSeconds(6);
        /// <summary>Starting a stream can take a while (connecting to the service).</summary>
        public static TimeSpan OutputConfirmTimeout = TimeSpan.FromSeconds(20);

        private async Task<string?> OutputAndWait(ObsOutputAction action, Func<ObsSnapshot, bool> confirmed, TimeSpan? timeout = null)
        {
            var obs = _p.Controller;
            var r = await obs.RunOutputActionAsync(action).ConfigureAwait(false);
            if (!r.Success) return r.ErrorKey;
            return await obs.WaitForAsync(confirmed, timeout ?? TimeSpan.FromSeconds(8)).ConfigureAwait(false) ? null : "error.not_confirmed";
        }

        private readonly ObsPrimitives _p;

        /// <summary>Set by the Streamer.bot bridge: runs a Streamer.bot action, returns null or an error key.</summary>
        public Func<string?, string?, Task<string?>>? StreamerBotAction { get; set; }
        private readonly ILog _log;
        // Several different actions may run at the same time (e.g. one with a long wait); the same action only once.
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> _running =
            new System.Collections.Concurrent.ConcurrentDictionary<string, byte>();

        public QuickActionRunner(ObsPrimitives primitives, ILog log)
        {
            _p = primitives;
            _log = log;
        }

        public bool IsRunning(QuickActionConfig action) => _running.ContainsKey(action.Id);

        public async Task<QuickActionResult> RunAsync(QuickActionConfig action)
        {
            if (!_running.TryAdd(action.Id, 0))
                return new QuickActionResult(false, 0, action.Steps.Count, -1, "error.action_busy");
            try
            {
                if (action.Steps.Count == 0) return new QuickActionResult(false, 0, 0, -1, "error.action_empty");
                for (int i = 0; i < action.Steps.Count; i++)
                {
                    string? error;
                    try
                    {
                        error = await RunStepAsync(action.Steps[i]).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        error = ObsErrorKeys.FromException(ex);
                    }
                    if (error != null)
                    {
                        _log.Info("Quick action '" + action.Name + "' stopped at step " + (i + 1) + ": " + error);
                        return new QuickActionResult(false, i, action.Steps.Count, i, error);
                    }
                }
                return new QuickActionResult(true, action.Steps.Count, action.Steps.Count, -1, null);
            }
            finally
            {
                _running.TryRemove(action.Id, out _);
            }
        }

        private async Task<string?> RunStepAsync(QuickStep step)
        {
            var obs = _p.Controller;
            switch (step.Type)
            {
                case QuickStepTypes.Scene:
                {
                    var scene = _p.FindScene(step.Scene, step.SceneUuid);
                    if (scene == null) return "error.not_found";
                    return await _p.SwitchSceneAsync(scene).ConfigureAwait(false);
                }
                case QuickStepTypes.Mute:
                {
                    if (string.IsNullOrEmpty(step.Input) && string.IsNullOrEmpty(step.InputUuid)) return "error.not_found";
                    bool target;
                    if (step.Mode == "mute") target = true;
                    else if (step.Mode == "unmute") target = false;
                    else target = !await _p.GetMutedAsync(step.Input, step.InputUuid).ConfigureAwait(false);
                    return await _p.SetMutedAsync(step.Input, step.InputUuid, target).ConfigureAwait(false);
                }
                case QuickStepTypes.Source:
                {
                    if (string.IsNullOrEmpty(step.Scene)) return "error.not_found";
                    var id = await _p.ResolveItemIdAsync(step.Scene!, step.SceneUuid, step.ItemId, step.Source).ConfigureAwait(false);
                    bool target;
                    if (step.Mode == "show") target = true;
                    else if (step.Mode == "hide") target = false;
                    else target = !await _p.GetItemEnabledAsync(step.Scene!, step.SceneUuid, id).ConfigureAwait(false);
                    return await _p.SetItemEnabledAsync(step.Scene!, step.SceneUuid, id, target).ConfigureAwait(false);
                }
                case QuickStepTypes.SaveReplay:
                {
                    var snap = obs.Snapshot;
                    if (snap.ReplayBuffer.NotAvailable) return "error.replay_disabled";
                    if (step.Mode == "save")
                    {
                        if (!snap.ReplayBuffer.Active) return "error.output_not_running";
                        var saved = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                        Action<string> handler = _ => saved.TrySetResult(true);
                        obs.ReplaySaved += handler;
                        try
                        {
                            var r = await obs.RunOutputActionAsync(ObsOutputAction.SaveReplayBuffer).ConfigureAwait(false);
                            if (!r.Success) return r.ErrorKey;
                            var done = await Task.WhenAny(saved.Task, Task.Delay(ReplayConfirmTimeout)).ConfigureAwait(false);
                            return done == saved.Task ? null : "error.not_confirmed";
                        }
                        finally
                        {
                            obs.ReplaySaved -= handler;
                        }
                    }
                    var start = step.Mode == "start" || (step.Mode == "toggle" && !snap.ReplayBuffer.Active);
                    if (start == snap.ReplayBuffer.Active) return null;
                    return await OutputAndWait(start ? ObsOutputAction.StartReplayBuffer : ObsOutputAction.StopReplayBuffer,
                        s => s.ReplayBuffer.Active == start).ConfigureAwait(false);
                }
                case QuickStepTypes.Record:
                {
                    var rec = obs.Snapshot.Record;
                    switch (step.Mode)
                    {
                        case "start":
                        case "stop":
                        case "toggle":
                        {
                            var start = step.Mode == "start" || (step.Mode == "toggle" && !rec.Active);
                            if (start == rec.Active) return null;
                            return await OutputAndWait(start ? ObsOutputAction.StartRecord : ObsOutputAction.StopRecord,
                                s => s.Record.Active == start).ConfigureAwait(false);
                        }
                        default:
                        {
                            if (!rec.Active) return "error.output_not_running";
                            bool pause = step.Mode == "pause" || (step.Mode == "pause_toggle" && !rec.Paused);
                            if (pause == rec.Paused) return null; // already in the wanted state
                            var r = await obs.RunOutputActionAsync(pause ? ObsOutputAction.PauseRecord : ObsOutputAction.ResumeRecord).ConfigureAwait(false);
                            return r.Success ? null : r.ErrorKey;
                        }
                    }
                }
                case QuickStepTypes.Stream:
                {
                    var live = obs.Snapshot.Stream.Active;
                    var start = step.Mode == "start" || (step.Mode == "toggle" && !live);
                    if (start == live) return null; // already in the wanted state
                    return await OutputAndWait(start ? ObsOutputAction.StartStream : ObsOutputAction.StopStream,
                        s => s.Stream.Active == start, OutputConfirmTimeout).ConfigureAwait(false);
                }
                case QuickStepTypes.VirtualCam:
                {
                    var vcam = obs.Snapshot.VirtualCam;
                    if (vcam.NotAvailable) return "error.invalid_state";
                    bool start = step.Mode == "start" || (step.Mode == "toggle" && !vcam.Active);
                    if (start == vcam.Active) return null;
                    return await OutputAndWait(start ? ObsOutputAction.StartVirtualCam : ObsOutputAction.StopVirtualCam,
                        s => s.VirtualCam.Active == start).ConfigureAwait(false);
                }
                case QuickStepTypes.Filter:
                {
                    if ((string.IsNullOrEmpty(step.Source) && string.IsNullOrEmpty(step.SourceUuid)) || string.IsNullOrEmpty(step.FilterName)) return "error.not_found";
                    bool target;
                    if (step.Mode == "on") target = true;
                    else if (step.Mode == "off") target = false;
                    else target = !await _p.GetFilterEnabledAsync(step.Source, step.SourceUuid, step.FilterName!).ConfigureAwait(false);
                    return await _p.SetFilterEnabledAsync(step.Source, step.SourceUuid, step.FilterName!, target).ConfigureAwait(false);
                }
                case QuickStepTypes.Media:
                {
                    if (string.IsNullOrEmpty(step.Input) && string.IsNullOrEmpty(step.InputUuid)) return "error.not_found";
                    return await _p.MediaActionAsync(step.Input, step.InputUuid, step.Mode).ConfigureAwait(false);
                }
                case QuickStepTypes.StreamerBot:
                {
                    var run = StreamerBotAction;
                    if (run == null) return "sb.error_not_connected";
                    if (string.IsNullOrEmpty(step.SbActionId) && string.IsNullOrEmpty(step.SbActionName)) return "error.not_found";
                    return await run(step.SbActionId, step.SbActionName).ConfigureAwait(false);
                }
                case QuickStepTypes.Delay:
                {
                    var seconds = QuickStepTypes.ParseDelay(step.Mode) ?? 1;
                    await Task.Delay(TimeSpan.FromSeconds(seconds)).ConfigureAwait(false);
                    return null;
                }
                default:
                    return "error.request_failed";
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SaberDeck.Core.Config;
using SaberDeck.Core.Logging;
using SaberDeck.Core.Obs;

namespace SaberDeck.Core.Actions
{
    public sealed class PrivacyResult
    {
        public bool Success => Failures == 0;
        public int Failures { get; }
        public int Done { get; }
        public string? FirstErrorKey { get; }
        public PrivacyResult(int done, int failures, string? firstError) { Done = done; Failures = failures; FirstErrorKey = firstError; }
    }

    /// <summary>
    /// Privacy mode: switch to the configured scene (if any), mute the configured inputs, hide the configured sources.
    /// Remembers exactly what it changed so "exit" can restore those states. Order on enter: scene first (viewers see
    /// the safe scene immediately), then audio, then sources. No guarantee that every private content is hidden –
    /// only what the user configured.
    /// </summary>
    public sealed class PrivacyService
    {
        private sealed class Remembered
        {
            public ObsScene? PreviousScene;
            public ObsScene? PrivacyScene;
            public readonly List<(InputRef Input, bool WasMuted)> Inputs = new List<(InputRef, bool)>();
            public readonly List<(ItemRef Item, int Id, bool WasEnabled)> Items = new List<(ItemRef, int, bool)>();
        }

        private readonly ObsPrimitives _p;
        private readonly Func<PrivacyConfig> _config;
        private readonly ILog _log;
        private Remembered? _remembered;
        private int _busy;

        public bool Active { get; private set; }
        public bool Busy => Volatile.Read(ref _busy) == 1;
        public event Action? Changed;

        public PrivacyService(ObsPrimitives primitives, Func<PrivacyConfig> config, ILog log)
        {
            _p = primitives;
            _config = config;
            _log = log;
        }

        public bool IsConfigured
        {
            get
            {
                var c = _config();
                return !string.IsNullOrEmpty(c.Scene) || c.MuteInputs.Count > 0 || c.HideItems.Count > 0;
            }
        }

        private void RaiseChanged()
        {
            try { Changed?.Invoke(); } catch (Exception ex) { _log.Error("Privacy Changed handler threw.", ex); }
        }

        public async Task<PrivacyResult> EnterAsync()
        {
            if (Active) return new PrivacyResult(0, 0, null);
            if (Interlocked.Exchange(ref _busy, 1) == 1) return new PrivacyResult(0, 1, "error.action_busy");
            RaiseChanged();
            var cfg = _config();
            var mem = new Remembered();
            int done = 0, failures = 0;
            string? firstError = null;
            void Fail(string? key) { failures++; firstError ??= key ?? "error.request_failed"; }
            try
            {
                if (!string.IsNullOrEmpty(cfg.Scene))
                {
                    var scene = _p.FindScene(cfg.Scene, cfg.SceneUuid);
                    if (scene == null) Fail("error.privacy_scene_missing");
                    else
                    {
                        mem.PreviousScene = _p.FindScene(_p.Controller.Snapshot.CurrentProgramScene, _p.Controller.Snapshot.CurrentProgramSceneUuid);
                        mem.PrivacyScene = scene;
                        var err = await Safe(() => _p.SwitchSceneAsync(scene)).ConfigureAwait(false);
                        if (err == null) done++; else Fail(err);
                    }
                }
                foreach (var input in cfg.MuteInputs)
                {
                    try
                    {
                        var was = await _p.GetMutedAsync(input.Name, input.Uuid).ConfigureAwait(false);
                        var err = await _p.SetMutedAsync(input.Name, input.Uuid, true).ConfigureAwait(false);
                        if (err == null) { done++; mem.Inputs.Add((input, was)); } else Fail(err);
                    }
                    catch (Exception ex) { Fail(ObsErrorKeys.FromException(ex)); }
                }
                foreach (var item in cfg.HideItems)
                {
                    try
                    {
                        var id = await _p.ResolveItemIdAsync(item.Scene, item.SceneUuid, item.ItemId, item.Source).ConfigureAwait(false);
                        var was = await _p.GetItemEnabledAsync(item.Scene, item.SceneUuid, id).ConfigureAwait(false);
                        var err = await _p.SetItemEnabledAsync(item.Scene, item.SceneUuid, id, false).ConfigureAwait(false);
                        if (err == null) { done++; mem.Items.Add((item, id, was)); } else Fail(err);
                    }
                    catch (Exception ex) { Fail(ObsErrorKeys.FromException(ex)); }
                }
                // Active as soon as anything was applied, so the user can always exit/restore.
                Active = done > 0;
                _remembered = Active ? mem : null;
                _log.Info("Privacy mode " + (Active ? "ON" : "not applied") + " (" + done + " changes, " + failures + " failures).");
                return new PrivacyResult(done, failures, firstError);
            }
            finally
            {
                Interlocked.Exchange(ref _busy, 0);
                RaiseChanged();
            }
        }

        public async Task<PrivacyResult> ExitAsync()
        {
            if (!Active) return new PrivacyResult(0, 0, null);
            if (Interlocked.Exchange(ref _busy, 1) == 1) return new PrivacyResult(0, 1, "error.action_busy");
            RaiseChanged();
            var mem = _remembered;
            int done = 0, failures = 0;
            string? firstError = null;
            void Fail(string? key) { failures++; firstError ??= key ?? "error.request_failed"; }
            try
            {
                if (mem != null && _config().RestoreOnExit)
                {
                    // Reverse order: sources, audio, then scene.
                    foreach (var (item, id, wasEnabled) in mem.Items)
                    {
                        if (!wasEnabled) continue; // was hidden before – stays hidden
                        try
                        {
                            var err = await _p.SetItemEnabledAsync(item.Scene, item.SceneUuid, id, true).ConfigureAwait(false);
                            if (err == null) done++; else Fail(err);
                        }
                        catch (Exception ex) { Fail(ObsErrorKeys.FromException(ex)); }
                    }
                    foreach (var (input, wasMuted) in mem.Inputs)
                    {
                        if (wasMuted) continue; // was muted before – stays muted
                        try
                        {
                            var err = await _p.SetMutedAsync(input.Name, input.Uuid, false).ConfigureAwait(false);
                            if (err == null) done++; else Fail(err);
                        }
                        catch (Exception ex) { Fail(ObsErrorKeys.FromException(ex)); }
                    }
                    // Only switch back if the user did not move to another scene meanwhile.
                    var snap = _p.Controller.Snapshot;
                    if (mem.PreviousScene != null && mem.PrivacyScene != null && snap.IsCurrent(mem.PrivacyScene))
                    {
                        var err = await Safe(() => _p.SwitchSceneAsync(mem.PreviousScene)).ConfigureAwait(false);
                        if (err == null) done++; else Fail(err);
                    }
                }
                if (failures == 0)
                {
                    Active = false;
                    _remembered = null;
                }
                _log.Info("Privacy mode exit: " + done + " restored, " + failures + " failures.");
                return new PrivacyResult(done, failures, firstError);
            }
            finally
            {
                Interlocked.Exchange(ref _busy, 0);
                RaiseChanged();
            }
        }

        /// <summary>Forget the remembered state without touching OBS (e.g. user changed everything manually).</summary>
        public void Reset()
        {
            Active = false;
            _remembered = null;
            RaiseChanged();
        }

        private static async Task<string?> Safe(Func<Task<string?>> f)
        {
            try { return await f().ConfigureAwait(false); }
            catch (Exception ex) { return ObsErrorKeys.FromException(ex); }
        }
    }
}

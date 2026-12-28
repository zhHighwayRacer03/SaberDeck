using System.Collections.Generic;
using System;
using System.Collections;
using System.Linq;
using System.Threading.Tasks;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.ViewControllers;
using SaberDeck.Core.Actions;
using SaberDeck.Core.Config;
using SaberDeck.Core.Localization;
using SaberDeck.Core.Obs;
using SaberDeck.Platform;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

namespace SaberDeck.UI
{
    /// <summary>Content of the pause-menu panel. Leaving privacy mode needs a second press within a few seconds
    /// (a modal dialog is deliberately avoided in the game scene).</summary>
    [ViewDefinition("SaberDeck.UI.Views.saberdeck-pause.bsml")]
    internal sealed class PauseMenuViewController : BSMLAutomaticViewController
    {
        private const int PerPage = 6;
        private int _page;
        private string? _confirmActionId;
        private DateTime? _confirmActionUntil;
        private static readonly TimeSpan ConfirmWindow = TimeSpan.FromSeconds(4);

        private ActionsService _actions = null!;
        private ObsController _obs = null!;
        private ObsConnectionManager _connection = null!;
        private Localizer _loc = null!;
        private CoalescedMainThreadAction _refresh = null!;
        private string _message = string.Empty;
        private DateTime? _privacyConfirmUntil;
        private bool _active;

        [UIComponent("lockIcon")] private BeatSaberMarkupLanguage.Components.ClickableImage? _lockIcon = null;
        private bool _unlocked;

        /// <summary>true = the panel may be moved (handle shown). Always starts locked.</summary>
        public event Action<bool>? MoveModeChanged;

        [UIObject("btnPausePrivacy")] private GameObject? _btnPrivacy = null;
        [UIObject("btnP1")] private GameObject? _btnP1 = null;
        [UIObject("btnP2")] private GameObject? _btnP2 = null;
        [UIObject("btnP3")] private GameObject? _btnP3 = null;
        [UIObject("btnP4")] private GameObject? _btnP4 = null;
        [UIObject("btnP5")] private GameObject? _btnP5 = null;
        [UIObject("btnP6")] private GameObject? _btnP6 = null;
        [UIObject("pageRow")] private GameObject? _pageRow = null;
        [UIObject("pauseStatus")] private GameObject? _statusText = null;
        private SaberDeck.Core.Config.ConfigStore _config = null!;

        private LanguageService? _language;

        [Inject]
        public void Construct(ActionsService actions, ObsController obs, ObsConnectionManager connection, Localizer loc,
            SaberDeck.Core.Config.ConfigStore config, [InjectOptional] LanguageService? language)
        {
            _language = language;
            _config = config;
            _actions = actions;
            _obs = obs;
            _connection = connection;
            _loc = loc;
            _refresh = new CoalescedMainThreadAction(Refresh);
        }

        protected override void DidActivate(bool firstActivation, bool addedToHierarchy, bool screenSystemEnabling)
        {
            base.DidActivate(firstActivation, addedToHierarchy, screenSystemEnabling);
            _active = true;
            _message = string.Empty;
            _privacyConfirmUntil = null;
            SetUnlocked(false);
            _obs.SnapshotChanged += _refresh.Request;
            _connection.StateChanged += _refresh.Request;
            _actions.Privacy.Changed += _refresh.Request;
            _actions.StatesChanged += _refresh.Request;
            if (_language != null)
            {
                _language.Refresh(); // the game language may have changed since the panel was built
                _language.LanguageChanged += OnLanguageChanged;
            }
            ApplyStaticTexts();
            _confirmActionId = null;
            _ = _actions.RefreshItemStatesAsync();
            Refresh();
            StartTick();
        }

        private Coroutine? _tick;

        private void StartTick()
        {
            if (_tick != null) StopCoroutine(_tick);
            _tick = StartCoroutine(Tick());
        }

        // The menu panel is hidden (SetActive false) during songs. Unity stops coroutines then, but the view stays
        // "activated" – restart the refresh so the panel does not show frozen texts afterwards.
        private void OnEnable()
        {
            if (!_active) return;
            _language?.Refresh();
            ApplyStaticTexts();
            Refresh();
            StartTick();
        }

        private void OnDisable() => _tick = null;

        protected override void DidDeactivate(bool removedFromHierarchy, bool screenSystemDisabling)
        {
            _active = false;
            SetUnlocked(false);
            _obs.SnapshotChanged -= _refresh.Request;
            _connection.StateChanged -= _refresh.Request;
            _actions.Privacy.Changed -= _refresh.Request;
            _actions.StatesChanged -= _refresh.Request;
            if (_language != null) _language.LanguageChanged -= OnLanguageChanged;
            base.DidDeactivate(removedFromHierarchy, screenSystemDisabling);
        }

        private IEnumerator Tick()
        {
            var wait = new WaitForSecondsRealtime(1f);
            while (_active)
            {
                yield return wait;
                if (_privacyConfirmUntil != null && DateTime.UtcNow > _privacyConfirmUntil) _privacyConfirmUntil = null;
                if (_confirmActionUntil != null && DateTime.UtcNow > _confirmActionUntil) { _confirmActionId = null; _confirmActionUntil = null; }
                Refresh();
            }
        }

        private bool CanAct => _connection.State == ObsConnectionState.Connected && !_obs.Snapshot.IsStale;

        private static string Color(string c, string t) => "<color=" + c + ">" + t + "</color>";

        [UIValue("StatusText")]
        private string StatusText
        {
            get
            {
                if (_connection.State != ObsConnectionState.Connected) return Color("#A0A0A0", "OBS: " + _loc.Get("state.disconnected"));
                var snap = _obs.Snapshot;
                var parts = "OBS: " + Color("#5BE37D", _loc.Get("state.connected"));
                if (snap.Stream.Active) parts += "  " + Color("#FF6B6B", _loc.Get("dash.live"));
                if (snap.Record.Active) parts += "  " + Color(snap.Record.Paused ? "#FFD166" : "#FF6B6B", snap.Record.Paused ? _loc.Get("dash.record_paused") : _loc.Get("dash.recording"));
                var mic = MainMic.Find(_config.Current, snap);
                if (mic != null && mic.Muted) parts += "  " + Color("#FF6B6B", "MIC " + _loc.Get("astate.muted"));
                if (_actions.Privacy.Active) parts += "\n" + Color("#FF6B6B", "<b>" + _loc.Get("privacy.title") + ": " + _loc.Get("privacy.active") + "</b>");
                return parts;
            }
        }

        private void OnLanguageChanged()
        {
            ApplyStaticTexts();
            _message = string.Empty;
            NotifyPropertyChanged(nameof(MessageText));
            Refresh();
        }

        /// <summary>Texts BSML only reads once when the panel is built.</summary>
        private void ApplyStaticTexts()
        {
            NotifyPropertyChanged(nameof(HintLock));
            NotifyPropertyChanged(nameof(LblPrivacy));
        }

        [UIValue("HintLock")] private string HintLock => _loc.Get("pause.lock_hint");

        [UIAction("LockClicked")]
        private void LockClicked()
        {
            SetUnlocked(!_unlocked);
            SetMessage(_unlocked ? Color("#FFD166", _loc.Get("pause.unlocked")) : string.Empty);
        }

        /// <summary>Closes the lock (e.g. when the song continues while the panel stays visible).</summary>
        public void ForceLock()
        {
            if (_unlocked) SetUnlocked(false);
        }

        private void SetUnlocked(bool unlocked)
        {
            var changed = unlocked != _unlocked;
            _unlocked = unlocked;
            if (_lockIcon != null)
            {
                var sprite = unlocked ? Icons.Unlocked : Icons.Locked;
                if (sprite != null) _lockIcon.sprite = sprite;
                _lockIcon.DefaultColor = unlocked ? new UnityEngine.Color(1f, 0.82f, 0.4f) : UnityEngine.Color.white;
            }
            if (changed) MoveModeChanged?.Invoke(unlocked);
        }

        [UIValue("MessageText")] private string MessageText => _message;
        [UIValue("LblPrivacy")] private string LblPrivacy => _loc.Get("privacy.button_on");

        private void SetMessage(string text)
        {
            _message = text;
            NotifyPropertyChanged(nameof(MessageText));
        }

        private void Refresh()
        {
            if (!_active) return;
            NotifyPropertyChanged(nameof(StatusText));
            var p = _actions.Privacy;
            string label;
            if (p.Busy) label = "...";
            else if (p.Active) label = _privacyConfirmUntil != null ? _loc.Get("privacy.confirm_again") : _loc.Get("privacy.button_off");
            else label = _loc.Get("privacy.button_on");
            SetLabel(_btnPrivacy, label);
            SetInteractable(_btnPrivacy, CanAct && !p.Busy && (p.Active || p.IsConfigured));

            var content = _config.Current.PauseMenu.Content;
            if (_statusText != null) _statusText.SetActive(content.ShowStatus);
            if (_btnPrivacy != null) _btnPrivacy.SetActive(content.ShowPrivacy);
            var favorites = content.ShowFavorites ? _actions.Favorites.ToList() : new List<QuickActionConfig>();
            var pages = Math.Max(1, (favorites.Count + PerPage - 1) / PerPage);
            if (_page >= pages) _page = pages - 1;
            var snap = _obs.Snapshot;
            var buttons = new[] { _btnP1, _btnP2, _btnP3, _btnP4, _btnP5, _btnP6 };
            for (int i = 0; i < buttons.Length; i++)
            {
                var b = buttons[i];
                if (b == null) continue;
                var index = _page * PerPage + i;
                b.SetActive(index < favorites.Count);
                if (index >= favorites.Count) continue;
                var action = favorites[index];
                var text = _confirmActionId == action.Id
                    ? Color("#FFD166", _loc.Get("privacy.confirm_again"))
                    : ActionStateText.ButtonLabel(action, snap, _actions, _loc);
                SetLabel(b, text);
                SetInteractable(b, CanAct && !_actions.Runner.IsRunning(action));
            }
            if (_pageRow != null) _pageRow.SetActive(pages > 1);
            NotifyPropertyChanged(nameof(PageText));
        }

        [UIValue("PageText")]
        private string PageText
        {
            get
            {
                var count = _actions?.Favorites.Count() ?? 0;
                var pages = Math.Max(1, (count + PerPage - 1) / PerPage);
                return (_page + 1) + "/" + pages;
            }
        }

        [UIAction("PagePrev")] private void PagePrev() { _page = Math.Max(0, _page - 1); Refresh(); }
        [UIAction("PageNext")] private void PageNext() { _page++; Refresh(); }

        private static void SetLabel(GameObject? button, string text)
        {
            if (button == null) return;
            var tmp = button.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
            if (tmp != null) tmp.text = text;
        }

        private static void SetInteractable(GameObject? go, bool value)
        {
            if (go == null) return;
            var button = go.GetComponent<Button>() ?? go.GetComponentInChildren<Button>(true);
            if (button != null) button.interactable = value;
        }

        [UIAction("PrivacyClicked")]
        private void PrivacyClicked()
        {
            if (!CanAct) return;
            var p = _actions.Privacy;
            if (p.Active && _privacyConfirmUntil == null)
            {
                _privacyConfirmUntil = DateTime.UtcNow + ConfirmWindow;
                SetMessage(Color("#FFD166", _loc.Get("privacy.exit_text")));
                Refresh();
                return;
            }
            _privacyConfirmUntil = null;
            SetMessage(Color("#FFD166", _loc.Get("privacy.working")));
            _ = ToggleAsync(p.Active);
        }

        private async Task ToggleAsync(bool wasActive)
        {
            var r = await _actions.TogglePrivacyAsync().ConfigureAwait(false);
            await MainThread.Run(() =>
            {
                SetMessage(r.Success
                    ? Color("#5BE37D", _loc.Get(wasActive ? "privacy.exited" : "privacy.entered"))
                    : Color("#FF6B6B", _loc.Format("privacy.partial", r.Failures, _loc.Get(r.FirstErrorKey ?? "error.request_failed"))));
                Refresh();
            }).ConfigureAwait(false);
        }

        [UIAction("P1")] private void P1() => Run(0);
        [UIAction("P2")] private void P2() => Run(1);
        [UIAction("P3")] private void P3() => Run(2);
        [UIAction("P4")] private void P4() => Run(3);
        [UIAction("P5")] private void P5() => Run(4);
        [UIAction("P6")] private void P6() => Run(5);

        private void Run(int slot)
        {
            var action = _actions.Favorites.Skip(_page * PerPage + slot).FirstOrDefault();
            if (action == null || !CanAct || _actions.Runner.IsRunning(action)) return;
            if (ActionsService.NeedsConfirmation(action) && _confirmActionId != action.Id)
            {
                // Stream/recording start or stop: second press within a few seconds confirms.
                _confirmActionId = action.Id;
                _confirmActionUntil = DateTime.UtcNow + ConfirmWindow;
                SetMessage(Color("#FFD166", _loc.Format("actions.confirm_text", "<noparse>" + action.Name + "</noparse>")));
                Refresh();
                return;
            }
            _confirmActionId = null;
            _confirmActionUntil = null;
            SetMessage(Color("#FFD166", _loc.Format("actions.running", "<noparse>" + action.Name + "</noparse>")));
            Refresh();
            _ = RunAsync(action);
        }

        private async Task RunAsync(QuickActionConfig action)
        {
            var r = await _actions.RunAsync(action).ConfigureAwait(false);
            await MainThread.Run(() =>
            {
                if (r.Success) SetMessage(Color("#5BE37D", _loc.Format(ActionsService.DoneKey(action), "<noparse>" + action.Name + "</noparse>")));
                else if (r.FailedStep >= 0) SetMessage(Color("#FF6B6B", _loc.Format("actions.failed_step", r.FailedStep + 1, r.StepCount, _loc.Get(r.ErrorKey ?? "error.request_failed"))));
                else SetMessage(Color("#FF6B6B", _loc.Get(r.ErrorKey ?? "error.request_failed")));
                Refresh();
            }).ConfigureAwait(false);
        }
    }
}

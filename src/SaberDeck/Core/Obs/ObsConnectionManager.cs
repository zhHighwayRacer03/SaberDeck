using System;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using SaberDeck.Core.Logging;

namespace SaberDeck.Core.Obs
{
    public sealed class ObsConnectionSettings
    {
        public string Host { get; set; } = ObsProtocolInfo.DefaultHost;
        public int Port { get; set; } = ObsProtocolInfo.DefaultPort;
        public string? Password { get; set; }
        public bool AutoReconnect { get; set; } = true;
    }

    public sealed class ObsTestResult
    {
        public bool Success { get; }
        public string? ErrorKey { get; }
        public string? ObsVersion { get; }
        public string? WebSocketVersion { get; }

        private ObsTestResult(bool success, string? errorKey, string? obsVersion, string? wsVersion)
        {
            Success = success;
            ErrorKey = errorKey;
            ObsVersion = obsVersion;
            WebSocketVersion = wsVersion;
        }

        public static ObsTestResult Ok(string obsVersion, string wsVersion) => new ObsTestResult(true, null, obsVersion, wsVersion);
        public static ObsTestResult Fail(string errorKey) => new ObsTestResult(false, errorKey, null, null);
    }

    /// <summary>Owns the single OBS connection: connect, identify, reconnect with capped backoff, disconnect.
    /// All public members are thread-safe. Events are raised on background threads.</summary>
    public sealed class ObsConnectionManager : IDisposable
    {
        public const ObsEventSubscription Subscriptions =
            ObsEventSubscription.General | ObsEventSubscription.Config |
            ObsEventSubscription.Scenes | ObsEventSubscription.Outputs |
            ObsEventSubscription.Inputs | ObsEventSubscription.SceneItems | ObsEventSubscription.Ui |
            ObsEventSubscription.Filters | ObsEventSubscription.MediaInputs;

        private readonly Func<ObsConnectionSettings> _settingsProvider;
        private readonly ILog _log;
        private readonly object _gate = new object();
        private CancellationTokenSource? _loopCts;
        private Task? _loop;
        private ObsSession? _session;
        private ObsConnectionState _state = ObsConnectionState.Disconnected;
        private bool _disposed;

        public ObsConnectionState State { get { lock (_gate) return _state; } }
        public string? LastErrorKey { get; private set; }
        public DateTime? NextRetryUtc { get; private set; }
        public string? ObsWebSocketVersion { get; private set; }

        /// <summary>True while the user wants a connection (Connect pressed / auto connect).</summary>
        public bool IsActive { get { lock (_gate) return _loop != null && !_loop.IsCompleted; } }

        public event Action? StateChanged;
        /// <summary>A freshly identified session is ready (also after every reconnect).</summary>
        public event Action<ObsSession>? SessionReady;
        public event Action<string, JObject>? EventReceived;

        public ObsConnectionManager(Func<ObsConnectionSettings> settingsProvider, ILog log)
        {
            _settingsProvider = settingsProvider;
            _log = log;
        }

        public ObsSession? CurrentSession
        {
            get
            {
                lock (_gate) return _state == ObsConnectionState.Connected ? _session : null;
            }
        }

        public void Connect()
        {
            lock (_gate)
            {
                if (_disposed) return;
                if (_loop != null && !_loop.IsCompleted) return;
                _loopCts = new CancellationTokenSource();
                var token = _loopCts.Token;
                _loop = Task.Run(() => RunAsync(token));
            }
        }

        public async Task DisconnectAsync()
        {
            CancellationTokenSource? cts;
            Task? loop;
            ObsSession? session;
            lock (_gate)
            {
                cts = _loopCts;
                loop = _loop;
                session = _session;
                _loopCts = null;
                _loop = null;
            }
            cts?.Cancel();
            if (session != null) await session.CloseAsync().ConfigureAwait(false);
            if (loop != null)
            {
                try { await loop.ConfigureAwait(false); } catch (Exception ex) { _log.Debug("Loop ended: " + ex.Message); }
            }
            cts?.Dispose();
            LastErrorKey = null;
            SetState(ObsConnectionState.Disconnected);
        }

        private async Task RunAsync(CancellationToken ct)
        {
            var attempt = 0;
            while (!ct.IsCancellationRequested)
            {
                NextRetryUtc = null;
                SetState(attempt == 0 ? ObsConnectionState.Connecting : ObsConnectionState.Reconnecting);

                var settings = _settingsProvider();
                var validationError = ObsEndpoint.TryCreate(settings.Host, settings.Port, out var endpoint);
                if (validationError != null)
                {
                    LastErrorKey = validationError;
                    SetState(ObsConnectionState.Disconnected);
                    return;
                }

                ObsSession? session = null;
                try
                {
                    _log.Info("Connecting to OBS at " + endpoint + " (attempt " + (attempt + 1) + ").");
                    session = await ObsSession.ConnectAsync(endpoint!, settings.Password, Subscriptions, _log, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    return;
                }
                catch (ObsAuthenticationException ex)
                {
                    LastErrorKey = ObsErrorKeys.FromException(ex);
                    _log.Warn("OBS authentication failed: " + ex.Message);
                    SetState(ObsConnectionState.AuthenticationFailed);
                    return; // never retry a wrong password automatically
                }
                catch (Exception ex)
                {
                    LastErrorKey = ObsErrorKeys.FromException(ex);
                    _log.Info("OBS connection attempt failed: " + ex.GetType().Name + ": " + Redactor.Redact(ex.Message));
                }

                if (session != null)
                {
                    attempt = 0;
                    LastErrorKey = null;
                    ObsWebSocketVersion = session.ObsWebSocketVersion;
                    var closed = new TaskCompletionSource<ObsCloseInfo>(TaskCreationOptions.RunContinuationsAsynchronously);
                    session.Closed += info => closed.TrySetResult(info);
                    session.EventReceived += ForwardEvent;
                    lock (_gate) _session = session;
                    SetState(ObsConnectionState.Connected);
                    _log.Info("Connected to OBS (obs-websocket " + session.ObsWebSocketVersion + ", rpc " + session.NegotiatedRpcVersion + ").");
                    try
                    {
                        SessionReady?.Invoke(session);
                    }
                    catch (Exception ex)
                    {
                        _log.Error("SessionReady handler threw.", ex);
                    }

                    ObsCloseInfo info;
                    using (ct.Register(() => closed.TrySetResult(new ObsCloseInfo(null, "cancelled", true))))
                        info = await closed.Task.ConfigureAwait(false);

                    lock (_gate) _session = null;
                    session.Dispose();
                    if (ct.IsCancellationRequested || info.ClosedByClient) return;

                    _log.Warn("Connection to OBS lost (" + info + ").");
                    LastErrorKey = "error.connection_lost";
                    if (info.Code == ObsCloseCode.SessionInvalidated || info.Code == ObsCloseCode.AuthenticationFailed)
                    {
                        SetState(ObsConnectionState.AuthenticationFailed);
                        return;
                    }
                }

                if (!settings.AutoReconnect)
                {
                    SetState(ObsConnectionState.Disconnected);
                    return;
                }

                var delay = ReconnectPolicy.GetDelaySeconds(attempt++);
                NextRetryUtc = DateTime.UtcNow.AddSeconds(delay);
                SetState(ObsConnectionState.Reconnecting);
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(delay), ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }

        private void ForwardEvent(string type, JObject data)
        {
            if (type == "ExitStarted") _log.Info("OBS is shutting down.");
            EventReceived?.Invoke(type, data);
        }

        private void SetState(ObsConnectionState state)
        {
            bool changed;
            lock (_gate)
            {
                changed = _state != state;
                _state = state;
            }
            // Always notify: error key / retry time may have changed even if the state did not.
            try
            {
                StateChanged?.Invoke();
            }
            catch (Exception ex)
            {
                _log.Error("StateChanged handler threw.", ex);
            }
            if (changed) _log.Debug("OBS connection state: " + state);
        }

        /// <summary>One-shot connection test that does not touch the main connection.</summary>
        public static async Task<ObsTestResult> TestAsync(ObsConnectionSettings settings, ILog log, CancellationToken ct)
        {
            var error = ObsEndpoint.TryCreate(settings.Host, settings.Port, out var endpoint);
            if (error != null) return ObsTestResult.Fail(error);
            ObsSession? session = null;
            try
            {
                session = await ObsSession.ConnectAsync(endpoint!, settings.Password, ObsEventSubscription.None, log, ct).ConfigureAwait(false);
                var version = await session.RequestAsync("GetVersion", null, null, ct).ConfigureAwait(false);
                return ObsTestResult.Ok((string?)version["obsVersion"] ?? "?", (string?)version["obsWebSocketVersion"] ?? session.ObsWebSocketVersion);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                log.Info("OBS connection test failed: " + ex.GetType().Name + ": " + Redactor.Redact(ex.Message));
                return ObsTestResult.Fail(ObsErrorKeys.FromException(ex));
            }
            finally
            {
                if (session != null)
                {
                    await session.CloseAsync().ConfigureAwait(false);
                    session.Dispose();
                }
            }
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed) return;
                _disposed = true;
            }
            // Bounded: never block shutdown for long.
            try { DisconnectAsync().Wait(TimeSpan.FromSeconds(3)); } catch (Exception ex) { _log.Debug("Dispose: " + ex.Message); }
            StateChanged = null;
            SessionReady = null;
            EventReceived = null;
        }
    }
}

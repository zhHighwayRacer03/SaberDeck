using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using SaberDeck.Core.Logging;
using SaberDeck.Core.Obs;

namespace SaberDeck.Core.StreamerBot
{
    public enum StreamerBotState { Disconnected, Connecting, Connected, Reconnecting, AuthenticationFailed }

    public sealed class StreamerBotSettings
    {
        public string Host { get; set; } = "127.0.0.1";
        public int Port { get; set; } = 8080;
        public string Endpoint { get; set; } = "/";
        public string? Password { get; set; }
        public bool AutoReconnect { get; set; } = true;

        public Uri ToUri()
        {
            var path = string.IsNullOrEmpty(Endpoint) ? "/" : (Endpoint.StartsWith("/") ? Endpoint : "/" + Endpoint);
            return new UriBuilder("ws", Host, Port, path).Uri;
        }
    }

    public sealed class StreamerBotAction
    {
        public string Id { get; }
        public string Name { get; }
        public string Group { get; }
        public bool Enabled { get; }

        public StreamerBotAction(string id, string name, string group, bool enabled)
        {
            Id = id;
            Name = name;
            Group = group;
            Enabled = enabled;
        }
    }

    /// <summary>
    /// Client for the Streamer.bot WebSocket server (docs.streamer.bot/api/servers/websocket): Hello (+ optional
    /// Authenticate, same SHA-256/base64 scheme as obs-websocket), GetActions, DoAction, Subscribe to General.Custom.
    /// Events and state changes are raised on background threads. Never runs anything on its own.
    /// </summary>
    public sealed class StreamerBotClient : IDisposable
    {
        public static TimeSpan RequestTimeout = TimeSpan.FromSeconds(5);
        private static readonly int[] RetryDelaysSeconds = { 2, 5, 10, 30 };
        private const int MaxMessageBytes = 4 * 1024 * 1024;

        private readonly Func<StreamerBotSettings> _settings;
        private readonly ILog _log;
        private readonly object _gate = new object();
        private readonly ConcurrentDictionary<string, TaskCompletionSource<JObject>> _pending =
            new ConcurrentDictionary<string, TaskCompletionSource<JObject>>();
        private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);
        private ClientWebSocket? _ws;
        private CancellationTokenSource? _loopCts;
        private int _requestCounter;

        public StreamerBotState State { get; private set; } = StreamerBotState.Disconnected;
        public string? LastErrorKey { get; private set; }
        public string? Version { get; private set; }
        public IReadOnlyList<StreamerBotAction> Actions { get; private set; } = Array.Empty<StreamerBotAction>();

        public event Action? StateChanged;
        public event Action? ActionsChanged;
        /// <summary>(source, type, data) of every subscribed event.</summary>
        public event Action<string, string, JToken?>? EventReceived;

        public StreamerBotClient(Func<StreamerBotSettings> settings, ILog log)
        {
            _settings = settings;
            _log = log;
        }

        public bool IsActive { get { lock (_gate) return _loopCts != null; } }

        private void SetState(StreamerBotState state, string? errorKey = null)
        {
            State = state;
            LastErrorKey = errorKey;
            try { StateChanged?.Invoke(); } catch (Exception ex) { _log.Error("Streamer.bot StateChanged handler threw.", ex); }
        }

        public void Connect()
        {
            lock (_gate)
            {
                if (_loopCts != null) return;
                _loopCts = new CancellationTokenSource();
                var token = _loopCts.Token;
                _ = Task.Run(() => LoopAsync(token));
            }
        }

        public async Task DisconnectAsync()
        {
            CancellationTokenSource? cts;
            ClientWebSocket? ws;
            lock (_gate)
            {
                cts = _loopCts;
                _loopCts = null;
                ws = _ws;
            }
            cts?.Cancel();
            if (ws != null)
            {
                try
                {
                    using (var t = new CancellationTokenSource(TimeSpan.FromSeconds(2)))
                        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", t.Token).ConfigureAwait(false);
                }
                catch (Exception) { }
            }
            FailPending();
            SetState(StreamerBotState.Disconnected);
        }

        private async Task LoopAsync(CancellationToken token)
        {
            var attempt = 0;
            while (!token.IsCancellationRequested)
            {
                SetState(attempt == 0 ? StreamerBotState.Connecting : StreamerBotState.Reconnecting, LastErrorKey);
                var settings = _settings();
                try
                {
                    await RunSessionAsync(settings, token).ConfigureAwait(false);
                    attempt = 0; // session ended after a successful connection
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    return;
                }
                catch (StreamerBotAuthException)
                {
                    SetState(StreamerBotState.AuthenticationFailed, "sb.error_auth");
                    lock (_gate) { if (_loopCts != null && _loopCts.Token == token) _loopCts = null; }
                    return; // never retry a wrong password
                }
                catch (Exception ex)
                {
                    _log.Debug("Streamer.bot connection failed: " + Redactor.Redact(ex.Message));
                    LastErrorKey = "sb.error_unreachable";
                }
                if (token.IsCancellationRequested) return;
                if (!settings.AutoReconnect)
                {
                    lock (_gate) { if (_loopCts != null && _loopCts.Token == token) _loopCts = null; }
                    SetState(StreamerBotState.Disconnected, LastErrorKey);
                    return;
                }
                var delay = RetryDelaysSeconds[Math.Min(attempt, RetryDelaysSeconds.Length - 1)];
                attempt++;
                SetState(StreamerBotState.Reconnecting, LastErrorKey);
                try { await Task.Delay(TimeSpan.FromSeconds(delay), token).ConfigureAwait(false); }
                catch (OperationCanceledException) { return; }
            }
        }

        private async Task RunSessionAsync(StreamerBotSettings settings, CancellationToken token)
        {
            using (var ws = new ClientWebSocket())
            {
                ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
                using (var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    connectTimeout.CancelAfter(TimeSpan.FromSeconds(5));
                    await ws.ConnectAsync(settings.ToUri(), connectTimeout.Token).ConfigureAwait(false);
                }
                lock (_gate) _ws = ws;
                using (var sessionCts = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    var hello = new TaskCompletionSource<JObject?>(TaskCreationOptions.RunContinuationsAsynchronously);
                    var receive = Task.Run(() => ReceiveLoopAsync(ws, hello, sessionCts.Token));
                    try
                    {
                        // Hello arrives right after connecting; without it we continue (older servers).
                        var first = await Task.WhenAny(hello.Task, Task.Delay(TimeSpan.FromSeconds(3), token)).ConfigureAwait(false);
                        var helloMessage = first == hello.Task ? hello.Task.Result : null;
                        Version = (string?)helloMessage?["info"]?["version"];
                        var auth = helloMessage?["authentication"] as JObject;
                        if (auth != null)
                        {
                            if (string.IsNullOrEmpty(settings.Password)) throw new StreamerBotAuthException();
                            var authString = ObsAuth.CreateAuthenticationString(settings.Password!, (string?)auth["salt"] ?? "", (string?)auth["challenge"] ?? "");
                            JObject response;
                            // Streamer.bot may answer a wrong password with an error, by closing the connection or not
                            // at all: every one of these counts as "wrong password" (no endless reconnect loop).
                            try { response = await RequestAsync(new JObject { ["request"] = "Authenticate", ["authentication"] = authString }).ConfigureAwait(false); }
                            catch (Exception ex) when (!(ex is OperationCanceledException && token.IsCancellationRequested)) { throw new StreamerBotAuthException(); }
                            if (!IsOk(response)) throw new StreamerBotAuthException();
                        }
                        JObject subscribed;
                        try
                        {
                            subscribed = await RequestAsync(new JObject
                            {
                                ["request"] = "Subscribe",
                                ["events"] = new JObject { ["General"] = new JArray("Custom") },
                            }).ConfigureAwait(false);
                        }
                        catch (Exception ex) when (auth != null && !(ex is OperationCanceledException && token.IsCancellationRequested))
                        {
                            throw new StreamerBotAuthException(); // dropped right after authenticating
                        }
                        if (auth != null && !IsOk(subscribed)) throw new StreamerBotAuthException();
                        SetState(StreamerBotState.Connected);
                        try { await RefreshActionsAsync().ConfigureAwait(false); }
                        catch (Exception ex) { _log.Debug("Streamer.bot GetActions failed: " + ex.Message); }
                        await receive.ConfigureAwait(false); // until the connection ends
                    }
                    finally
                    {
                        sessionCts.Cancel();
                        lock (_gate) { if (_ws == ws) _ws = null; }
                        FailPending();
                    }
                }
            }
        }

        private static bool IsOk(JObject response)
        {
            var status = (string?)response["status"];
            return status == null ? response["error"] == null : string.Equals(status, "ok", StringComparison.OrdinalIgnoreCase);
        }

        private async Task ReceiveLoopAsync(ClientWebSocket ws, TaskCompletionSource<JObject?> hello, CancellationToken token)
        {
            var buffer = new byte[16 * 1024];
            while (!token.IsCancellationRequested && ws.State == WebSocketState.Open)
            {
                using (var ms = new MemoryStream())
                {
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), token).ConfigureAwait(false);
                        if (result.MessageType == WebSocketMessageType.Close) return;
                        ms.Write(buffer, 0, result.Count);
                        if (ms.Length > MaxMessageBytes) throw new InvalidDataException("Streamer.bot message too large");
                    } while (!result.EndOfMessage);
                    JObject message;
                    try { message = JObject.Parse(Encoding.UTF8.GetString(ms.ToArray())); }
                    catch (Exception) { continue; }
                    Dispatch(message, hello);
                }
            }
        }

        private void Dispatch(JObject message, TaskCompletionSource<JObject?> hello)
        {
            if ((string?)message["request"] == "Hello")
            {
                hello.TrySetResult(message);
                return;
            }
            var id = (string?)message["id"];
            if (id != null && _pending.TryRemove(id, out var tcs))
            {
                tcs.TrySetResult(message);
                return;
            }
            if (message["event"] is JObject ev)
            {
                var source = (string?)ev["source"] ?? string.Empty;
                var type = (string?)ev["type"] ?? string.Empty;
                try { EventReceived?.Invoke(source, type, message["data"]); }
                catch (Exception ex) { _log.Error("Streamer.bot event handler threw.", ex); }
            }
        }

        private void FailPending()
        {
            foreach (var key in _pending.Keys.ToList())
                if (_pending.TryRemove(key, out var tcs)) tcs.TrySetException(new ObsNotConnectedException("Streamer.bot connection closed."));
        }

        /// <summary>Sends a request and waits for the response with the same id.</summary>
        public async Task<JObject> RequestAsync(JObject request)
        {
            ClientWebSocket? ws;
            lock (_gate) ws = _ws;
            if (ws == null || ws.State != WebSocketState.Open) throw new ObsNotConnectedException("Not connected to Streamer.bot.");
            var id = "saberdeck-" + Interlocked.Increment(ref _requestCounter);
            request["id"] = id;
            var tcs = new TaskCompletionSource<JObject>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending[id] = tcs;
            var bytes = Encoding.UTF8.GetBytes(request.ToString(Newtonsoft.Json.Formatting.None));
            await _sendLock.WaitAsync().ConfigureAwait(false);
            try
            {
                await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None).ConfigureAwait(false);
            }
            finally
            {
                _sendLock.Release();
            }
            var done = await Task.WhenAny(tcs.Task, Task.Delay(RequestTimeout)).ConfigureAwait(false);
            if (done != tcs.Task)
            {
                _pending.TryRemove(id, out _);
                throw new ObsTimeoutException("Streamer.bot did not answer " + (string?)request["request"]);
            }
            return await tcs.Task.ConfigureAwait(false);
        }

        public async Task RefreshActionsAsync()
        {
            var response = await RequestAsync(new JObject { ["request"] = "GetActions" }).ConfigureAwait(false);
            var list = new List<StreamerBotAction>();
            foreach (var a in (response["actions"] as JArray ?? new JArray()).OfType<JObject>())
            {
                var id = (string?)a["id"];
                var name = (string?)a["name"];
                if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(name)) continue;
                list.Add(new StreamerBotAction(id!, name!, (string?)a["group"] ?? string.Empty, (bool?)a["enabled"] ?? true));
            }
            Actions = list.OrderBy(a => a.Group).ThenBy(a => a.Name).ToList();
            try { ActionsChanged?.Invoke(); } catch (Exception ex) { _log.Error("Streamer.bot ActionsChanged handler threw.", ex); }
        }

        /// <summary>Runs a Streamer.bot action (by id, falling back to name). Returns null on success, else an error key.
        /// Success means Streamer.bot accepted the request; what the action does inside Streamer.bot is up to it.</summary>
        public async Task<string?> DoActionAsync(string? id, string? name)
        {
            if (State != StreamerBotState.Connected) return "sb.error_not_connected";
            var action = new JObject();
            if (!string.IsNullOrEmpty(id)) action["id"] = id;
            if (!string.IsNullOrEmpty(name)) action["name"] = name;
            try
            {
                var response = await RequestAsync(new JObject
                {
                    ["request"] = "DoAction",
                    ["action"] = action,
                    ["args"] = new JObject { ["source"] = "SaberDeck" },
                }).ConfigureAwait(false);
                return IsOk(response) ? null : "sb.error_action_failed";
            }
            catch (ObsTimeoutException) { return "sb.error_timeout"; }
            catch (ObsNotConnectedException) { return "sb.error_not_connected"; }
        }

        public void Dispose()
        {
            _ = DisconnectAsync();
        }
    }

    public sealed class StreamerBotAuthException : Exception
    {
        public StreamerBotAuthException() : base("Streamer.bot authentication failed.") { }
    }
}

using System;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using SaberDeck.Core.Logging;

namespace SaberDeck.Core.Obs
{
    public sealed class ObsCloseInfo
    {
        public int? Code { get; }
        public string? Description { get; }
        public bool ClosedByClient { get; }

        public ObsCloseInfo(int? code, string? description, bool closedByClient)
        {
            Code = code;
            Description = description;
            ClosedByClient = closedByClient;
        }

        public override string ToString() => $"code={Code?.ToString() ?? "none"} reason={Description ?? "none"} byClient={ClosedByClient}";
    }

    /// <summary>One identified connection to an obs-websocket 5 server.
    /// Created only through <see cref="ConnectAsync"/>; once closed it cannot be reused.</summary>
    public sealed class ObsSession : IDisposable
    {
        public const int MaxMessageBytes = 8 * 1024 * 1024;
        public static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(5);
        public static readonly TimeSpan HandshakeTimeout = TimeSpan.FromSeconds(5);
        public static readonly TimeSpan DefaultRequestTimeout = TimeSpan.FromSeconds(5);

        private readonly ClientWebSocket _ws;
        private readonly ILog _log;
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);
        private readonly ObsRequestTracker _tracker = new ObsRequestTracker();
        private int _closed;

        public string ObsWebSocketVersion { get; private set; } = "?";
        public int NegotiatedRpcVersion { get; private set; }
        public bool IsOpen => Volatile.Read(ref _closed) == 0 && _ws.State == WebSocketState.Open;

        /// <summary>Raised on the receive thread for every op 5 event: (eventType, eventData).</summary>
        public event Action<string, JObject>? EventReceived;

        /// <summary>Raised exactly once when the session ends for any reason.</summary>
        public event Action<ObsCloseInfo>? Closed;

        private ObsSession(ClientWebSocket ws, ILog log)
        {
            _ws = ws;
            _log = log;
        }

        public static async Task<ObsSession> ConnectAsync(ObsEndpoint endpoint, string? password,
            ObsEventSubscription subscriptions, ILog log, CancellationToken cancellationToken)
        {
            var ws = new ClientWebSocket();
            ws.Options.AddSubProtocol(ObsProtocolInfo.SubProtocolJson);
            ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
            var session = new ObsSession(ws, log);
            try
            {
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                {
                    timeout.CancelAfter(ConnectTimeout);
                    try
                    {
                        await ws.ConnectAsync(endpoint.ToUri(), timeout.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                    {
                        throw new ObsTimeoutException("Timed out connecting to " + endpoint);
                    }
                }
                await session.HandshakeAsync(password, subscriptions, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                session.AbortSilently();
                throw;
            }

            _ = Task.Run(session.ReceiveLoopAsync);
            return session;
        }

        private async Task HandshakeAsync(string? password, ObsEventSubscription subscriptions, CancellationToken ct)
        {
            var hello = await ReceiveEnvelopeWithTimeoutAsync(ct).ConfigureAwait(false);
            if (hello == null)
                throw new ObsProtocolException("Server closed the connection before Hello (" + DescribeClose() + ").");
            if (hello.Value.Op != ObsOpCode.Hello)
                throw new ObsProtocolException("Expected Hello (op 0), got op " + hello.Value.Op + ". Is this obs-websocket 5?");

            var d = hello.Value.D;
            ObsWebSocketVersion = (string?)d["obsWebSocketVersion"] ?? "?";
            var serverRpc = (int?)d["rpcVersion"] ?? 0;
            if (serverRpc < 1)
                throw new ObsProtocolException("Unsupported obs-websocket rpcVersion " + serverRpc + ".");

            string? auth = null;
            if (d["authentication"] is JObject authInfo)
            {
                if (string.IsNullOrEmpty(password))
                    throw new ObsAuthenticationException("OBS requires a password, but none is configured.", passwordMissing: true);
                var challenge = (string?)authInfo["challenge"];
                var salt = (string?)authInfo["salt"];
                if (challenge == null || salt == null)
                    throw new ObsProtocolException("Hello authentication block is incomplete.");
                auth = ObsAuth.CreateAuthenticationString(password!, salt, challenge);
            }

            await SendRawAsync(ObsMessages.Identify(ObsProtocolInfo.RpcVersion, auth, subscriptions), ct).ConfigureAwait(false);

            var identified = await ReceiveEnvelopeWithTimeoutAsync(ct).ConfigureAwait(false);
            if (identified == null)
            {
                var code = (int?)_ws.CloseStatus;
                if (code == ObsCloseCode.AuthenticationFailed)
                    throw new ObsAuthenticationException("OBS rejected the password.", passwordMissing: false);
                if (code == ObsCloseCode.UnsupportedRpcVersion)
                    throw new ObsProtocolException("OBS does not support rpcVersion " + ObsProtocolInfo.RpcVersion + ".");
                throw new ObsProtocolException("Server closed the connection during Identify (" + DescribeClose() + ").");
            }
            if (identified.Value.Op != ObsOpCode.Identified)
                throw new ObsProtocolException("Expected Identified (op 2), got op " + identified.Value.Op + ".");
            NegotiatedRpcVersion = (int?)identified.Value.D["negotiatedRpcVersion"] ?? ObsProtocolInfo.RpcVersion;
        }

        private string DescribeClose()
        {
            var code = (int?)_ws.CloseStatus;
            return "close code " + (code?.ToString() ?? "none") + (string.IsNullOrEmpty(_ws.CloseStatusDescription) ? "" : ": " + _ws.CloseStatusDescription);
        }

        private async Task<(int Op, JObject D)?> ReceiveEnvelopeWithTimeoutAsync(CancellationToken ct)
        {
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                timeout.CancelAfter(HandshakeTimeout);
                try
                {
                    var text = await ReceiveTextAsync(timeout.Token).ConfigureAwait(false);
                    if (text == null) return null;
                    if (!ObsMessages.TryParse(text, out var op, out var d))
                        throw new ObsProtocolException("Received a message that is not a valid obs-websocket envelope.");
                    return (op, d);
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    throw new ObsTimeoutException("Timed out during the obs-websocket handshake.");
                }
            }
        }

        /// <summary>Reads one complete text message, or returns null if the server closed the socket.</summary>
        private async Task<string?> ReceiveTextAsync(CancellationToken ct)
        {
            var buffer = new byte[16 * 1024];
            using (var ms = new MemoryStream())
            {
                while (true)
                {
                    var result = await _ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct).ConfigureAwait(false);
                    if (result.MessageType == WebSocketMessageType.Close) return null;
                    if (ms.Length + result.Count > MaxMessageBytes)
                        throw new ObsProtocolException("Message from OBS exceeds the size limit.");
                    ms.Write(buffer, 0, result.Count);
                    if (result.EndOfMessage) break;
                }
                return Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
            }
        }

        private async Task ReceiveLoopAsync()
        {
            ObsCloseInfo? closeInfo = null;
            try
            {
                while (!_lifetime.IsCancellationRequested)
                {
                    var text = await ReceiveTextAsync(_lifetime.Token).ConfigureAwait(false);
                    if (text == null)
                    {
                        closeInfo = new ObsCloseInfo((int?)_ws.CloseStatus, _ws.CloseStatusDescription, false);
                        break;
                    }
                    if (!ObsMessages.TryParse(text, out var op, out var d))
                    {
                        _log.Warn("Ignoring malformed message from OBS.");
                        continue;
                    }
                    Dispatch(op, d);
                }
            }
            catch (OperationCanceledException)
            {
                closeInfo = new ObsCloseInfo(null, "cancelled", true);
            }
            catch (Exception ex)
            {
                _log.Debug("OBS receive loop ended: " + ex.GetType().Name + ": " + Redactor.Redact(ex.Message));
                closeInfo = new ObsCloseInfo((int?)_ws.CloseStatus, ex.Message, false);
            }
            Shutdown(closeInfo ?? new ObsCloseInfo(null, null, false));
        }

        private void Dispatch(int op, JObject d)
        {
            switch (op)
            {
                case ObsOpCode.Event:
                    var type = (string?)d["eventType"];
                    if (type == null) return;
                    var data = d["eventData"] as JObject ?? new JObject();
                    try
                    {
                        EventReceived?.Invoke(type, data);
                    }
                    catch (Exception ex)
                    {
                        _log.Error("Event handler for " + type + " threw.", ex);
                    }
                    break;
                case ObsOpCode.Identified:
                    break; // answer to Reidentify
                case ObsOpCode.RequestResponse:
                    if (!_tracker.HandleResponse(d))
                        _log.Debug("Ignoring response for unknown/expired request.");
                    break;
                default:
                    _log.Debug("Ignoring op " + op + ".");
                    break;
            }
        }

        public async Task<JObject> RequestAsync(string requestType, JObject? requestData = null,
            TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        {
            if (!IsOpen) throw new ObsNotConnectedException("Not connected to OBS.");
            var (id, response) = _tracker.Register(requestType);
            try
            {
                await SendRawAsync(ObsMessages.Request(requestType, id, requestData), cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _tracker.Cancel(id, new ObsNotConnectedException("Could not send request: " + ex.Message));
                throw new ObsNotConnectedException("Could not send request to OBS: " + ex.Message);
            }

            using (var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token))
            {
                var delay = Task.Delay(timeout ?? DefaultRequestTimeout, cts.Token);
                var finished = await Task.WhenAny(response, delay).ConfigureAwait(false);
                if (finished != response)
                {
                    _tracker.Cancel(id, new ObsTimeoutException("OBS did not answer " + requestType + " in time."));
                }
                cts.Cancel();
            }
            return await response.ConfigureAwait(false);
        }

        /// <summary>Changes which events OBS sends (op 3). OBS answers with Identified, which the loop ignores.</summary>
        public async Task ReidentifyAsync(ObsEventSubscription subscriptions, CancellationToken ct = default)
        {
            if (!IsOpen) throw new ObsNotConnectedException("Not connected to OBS.");
            await SendRawAsync(ObsMessages.Reidentify(subscriptions), ct).ConfigureAwait(false);
        }

        private async Task SendRawAsync(string json, CancellationToken ct)
        {
            var bytes = Encoding.UTF8.GetBytes(json);
            await _sendLock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                await _ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, ct).ConfigureAwait(false);
            }
            finally
            {
                _sendLock.Release();
            }
        }

        /// <summary>Gracefully closes the connection (best effort, bounded time).</summary>
        public async Task CloseAsync()
        {
            if (Volatile.Read(ref _closed) != 0) return;
            try
            {
                if (_ws.State == WebSocketState.Open)
                {
                    using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2)))
                        await _ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "SaberDeck disconnect", timeout.Token).ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                _log.Debug("Close handshake failed: " + ex.Message);
            }
            Shutdown(new ObsCloseInfo(1000, "closed by SaberDeck", true));
        }

        private void Shutdown(ObsCloseInfo info)
        {
            if (Interlocked.Exchange(ref _closed, 1) != 0) return;
            _tracker.FailAll(new ObsNotConnectedException("Connection to OBS closed."));
            try { _lifetime.Cancel(); } catch (ObjectDisposedException) { }
            try { _ws.Abort(); } catch { /* already gone */ }
            try
            {
                Closed?.Invoke(info);
            }
            catch (Exception ex)
            {
                _log.Error("Closed handler threw.", ex);
            }
        }

        private void AbortSilently()
        {
            Interlocked.Exchange(ref _closed, 1);
            try { _lifetime.Cancel(); } catch { }
            try { _ws.Abort(); } catch { }
            try { _ws.Dispose(); } catch { }
        }

        public void Dispose()
        {
            Shutdown(new ObsCloseInfo(1000, "disposed", true));
            try { _ws.Dispose(); } catch { }
            EventReceived = null;
            Closed = null;
        }
    }
}

using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using SaberDeck.Core.Actions;
using SaberDeck.Core.Config;
using SaberDeck.Core.Logging;
using SaberDeck.Core.Obs;
using SaberDeck.Core.StreamerBot;

namespace SaberDeck.Tests
{
    /// <summary>Simulated Streamer.bot WebSocket server (Hello, Authenticate, Subscribe, GetActions, DoAction, General.Custom).
    /// Modelled after docs.streamer.bot; not the real program.</summary>
    internal sealed class MockStreamerBotServer : IDisposable
    {
        private readonly HttpListener _listener = new HttpListener();
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private readonly ConcurrentDictionary<WebSocket, SemaphoreSlim> _clients = new ConcurrentDictionary<WebSocket, SemaphoreSlim>();

        public int Port { get; }
        public string? Password { get; set; }
        public ConcurrentQueue<JObject> DoActions { get; } = new ConcurrentQueue<JObject>();
        public int Subscribed;
        public int AuthFailures;
        /// <summary>How a wrong password is answered: "reply" (error status), "close" (drop the connection) or "silent".</summary>
        public string WrongAuthMode { get; set; } = "reply";

        public MockStreamerBotServer()
        {
            Port = MockObsServer.FreePort();
            _listener.Prefixes.Add("http://127.0.0.1:" + Port + "/");
            _listener.Start();
            _ = Task.Run(AcceptLoopAsync);
        }

        private async Task AcceptLoopAsync()
        {
            while (!_cts.IsCancellationRequested)
            {
                HttpListenerContext ctx;
                try { ctx = await _listener.GetContextAsync(); } catch { return; }
                if (!ctx.Request.IsWebSocketRequest) { ctx.Response.StatusCode = 400; ctx.Response.Close(); continue; }
                _ = Task.Run(() => HandleAsync(ctx));
            }
        }

        private async Task HandleAsync(HttpListenerContext ctx)
        {
            var ws = (await ctx.AcceptWebSocketAsync(null)).WebSocket;
            var gate = new SemaphoreSlim(1, 1);
            _clients[ws] = gate;
            var salt = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
            var challenge = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
            var authed = Password == null;
            try
            {
                var hello = new JObject { ["request"] = "Hello", ["info"] = new JObject { ["version"] = "1.0.0-mock" } };
                if (Password != null) hello["authentication"] = new JObject { ["salt"] = salt, ["challenge"] = challenge };
                await SendAsync(ws, hello);
                while (ws.State == WebSocketState.Open && !_cts.IsCancellationRequested)
                {
                    var msg = await ReceiveAsync(ws);
                    if (msg == null) break;
                    var id = (string?)msg["id"];
                    var request = (string?)msg["request"];
                    if (request == "Authenticate")
                    {
                        authed = (string?)msg["authentication"] == ObsAuth.CreateAuthenticationString(Password ?? "", salt, challenge);
                        if (!authed) Interlocked.Increment(ref AuthFailures);
                        if (!authed && WrongAuthMode == "close") { await ws.CloseAsync(WebSocketCloseStatus.PolicyViolation, "auth", CancellationToken.None); return; }
                        if (!authed && WrongAuthMode == "silent") continue;
                        await SendAsync(ws, new JObject { ["id"] = id, ["status"] = authed ? "ok" : "error", ["error"] = authed ? null : "Authentication failed" });
                        if (!authed) { await ws.CloseAsync(WebSocketCloseStatus.PolicyViolation, "auth", CancellationToken.None); return; }
                        continue;
                    }
                    if (!authed)
                    {
                        await SendAsync(ws, new JObject { ["id"] = id, ["status"] = "error", ["error"] = "not authenticated" });
                        continue;
                    }
                    switch (request)
                    {
                        case "Subscribe":
                            Interlocked.Increment(ref Subscribed);
                            await SendAsync(ws, new JObject { ["id"] = id, ["status"] = "ok", ["events"] = msg["events"] });
                            break;
                        case "GetActions":
                            await SendAsync(ws, new JObject
                            {
                                ["id"] = id, ["status"] = "ok", ["count"] = 2,
                                ["actions"] = new JArray(
                                    new JObject { ["id"] = "guid-alert", ["name"] = "Play Alert", ["group"] = "Overlays", ["enabled"] = true, ["subaction_count"] = 1 },
                                    new JObject { ["id"] = "guid-clip", ["name"] = "Create Clip", ["group"] = "None", ["enabled"] = true, ["subaction_count"] = 2 }),
                            });
                            break;
                        case "DoAction":
                            DoActions.Enqueue(msg);
                            var known = (string?)msg["action"]?["id"] == "guid-alert" || (string?)msg["action"]?["id"] == "guid-clip";
                            await SendAsync(ws, new JObject { ["id"] = id, ["status"] = known ? "ok" : "error" });
                            break;
                        default:
                            await SendAsync(ws, new JObject { ["id"] = id, ["status"] = "error", ["error"] = "unknown request" });
                            break;
                    }
                }
            }
            catch (Exception) { }
            finally { _clients.TryRemove(ws, out _); }
        }

        /// <summary>Like CPH.WebsocketBroadcastJson: a General.Custom event to every client.</summary>
        public async Task BroadcastCustomAsync(string json)
        {
            var ev = new JObject
            {
                ["timeStamp"] = DateTime.UtcNow.ToString("o"),
                ["event"] = new JObject { ["source"] = "General", ["type"] = "Custom" },
                ["data"] = JToken.Parse(json),
            };
            foreach (var ws in _clients.Keys) await SendAsync(ws, ev);
        }

        private async Task SendAsync(WebSocket ws, JObject msg)
        {
            if (!_clients.TryGetValue(ws, out var gate)) return;
            var bytes = Encoding.UTF8.GetBytes(msg.ToString(Newtonsoft.Json.Formatting.None));
            await gate.WaitAsync();
            try { await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None); }
            finally { gate.Release(); }
        }

        private static async Task<JObject?> ReceiveAsync(WebSocket ws)
        {
            var buffer = new byte[8192];
            using var ms = new MemoryStream();
            WebSocketReceiveResult r;
            do
            {
                r = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                if (r.MessageType == WebSocketMessageType.Close) return null;
                ms.Write(buffer, 0, r.Count);
            } while (!r.EndOfMessage);
            return JObject.Parse(Encoding.UTF8.GetString(ms.ToArray()));
        }

        public void Dispose()
        {
            _cts.Cancel();
            try { _listener.Stop(); } catch { }
        }
    }

    internal static class StreamerBotTests
    {
        private static string TempDir()
        {
            var dir = Path.Combine(Path.GetTempPath(), "saberdeck-sb-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        /// <summary>Bridge wired like in the game; OBS is never connected here.</summary>
        private static (StreamerBotBridge Bridge, ConfigStore Store, SecretStore Secrets) CreateBridge(MockStreamerBotServer server, string? password, Action<SaberDeckConfig>? setup = null)
        {
            var dir = TempDir();
            var store = new ConfigStore(dir, NullLog.Instance);
            var cfg = store.Load();
            cfg.StreamerBot.Enabled = true;
            cfg.StreamerBot.Port = server.Port;
            cfg.StreamerBot.UseAuthentication = password != null;
            setup?.Invoke(cfg);
            var secrets = new SecretStore(dir, new FakeProtector(), NullLog.Instance);
            secrets.Load();
            if (password != null) secrets.SetSecret(SecretStore.StreamerBotKey, password);
            var conn = new ObsConnectionManager(() => new ObsConnectionSettings { Host = "127.0.0.1", Port = MockObsServer.FreePort() }, NullLog.Instance);
            var actions = new ActionsService(store, new ObsController(conn, NullLog.Instance), NullLog.Instance);
            return (new StreamerBotBridge(store, secrets, actions, NullLog.Instance), store, secrets);
        }

        private static QuickActionConfig SbAction(string name) => new QuickActionConfig
        {
            Name = name,
            Steps = { new QuickStep { Type = QuickStepTypes.StreamerBot, Mode = "run", SbActionId = "guid-alert", SbActionName = "Play Alert" } },
        };

        public static void Register()
        {
            Program.Add("Streamer.bot: command parsing (object, JSON string, foreign events ignored)", () =>
            {
                var run = StreamerBotCommand.Parse(JObject.Parse("{\"saberdeck\":\"run\",\"action\":\" BRB \"}"));
                Assert.True(run != null && run.Kind == StreamerBotCommand.Run && run.Argument == "BRB", "run");
                var priv = StreamerBotCommand.Parse(new JValue("{\"saberdeck\":\"PRIVACY\",\"state\":\"On\"}"));
                Assert.True(priv != null && priv.Kind == StreamerBotCommand.Privacy && priv.Argument == "on", "privacy from string");
                Assert.True(StreamerBotCommand.Parse(JObject.Parse("{\"saberdeck\":\"privacy\"}"))!.Argument == "toggle", "default toggle");
                Assert.True(StreamerBotCommand.Parse(JObject.Parse("{\"event\":\"mediaPlayer\",\"action\":\"pause\"}")) == null, "other overlay ignored");
                Assert.True(StreamerBotCommand.Parse(JObject.Parse("{\"saberdeck\":\"run\"}")) == null, "run without name");
                Assert.True(StreamerBotCommand.Parse(JObject.Parse("{\"saberdeck\":\"privacy\",\"state\":\"maybe\"}")) == null, "bad state");
                Assert.True(StreamerBotCommand.Parse(JObject.Parse("{\"saberdeck\":\"shell\",\"cmd\":\"x\"}")) == null, "unknown kind");
                Assert.True(StreamerBotCommand.Parse(new JValue("Hello, world!")) == null, "plain string");
                Assert.True(StreamerBotCommand.Parse(null) == null, "null");
            });

            Program.Add("Streamer.bot: success text only claims OBS confirmation for OBS steps", () =>
            {
                Assert.Equal("actions.done_sb", ActionsService.DoneKey(SbAction("a")), "only Streamer.bot");
                var withDelay = SbAction("b");
                withDelay.Steps.Add(new QuickStep { Type = QuickStepTypes.Delay, Mode = "1" });
                Assert.Equal("actions.done_sb", ActionsService.DoneKey(withDelay), "Streamer.bot + wait");
                var mixed = SbAction("c");
                mixed.Steps.Add(new QuickStep { Type = QuickStepTypes.Scene, Scene = "Gameplay" });
                Assert.Equal("actions.done_mixed", ActionsService.DoneKey(mixed), "mixed");
                var obs = new QuickActionConfig { Name = "d", Steps = { new QuickStep { Type = QuickStepTypes.Scene, Scene = "Gameplay" } } };
                Assert.Equal("actions.done", ActionsService.DoneKey(obs), "only OBS");
            });

            Program.Add("Streamer.bot: off by default, config is validated", () =>
            {
                var dir = TempDir();
                File.WriteAllText(Path.Combine(dir, ConfigStore.FileName), "{\"configVersion\":5,\"streamerBot\":{\"port\":0,\"host\":\" \"}}");
                var cfg = new ConfigStore(dir, NullLog.Instance).Load();
                Assert.Equal(false, cfg.StreamerBot.Enabled, "off");
                Assert.Equal(false, cfg.StreamerBot.AllowRemote, "remote off");
                Assert.Equal(false, cfg.StreamerBot.AllowRemoteOutputs, "outputs off");
                Assert.Equal(false, cfg.StreamerBot.AllowRemotePrivacyOff, "privacy off off");
                Assert.Equal(8080, cfg.StreamerBot.Port, "port reset");
                Assert.Equal("127.0.0.1", cfg.StreamerBot.Host, "host reset");
                var fresh = new ConfigStore(TempDir(), NullLog.Instance).Load();
                Assert.Equal(false, fresh.StreamerBot.Enabled, "fresh off");
            });

            Program.Add("Streamer.bot: password is stored encrypted next to the OBS passwords", () =>
            {
                var dir = TempDir();
                var s = new SecretStore(dir, new FakeProtector(), NullLog.Instance);
                s.Load();
                s.SetSecret(SecretStore.StreamerBotKey, "sb-secret");
                Assert.True(!File.ReadAllText(Path.Combine(dir, SecretStore.FileName)).Contains("sb-secret"), "not in plain text");
                var s2 = new SecretStore(dir, new FakeProtector(), NullLog.Instance);
                s2.Load();
                Assert.Equal("sb-secret", s2.GetSecret(SecretStore.StreamerBotKey), "reloaded");
                Assert.True(!s2.HasObsPassword, "OBS password untouched");
                s2.SetSecret(SecretStore.StreamerBotKey, null);
                Assert.True(!s2.HasSecret(SecretStore.StreamerBotKey), "cleared");
            });

            Program.Add("Streamer.bot (mock): authenticates, subscribes to General.Custom and loads actions", async () =>
            {
                using var server = new MockStreamerBotServer { Password = "sb-pass" };
                var (bridge, _, _) = CreateBridge(server, "sb-pass");
                try
                {
                    await Assert.EventuallyAsync(() => bridge.Client.State == StreamerBotState.Connected && bridge.Client.Actions.Count == 2, "connected with actions");
                    Assert.Equal(1, server.Subscribed, "subscribed once");
                    Assert.Equal("1.0.0-mock", bridge.Client.Version, "version from Hello");
                }
                finally { bridge.Dispose(); }
            });

            Program.Add("Streamer.bot (mock): wrong password stops without retrying", async () =>
            {
                using var server = new MockStreamerBotServer { Password = "right" };
                var (bridge, _, _) = CreateBridge(server, "wrong");
                try
                {
                    await Assert.EventuallyAsync(() => bridge.Client.State == StreamerBotState.AuthenticationFailed, "auth failed");
                    await Task.Delay(2500);
                    Assert.Equal(1, server.AuthFailures, "no automatic retry with a wrong password");
                }
                finally { bridge.Dispose(); }
            });

            foreach (var mode in new[] { "close", "silent" })
            {
                Program.Add("Streamer.bot (mock): wrong password answered by '" + mode + "' also stops without retrying", async () =>
                {
                    using var server = new MockStreamerBotServer { Password = "right", WrongAuthMode = mode };
                    var old = StreamerBotClient.RequestTimeout;
                    StreamerBotClient.RequestTimeout = TimeSpan.FromSeconds(1);
                    var (bridge, _, _) = CreateBridge(server, "wrong");
                    try
                    {
                        await Assert.EventuallyAsync(() => bridge.Client.State == StreamerBotState.AuthenticationFailed, "auth failed");
                        await Task.Delay(2500);
                        Assert.Equal(1, server.AuthFailures, "no automatic retry");
                    }
                    finally
                    {
                        bridge.Dispose();
                        StreamerBotClient.RequestTimeout = old;
                    }
                });
            }

            Program.Add("Streamer.bot (mock): quick action step runs a Streamer.bot action (without OBS)", async () =>
            {
                using var server = new MockStreamerBotServer();
                var (bridge, store, _) = CreateBridge(server, null);
                try
                {
                    await Assert.EventuallyAsync(() => bridge.Client.State == StreamerBotState.Connected, "connected");
                    var action = SbAction("Alert");
                    store.Current.QuickActions.Add(action);
                    var actions = new ActionsService(store, new ObsController(new ObsConnectionManager(() => new ObsConnectionSettings(), NullLog.Instance), NullLog.Instance), NullLog.Instance);
                    actions.Runner.StreamerBotAction = (id, name) => bridge.Client.DoActionAsync(id, name);
                    var result = await actions.RunAsync(action);
                    Assert.True(result.Success, "ran: " + result.ErrorKey);
                    Assert.True(server.DoActions.TryDequeue(out var sent), "DoAction sent");
                    Assert.Equal("guid-alert", (string?)sent!["action"]!["id"], "by id");
                    Assert.Equal("Play Alert", (string?)sent["action"]!["name"], "with name");

                    var missing = new QuickActionConfig { Name = "Gone", Steps = { new QuickStep { Type = QuickStepTypes.StreamerBot, SbActionId = "deleted", SbActionName = "Deleted" } } };
                    var failed = await actions.RunAsync(missing);
                    Assert.True(!failed.Success && failed.ErrorKey == "sb.error_action_failed", "rejected action reported, not success");
                }
                finally { bridge.Dispose(); }
            });

            Program.Add("Streamer.bot (mock): remote commands are ignored unless allowed", async () =>
            {
                using var server = new MockStreamerBotServer();
                var (bridge, store, _) = CreateBridge(server, null, c => c.QuickActions.Add(SbAction("Alert")));
                try
                {
                    await Assert.EventuallyAsync(() => bridge.Client.State == StreamerBotState.Connected, "connected");
                    await server.BroadcastCustomAsync("{\"saberdeck\":\"run\",\"action\":\"Alert\"}");
                    await Assert.EventuallyAsync(() => bridge.Log.Count == 1, "logged");
                    Assert.Equal("sb.remote_disabled", bridge.Log[0].ResultKey, "disabled by default");
                    Assert.True(server.DoActions.IsEmpty, "nothing ran");

                    store.Current.StreamerBot.AllowRemote = true;
                    await server.BroadcastCustomAsync("{\"saberdeck\":\"run\",\"action\":\"alert\"}");
                    await Assert.EventuallyAsync(() => bridge.Log.Count == 2, "logged 2");
                    Assert.Equal("sb.remote_ok", bridge.Log[0].ResultKey, "ran (name case-insensitive)");
                    Assert.Equal(1, server.DoActions.Count, "ran once");

                    await server.BroadcastCustomAsync("{\"saberdeck\":\"run\",\"action\":\"Nope\"}");
                    await Assert.EventuallyAsync(() => bridge.Log.Count == 3, "logged 3");
                    Assert.Equal("sb.remote_unknown_action", bridge.Log[0].ResultKey, "unknown name");

                    await server.BroadcastCustomAsync("{\"event\":\"mediaPlayer\"}");
                    await Task.Delay(300);
                    Assert.Equal(3, bridge.Log.Count, "foreign custom event ignored");
                }
                finally { bridge.Dispose(); }
            });

            Program.Add("Streamer.bot: stream/recording actions and privacy-off need their own switch", async () =>
            {
                using var server = new MockStreamerBotServer();
                var stream = new QuickActionConfig { Name = "Go live", Steps = { new QuickStep { Type = QuickStepTypes.Stream, Mode = "start" } } };
                var (bridge, store, _) = CreateBridge(server, null, c => { c.AllowRemote(); c.QuickActions.Add(stream); });
                try
                {
                    var r1 = await bridge.HandleAsync(new StreamerBotCommand(StreamerBotCommand.Run, "Go live"));
                    Assert.Equal("sb.remote_blocked_output", r1, "stream start blocked");
                    store.Current.StreamerBot.AllowRemoteOutputs = true;
                    var r2 = await bridge.HandleAsync(new StreamerBotCommand(StreamerBotCommand.Run, "Go live"));
                    Assert.Equal("error.not_connected", r2, "allowed, but OBS is not connected: not queued");
                    var r3 = await bridge.HandleAsync(new StreamerBotCommand(StreamerBotCommand.Privacy, "off"));
                    Assert.Equal("sb.remote_ok", r3, "privacy already off");
                    var r4 = await bridge.HandleAsync(new StreamerBotCommand(StreamerBotCommand.Privacy, "on"));
                    Assert.Equal("privacy.setup_first", r4, "privacy without setup");
                    store.Current.Enabled = false;
                    var r5 = await bridge.HandleAsync(new StreamerBotCommand(StreamerBotCommand.Run, "Go live"));
                    Assert.Equal("sb.remote_disabled", r5, "mod switched off");
                }
                finally { bridge.Dispose(); }
            });
        }

        private static void AllowRemote(this SaberDeckConfig cfg) => cfg.StreamerBot.AllowRemote = true;
    }
}

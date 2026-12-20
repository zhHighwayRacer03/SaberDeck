using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using SaberDeck.Core.Logging;
using SaberDeck.Core.Obs;

namespace SaberDeck.Tests
{
    /// <summary>Integration tests against <see cref="MockObsServer"/> (simulated, not real OBS).</summary>
    internal static class ConnectionTests
    {
        private static (ObsConnectionManager Conn, ObsController Ctl) Create(MockObsServer server, string? password, bool autoReconnect = true, int? port = null)
        {
            var conn = new ObsConnectionManager(() => new ObsConnectionSettings
            {
                Host = "127.0.0.1",
                Port = port ?? server.Port,
                Password = password,
                AutoReconnect = autoReconnect,
            }, NullLog.Instance);
            return (conn, new ObsController(conn, NullLog.Instance));
        }

        public static void Register()
        {
            Program.Add("Mock: correct password connects and loads scenes + status", async () =>
            {
                using var server = new MockObsServer { Password = "correct horse" };
                var (conn, ctl) = Create(server, "correct horse");
                using (conn) using (ctl)
                {
                    conn.Connect();
                    await Assert.EventuallyAsync(() => ctl.Snapshot.HasData, "snapshot loaded");
                    Assert.Equal(ObsConnectionState.Connected, conn.State, "state");
                    Assert.Equal("Starting,Gameplay,BRB", string.Join(",", ctl.Snapshot.Scenes.Select(s => s.Name)), "OBS dock order");
                    Assert.Equal("Starting", ctl.Snapshot.CurrentProgramScene, "current");
                    Assert.Equal("31.0.0-mock", ctl.Snapshot.ObsVersion, "version");
                    Assert.True(ctl.Snapshot.Stream.Known && !ctl.Snapshot.Stream.Active, "stream offline");
                }
            });

            Program.Add("Mock: wrong password -> AuthenticationFailed, no automatic retry", async () =>
            {
                using var server = new MockObsServer { Password = "right" };
                var (conn, ctl) = Create(server, "wrong");
                using (conn) using (ctl)
                {
                    conn.Connect();
                    await Assert.EventuallyAsync(() => conn.State == ObsConnectionState.AuthenticationFailed, "auth failed state");
                    Assert.Equal("error.auth_failed", conn.LastErrorKey, "error key");
                    await Task.Delay(1500);
                    Assert.Equal(1, server.ConnectionCount, "no retries with a wrong password");
                    Assert.Equal(ObsConnectionState.AuthenticationFailed, conn.State, "state stays");
                }
            });

            Program.Add("Mock: missing password -> clear error, no Identify sent", async () =>
            {
                using var server = new MockObsServer { Password = "right" };
                var (conn, ctl) = Create(server, null);
                using (conn) using (ctl)
                {
                    conn.Connect();
                    await Assert.EventuallyAsync(() => conn.State == ObsConnectionState.AuthenticationFailed, "auth failed");
                    Assert.Equal("error.password_required", conn.LastErrorKey, "error key");
                    Assert.Equal(0, server.IdentifyCount, "identify count");
                }
            });

            Program.Add("Mock: server without authentication", async () =>
            {
                using var server = new MockObsServer { Password = null };
                var (conn, ctl) = Create(server, "ignored-password");
                using (conn) using (ctl)
                {
                    conn.Connect();
                    await Assert.EventuallyAsync(() => conn.State == ObsConnectionState.Connected, "connected");
                }
            });

            Program.Add("Mock: scene switch is confirmed by the OBS event (uses uuid)", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl) = Create(server, null);
                using (conn) using (ctl)
                {
                    conn.Connect();
                    await Assert.EventuallyAsync(() => ctl.Snapshot.HasData, "loaded");
                    var target = ctl.Snapshot.Scenes.First(s => s.Name == "Gameplay");
                    var result = await ctl.SwitchSceneAsync(target);
                    Assert.True(result.Success, "accepted");
                    await Assert.EventuallyAsync(() => ctl.Snapshot.CurrentProgramScene == "Gameplay", "event applied");
                    var sent = server.ReceivedRequestData.Last(d => d["sceneUuid"] != null || d["sceneName"] != null);
                    Assert.Equal("uuid-game", (string?)sent["sceneUuid"], "uuid used");
                }
            });

            Program.Add("Mock: older server without uuids switches by name", async () =>
            {
                using var server = new MockObsServer { SendUuids = false };
                var (conn, ctl) = Create(server, null);
                using (conn) using (ctl)
                {
                    conn.Connect();
                    await Assert.EventuallyAsync(() => ctl.Snapshot.HasData, "loaded");
                    var result = await ctl.SwitchSceneAsync(ctl.Snapshot.Scenes.First(s => s.Name == "BRB"));
                    Assert.True(result.Success, "accepted");
                    await Assert.EventuallyAsync(() => ctl.Snapshot.CurrentProgramScene == "BRB", "event applied");
                }
            });

            Program.Add("Mock: switching to a removed scene reports an error (no fake success)", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl) = Create(server, null);
                using (conn) using (ctl)
                {
                    conn.Connect();
                    await Assert.EventuallyAsync(() => ctl.Snapshot.HasData, "loaded");
                    var result = await ctl.SwitchSceneAsync(new ObsScene("Deleted", "uuid-deleted", 9));
                    Assert.True(!result.Success, "must fail");
                    Assert.Equal("error.not_found", result.ErrorKey, "error key (removed scene)");
                    Assert.Equal("Starting", ctl.Snapshot.CurrentProgramScene, "unchanged");
                }
            });

            Program.Add("Mock: scene list updates live from SceneListChanged", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl) = Create(server, null);
                using (conn) using (ctl)
                {
                    conn.Connect();
                    await Assert.EventuallyAsync(() => ctl.Snapshot.HasData, "loaded");
                    server.Scenes.Add(("Ending", "uuid-end"));
                    await server.BroadcastEventAsync("SceneListChanged", new JObject { ["scenes"] = server.SceneListJson()["scenes"] });
                    await Assert.EventuallyAsync(() => ctl.Snapshot.Scenes.Count == 4, "new scene visible");
                }
            });

            Program.Add("Mock: stream state event updates live status without polling", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl) = Create(server, null);
                using (conn) using (ctl)
                {
                    conn.Connect();
                    await Assert.EventuallyAsync(() => ctl.Snapshot.HasData, "loaded");
                    await server.BroadcastEventAsync("StreamStateChanged", new JObject { ["outputActive"] = true, ["outputState"] = "OBS_WEBSOCKET_OUTPUT_STARTED" });
                    await Assert.EventuallyAsync(() => ctl.Snapshot.Stream.Active, "live");
                    await server.BroadcastEventAsync("StreamStateChanged", new JObject { ["outputActive"] = false, ["outputState"] = "OBS_WEBSOCKET_OUTPUT_STOPPED" });
                    await Assert.EventuallyAsync(() => !ctl.Snapshot.Stream.Active, "offline");
                }
            });

            Program.Add("Mock: connection loss marks data stale, reconnects and refetches", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl) = Create(server, null);
                using (conn) using (ctl)
                {
                    conn.Connect();
                    await Assert.EventuallyAsync(() => ctl.Snapshot.HasData && !ctl.Snapshot.IsStale, "loaded");
                    server.DropAll();
                    await Assert.EventuallyAsync(() => ctl.Snapshot.IsStale, "stale after loss");
                    Assert.True(conn.State == ObsConnectionState.Reconnecting || conn.State == ObsConnectionState.Connecting, "reconnecting: " + conn.State);
                    var failed = await ctl.SwitchSceneAsync(ctl.Snapshot.Scenes[1]);
                    Assert.True(!failed.Success, "actions blocked while disconnected");
                    await Assert.EventuallyAsync(() => conn.State == ObsConnectionState.Connected && !ctl.Snapshot.IsStale, "reconnected + fresh", 10000);
                    Assert.True(server.IdentifyCount >= 2, "identified again");
                    Assert.True(!server.ReceivedRequestTypes.Any(t => t.StartsWith("Start") || t.StartsWith("Stop")), "no output commands were ever sent");
                }
            });

            Program.Add("Mock: OBS not running -> Reconnecting with backoff, Disconnect stops it", async () =>
            {
                var port = MockObsServer.FreePort(); // nothing listens here
                using var dummy = new MockObsServer();
                var (conn, ctl) = Create(dummy, null, port: port);
                using (conn) using (ctl)
                {
                    conn.Connect();
                    await Assert.EventuallyAsync(() => conn.State == ObsConnectionState.Reconnecting && conn.NextRetryUtc != null, "reconnecting");
                    Assert.Equal("error.obs_unreachable", conn.LastErrorKey, "error key");
                    await conn.DisconnectAsync();
                    Assert.Equal(ObsConnectionState.Disconnected, conn.State, "disconnected");
                    Assert.True(!conn.IsActive, "loop stopped");
                }
            });

            Program.Add("Mock: auto reconnect off -> stays disconnected after loss", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl) = Create(server, null, autoReconnect: false);
                using (conn) using (ctl)
                {
                    conn.Connect();
                    await Assert.EventuallyAsync(() => conn.State == ObsConnectionState.Connected, "connected");
                    server.DropAll();
                    await Assert.EventuallyAsync(() => conn.State == ObsConnectionState.Disconnected, "disconnected");
                    await Task.Delay(1500);
                    Assert.Equal(1, server.ConnectionCount, "no reconnect");
                }
            });

            Program.Add("Mock: request timeout surfaces as error, connection stays usable", async () =>
            {
                using var server = new MockObsServer();
                var (conn, ctl) = Create(server, null);
                using (conn) using (ctl)
                {
                    conn.Connect();
                    await Assert.EventuallyAsync(() => ctl.Snapshot.HasData, "loaded");
                    server.SwallowRequests.Add("SetCurrentProgramScene");
                    var session = conn.CurrentSession!;
                    await Assert.ThrowsAsync<ObsTimeoutException>(() => session.RequestAsync("SetCurrentProgramScene",
                        new JObject { ["sceneName"] = "BRB" }, TimeSpan.FromMilliseconds(300)), "timeout");
                    var v = await session.RequestAsync("GetVersion");
                    Assert.Equal("31.0.0-mock", (string?)v["obsVersion"], "still usable");
                }
            });

            Program.Add("Mock: Test Connection does not affect the main connection", async () =>
            {
                using var server = new MockObsServer { Password = "pw" };
                var ok = await ObsConnectionManager.TestAsync(new ObsConnectionSettings { Host = "127.0.0.1", Port = server.Port, Password = "pw" }, NullLog.Instance, CancellationToken.None);
                Assert.True(ok.Success && ok.ObsVersion == "31.0.0-mock", "test ok");
                var bad = await ObsConnectionManager.TestAsync(new ObsConnectionSettings { Host = "127.0.0.1", Port = server.Port, Password = "nope" }, NullLog.Instance, CancellationToken.None);
                Assert.Equal("error.auth_failed", bad.ErrorKey, "bad password");
                var invalid = await ObsConnectionManager.TestAsync(new ObsConnectionSettings { Host = "", Port = server.Port }, NullLog.Instance, CancellationToken.None);
                Assert.Equal("error.host_empty", invalid.ErrorKey, "validation");
            });

            Program.Add("Mock: non-OBS server is reported as protocol/unreachable error", async () =>
            {
                // A plain HTTP server that refuses the WebSocket upgrade.
                var port = MockObsServer.FreePort();
                using var http = new System.Net.HttpListener();
                http.Prefixes.Add("http://127.0.0.1:" + port + "/");
                http.Start();
                _ = Task.Run(async () => { while (true) { var c = await http.GetContextAsync(); c.Response.StatusCode = 404; c.Response.Close(); } });
                var r = await ObsConnectionManager.TestAsync(new ObsConnectionSettings { Host = "127.0.0.1", Port = port }, NullLog.Instance, CancellationToken.None);
                Assert.True(!r.Success, "fails");
            });
        }
    }
}

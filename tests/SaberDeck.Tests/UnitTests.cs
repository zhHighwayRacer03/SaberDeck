using System;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using SaberDeck.Core.Logging;
using SaberDeck.Core.Obs;

namespace SaberDeck.Tests
{
    internal static class UnitTests
    {
        public static void Register()
        {
            Program.Add("Auth: documented obs-websocket example values", () =>
            {
                // Example from obs-websocket docs/generated/protocol.md ("Creating an authentication string").
                var auth = ObsAuth.CreateAuthenticationString("supersecretpassword",
                    "lM1GncleQOaCu9lT1yeUZhFYnqhsLLP1G5lAGo3ixaI=",
                    "+IxH4CnCiqpX1rM9scsNynZzbOe4KhDeYcTNS3PDaeY=");
                Assert.Equal("1Ct943GAT+6YQUUX47Ia/ncufilbe6+oD6lY+5kaCu4=", auth, "auth string");
            });

            Program.Add("Messages: Identify envelope", () =>
            {
                var json = JObject.Parse(ObsMessages.Identify(1, "abc", ObsEventSubscription.Scenes | ObsEventSubscription.Outputs));
                Assert.Equal(1, (int)json["op"]!, "op");
                Assert.Equal(1, (int)json["d"]!["rpcVersion"]!, "rpcVersion");
                Assert.Equal("abc", (string?)json["d"]!["authentication"], "authentication");
                Assert.Equal(68, (int)json["d"]!["eventSubscriptions"]!, "subscriptions bitmask");
            });

            Program.Add("Messages: Identify without password has no authentication field", () =>
            {
                var json = JObject.Parse(ObsMessages.Identify(1, null, ObsEventSubscription.None));
                Assert.True(json["d"]!["authentication"] == null, "authentication must be absent");
            });

            Program.Add("Messages: TryParse rejects invalid input", () =>
            {
                Assert.True(!ObsMessages.TryParse("not json", out _, out _), "garbage");
                Assert.True(!ObsMessages.TryParse("{\"op\":\"x\",\"d\":{}}", out _, out _), "op as string");
                Assert.True(!ObsMessages.TryParse("{\"op\":5}", out _, out _), "missing d");
                Assert.True(ObsMessages.TryParse("{\"op\":5,\"d\":{\"eventType\":\"X\"}}", out var op, out var d) && op == 5 && (string?)d["eventType"] == "X", "valid");
            });

            Program.Add("RequestTracker: matches responses by id, ignores unknown ids", async () =>
            {
                var t = new ObsRequestTracker();
                var (id1, r1) = t.Register("GetVersion");
                var (id2, r2) = t.Register("GetSceneList");
                Assert.True(id1 != id2, "ids unique");
                Assert.True(!t.HandleResponse(new JObject { ["requestId"] = "nope" }), "unknown id ignored");
                t.HandleResponse(new JObject { ["requestId"] = id2, ["requestStatus"] = new JObject { ["result"] = true, ["code"] = 100 }, ["responseData"] = new JObject { ["x"] = 2 } });
                Assert.True(r2.IsCompleted && !r1.IsCompleted, "only the matching request completes");
                Assert.Equal(2, (int)(await r2)["x"]!, "response data");
                Assert.True(!t.HandleResponse(new JObject { ["requestId"] = id2 }), "late duplicate ignored");
            });

            Program.Add("RequestTracker: failed status throws ObsRequestFailedException", async () =>
            {
                var t = new ObsRequestTracker();
                var (id, r) = t.Register("SetCurrentProgramScene");
                t.HandleResponse(new JObject { ["requestId"] = id, ["requestStatus"] = new JObject { ["result"] = false, ["code"] = 600, ["comment"] = "missing" } });
                var ex = await Assert.ThrowsAsync<ObsRequestFailedException>(() => r, "failed request");
                Assert.Equal(600, ex.Code, "code");
            });

            Program.Add("RequestTracker: FailAll fails every pending request", async () =>
            {
                var t = new ObsRequestTracker();
                var (_, r1) = t.Register("A");
                var (_, r2) = t.Register("B");
                t.FailAll(new ObsNotConnectedException("gone"));
                await Assert.ThrowsAsync<ObsNotConnectedException>(() => r1, "r1");
                await Assert.ThrowsAsync<ObsNotConnectedException>(() => r2, "r2");
                Assert.Equal(0, t.PendingCount, "pending");
            });

            Program.Add("RequestTracker: bounded number of pending requests", () =>
            {
                var t = new ObsRequestTracker();
                for (int i = 0; i < ObsRequestTracker.MaxPending; i++) t.Register("X");
                try { t.Register("X"); throw new AssertionException("expected InvalidOperationException"); }
                catch (InvalidOperationException) { }
            });

            Program.Add("ReconnectPolicy: capped exponential backoff", () =>
            {
                var seq = Enumerable.Range(0, 8).Select(ReconnectPolicy.GetDelaySeconds).ToArray();
                Assert.Equal("1,2,4,8,16,30,30,30", string.Join(",", seq), "delays");
            });

            Program.Add("Endpoint: validation", () =>
            {
                Assert.Equal(null, ObsEndpoint.TryCreate("127.0.0.1", 4455, out var e), "localhost ok");
                Assert.Equal("ws://127.0.0.1:4455/", e!.ToUri().ToString(), "uri");
                Assert.Equal(null, ObsEndpoint.TryCreate("192.168.1.20", 4455, out _), "LAN ok");
                Assert.Equal(null, ObsEndpoint.TryCreate("streampc", 4455, out _), "hostname ok");
                Assert.Equal("error.host_empty", ObsEndpoint.TryCreate(" ", 4455, out _), "empty");
                Assert.Equal("error.host_invalid", ObsEndpoint.TryCreate("ws://127.0.0.1", 4455, out _), "scheme");
                Assert.Equal("error.host_invalid", ObsEndpoint.TryCreate("127.0.0.1:4455", 4455, out _), "port in host");
                Assert.Equal("error.port_invalid", ObsEndpoint.TryCreate("127.0.0.1", 0, out _), "port 0");
                Assert.Equal("error.port_invalid", ObsEndpoint.TryCreate("127.0.0.1", 70000, out _), "port too big");
            });

            Program.Add("SceneList: sorted like the OBS dock, uuids kept, empty names skipped", () =>
            {
                var arr = JArray.Parse("[{\"sceneName\":\"C\",\"sceneIndex\":0,\"sceneUuid\":\"u3\"},{\"sceneName\":\"\",\"sceneIndex\":1},{\"sceneName\":\"A\",\"sceneIndex\":2,\"sceneUuid\":\"u1\"}]");
                var scenes = ObsController.ParseSceneList(arr);
                Assert.Equal("A,C", string.Join(",", scenes.Select(s => s.Name)), "order");
                Assert.Equal("u1", scenes[0].Uuid, "uuid");
            });

            Program.Add("Scene: same-named scenes are distinguished by uuid", () =>
            {
                var a = new ObsScene("Cam", "u1", 0);
                Assert.True(a.Matches("Cam", "u1") && !a.Matches("Cam", "u2"), "uuid match");
                var legacy = new ObsScene("Cam", null, 0);
                Assert.True(legacy.Matches("Cam", null), "name fallback");
            });

            Program.Add("OutputStatus: duration only while active, frozen while paused", () =>
            {
                var t0 = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                var live = ObsController.ParseOutputStatus(JObject.Parse("{\"outputActive\":true,\"outputDuration\":60000}"), t0);
                Assert.Equal(TimeSpan.FromSeconds(70), live.DurationAt(t0.AddSeconds(10)), "extrapolated");
                var off = ObsController.ParseOutputStatus(JObject.Parse("{\"outputActive\":false,\"outputDuration\":60000}"), t0);
                Assert.Equal<TimeSpan?>(null, off.DurationAt(t0), "inactive has no duration");
                var paused = ObsController.ParseOutputStatus(JObject.Parse("{\"outputActive\":true,\"outputPaused\":true,\"outputDuration\":5000}"), t0);
                Assert.Equal(TimeSpan.FromSeconds(5), paused.DurationAt(t0.AddSeconds(30)), "paused");
            });

            Program.Add("Redactor: hides passwords, auth strings and user names", () =>
            {
                var s = Redactor.Redact("{\"authentication\":\"abc\",\"obsPassword\":\"x\"} C:\\Users\\scher\\Desktop");
                Assert.True(!s.Contains("abc") && !s.Contains("\"x\"") && !s.Contains("scher"), s);
            });

            Program.Add("ErrorKeys: exception mapping", () =>
            {
                Assert.Equal("error.auth_failed", ObsErrorKeys.FromException(new ObsAuthenticationException("x", false)), "auth");
                Assert.Equal("error.password_required", ObsErrorKeys.FromException(new ObsAuthenticationException("x", true)), "missing pw");
                Assert.Equal("error.obs_unreachable", ObsErrorKeys.FromException(new System.Net.WebSockets.WebSocketException()), "socket");
            });
        }
    }
}

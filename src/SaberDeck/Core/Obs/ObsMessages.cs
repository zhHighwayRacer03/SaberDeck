using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SaberDeck.Core.Obs
{
    /// <summary>Builds and parses the JSON envelope { "op": n, "d": { ... } }.</summary>
    public static class ObsMessages
    {
        public static string Identify(int rpcVersion, string? authentication, ObsEventSubscription subscriptions)
        {
            var d = new JObject
            {
                ["rpcVersion"] = rpcVersion,
                ["eventSubscriptions"] = (int)subscriptions,
            };
            if (authentication != null) d["authentication"] = authentication;
            return Envelope(ObsOpCode.Identify, d);
        }

        /// <summary>Changes the event subscriptions of an identified session (op 3).</summary>
        public static string Reidentify(ObsEventSubscription subscriptions) =>
            Envelope(ObsOpCode.Reidentify, new JObject { ["eventSubscriptions"] = (int)subscriptions });

        public static string Request(string requestType, string requestId, JObject? requestData)
        {
            var d = new JObject
            {
                ["requestType"] = requestType,
                ["requestId"] = requestId,
            };
            if (requestData != null) d["requestData"] = requestData;
            return Envelope(ObsOpCode.Request, d);
        }

        public static string Envelope(int op, JObject d)
        {
            var root = new JObject { ["op"] = op, ["d"] = d };
            return root.ToString(Formatting.None);
        }

        /// <summary>Parses an incoming message. Returns false for anything that is not a valid envelope.</summary>
        public static bool TryParse(string json, out int op, out JObject d)
        {
            op = -1;
            d = new JObject();
            JObject root;
            try
            {
                root = JObject.Parse(json);
            }
            catch (JsonException)
            {
                return false;
            }
            var opToken = root["op"];
            if (opToken == null || opToken.Type != JTokenType.Integer) return false;
            if (!(root["d"] is JObject data)) return false;
            op = (int)opToken;
            d = data;
            return true;
        }
    }
}

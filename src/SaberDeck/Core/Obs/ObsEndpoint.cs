using System;
using System.Globalization;

namespace SaberDeck.Core.Obs
{
    /// <summary>Validated OBS WebSocket target (host + port). Only plain ws:// on the local machine or LAN;
    /// no port forwarding / public exposure is ever required.</summary>
    public sealed class ObsEndpoint
    {
        public string Host { get; }
        public int Port { get; }

        private ObsEndpoint(string host, int port)
        {
            Host = host;
            Port = port;
        }

        public Uri ToUri()
        {
            var host = Host.Contains(":") && !Host.StartsWith("[", StringComparison.Ordinal) ? "[" + Host + "]" : Host;
            return new Uri("ws://" + host + ":" + Port.ToString(CultureInfo.InvariantCulture) + "/");
        }

        public override string ToString() => ToUri().ToString();

        /// <summary>Validates user input. Returns an error key (localization key) or null on success.</summary>
        public static string? TryCreate(string? host, int port, out ObsEndpoint? endpoint)
        {
            endpoint = null;
            var h = (host ?? string.Empty).Trim();
            if (h.Length == 0) return "error.host_empty";
            if (h.Contains("://") || h.Contains("/") || h.Contains(" ") || h.Length > 253) return "error.host_invalid";
            if (port < 1 || port > 65535) return "error.port_invalid";
            if (Uri.CheckHostName(h.Trim('[', ']')) == UriHostNameType.Unknown) return "error.host_invalid";
            endpoint = new ObsEndpoint(h, port);
            return null;
        }
    }
}

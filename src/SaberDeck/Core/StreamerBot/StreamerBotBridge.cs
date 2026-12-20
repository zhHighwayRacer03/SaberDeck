using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using SaberDeck.Core.Actions;
using SaberDeck.Core.Config;
using SaberDeck.Core.Logging;

namespace SaberDeck.Core.StreamerBot
{
    /// <summary>A command Streamer.bot sent to SaberDeck through a custom WebSocket broadcast.</summary>
    public sealed class StreamerBotCommand
    {
        public const string Run = "run";
        public const string Privacy = "privacy";

        public string Kind { get; }
        /// <summary>Quick action name (run) or on/off/toggle (privacy).</summary>
        public string Argument { get; }

        public StreamerBotCommand(string kind, string argument)
        {
            Kind = kind;
            Argument = argument;
        }

        /// <summary>
        /// Reads the payload of a General.Custom event. Expected (from a Streamer.bot C# action):
        /// CPH.WebsocketBroadcastJson("{\"saberdeck\":\"run\",\"action\":\"My action\"}") or
        /// {"saberdeck":"privacy","state":"on|off|toggle"}. Anything else (other overlays use custom events too) is null.
        /// </summary>
        public static StreamerBotCommand? Parse(JToken? data)
        {
            if (data == null) return null;
            JObject? obj = data as JObject;
            if (obj == null && data.Type == JTokenType.String)
            {
                var text = ((string?)data ?? string.Empty).Trim();
                if (!text.StartsWith("{")) return null;
                try { obj = JObject.Parse(text); } catch (Exception) { return null; }
            }
            if (obj == null) return null;
            var kind = ((string?)obj["saberdeck"])?.Trim().ToLowerInvariant();
            switch (kind)
            {
                case Run:
                    var name = ((string?)obj["action"])?.Trim();
                    return string.IsNullOrEmpty(name) ? null : new StreamerBotCommand(Run, name!);
                case Privacy:
                    var state = (((string?)obj["state"]) ?? "toggle").Trim().ToLowerInvariant();
                    return state == "on" || state == "off" || state == "toggle" ? new StreamerBotCommand(Privacy, state) : null;
                default:
                    return null;
            }
        }
    }

    public sealed class StreamerBotLogEntry
    {
        public DateTime Time { get; }
        public string Command { get; }
        public string ResultKey { get; }
        public StreamerBotLogEntry(DateTime time, string command, string resultKey)
        {
            Time = time;
            Command = command;
            ResultKey = resultKey;
        }
    }

    /// <summary>
    /// Connects SaberDeck and Streamer.bot both ways: quick action steps can run Streamer.bot actions, and
    /// (only if allowed in the settings) Streamer.bot can run SaberDeck quick actions or switch privacy mode.
    /// Off unless the user enables it. Remote commands never start/stop outputs or end privacy unless the matching
    /// extra switch is on, are never queued or repeated, and are ignored while OBS is not connected.
    /// </summary>
    public sealed class StreamerBotBridge : IDisposable
    {
        public const int MaxLog = 20;

        private readonly ConfigStore _config;
        private readonly SecretStore _secrets;
        private readonly ActionsService _actions;
        private readonly ILog _log;
        private readonly List<StreamerBotLogEntry> _entries = new List<StreamerBotLogEntry>();

        public StreamerBotClient Client { get; }
        public event Action? LogChanged;

        public StreamerBotBridge(ConfigStore config, SecretStore secrets, ActionsService actions, ILog log)
        {
            _config = config;
            _secrets = secrets;
            _actions = actions;
            _log = log;
            Client = new StreamerBotClient(CreateSettings, log);
            Client.EventReceived += OnEvent;
            _actions.Runner.StreamerBotAction = (id, name) => Client.DoActionAsync(id, name);
            if (_config.Current.Enabled && _config.Current.StreamerBot.Enabled) Client.Connect();
        }

        public StreamerBotConfig Settings => _config.Current.StreamerBot;

        private StreamerBotSettings CreateSettings()
        {
            var cfg = _config.Current.StreamerBot;
            return new StreamerBotSettings
            {
                Host = cfg.Host,
                Port = cfg.Port,
                Endpoint = cfg.Endpoint,
                Password = cfg.UseAuthentication ? _secrets.GetSecret(SecretStore.StreamerBotKey) : null,
                AutoReconnect = true,
            };
        }

        public IReadOnlyList<StreamerBotLogEntry> Log
        {
            get { lock (_entries) return _entries.ToList(); }
        }

        /// <summary>Applies the enabled switch: connects or disconnects.</summary>
        public async Task ApplyEnabledAsync()
        {
            if (_config.Current.Enabled && Settings.Enabled)
            {
                if (!Client.IsActive) Client.Connect();
            }
            else
            {
                await Client.DisconnectAsync().ConfigureAwait(false);
            }
        }

        /// <summary>After host/port/password changes: reconnect with the new values (only if enabled).</summary>
        public async Task ReconnectAsync()
        {
            await Client.DisconnectAsync().ConfigureAwait(false);
            if (_config.Current.Enabled && Settings.Enabled) Client.Connect();
        }

        private void OnEvent(string source, string type, JToken? data)
        {
            if (!string.Equals(source, "General", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(type, "Custom", StringComparison.OrdinalIgnoreCase)) return;
            var command = StreamerBotCommand.Parse(data);
            if (command == null) return;
            _ = HandleAsync(command);
        }

        /// <summary>Runs one remote command once. Returns the result key (also written to the log).</summary>
        public async Task<string> HandleAsync(StreamerBotCommand command)
        {
            string result;
            try { result = await ExecuteAsync(command).ConfigureAwait(false); }
            catch (Exception ex)
            {
                _log.Error("Streamer.bot command failed.", ex);
                result = "sb.remote_failed";
            }
            var label = command.Kind == StreamerBotCommand.Run ? command.Argument : "privacy " + command.Argument;
            lock (_entries)
            {
                _entries.Insert(0, new StreamerBotLogEntry(DateTime.Now, label, result));
                if (_entries.Count > MaxLog) _entries.RemoveRange(MaxLog, _entries.Count - MaxLog);
            }
            _log.Info("Streamer.bot command '" + command.Kind + "': " + result);
            try { LogChanged?.Invoke(); } catch (Exception ex) { _log.Error("LogChanged handler threw.", ex); }
            return result;
        }

        private async Task<string> ExecuteAsync(StreamerBotCommand command)
        {
            var cfg = _config.Current;
            if (!cfg.Enabled || !cfg.StreamerBot.Enabled || !cfg.StreamerBot.AllowRemote) return "sb.remote_disabled";
            if (command.Kind == StreamerBotCommand.Run)
            {
                var action = cfg.QuickActions.FirstOrDefault(a => string.Equals(a.Name, command.Argument, StringComparison.Ordinal))
                             ?? cfg.QuickActions.FirstOrDefault(a => string.Equals(a.Name, command.Argument, StringComparison.OrdinalIgnoreCase));
                if (action == null) return "sb.remote_unknown_action";
                if (ActionsService.NeedsConfirmation(action) && !cfg.StreamerBot.AllowRemoteOutputs) return "sb.remote_blocked_output";
                if (_actions.Runner.IsRunning(action)) return "sb.remote_busy";
                var run = await _actions.RunAsync(action).ConfigureAwait(false);
                return run.Success ? "sb.remote_ok" : (run.ErrorKey ?? "sb.remote_failed");
            }
            // privacy
            var active = _actions.Privacy.Active;
            var wantOn = command.Argument == "on" || (command.Argument == "toggle" && !active);
            if (wantOn == active) return "sb.remote_ok"; // already in the requested state
            if (!wantOn && !cfg.StreamerBot.AllowRemotePrivacyOff) return "sb.remote_blocked_privacy";
            if (!_actions.Privacy.IsConfigured) return "privacy.setup_first";
            var privacy = await _actions.TogglePrivacyAsync().ConfigureAwait(false);
            return privacy.Success ? "sb.remote_ok" : (privacy.FirstErrorKey ?? "sb.remote_failed");
        }

        public void Dispose()
        {
            Client.EventReceived -= OnEvent;
            _actions.Runner.StreamerBotAction = null;
            Client.Dispose();
        }
    }
}

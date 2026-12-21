using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using SaberDeck.Core.Config;
using SaberDeck.Core.Logging;

namespace SaberDeck.Core.Obs
{
    /// <summary>Latest level of one audio input (from OBS' InputVolumeMeters event).</summary>
    public readonly struct MeterLevel
    {
        public float MagnitudeDb { get; }
        public float PeakDb { get; }
        public DateTime Utc { get; }

        public MeterLevel(float magnitudeDb, float peakDb, DateTime utc)
        {
            MagnitudeDb = magnitudeDb;
            PeakDb = peakDb;
            Utc = utc;
        }
    }

    [Flags]
    public enum StreamWarning
    {
        None = 0,
        /// <summary>OBS drops frames because the connection cannot keep up.</summary>
        SkippedFrames = 1,
        /// <summary>The network is congested (OBS' congestion value is high).</summary>
        Congestion = 2,
        /// <summary>The stream lost its connection and OBS is reconnecting.</summary>
        Reconnecting = 4,
    }

    public enum ChapterSupport
    {
        Unknown,
        Supported,
        /// <summary>OBS / obs-websocket does not offer CreateRecordChapter (needs OBS 30.2+).</summary>
        ObsTooOld,
        /// <summary>The recording format is not Hybrid MP4 / Hybrid MOV (or a custom FFmpeg output).</summary>
        WrongFormat,
        /// <summary>The format could not be read from OBS.</summary>
        NotReadable,
    }

    /// <summary>One sample of GetStreamStatus, for the health check.</summary>
    public readonly struct StreamSample
    {
        public long Skipped { get; }
        public long Total { get; }
        public double Congestion { get; }
        public bool Reconnecting { get; }

        public StreamSample(long skipped, long total, double congestion, bool reconnecting)
        {
            Skipped = skipped;
            Total = total;
            Congestion = congestion;
            Reconnecting = reconnecting;
        }
    }

    /// <summary>
    /// Read-only monitoring on top of the OBS connection: audio levels (only subscribed while someone shows them),
    /// stream health warnings, and chapter markers in the running recording. Never starts or stops anything.
    /// </summary>
    public sealed class ObsMonitor : IDisposable
    {
        public static TimeSpan HealthPollInterval = TimeSpan.FromSeconds(2);
        /// <summary>A warning stays visible at least this long after it was last seen.</summary>
        public static TimeSpan WarningHold = TimeSpan.FromSeconds(10);
        public const double SkippedRatioWarning = 0.01; // 1 % of the frames in the last interval
        public const long SkippedMinimum = 5;
        public const double CongestionWarning = 0.5;
        public const float SilenceDb = -60f;

        private static readonly string[] ChapterFormats = { "hybrid_mp4", "hybrid_mov" };

        private readonly ObsConnectionManager _connection;
        private readonly ObsController _obs;
        private readonly ConfigStore _config;
        private readonly ILog _log;
        private readonly object _gate = new object();
        private readonly HashSet<string> _meterOwners = new HashSet<string>();
        private readonly Dictionary<string, MeterLevel> _levels = new Dictionary<string, MeterLevel>(StringComparer.Ordinal);
        private CancellationTokenSource? _sessionCts;
        private bool _metersSubscribed;
        private bool _reconnectingEvent;
        private StreamSample? _lastSample;
        private readonly Dictionary<StreamWarning, DateTime> _lastSeen = new Dictionary<StreamWarning, DateTime>();

        public StreamWarning Warnings { get; private set; }
        public ChapterSupport ChapterSupport { get; private set; }
        /// <summary>Recording format as OBS reports it (for messages), e.g. "mkv".</summary>
        public string? RecordFormat { get; private set; }
        public string? LastChapterError { get; private set; }

        /// <summary>(old, new) warnings. Raised on a background thread.</summary>
        public event Action<StreamWarning, StreamWarning>? WarningsChanged;
        public event Action? ChapterSupportChanged;

        public ObsMonitor(ObsConnectionManager connection, ObsController obs, ConfigStore config, ILog log)
        {
            _connection = connection;
            _obs = obs;
            _config = config;
            _log = log;
            _connection.SessionReady += OnSessionReady;
            _connection.EventReceived += OnEvent;
            _connection.StateChanged += OnStateChanged;
        }

        // ---------------- audio levels ----------------

        /// <summary>Levels are only subscribed (50 ms event) while at least one owner shows them.</summary>
        public void SetMetersWanted(string owner, bool wanted)
        {
            bool changed;
            lock (_gate)
            {
                changed = wanted ? _meterOwners.Add(owner) : _meterOwners.Remove(owner);
                if (_meterOwners.Count == 0) _levels.Clear();
            }
            if (changed) _ = ApplyMeterSubscriptionAsync();
        }

        public bool MetersWanted { get { lock (_gate) return _meterOwners.Count > 0; } }

        public bool TryGetLevel(string? name, string? uuid, out MeterLevel level)
        {
            lock (_gate)
            {
                if (!string.IsNullOrEmpty(uuid) && _levels.TryGetValue("u:" + uuid, out level)) return true;
                if (!string.IsNullOrEmpty(name) && _levels.TryGetValue("n:" + name, out level)) return true;
            }
            level = default;
            return false;
        }

        private async Task ApplyMeterSubscriptionAsync()
        {
            var session = _connection.CurrentSession;
            if (session == null || !session.IsOpen) return;
            var want = MetersWanted;
            lock (_gate)
            {
                if (_metersSubscribed == want) return;
                _metersSubscribed = want;
            }
            var subs = ObsConnectionManager.Subscriptions | (want ? ObsEventSubscription.InputVolumeMeters : ObsEventSubscription.None);
            try { await session.ReidentifyAsync(subs).ConfigureAwait(false); }
            catch (Exception ex)
            {
                lock (_gate) _metersSubscribed = !want;
                _log.Debug("Reidentify failed: " + ex.Message);
            }
        }

        /// <summary>Parses InputVolumeMeters: per input the loudest channel (magnitude and peak) in dBFS.</summary>
        public static IEnumerable<(string? Name, string? Uuid, MeterLevel Level)> ParseMeters(JObject data, DateTime utc)
        {
            foreach (var input in (data["inputs"] as JArray ?? new JArray()).OfType<JObject>())
            {
                double magnitude = 0, peak = 0;
                foreach (var channel in (input["inputLevelsMul"] as JArray ?? new JArray()).OfType<JArray>())
                {
                    if (channel.Count > 0) magnitude = Math.Max(magnitude, (double?)channel[0] ?? 0);
                    if (channel.Count > 1) peak = Math.Max(peak, (double?)channel[1] ?? 0);
                }
                yield return ((string?)input["inputName"], (string?)input["inputUuid"], new MeterLevel(ToDb(magnitude), ToDb(peak), utc));
            }
        }

        public static float ToDb(double mul)
        {
            if (mul <= 0) return SilenceDb;
            var db = 20.0 * Math.Log10(mul);
            return (float)Math.Max(SilenceDb, Math.Min(0, db));
        }

        // ---------------- stream health ----------------

        /// <summary>Warnings from two consecutive samples (pure, for tests).</summary>
        public static StreamWarning Evaluate(StreamSample? previous, StreamSample current, bool reconnectingEvent)
        {
            var w = StreamWarning.None;
            if (current.Reconnecting || reconnectingEvent) w |= StreamWarning.Reconnecting;
            if (current.Congestion >= CongestionWarning) w |= StreamWarning.Congestion;
            if (previous != null)
            {
                var skipped = current.Skipped - previous.Value.Skipped;
                var total = current.Total - previous.Value.Total;
                if (skipped >= SkippedMinimum && total > 0 && (double)skipped / total >= SkippedRatioWarning)
                    w |= StreamWarning.SkippedFrames;
            }
            return w;
        }

        private bool HealthWanted
        {
            get
            {
                var c = _config.Current;
                return c.Enabled && (c.Hud.StreamWarnings || c.Hud.WarningHaptics);
            }
        }

        private async Task HealthLoopAsync(ObsSession session, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    if (HealthWanted && _obs.Snapshot.Stream.Active && session.IsOpen)
                    {
                        var s = await session.RequestAsync("GetStreamStatus", null, null, ct).ConfigureAwait(false);
                        var sample = new StreamSample(
                            (long?)s["outputSkippedFrames"] ?? 0, (long?)s["outputTotalFrames"] ?? 0,
                            (double?)s["outputCongestion"] ?? 0, (bool?)s["outputReconnecting"] ?? false);
                        bool reconnectingEvent;
                        StreamSample? previous;
                        lock (_gate)
                        {
                            previous = _lastSample;
                            _lastSample = sample;
                            reconnectingEvent = _reconnectingEvent;
                        }
                        Publish(Evaluate(previous, sample, reconnectingEvent));
                    }
                    else
                    {
                        lock (_gate) _lastSample = null;
                        Publish(ReconnectingEventSeen() ? StreamWarning.Reconnecting : StreamWarning.None, hold: false);
                    }
                }
                catch (ObsNotConnectedException) { return; }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
                catch (Exception ex) { _log.Debug("Stream health check failed: " + ex.Message); }
                try { await Task.Delay(HealthPollInterval, ct).ConfigureAwait(false); }
                catch (OperationCanceledException) { return; }
            }
        }

        private bool ReconnectingEventSeen() { lock (_gate) return _reconnectingEvent; }

        /// <summary>Applies new raw warnings; each one is held for <see cref="WarningHold"/> after it was last seen.</summary>
        private void Publish(StreamWarning raw, bool hold = true)
        {
            var now = DateTime.UtcNow;
            StreamWarning old, result = StreamWarning.None;
            lock (_gate)
            {
                foreach (StreamWarning flag in new[] { StreamWarning.SkippedFrames, StreamWarning.Congestion, StreamWarning.Reconnecting })
                {
                    if ((raw & flag) != 0) _lastSeen[flag] = now;
                    else if (!hold) _lastSeen.Remove(flag);
                    if (_lastSeen.TryGetValue(flag, out var seen) && now - seen <= WarningHold) result |= flag;
                }
                old = Warnings;
                Warnings = result;
            }
            if (old != result)
            {
                try { WarningsChanged?.Invoke(old, result); }
                catch (Exception ex) { _log.Error("WarningsChanged handler threw.", ex); }
            }
        }

        // ---------------- chapters ----------------

        /// <summary>Checks whether OBS can put chapter markers into the recording (OBS 30.2+, Hybrid MP4/MOV).</summary>
        public async Task<ChapterSupport> CheckChapterSupportAsync()
        {
            var session = _connection.CurrentSession;
            if (session == null || !session.IsOpen) return SetSupport(ChapterSupport.Unknown, null);
            try
            {
                var version = await session.RequestAsync("GetVersion").ConfigureAwait(false);
                var requests = (version["availableRequests"] as JArray)?.Select(t => (string?)t).ToList();
                if (requests == null || !requests.Contains("CreateRecordChapter")) return SetSupport(ChapterSupport.ObsTooOld, null);

                var mode = await ProfileParameterAsync(session, "Output", "Mode").ConfigureAwait(false);
                string? format;
                if (string.Equals(mode, "Advanced", StringComparison.OrdinalIgnoreCase))
                {
                    var type = await ProfileParameterAsync(session, "AdvOut", "RecType").ConfigureAwait(false);
                    if (string.Equals(type, "FFmpeg", StringComparison.OrdinalIgnoreCase)) return SetSupport(ChapterSupport.WrongFormat, "FFmpeg");
                    format = await ProfileParameterAsync(session, "AdvOut", "RecFormat2").ConfigureAwait(false)
                             ?? await ProfileParameterAsync(session, "AdvOut", "RecFormat").ConfigureAwait(false);
                }
                else
                {
                    format = await ProfileParameterAsync(session, "SimpleOutput", "RecFormat2").ConfigureAwait(false)
                             ?? await ProfileParameterAsync(session, "SimpleOutput", "RecFormat").ConfigureAwait(false);
                }
                return SetSupport(Classify(format), format);
            }
            catch (ObsRequestFailedException ex)
            {
                _log.Debug("Chapter check failed: " + ex.Message);
                return SetSupport(ChapterSupport.NotReadable, null);
            }
            catch (Exception ex) when (ex is ObsNotConnectedException || ex is ObsTimeoutException)
            {
                return SetSupport(ChapterSupport.Unknown, null);
            }
        }

        public static ChapterSupport Classify(string? format)
        {
            if (string.IsNullOrWhiteSpace(format)) return ChapterSupport.NotReadable;
            return ChapterFormats.Contains(format!.Trim().ToLowerInvariant()) ? ChapterSupport.Supported : ChapterSupport.WrongFormat;
        }

        private static async Task<string?> ProfileParameterAsync(ObsSession session, string category, string name)
        {
            var d = await session.RequestAsync("GetProfileParameter",
                new JObject { ["parameterCategory"] = category, ["parameterName"] = name }).ConfigureAwait(false);
            var value = (string?)d["parameterValue"];
            if (string.IsNullOrEmpty(value)) value = (string?)d["defaultParameterValue"];
            return string.IsNullOrEmpty(value) ? null : value;
        }

        private ChapterSupport SetSupport(ChapterSupport support, string? format)
        {
            var changed = ChapterSupport != support || RecordFormat != format;
            ChapterSupport = support;
            RecordFormat = format;
            if (changed)
            {
                try { ChapterSupportChanged?.Invoke(); }
                catch (Exception ex) { _log.Error("ChapterSupportChanged handler threw.", ex); }
            }
            return support;
        }

        /// <summary>Adds a chapter to the running recording. Returns null on success, else an error key.
        /// Only runs if the option is on, OBS was checked as supported, and a recording is running.</summary>
        public async Task<string?> CreateChapterAsync(string name)
        {
            var c = _config.Current;
            if (!c.Enabled || !c.Recording.ChapterPerSong) return "chapters.off";
            if (!_obs.Snapshot.Record.Active) return "chapters.not_recording";
            if (ChapterSupport != ChapterSupport.Supported) await CheckChapterSupportAsync().ConfigureAwait(false);
            if (ChapterSupport != ChapterSupport.Supported) return "chapters.unsupported";
            var session = _connection.CurrentSession;
            if (session == null || !session.IsOpen) return "error.not_connected";
            var chapter = name.Length > 120 ? name.Substring(0, 120) : name;
            try
            {
                await session.RequestAsync("CreateRecordChapter", new JObject { ["chapterName"] = chapter }).ConfigureAwait(false);
                LastChapterError = null;
                return null;
            }
            catch (ObsRequestFailedException ex)
            {
                // OBS refused (e.g. format changed since the check): stop trying for this recording.
                _log.Info("CreateRecordChapter failed: " + ex.Message);
                SetSupport(ChapterSupport.WrongFormat, RecordFormat);
                LastChapterError = "chapters.unsupported";
                return LastChapterError;
            }
            catch (Exception ex) when (ex is ObsNotConnectedException || ex is ObsTimeoutException)
            {
                return "error.timeout";
            }
        }

        // ---------------- connection plumbing ----------------

        private void OnSessionReady(ObsSession session)
        {
            var cts = new CancellationTokenSource();
            CancellationTokenSource? old;
            lock (_gate)
            {
                old = _sessionCts;
                _sessionCts = cts;
                _metersSubscribed = false;
                _reconnectingEvent = false;
                _lastSample = null;
                _levels.Clear();
            }
            old?.Cancel();
            _ = ApplyMeterSubscriptionAsync();
            _ = Task.Run(() => HealthLoopAsync(session, cts.Token));
            if (_config.Current.Recording.ChapterPerSong) _ = CheckChapterSupportAsync();
        }

        private void OnStateChanged()
        {
            if (_connection.State == ObsConnectionState.Connected) return;
            CancellationTokenSource? cts;
            lock (_gate)
            {
                cts = _sessionCts;
                _sessionCts = null;
                _levels.Clear();
                _metersSubscribed = false;
            }
            cts?.Cancel();
            Publish(StreamWarning.None, hold: false);
        }

        private void OnEvent(string type, JObject data)
        {
            switch (type)
            {
                case "InputVolumeMeters":
                    var now = DateTime.UtcNow;
                    lock (_gate)
                    {
                        if (_meterOwners.Count == 0) return;
                        foreach (var (name, uuid, level) in ParseMeters(data, now))
                        {
                            if (!string.IsNullOrEmpty(uuid)) _levels["u:" + uuid] = level;
                            if (!string.IsNullOrEmpty(name)) _levels["n:" + name] = level;
                        }
                    }
                    break;
                case "StreamStateChanged":
                    var state = (string?)data["outputState"];
                    lock (_gate) _reconnectingEvent = state == "OBS_WEBSOCKET_OUTPUT_RECONNECTING";
                    if (state == "OBS_WEBSOCKET_OUTPUT_RECONNECTING") Publish(StreamWarning.Reconnecting);
                    else if (state == "OBS_WEBSOCKET_OUTPUT_STOPPED") { lock (_gate) _lastSample = null; Publish(StreamWarning.None, hold: false); }
                    break;
                case "RecordStateChanged":
                    if ((string?)data["outputState"] == "OBS_WEBSOCKET_OUTPUT_STARTED" && _config.Current.Recording.ChapterPerSong)
                        _ = CheckChapterSupportAsync();
                    break;
                case "CurrentProfileChanged":
                    if (_config.Current.Recording.ChapterPerSong) _ = CheckChapterSupportAsync();
                    break;
            }
        }

        public void Dispose()
        {
            _connection.SessionReady -= OnSessionReady;
            _connection.EventReceived -= OnEvent;
            _connection.StateChanged -= OnStateChanged;
            lock (_gate) _sessionCts?.Cancel();
        }
    }
}

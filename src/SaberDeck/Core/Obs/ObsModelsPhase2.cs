using System;
using System.Collections.Generic;

namespace SaberDeck.Core.Obs
{
    /// <summary>An OBS input that has audio (shown in the Audio tab).</summary>
    public sealed class ObsAudioInput
    {
        public string Name { get; }
        public string? Uuid { get; }
        public string? Kind { get; }
        public bool Muted { get; }
        /// <summary>Volume in dB as reported by OBS (-100 = -inf ... 26).</summary>
        public double VolumeDb { get; }

        public ObsAudioInput(string name, string? uuid, string? kind, bool muted, double volumeDb)
        {
            Name = name;
            Uuid = uuid;
            Kind = kind;
            Muted = muted;
            VolumeDb = volumeDb;
        }

        public bool Matches(string? name, string? uuid)
        {
            if (!string.IsNullOrEmpty(Uuid) && !string.IsNullOrEmpty(uuid)) return Uuid == uuid;
            return name != null && Name == name;
        }

        public ObsAudioInput WithMuted(bool muted) => new ObsAudioInput(Name, Uuid, Kind, muted, VolumeDb);
        public ObsAudioInput WithVolume(double db) => new ObsAudioInput(Name, Uuid, Kind, Muted, db);
        public ObsAudioInput WithName(string name) => new ObsAudioInput(name, Uuid, Kind, Muted, VolumeDb);
    }

    /// <summary>A scene item of the scene shown in the Sources tab. Items inside a group have
    /// <see cref="Depth"/> 1 and <see cref="ContainerName"/> = the group's name. (Container, Id) is unique even if
    /// several items show the same source.</summary>
    public sealed class ObsSceneItem
    {
        public int Id { get; }
        public string SourceName { get; }
        public string? SourceUuid { get; }
        public string? InputKind { get; }
        public bool Enabled { get; }
        public bool IsGroup { get; }
        public bool IsScene { get; }
        public int Depth { get; }
        /// <summary>Scene or group that contains the item (used for SetSceneItemEnabled).</summary>
        public string ContainerName { get; }
        public string? ContainerUuid { get; }

        public ObsSceneItem(int id, string sourceName, string? sourceUuid, string? inputKind, bool enabled, bool isGroup,
            bool isScene, int depth, string containerName, string? containerUuid)
        {
            Id = id;
            SourceName = sourceName;
            SourceUuid = sourceUuid;
            InputKind = inputKind;
            Enabled = enabled;
            IsGroup = isGroup;
            IsScene = isScene;
            Depth = depth;
            ContainerName = containerName;
            ContainerUuid = containerUuid;
        }

        public string Key => ContainerName + "\u0001" + Id;

        public ObsSceneItem WithEnabled(bool enabled) =>
            new ObsSceneItem(Id, SourceName, SourceUuid, InputKind, enabled, IsGroup, IsScene, Depth, ContainerName, ContainerUuid);
    }

    /// <summary>Simple on/off output (replay buffer, virtual camera).</summary>
    public sealed class ObsToggleOutput
    {
        public static readonly ObsToggleOutput Unknown = new ObsToggleOutput(false, false, false);
        public static readonly ObsToggleOutput Unavailable = new ObsToggleOutput(true, false, true);

        public bool Known { get; }
        public bool Active { get; }
        /// <summary>OBS reports the output is not configured/enabled (e.g. replay buffer disabled in OBS settings).</summary>
        public bool NotAvailable { get; }

        public ObsToggleOutput(bool known, bool active, bool notAvailable)
        {
            Known = known;
            Active = active;
            NotAvailable = notAvailable;
        }
    }

    /// <summary>OBS performance statistics. Every value is what OBS reported; nothing is estimated.
    /// Stream bitrate is computed from two measured byte counters (see <see cref="BitrateCalculator"/>).</summary>
    public sealed class ObsStats
    {
        public double? ActiveFps { get; }
        public double? CpuUsage { get; }
        public double? MemoryMb { get; }
        public long? RenderSkippedFrames { get; }
        public long? RenderTotalFrames { get; }
        public long? OutputSkippedFrames { get; }
        public long? OutputTotalFrames { get; }
        public long? StreamSkippedFrames { get; }
        public long? StreamTotalFrames { get; }
        public double? StreamKbps { get; }
        public DateTime CapturedUtc { get; }

        public ObsStats(double? activeFps, double? cpuUsage, double? memoryMb, long? renderSkipped, long? renderTotal,
            long? outputSkipped, long? outputTotal, long? streamSkipped, long? streamTotal, double? streamKbps, DateTime capturedUtc)
        {
            ActiveFps = activeFps;
            CpuUsage = cpuUsage;
            MemoryMb = memoryMb;
            RenderSkippedFrames = renderSkipped;
            RenderTotalFrames = renderTotal;
            OutputSkippedFrames = outputSkipped;
            OutputTotalFrames = outputTotal;
            StreamSkippedFrames = streamSkipped;
            StreamTotalFrames = streamTotal;
            StreamKbps = streamKbps;
            CapturedUtc = capturedUtc;
        }
    }

    /// <summary>Computes stream bitrate from consecutive (outputBytes, outputDuration) samples of GetStreamStatus.</summary>
    public sealed class BitrateCalculator
    {
        private long? _lastBytes;
        private long? _lastDurationMs;

        /// <summary>Returns kbit/s, or null when there is no valid previous sample (first sample, restart, no progress).</summary>
        public double? Add(long bytes, long durationMs)
        {
            double? result = null;
            if (_lastBytes != null && _lastDurationMs != null)
            {
                var dBytes = bytes - _lastBytes.Value;
                var dMs = durationMs - _lastDurationMs.Value;
                if (dBytes >= 0 && dMs > 0) result = dBytes * 8.0 / dMs; // bytes*8 / ms = kbit/s
            }
            _lastBytes = bytes;
            _lastDurationMs = durationMs;
            return result;
        }

        public void Reset()
        {
            _lastBytes = null;
            _lastDurationMs = null;
        }
    }

    /// <summary>Limits how often a value is sent: at most one send per interval, the latest value always wins and
    /// is sent last (trailing). Used for the volume slider so dragging does not flood OBS with requests.</summary>
    public sealed class ValueThrottler<T>
    {
        private readonly TimeSpan _interval;
        private readonly Func<T, System.Threading.Tasks.Task> _send;
        private readonly object _gate = new object();
        private bool _hasPending;
        private T _pending = default!;
        private bool _running;

        public int SentCount { get; private set; }

        public ValueThrottler(TimeSpan interval, Func<T, System.Threading.Tasks.Task> send)
        {
            _interval = interval;
            _send = send;
        }

        public void Submit(T value)
        {
            lock (_gate)
            {
                _pending = value;
                _hasPending = true;
                if (_running) return;
                _running = true;
            }
            _ = System.Threading.Tasks.Task.Run(PumpAsync);
        }

        private async System.Threading.Tasks.Task PumpAsync()
        {
            while (true)
            {
                T value;
                lock (_gate)
                {
                    if (!_hasPending)
                    {
                        _running = false;
                        return;
                    }
                    value = _pending;
                    _hasPending = false;
                }
                try
                {
                    SentCount++;
                    await _send(value).ConfigureAwait(false);
                }
                catch
                {
                    // errors are reported by the sender; keep pumping the latest value
                }
                await System.Threading.Tasks.Task.Delay(_interval).ConfigureAwait(false);
            }
        }
    }
}

namespace SaberDeck.Core.Obs
{
    /// <summary>A filter on a source (scene or input), for the filter step.</summary>
    public sealed class ObsFilterTarget
    {
        public string Source { get; }
        public string? SourceUuid { get; }
        public string Filter { get; }
        public bool Enabled { get; }
        public ObsFilterTarget(string source, string? sourceUuid, string filter, bool enabled)
        {
            Source = source;
            SourceUuid = sourceUuid;
            Filter = filter;
            Enabled = enabled;
        }
    }

    /// <summary>A media source (video/audio file or VLC playlist), for the media step.</summary>
    public sealed class ObsMediaInput
    {
        public string Name { get; }
        public string? Uuid { get; }
        public ObsMediaInput(string name, string? uuid)
        {
            Name = name;
            Uuid = uuid;
        }
    }
}

using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace SaberDeck.Core.Obs
{
    /// <summary>Matches RequestResponse messages to pending requests by requestId.
    /// Bounded: refuses new requests when too many are outstanding.</summary>
    public sealed class ObsRequestTracker
    {
        public const int MaxPending = 64;

        private sealed class Pending
        {
            public readonly string RequestType;
            public readonly TaskCompletionSource<JObject> Completion =
                new TaskCompletionSource<JObject>(TaskCreationOptions.RunContinuationsAsynchronously);
            public Pending(string requestType) { RequestType = requestType; }
        }

        private readonly ConcurrentDictionary<string, Pending> _pending = new ConcurrentDictionary<string, Pending>();
        private long _counter;

        public int PendingCount => _pending.Count;

        /// <summary>Registers a request and returns its id and the task that completes with responseData.</summary>
        public (string RequestId, Task<JObject> Response) Register(string requestType)
        {
            if (_pending.Count >= MaxPending)
                throw new InvalidOperationException("Too many pending OBS requests.");
            var id = "sd-" + Interlocked.Increment(ref _counter).ToString(System.Globalization.CultureInfo.InvariantCulture);
            var pending = new Pending(requestType);
            _pending[id] = pending;
            return (id, pending.Completion.Task);
        }

        /// <summary>Handles the "d" object of an op 7 message. Returns false if no request matched
        /// (late/stale responses are ignored).</summary>
        public bool HandleResponse(JObject d)
        {
            var id = (string?)d["requestId"];
            if (id == null || !_pending.TryRemove(id, out var pending)) return false;

            var status = d["requestStatus"] as JObject;
            var ok = status != null && (bool?)status["result"] == true;
            if (ok)
            {
                pending.Completion.TrySetResult(d["responseData"] as JObject ?? new JObject());
            }
            else
            {
                var code = (int?)status?["code"] ?? 0;
                var comment = (string?)status?["comment"];
                pending.Completion.TrySetException(new ObsRequestFailedException(pending.RequestType, code, comment));
            }
            return true;
        }

        public void Cancel(string requestId, Exception reason)
        {
            if (_pending.TryRemove(requestId, out var pending))
                pending.Completion.TrySetException(reason);
        }

        /// <summary>Fails every outstanding request, e.g. when the connection drops.</summary>
        public void FailAll(Exception reason)
        {
            foreach (var key in _pending.Keys)
            {
                if (_pending.TryRemove(key, out var pending))
                    pending.Completion.TrySetException(reason);
            }
        }
    }
}

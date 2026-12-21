using System;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using SaberDeck.Core.Config;
using SaberDeck.Core.Obs;

namespace SaberDeck.Core.Actions
{
    /// <summary>Verified OBS operations shared by quick actions and privacy mode. Every "set" is followed by a read-back,
    /// so a step only counts as done when OBS really is in the requested state.</summary>
    public sealed class ObsPrimitives
    {
        public static TimeSpan ConfirmTimeout = TimeSpan.FromSeconds(3);
        private readonly ObsController _obs;

        public ObsPrimitives(ObsController obs) { _obs = obs; }

        public ObsController Controller => _obs;

        private static JObject Input(string? name, string? uuid)
        {
            var o = new JObject();
            if (!string.IsNullOrEmpty(uuid)) o["inputUuid"] = uuid;
            else o["inputName"] = name;
            return o;
        }

        private static JObject Scene(string? name, string? uuid)
        {
            var o = new JObject();
            if (!string.IsNullOrEmpty(uuid)) o["sceneUuid"] = uuid;
            else o["sceneName"] = name;
            return o;
        }

        public async Task<bool> GetMutedAsync(string? name, string? uuid)
        {
            var d = await _obs.RequestAsync("GetInputMute", Input(name, uuid)).ConfigureAwait(false);
            return (bool?)d["inputMuted"] ?? false;
        }

        /// <summary>Sets mute and verifies it. Returns null on success, else an error key.</summary>
        public async Task<string?> SetMutedAsync(string? name, string? uuid, bool muted)
        {
            var data = Input(name, uuid);
            data["inputMuted"] = muted;
            await _obs.RequestAsync("SetInputMute", data).ConfigureAwait(false);
            return await GetMutedAsync(name, uuid).ConfigureAwait(false) == muted ? null : "error.not_confirmed";
        }

        /// <summary>Finds the scene-item id: the stored id if it still shows the same source, else by source name.</summary>
        public async Task<int> ResolveItemIdAsync(string scene, string? sceneUuid, int? itemId, string? sourceName)
        {
            if (itemId != null)
            {
                try
                {
                    var list = await _obs.RequestAsync("GetSceneItemList", Scene(scene, sceneUuid)).ConfigureAwait(false);
                    var match = (list["sceneItems"] as JArray)?.OfType<JObject>()
                        .FirstOrDefault(i => (int?)i["sceneItemId"] == itemId && (sourceName == null || (string?)i["sourceName"] == sourceName));
                    if (match != null) return itemId.Value;
                }
                catch (ObsRequestFailedException)
                {
                    // scene may be a group: fall through to GetSceneItemId by name
                }
                if (sourceName == null) return itemId.Value;
            }
            var data = Scene(scene, sceneUuid);
            data["sourceName"] = sourceName;
            var d = await _obs.RequestAsync("GetSceneItemId", data).ConfigureAwait(false);
            return (int?)d["sceneItemId"] ?? throw new ObsRequestFailedException("GetSceneItemId", ObsRequestStatus.ResourceNotFound, "no id");
        }

        public async Task<bool> GetItemEnabledAsync(string scene, string? sceneUuid, int itemId)
        {
            var data = Scene(scene, sceneUuid);
            data["sceneItemId"] = itemId;
            var d = await _obs.RequestAsync("GetSceneItemEnabled", data).ConfigureAwait(false);
            return (bool?)d["sceneItemEnabled"] ?? false;
        }

        public async Task<string?> SetItemEnabledAsync(string scene, string? sceneUuid, int itemId, bool enabled)
        {
            var data = Scene(scene, sceneUuid);
            data["sceneItemId"] = itemId;
            data["sceneItemEnabled"] = enabled;
            await _obs.RequestAsync("SetSceneItemEnabled", data).ConfigureAwait(false);
            return await GetItemEnabledAsync(scene, sceneUuid, itemId).ConfigureAwait(false) == enabled ? null : "error.not_confirmed";
        }

        // ---------------- filters ----------------

        private static JObject Source(string? name, string? uuid)
        {
            var o = new JObject();
            if (!string.IsNullOrEmpty(uuid)) o["sourceUuid"] = uuid;
            else o["sourceName"] = name;
            return o;
        }

        public async Task<bool> GetFilterEnabledAsync(string? source, string? sourceUuid, string filter)
        {
            var data = Source(source, sourceUuid);
            data["filterName"] = filter;
            var d = await _obs.RequestAsync("GetSourceFilter", data).ConfigureAwait(false);
            return (bool?)d["filterEnabled"] ?? false;
        }

        /// <summary>Turns a source filter on/off and verifies it.</summary>
        public async Task<string?> SetFilterEnabledAsync(string? source, string? sourceUuid, string filter, bool enabled)
        {
            var data = Source(source, sourceUuid);
            data["filterName"] = filter;
            data["filterEnabled"] = enabled;
            await _obs.RequestAsync("SetSourceFilterEnabled", data).ConfigureAwait(false);
            return await GetFilterEnabledAsync(source, sourceUuid, filter).ConfigureAwait(false) == enabled ? null : "error.not_confirmed";
        }

        // ---------------- media ----------------

        public const string MediaPlaying = "OBS_MEDIA_STATE_PLAYING";
        public const string MediaPaused = "OBS_MEDIA_STATE_PAUSED";
        public const string MediaStopped = "OBS_MEDIA_STATE_STOPPED";
        public const string MediaEnded = "OBS_MEDIA_STATE_ENDED";
        public const string MediaNone = "OBS_MEDIA_STATE_NONE";
        public const string MediaOpening = "OBS_MEDIA_STATE_OPENING";
        public const string MediaBuffering = "OBS_MEDIA_STATE_BUFFERING";

        public async Task<string> GetMediaStateAsync(string? name, string? uuid)
        {
            var d = await _obs.RequestAsync("GetMediaInputStatus", Input(name, uuid)).ConfigureAwait(false);
            return (string?)d["mediaState"] ?? MediaNone;
        }

        /// <summary>Plays/pauses/stops/restarts a media source and waits until OBS reports the matching state.</summary>
        public async Task<string?> MediaActionAsync(string? name, string? uuid, string mode)
        {
            if (mode == "playpause")
                mode = await GetMediaStateAsync(name, uuid).ConfigureAwait(false) == MediaPlaying ? "pause" : "play";
            string action;
            Func<string, bool> done;
            switch (mode)
            {
                case "play":
                    action = "OBS_WEBSOCKET_MEDIA_INPUT_ACTION_PLAY";
                    done = st => st == MediaPlaying || st == MediaOpening || st == MediaBuffering;
                    break;
                case "pause":
                    action = "OBS_WEBSOCKET_MEDIA_INPUT_ACTION_PAUSE";
                    done = st => st == MediaPaused;
                    break;
                case "stop":
                    action = "OBS_WEBSOCKET_MEDIA_INPUT_ACTION_STOP";
                    done = st => st == MediaStopped || st == MediaNone || st == MediaEnded;
                    break;
                case "restart":
                    action = "OBS_WEBSOCKET_MEDIA_INPUT_ACTION_RESTART";
                    done = st => st == MediaPlaying || st == MediaOpening || st == MediaBuffering;
                    break;
                default:
                    return "error.not_found";
            }
            var data = Input(name, uuid);
            data["mediaAction"] = action;
            await _obs.RequestAsync("TriggerMediaInputAction", data).ConfigureAwait(false);
            var until = DateTime.UtcNow + ConfirmTimeout;
            while (true)
            {
                if (done(await GetMediaStateAsync(name, uuid).ConfigureAwait(false))) return null;
                if (DateTime.UtcNow >= until) return "error.not_confirmed";
                await Task.Delay(150).ConfigureAwait(false);
            }
        }

        public ObsScene? FindScene(string? name, string? uuid) =>
            _obs.Snapshot.Scenes.FirstOrDefault(s => s.Matches(name, uuid)) ??
            (name != null ? _obs.Snapshot.Scenes.FirstOrDefault(s => s.Name == name) : null);

        /// <summary>Switches the program scene and waits for OBS to confirm it.</summary>
        public async Task<string?> SwitchSceneAsync(ObsScene scene)
        {
            var r = await _obs.SwitchSceneAsync(scene).ConfigureAwait(false);
            if (!r.Success) return r.ErrorKey;
            return await _obs.WaitForAsync(s => s.IsCurrent(scene), ConfirmTimeout).ConfigureAwait(false) ? null : "error.not_confirmed";
        }
    }
}

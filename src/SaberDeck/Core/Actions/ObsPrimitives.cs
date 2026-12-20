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

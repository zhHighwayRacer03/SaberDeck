using System.Linq;
using SaberDeck.Core.Obs;

namespace SaberDeck.Core.Config
{
    /// <summary>Which OBS input is the streamer's main microphone.</summary>
    public static class MainMic
    {
        /// <summary>The chosen input, or (automatic) the first microphone OBS reports; null if there is none.</summary>
        public static InputRef? Resolve(SaberDeckConfig config, ObsSnapshot snapshot)
        {
            var chosen = config.MainMic;
            if (chosen != null && (!string.IsNullOrEmpty(chosen.Name) || !string.IsNullOrEmpty(chosen.Uuid))) return chosen;
            var mic = snapshot.AudioInputs.FirstOrDefault(a => a.Kind != null && a.Kind.Contains("input_capture"));
            return mic == null ? null : new InputRef { Name = mic.Name, Uuid = mic.Uuid };
        }

        /// <summary>The OBS audio input of the main microphone, if OBS reports it.</summary>
        public static ObsAudioInput? Find(SaberDeckConfig config, ObsSnapshot snapshot)
        {
            var mic = Resolve(config, snapshot);
            return mic == null ? null : snapshot.AudioInputs.FirstOrDefault(a => a.Matches(mic.Name, mic.Uuid));
        }
    }
}

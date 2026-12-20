using System.Linq;
using SaberDeck.Core.Actions;
using SaberDeck.Core.Config;
using SaberDeck.Core.Localization;
using SaberDeck.Core.Obs;

namespace SaberDeck.UI
{
    /// <summary>Short live state for a quick action ("muted", "REC", ...), taken from its first step that has a state.
    /// Shown on action buttons so you can see what a toggle will do. Empty when unknown.</summary>
    internal static class ActionStateText
    {
        private const string Green = "#5BE37D";
        private const string Red = "#FF6B6B";
        private const string Yellow = "#FFD166";
        private const string Grey = "#A0A0A0";

        private static string C(string color, string text) => "<color=" + color + ">" + text + "</color>";

        public static string For(QuickActionConfig action, ObsSnapshot snap, ActionsService actions, Localizer loc)
        {
            if (!snap.HasData || snap.IsStale) return string.Empty;
            foreach (var step in action.Steps)
            {
                switch (step.Type)
                {
                    case QuickStepTypes.Mute:
                        var input = snap.AudioInputs.FirstOrDefault(i => i.Matches(step.Input, step.InputUuid))
                                    ?? snap.AudioInputs.FirstOrDefault(i => i.Name == step.Input);
                        if (input == null) continue;
                        return input.Muted ? C(Red, loc.Get("audio.muted_short")) : C(Green, loc.Get("astate.on_air"));
                    case QuickStepTypes.Source:
                        var enabled = actions.ItemEnabled(step);
                        if (enabled == null) continue;
                        return enabled.Value ? C(Green, loc.Get("sources.on")) : C(Grey, loc.Get("sources.off"));
                    case QuickStepTypes.Record:
                        if (!snap.Record.Known) continue;
                        if (!snap.Record.Active) return C(Grey, loc.Get("astate.rec_off"));
                        return snap.Record.Paused ? C(Yellow, loc.Get("astate.rec_paused")) : C(Red, loc.Get("astate.rec_on"));
                    case QuickStepTypes.Stream:
                        if (!snap.Stream.Known) continue;
                        return snap.Stream.Active ? C(Red, loc.Get("dash.live")) : C(Grey, loc.Get("dash.offline"));
                    case QuickStepTypes.SaveReplay:
                        if (!snap.ReplayBuffer.Known) continue;
                        if (snap.ReplayBuffer.NotAvailable) return C(Grey, loc.Get("astate.na"));
                        return snap.ReplayBuffer.Active ? C(Green, loc.Get("sources.on")) : C(Grey, loc.Get("sources.off"));
                    case QuickStepTypes.VirtualCam:
                        if (!snap.VirtualCam.Known || snap.VirtualCam.NotAvailable) continue;
                        return snap.VirtualCam.Active ? C(Green, loc.Get("sources.on")) : C(Grey, loc.Get("sources.off"));
                }
            }
            return string.Empty;
        }

        /// <summary>Button label: name and the state in smaller text on the same line (two lines got clipped).</summary>
        public static string ButtonLabel(QuickActionConfig action, ObsSnapshot snap, ActionsService actions, Localizer loc)
        {
            var state = For(action, snap, actions, loc);
            var name = "<noparse>" + action.Name + "</noparse>";
            return state.Length == 0 ? name : name + "  <size=70%>" + state + "</size>";
        }
    }
}

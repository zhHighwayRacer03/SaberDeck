using BeatSaberMarkupLanguage.FloatingScreen;
using SaberDeck.Core.Config;
using UnityEngine;

namespace SaberDeck.Platform
{
    internal static class ScreenUtil
    {
        /// <summary>Gap between the panel's top edge and the HUD (screen units).</summary>
        public const float HudGap = 3f;

        /// <summary>Default HUD pose: same rotation as the panel, directly above it.</summary>
        public static void PlaceAbove(FloatingScreen hud, Vector2 hudSize, Vector3 panelPosition, Quaternion panelRotation, Vector2 panelSize)
        {
            var unit = hud.transform.lossyScale.y;
            var up = (panelSize.y / 2f + hudSize.y / 2f + HudGap) * unit;
            hud.transform.rotation = panelRotation;
            hud.transform.position = panelPosition + panelRotation * Vector3.up * up;
        }

        /// <summary>Beat Saber layer that is only rendered in the headset (not in the desktop mirror, Camera2 or OBS
        /// capture of the desktop). Value verified against CameraUtils' VisibilityLayer enum (HmdOnly = 17).</summary>
        public const int HmdOnlyLayer = 17;
        /// <summary>Normal UI layer (5); desktop/Camera2 cameras show it when their UI layer is enabled.</summary>
        public const int UiLayer = 5;
        /// <summary>Not rendered in the headset, only by desktop cameras (CameraUtils' VisibilityLayer DesktopOnly = 18).</summary>
        public const int DesktopOnlyLayer = 18;

        public static void ApplyVisibility(GameObject root, string visibility)
        {
            var layer = visibility == Visibility.Everywhere ? UiLayer : visibility == Visibility.DesktopOnly ? DesktopOnlyLayer : HmdOnlyLayer;
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        /// <summary>Pause panel width (units) the handle sizes are based on.</summary>
        public const float ReferenceWidth = 58f;
        /// <summary>Handle bar width relative to the default bar of a <see cref="ReferenceWidth"/>-wide panel.</summary>
        public const float HandleWidthFactor = 0.85f;

        /// <summary>Makes the handle bar a bit narrower and the same width on every SaberDeck screen, whatever the
        /// screen's own width. BSML scales the bar with the screen width, so the bar is rescaled relative to that.
        /// Must be called again after ShowHandle is changed (BSML may rebuild the bar).</summary>
        public static void FitHandle(FloatingScreen screen, float screenWidth)
        {
            var handle = screen.Handle;
            if (handle == null || screenWidth <= 0f) return;
            var s = handle.transform.localScale;
            var key = handle.GetComponent<HandleWidthMarker>() ?? handle.AddComponent<HandleWidthMarker>();
            if (key.OriginalX <= 0f) key.OriginalX = s.x;
            var x = key.OriginalX * (ReferenceWidth / screenWidth) * HandleWidthFactor;
            handle.transform.localScale = new Vector3(x, s.y, s.z);
        }
    }

    /// <summary>Remembers the handle's original width so repeated calls do not shrink it further.</summary>
    internal sealed class HandleWidthMarker : MonoBehaviour
    {
        public float OriginalX;
    }
}

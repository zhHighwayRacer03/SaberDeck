using System.Linq;
using UnityEngine;

namespace SaberDeck.Platform
{
    /// <summary>
    /// Parent for the in-game panel / HUD in 360° and 90° maps: turns around the player (world origin) with the
    /// game's spawn rotation, like Beat Saber's own HUD and pause menu. Only reads the rotation; changes nothing in
    /// the game. In normal maps the rotation stays 0, so nothing moves.
    /// </summary>
    internal sealed class SpawnRotationPivot : MonoBehaviour
    {
        private EnvironmentSpawnRotation? _source;
        private FlyingGameHUDRotation? _hudRotation;

        public static SpawnRotationPivot? Create(string name, EnvironmentSpawnRotation? source)
        {
            source ??= Resources.FindObjectsOfTypeAll<EnvironmentSpawnRotation>().FirstOrDefault(r => r != null && r.isActiveAndEnabled);
            if (source == null) return null;
            var go = new GameObject(name);
            var pivot = go.AddComponent<SpawnRotationPivot>();
            pivot._source = source;
            // The game's own HUD follower (also used by BeatSaberPlus for its chat): it turns smoothly and ahead of
            // the environment, following the beat lines. Only its angle around the vertical axis is read.
            pivot._hudRotation = Resources.FindObjectsOfTypeAll<FlyingGameHUDRotation>().FirstOrDefault(h => h != null && h.isActiveAndEnabled);
            pivot.Apply();
            return pivot;
        }

        /// <summary>Angle in degrees around the vertical axis: the game's HUD rotation (smooth, like the score HUD);
        /// without it the spawn rotation's target angle.</summary>
        public float Angle
        {
            get
            {
                if (_hudRotation != null && _hudRotation.isActiveAndEnabled) return _hudRotation.transform.eulerAngles.y;
                return _source == null ? 0f : _source.targetRotation;
            }
        }

        private void LateUpdate() => Apply();

        // Applied again right before rendering, after the game's HUD has moved this frame (no one-frame lag).
        private void OnEnable() => Application.onBeforeRender += Apply;
        private void OnDisable() => Application.onBeforeRender -= Apply;

        private void Apply() => transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, Angle, 0f));

        /// <summary>Puts a screen under the pivot, keeping the saved pose relative to the pivot.</summary>
        public void Adopt(Transform screen, Vector3 localPosition, Quaternion localRotation)
        {
            screen.SetParent(transform, false);
            screen.localPosition = localPosition;
            screen.localRotation = localRotation;
        }

        /// <summary>World pose (e.g. after dragging) → pose relative to the pivot, for saving.</summary>
        public (Vector3, Quaternion) ToLocal(Vector3 worldPosition, Quaternion worldRotation)
        {
            var inverse = Quaternion.Inverse(transform.rotation);
            return (inverse * (worldPosition - transform.position), inverse * worldRotation);
        }
    }
}

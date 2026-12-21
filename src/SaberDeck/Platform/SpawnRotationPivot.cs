using System;
using System.Linq;
using System.Reflection;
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
        private static readonly FieldInfo? CurrentRotationField =
            typeof(EnvironmentSpawnRotation).GetField("_currentRotation", BindingFlags.Instance | BindingFlags.NonPublic);

        private EnvironmentSpawnRotation? _source;

        public static SpawnRotationPivot? Create(string name, EnvironmentSpawnRotation? source)
        {
            source ??= Resources.FindObjectsOfTypeAll<EnvironmentSpawnRotation>().FirstOrDefault(r => r != null && r.isActiveAndEnabled);
            if (source == null) return null;
            var go = new GameObject(name);
            var pivot = go.AddComponent<SpawnRotationPivot>();
            pivot._source = source;
            pivot.Apply();
            return pivot;
        }

        /// <summary>Current (smoothed) angle in degrees around the vertical axis.</summary>
        public float Angle
        {
            get
            {
                if (_source == null) return 0f;
                try
                {
                    if (CurrentRotationField?.GetValue(_source) is float current) return current;
                }
                catch (Exception) { /* fall back to the target angle */ }
                return _source.targetRotation;
            }
        }

        private void LateUpdate() => Apply();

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

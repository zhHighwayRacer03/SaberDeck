using BeatSaberMarkupLanguage.Components;
using UnityEngine;

namespace SaberDeck.UI
{
    /// <summary>BSML's scrollable settings container jumps back to the top whenever its content height changes
    /// (a row shown or hidden, texts of another length after a language switch). This keeps the place the user
    /// scrolled to: BSML resets the position in Update, this puts it back in LateUpdate of the same frame.</summary>
    internal sealed class ScrollKeeper : MonoBehaviour
    {
        private BSMLScrollableContainer? _container;
        private float _height = -1f;
        private float _position;

        public static void AttachAll(GameObject root)
        {
            foreach (var c in root.GetComponentsInChildren<BSMLScrollableContainer>(true))
                if (c.GetComponent<ScrollKeeper>() == null) c.gameObject.AddComponent<ScrollKeeper>()._container = c;
        }

        private void LateUpdate()
        {
            if (_container == null || _container.ContentRect == null) return;
            var height = _container.ContentRect.rect.height;
            if (_height >= 0f && !Mathf.Approximately(height, _height) && _position > 0.01f)
                _container.ScrollTo(_position, false);
            _height = height;
            _position = _container.position;
        }
    }
}

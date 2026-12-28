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
        private int _holdFrames;
        private float _holdPosition;

        public static void AttachAll(GameObject root)
        {
            foreach (var c in root.GetComponentsInChildren<BSMLScrollableContainer>(true))
                if (c.GetComponent<ScrollKeeper>() == null) c.gameObject.AddComponent<ScrollKeeper>()._container = c;
        }

        /// <summary>Keeps every scroll list under <paramref name="root"/> where it is for the next frames, whatever
        /// re-layouts happen meanwhile (used for the language switch, which changes many texts at once).</summary>
        public static void HoldAll(GameObject root, int frames = 45)
        {
            foreach (var k in root.GetComponentsInChildren<ScrollKeeper>(true))
            {
                if (k._container == null) continue;
                k._holdPosition = k._container.position;
                k._holdFrames = frames;
            }
        }

        private void LateUpdate()
        {
            if (_container == null || _container.ContentRect == null) return;
            if (_holdFrames > 0)
            {
                _holdFrames--;
                if (Mathf.Abs(_container.position - _holdPosition) > 0.01f) _container.ScrollTo(_holdPosition, false);
                _height = _container.ContentRect.rect.height * 10000f + (_container.Viewport != null ? _container.Viewport.rect.height : 0f);
                _position = _container.position;
                return;
            }
            // Content and visible area: either changing makes BSML re-layout the list.
            var height = _container.ContentRect.rect.height * 10000f + (_container.Viewport != null ? _container.Viewport.rect.height : 0f);
            var changed = _height >= 0f && !Mathf.Approximately(height, _height);
            // A jump straight to the top within one frame is never the user (their scrolling is animated).
            var jumpedToTop = _position > 2f && _container.position < 0.01f;
            if ((changed || jumpedToTop) && _position > 0.01f)
                _container.ScrollTo(_position, false);
            _height = height;
            _position = _container.position;
        }
    }
}

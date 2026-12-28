using BeatSaberMarkupLanguage.Components;
using UnityEngine;

namespace SaberDeck.UI
{
    /// <summary>BSML's scroll lists (scrollable-settings-container = BSMLScrollView) jump back to the top whenever
    /// their size or content changes: a row shown or hidden, texts of another length after a language switch, a
    /// message line appearing. This keeps the place the user scrolled to.</summary>
    internal sealed class ScrollKeeper : MonoBehaviour
    {
        private HMUI.ScrollView? _view;
        private float _size = -1f;
        private float _position;
        private int _holdFrames;
        private float _holdPosition;

        public static void AttachAll(GameObject root)
        {
            foreach (var view in root.GetComponentsInChildren<HMUI.ScrollView>(true))
            {
                // Only BSML's own scroll lists; the table lists (scenes, audio, ...) handle their position themselves.
                if (!(view is BSMLScrollView) && !(view is BSMLScrollableContainer)) continue;
                if (view.GetComponent<ScrollKeeper>() == null) view.gameObject.AddComponent<ScrollKeeper>()._view = view;
            }
        }

        /// <summary>Keeps every scroll list under <paramref name="root"/> where it is for the next frames, whatever
        /// re-layouts happen meanwhile (used for the language switch, which changes many texts at once).</summary>
        public static void HoldAll(GameObject root, int frames = 45)
        {
            foreach (var k in root.GetComponentsInChildren<ScrollKeeper>(true))
            {
                if (k._view == null) continue;
                k._holdPosition = k._position > 0.01f ? k._position : k._view.position;
                k._holdFrames = frames;
            }
        }

        private float Size()
        {
            var content = _view!.contentTransform;
            var viewport = _view.viewportTransform;
            return (content != null ? content.rect.height : 0f) * 10000f + (viewport != null ? viewport.rect.height : 0f);
        }

        private void LateUpdate()
        {
            if (_view == null) return;
            if (_holdFrames > 0)
            {
                _holdFrames--;
                if (Mathf.Abs(_view.position - _holdPosition) > 0.01f) _view.ScrollTo(_holdPosition, false);
                _size = Size();
                _position = _view.position;
                return;
            }
            var size = Size();
            var changed = _size >= 0f && !Mathf.Approximately(size, _size);
            // A jump straight to the top within one frame is never the user (their scrolling is animated).
            var jumpedToTop = _position > 2f && _view.position < 0.01f;
            if ((changed || jumpedToTop) && _position > 0.01f) _view.ScrollTo(_position, false);
            _size = size;
            _position = _view.position;
        }
    }
}

using System.Collections;
using BeatSaberMarkupLanguage.Components;
using SaberDeck.Core.Logging;
using UnityEngine;

namespace SaberDeck.UI
{
    /// <summary>BSML's scroll lists (scrollable-settings-container = BSMLScrollView) jump back to the top whenever
    /// their size or content changes: a row shown or hidden, texts of another length after a language switch, a
    /// message line appearing. This keeps the place the user scrolled to.</summary>
    internal sealed class ScrollKeeper : MonoBehaviour
    {
        private static ILog _log = NullLog.Instance;
        private HMUI.ScrollView? _view;
        private bool _settled;
        private float _size = -1f;
        private float _position;
        private int _holdFrames;
        private float _holdPosition;

        public static void AttachAll(GameObject root, ILog log)
        {
            _log = log;
            var count = 0;
            foreach (var view in root.GetComponentsInChildren<HMUI.ScrollView>(true))
            {
                // Only BSML's own scroll lists; the table lists (scenes, audio, ...) handle their position themselves.
                if (!(view is BSMLScrollView) && !(view is BSMLScrollableContainer)) continue;
                if (view.GetComponent<ScrollKeeper>() == null) { view.gameObject.AddComponent<ScrollKeeper>().Init(view); count++; }
            }
            _log.Debug("Scroll keeper on " + count + " list(s).");
        }

        /// <summary>Keeps every scroll list under <paramref name="root"/> where it is for the next frames, whatever
        /// re-layouts happen meanwhile (used for the language switch, which changes many texts at once).</summary>
        public static void HoldAll(GameObject root, int frames = 45)
        {
            foreach (var k in root.GetComponentsInChildren<ScrollKeeper>(true))
            {
                if (k._view == null) continue;
                k._holdPosition = k._position > 0.01f ? k._position : k.Pos();
                k._holdFrames = frames;
            }
        }

        /// <summary>Scroll position read straight from the content (BSML patches ScrollView.position).</summary>
        private float Pos()
        {
            var content = _view!.contentTransform;
            return content != null ? content.anchoredPosition.y : 0f;
        }

        private void Restore(float position, string reason)
        {
            _view!.ScrollTo(position, false);
            _log.Debug("Scroll list kept at " + position.ToString("0.0") + " (" + reason + "), now " + Pos().ToString("0.0") + ".");
        }

        private float Size()
        {
            var content = _view!.contentTransform;
            var viewport = _view.viewportTransform;
            return (content != null ? content.rect.height : 0f) * 10000f + (viewport != null ? viewport.rect.height : 0f);
        }

        // The first content update after the list appears toggles BSML's page buttons, which resizes the list once and
        // sends it to the top. Let that happen right away, while the list is still at the top anyway.
        private void Init(HMUI.ScrollView view)
        {
            _view = view;
            if (isActiveAndEnabled) StartCoroutine(Settle());
        }

        private void OnEnable()
        {
            if (!_settled && _view != null) StartCoroutine(Settle());
        }

        private IEnumerator Settle()
        {
            yield return null;
            yield return null;
            if (_view == null) yield break;
            _settled = true;
            if (Pos() < 0.01f) _view.UpdateContentSize();
            _size = Size();
            _position = Pos();
        }

        private void LateUpdate()
        {
            if (_view == null) return;
            if (_holdFrames > 0)
            {
                _holdFrames--;
                if (Mathf.Abs(Pos() - _holdPosition) > 0.01f) Restore(_holdPosition, "language");
                _size = Size();
                _position = Pos();
                return;
            }
            var size = Size();
            var changed = _size >= 0f && !Mathf.Approximately(size, _size);
            // A jump straight to the top within one frame is never the user (their scrolling is animated).
            var now = Pos();
            var jumpedToTop = _position > 2f && Mathf.Abs(now) < 0.01f;
            if ((changed || jumpedToTop) && _position > 0.01f && Mathf.Abs(now - _position) > 0.01f)
                Restore(_position, changed ? "size changed" : "jump to top");
            _size = size;
            _position = Pos();
        }
    }
}

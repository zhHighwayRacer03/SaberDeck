using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using BeatSaberMarkupLanguage;
using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Parser;
using SaberDeck.Core.Localization;
using SaberDeck.Core.Logging;
using SaberDeck.Platform;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SaberDeck.UI
{
    /// <summary>
    /// Full VR keyboard: letters, symbols, number pad, Shift/Caps, Backspace and the text tools Clear/Copy/Paste.
    /// Keys are cloned from Beat Saber's own keyboard key prefab (UIKeyboard._keyButtonPrefab) so they look like the
    /// game's keyboard; if the prefab cannot be found, BSML buttons are used instead.
    /// Secret fields are always masked, never pre-filled and cannot be copied. Paste lets users copy the OBS password
    /// on the desktop and insert it in VR without typing it.
    /// </summary>
    internal sealed class VrKeyboard : INotifyPropertyChanged
    {
        public const int MaxLength = 128;

        private sealed class KeyHost
        {
            private readonly Action _press;
            public KeyHost(Action press) { _press = press; }
            [UIAction("press")] private void Press() => _press();
        }

        private sealed class Key
        {
            public string Lower = string.Empty;
            public string Upper = string.Empty;
            public TextMeshProUGUI? Label;
        }

        private readonly Localizer _loc;
        private readonly ILog _log;
        private readonly List<Key> _letterKeys = new List<Key>();
        private readonly List<KeyHost> _hosts = new List<KeyHost>();
        private BSMLParserParams? _params;
        private GameObject? _root;
        private GameObject? _keyPrefab;
        private GameObject? _okPrefab;
        private string _value = string.Empty;
        private string _title = string.Empty;
        private string _hint = string.Empty;
        private bool _secret;
        private bool _shift;
        private bool _caps;
        private TextMeshProUGUI? _capsLabel;
        private TextMeshProUGUI? _shiftLabel;
        private Action<string>? _onApply;

        [UIComponent("row0")] private HorizontalLayoutGroup? _row0 = null;
        [UIComponent("row1")] private HorizontalLayoutGroup? _row1 = null;
        [UIComponent("row2")] private HorizontalLayoutGroup? _row2 = null;
        [UIComponent("row3")] private HorizontalLayoutGroup? _row3 = null;
        [UIComponent("row4")] private HorizontalLayoutGroup? _row4 = null;
        [UIComponent("actionRow")] private HorizontalLayoutGroup? _actionRow = null;
        [UIComponent("copyButton")] private Button? _copyButton = null;

        public event PropertyChangedEventHandler? PropertyChanged;

        public VrKeyboard(Localizer loc, ILog log)
        {
            _loc = loc;
            _log = log;
        }

        public bool IsBuilt => _params != null;

        /// <summary>Creates the (hidden) keyboard modal under <paramref name="parent"/>.</summary>
        public void Build(GameObject parent)
        {
            FindGamePrefabs();
            var bsml = EmbeddedResources.ReadText("SaberDeck.UI.Views.saberdeck-keyboard.bsml")!;
            var before = new HashSet<Transform>(parent.transform.Cast<Transform>());
            _params = BSMLParser.Instance.Parse(bsml, parent, this);
            _root = parent.transform.Cast<Transform>().FirstOrDefault(t => !before.Contains(t))?.gameObject;

            // Row 0: symbols | number pad operators
            foreach (var s in new[] { "/", ".", ",", "!", "?", "@", "#", ":", ";", "-", "_", "=", "&", "%", "$" }) AddChar(_row0, s, 6.2f);
            AddSpacer(_row0, 4);
            foreach (var s in new[] { "*", "+", "~" }) AddChar(_row0, s, 6.2f);

            // Row 1: q..p, Backspace | 7 8 9
            foreach (var c in "qwertyuiop") AddLetter(_row1, c);
            AddKey(_row1, "DEL", 12, Backspace);
            AddSpacer(_row1, 4);
            foreach (var s in new[] { "7", "8", "9" }) AddChar(_row1, s, 6.2f);

            // Row 2: Caps, a..l | 4 5 6
            _capsLabel = AddKey(_row2, "CAPS", 12, ToggleCaps);
            foreach (var c in "asdfghjkl") AddLetter(_row2, c);
            AddSpacer(_row2, 4 + 7.8f);
            foreach (var s in new[] { "4", "5", "6" }) AddChar(_row2, s, 6.2f);

            // Row 3: Shift, z..m, brackets | 1 2 3
            _shiftLabel = AddKey(_row3, "SHIFT", 14, ToggleShift);
            foreach (var c in "zxcvbnm") AddLetter(_row3, c);
            foreach (var s in new[] { "(", ")", "[", "]" }) AddChar(_row3, s, 6.2f);
            AddSpacer(_row3, 4);
            foreach (var s in new[] { "1", "2", "3" }) AddChar(_row3, s, 6.2f);

            // Row 4: quotes/brackets, Space | 0
            foreach (var s in new[] { "'", "\"", "<", ">", "{", "}" }) AddChar(_row4, s, 6.2f);
            AddKey(_row4, _loc.Get("keyboard.space"), 46, () => Insert(" "));
            AddSpacer(_row4, 4);
            AddChar(_row4, "0", 20f);

            // OK button next to Cancel (game's orange OK button if available)
            AddOkButton();
        }

        /// <summary>Removes the keyboard modal (used before rebuilding it in another language).</summary>
        public void Destroy()
        {
            _onApply = null;
            _value = string.Empty;
            if (_root != null) Object.Destroy(_root);
            _root = null;
            _params = null;
        }

        public void Open(string title, string initialValue, bool secret, Action<string> onApply)
        {
            if (_params == null) return;
            _title = title;
            _secret = secret;
            _value = secret ? string.Empty : initialValue ?? string.Empty; // never pre-fill a secret
            _onApply = onApply;
            _shift = false;
            _caps = false;
            _hint = secret ? _loc.Get("keyboard.secret_hint") : string.Empty;
            if (_copyButton != null) _copyButton.interactable = !secret;
            RefreshLetters();
            NotifyAll();
            _params.EmitEvent("kb-show");
        }

        private void Close()
        {
            _value = string.Empty; // do not keep typed secrets around
            _onApply = null;
            _params?.EmitEvent("kb-hide");
        }

        // ---------- bindings ----------

        [UIValue("Title")] private string Title => _title;
        [UIValue("Hint")] private string Hint => _hint;
        [UIValue("LblClear")] private string LblClear => _loc.Get("keyboard.clear");
        [UIValue("LblCopy")] private string LblCopy => _loc.Get("keyboard.copy");
        [UIValue("LblPaste")] private string LblPaste => _loc.Get("keyboard.paste");
        [UIValue("LblCancel")] private string LblCancel => _loc.Get("keyboard.cancel");

        [UIValue("Display")]
        private string Display
        {
            get
            {
                if (_value.Length == 0) return "<color=#808080>" + _loc.Get("keyboard.empty") + "</color>";
                var shown = _secret ? new string('*', _value.Length) : _value;
                return "<noparse>" + shown.Replace("</noparse>", "") + "</noparse><color=#5BC0FF>|</color>";
            }
        }

        private void NotifyAll()
        {
            foreach (var name in new[] { nameof(Title), nameof(Hint), nameof(Display) })
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        private void NotifyDisplay() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Display)));

        // ---------- actions ----------

        [UIAction("ClearClicked")]
        private void ClearClicked()
        {
            _value = string.Empty;
            NotifyDisplay();
        }

        [UIAction("CopyClicked")]
        private void CopyClicked()
        {
            if (_secret) return;
            GUIUtility.systemCopyBuffer = _value;
        }

        [UIAction("PasteClicked")]
        private void PasteClicked()
        {
            var text = GUIUtility.systemCopyBuffer ?? string.Empty;
            text = text.Replace("\r", string.Empty).Replace("\n", string.Empty).Trim();
            Insert(text);
        }

        [UIAction("CancelClicked")] private void CancelClicked() => Close();

        private void Apply()
        {
            var value = _value;
            var callback = _onApply;
            Close();
            callback?.Invoke(value);
        }

        private void Insert(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            var room = MaxLength - _value.Length;
            if (room <= 0) return;
            _value += text.Length > room ? text.Substring(0, room) : text;
            NotifyDisplay();
        }

        private void Backspace()
        {
            if (_value.Length == 0) return;
            _value = _value.Substring(0, _value.Length - 1);
            NotifyDisplay();
        }

        private void ToggleCaps()
        {
            _caps = !_caps;
            RefreshLetters();
        }

        private void ToggleShift()
        {
            _shift = !_shift;
            RefreshLetters();
        }

        private bool Upper => _caps ^ _shift;

        private void RefreshLetters()
        {
            foreach (var key in _letterKeys)
                if (key.Label != null) key.Label.text = Upper ? key.Upper : key.Lower;
            // Active modifiers are shown by text, not only by colour.
            if (_capsLabel != null) _capsLabel.text = _caps ? "CAPS*" : "CAPS";
            if (_shiftLabel != null) _shiftLabel.text = _shift ? "SHIFT*" : "SHIFT";
        }

        // ---------- key creation ----------

        private void FindGamePrefabs()
        {
            _keyPrefab = null;
            _okPrefab = null;
            try
            {
                var keyboard = Resources.FindObjectsOfTypeAll<UIKeyboard>().FirstOrDefault();
                if (keyboard == null) return;
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var keyButton = typeof(UIKeyboard).GetField("_keyButtonPrefab", flags)?.GetValue(keyboard) as TextMeshProButton;
                var okButton = typeof(UIKeyboard).GetField("_okButton", flags)?.GetValue(keyboard) as Button;
                _keyPrefab = keyButton != null ? keyButton.gameObject : null;
                _okPrefab = okButton != null ? okButton.gameObject : null;
            }
            catch (Exception ex)
            {
                _log.Debug("Game keyboard prefab not available, using BSML buttons: " + ex.Message);
            }
        }

        private void AddLetter(HorizontalLayoutGroup? row, char c)
        {
            var key = new Key { Lower = c.ToString(), Upper = char.ToUpperInvariant(c).ToString() };
            key.Label = AddKey(row, key.Lower, 7.8f, () =>
            {
                Insert(Upper ? key.Upper : key.Lower);
                if (_shift) { _shift = false; RefreshLetters(); }
            });
            _letterKeys.Add(key);
        }

        private void AddChar(HorizontalLayoutGroup? row, string ch, float width) => AddKey(row, ch, width, () => Insert(ch));

        private void AddSpacer(HorizontalLayoutGroup? row, float width)
        {
            if (row == null) return;
            var go = new GameObject("SaberDeckKeySpacer", typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(row.transform, false);
            go.GetComponent<LayoutElement>().preferredWidth = width;
        }

        private TextMeshProUGUI? AddKey(HorizontalLayoutGroup? row, string label, float width, Action action)
        {
            if (row == null) return null;
            if (_keyPrefab != null)
            {
                var tmp = CloneGameButton(_keyPrefab, row.transform, label, width, 7f, action);
                if (tmp != null) return tmp;
            }
            return AddBsmlButton(row, label, width, action, primary: false);
        }

        private void AddOkButton()
        {
            if (_actionRow == null) return;
            var label = _loc.Get("keyboard.apply");
            if (_okPrefab != null && CloneGameButton(_okPrefab, _actionRow.transform, label, 44f, 7f, Apply) != null) return;
            AddBsmlButton(_actionRow, label, 44f, Apply, primary: true);
        }

        /// <summary>Clones a game button, removes its game behaviour (key handling, localization) and wires it to us.</summary>
        private TextMeshProUGUI? CloneGameButton(GameObject prefab, Transform parent, string label, float width, float height, Action action)
        {
            try
            {
                var go = Object.Instantiate(prefab, parent, false);
                go.name = "SaberDeckKey";
                foreach (var key in go.GetComponentsInChildren<HMUI.UIKeyboardKey>(true)) Object.DestroyImmediate(key);
                foreach (var loc in go.GetComponentsInChildren<BGLib.Polyglot.LocalizedTextMeshProUGUI>(true)) Object.DestroyImmediate(loc);
                var button = go.GetComponentInChildren<Button>(true);
                if (button == null)
                {
                    Object.Destroy(go);
                    return null;
                }
                button.onClick.RemoveAllListeners();
                button.onClick = new Button.ButtonClickedEvent(); // drop persistent listeners of the original
                button.onClick.AddListener(() => action());
                button.interactable = true;

                var layout = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
                layout.preferredWidth = width;
                layout.preferredHeight = height;
                layout.minWidth = width;
                layout.flexibleWidth = 0;

                var tmp = go.GetComponentInChildren<TextMeshProUGUI>(true);
                if (tmp != null)
                {
                    tmp.richText = false; // keys like "<" must render literally
                    tmp.fontStyle &= ~(FontStyles.UpperCase | FontStyles.LowerCase | FontStyles.SmallCaps); // show real case
                    tmp.text = label;
                    tmp.enableAutoSizing = false;
                    tmp.fontSize = label.Length > 3 ? 3.4f : 4.2f;
                }
                go.SetActive(true);
                return tmp;
            }
            catch (Exception ex)
            {
                _log.Debug("Cloning a game button failed: " + ex.Message);
                return null;
            }
        }

        private TextMeshProUGUI? AddBsmlButton(HorizontalLayoutGroup row, string label, float width, Action action, bool primary)
        {
            var host = new KeyHost(action);
            _hosts.Add(host);
            var w = width.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var tag = primary ? "primary-button" : "button";
            BSMLParser.Instance.Parse("<" + tag + " text='k' on-click='press' pref-width='" + w + "' pref-height='7' />", row.gameObject, host);
            var button = row.transform.GetChild(row.transform.childCount - 1);
            var tmp = button.GetComponentInChildren<TextMeshProUGUI>();
            if (tmp != null)
            {
                tmp.richText = false;
                tmp.fontStyle &= ~(FontStyles.UpperCase | FontStyles.LowerCase | FontStyles.SmallCaps); // Beat Saber buttons force upper case
                tmp.text = label;
                tmp.fontSize = 3.6f;
            }
            return tmp;
        }
    }
}

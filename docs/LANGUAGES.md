# Languages

SaberDeck supports **exactly the languages that Beat Saber itself offers** – no more.

## How the list was determined

From the local game files of Beat Saber `1.40.8_7379` (BSManager instance):

| Source | Finding |
| --- | --- |
| `BGLib.Polyglot.dll` → enum `BGLib.Polyglot.Language` | 28 possible languages + 3 debug entries |
| Game asset `LocalizationMain` (Polyglot `Localization` ScriptableObject, exported with AssetRipper) | `supportedLanguages: [0, 1, 2, 3, 16, 19]` |
| Mapping of those indices to the enum | English, French, Spanish, German, Japanese, Korean |
| `Localization.csv` (game strings) | the same six columns are filled (≈775 of 782 keys); Simplified Chinese only partially (260 keys) and not in `supportedLanguages` |

For Beat Saber 1.42.3 the language list in `BGLib.Polyglot.dll` is the same (the enum is renamed to
`LocalizationLanguage`); the game asset `LocalizationMain` was not exported again for that version.

**Joke languages:** `en-uwu` UwU English and `en-pirate` Pirate English (GitHub issue #1). They can only be chosen by
hand in Settings → Language and are never picked by "follow game". They are built from `en.json` by
`tools/fun_languages.py` (run it again after changing English texts); OBS names, placeholders, tags and product names
stay unchanged, missing texts fall back to English.

**Supported:** `en` English · `fr` Français · `es` Español · `de` Deutsch · `ja` 日本語 · `ko` 한국어

Languages added by other mods (for example SiraLocalizer's community languages) are **not** supported;
if the game is set to one of them, SaberDeck uses English.

## Selection

- Default: **Follow game** – SaberDeck reads the language selected in Beat Saber (`BGLib.Polyglot.Localization.Instance.SelectedLanguage`).
  The Windows and OBS languages are never used.
- Optional manual choice of one of the six languages in *Settings → Language*.
- Unknown / undetectable language → English.

## Translation status (1.0.0)

| Code | Status |
| --- | --- |
| en | complete (reference) |
| de | complete |
| fr | complete – AI-assisted, native review welcome |
| es | complete – AI-assisted, native review welcome |
| ja | complete – AI-assisted, native review welcome; check text widths in VR |
| ko | complete – AI-assisted, native review welcome; check text widths in VR |

Missing keys are logged once at debug level (`Missing translation: <lang> / <key>`). A key that is missing even in
English is shown as `[key]` so it is visible instead of silently empty. The test suite checks that every key used in the
code exists in English, that German is complete and that placeholders (`{0}`) match in every language.

## Rules for translators

- Tables: `src/SaberDeck/Resources/Localization/<code>.json`, flat `"key": "text"` objects; keys starting with `_` are metadata.
- Keep placeholders like `{0}` exactly.
- OBS scene/source names and user-created names are never translated.
- Avoid special symbols (●, ⚠, “ ”) – the game font may not contain them.
- Japanese and Korean rely on the game's own font fallbacks (they are official game languages); check text widths in VR.

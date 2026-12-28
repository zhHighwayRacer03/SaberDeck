# Changelog

All notable changes to SaberDeck are documented here. Versions follow [Semantic Versioning](https://semver.org/).

## [1.2.0] – 2026-12-28

### Features
- **Main microphone** in Settings (below Language): choose your microphone in OBS, or automatic (the first microphone).
  The HUD level bar uses it, and HUD and pause panel show "MIC muted" when it is muted. The microphone chosen for the
  HUD in 1.1 is taken over.
- **Joke languages** UwU English and Pirate English (GitHub issue #1, like ChroMapper) – only selectable by hand in
  Settings → Language, never chosen by following the game. Built from the English texts by `tools/fun_languages.py`.
- **Refresh buttons** in the Audio and Sources tabs (Scenes already had one): reload scenes, audio and sources from OBS,
  with a short message in the tab.

### Fixes
- A stream step set to **toggle** did nothing when offline (it was treated like "stop") – it now starts the stream when
  offline and stops it when live.
- HUD and pause panel follow a language change right away – in the game settings or in SaberDeck – instead of keeping
  the old language until the SaberDeck menu was opened.
- The menu HUD and panel no longer freeze after a song (their refresh did not restart after being hidden).
- The settings list keeps its scroll position when something changes (language, microphone, rows shown or hidden)
  instead of jumping to the top.

### Notes
- Config version 7 (the HUD microphone moves to the main microphone; migrated automatically).
- Tested in Beat Saber 1.40.8 and 1.42.3 – see [docs/TESTING.md](docs/TESTING.md).

## [1.1.0] – 2026-12-21

### Features
- **Mic level in the HUD** (optional, off by default): live bar with peak in dB, input selectable (default: first
  audio input capture), shows "muted" when muted. Meter data is only requested while the bar is shown.
- **Stream warnings in the HUD** while live: skipped frames, network congestion, reconnecting – held for 10 s.
  Optional controller vibration on a new warning (off by default, at most every 15 s, test button).
- **Chapter per song** (off by default): chapter marker at every song start (song, artist, mapper, game mode,
  difficulty, length) and at the end of the level (played time / length) – finished, failed, quit or restarted.
  Only switchable on if OBS (30.2+) records in Hybrid MP4/MOV; SaberDeck checks the format first and stays off otherwise.
- **Filter step** for quick actions: turn a source filter on, off or toggle, picked from a list, confirmed by OBS.
- **Media step** for quick actions: play/pause, play, pause, stop or restart a media source (Media Source / VLC Video
  Source), picked from a list, confirmed by OBS.
- **360° / 90° maps:** pause panel and HUD turn with the play direction, following the game's own HUD rotation
  (option "Follow 360°/90° rotation", on by default).

### Fixes
- REC/LIVE timer in the HUD and panel disappears right after stopping, even while OBS still finishes the file.

### Game versions
- Two downloads: `bs1.40.0-to-1.40.8` (Beat Saber 1.40.x) and `bs1.42.0-to-1.42.3` (Beat Saber 1.42.x, built against
  BSML 1.14 / SiraUtil 3.3). Tested in 1.40.0, 1.40.8 and 1.42.3.

### Notes
- Config version 6 (older configs are migrated automatically; new options start off or safe).
- See [docs/TESTING.md](docs/TESTING.md) for what was tested in game.

## [1.0.0] – 2026-12-21

First public release for Beat Saber 1.40.8.

### Features
- **OBS connection** via obs-websocket 5.x: local or in the LAN, password stored encrypted (Windows DPAPI), automatic
  reconnect, outdated data marked, actions locked while OBS is unreachable. **OBS profiles** for several PCs.
- **Tabs:** Dashboard with statistics, Scenes (incl. Studio Mode), Audio, Sources, Outputs (stream, recording with
  pause, replay buffer, virtual camera) – stream start/stop always asks first.
- **Quick actions** with up to 10 steps (scene, mute, source, recording, stream, replay buffer, virtual camera,
  Streamer.bot action, wait), favourites as big buttons.
- **Privacy mode:** switches to a chosen scene, mutes/hides what you list and restores it afterwards.
- **Pause panel and HUD** during songs and optionally in the menu: movable, content selectable, visible in the
  headset only, in the stream only or both.
- **Automations** (off by default): game event → quick action, with test mode.
- **Streamer.bot** (optional, off by default): run Streamer.bot actions from quick actions; Streamer.bot can run quick
  actions and switch privacy mode – each risky part behind its own switch.
- **Languages:** English, Deutsch, Français, Español, 日本語, 한국어 (follows the game language).
- **About** tab and an entry in Beat Saber's **Settings → Mod Settings** (always in the game language, with the
  on/off switch for the mod): version, links to GitHub, Discord (support & community), Twitch, Ko-fi and Linktree
  (open in the desktop browser), license and translation notes.
- Master switch to turn SaberDeck off. No telemetry. SaberDeck never starts or stops stream or recording on its own.

### Notes
- Tested in game with OBS 33.0.3 and Streamer.bot, see [docs/TESTING.md](docs/TESTING.md). Not yet tested during a
  real public live stream.
- License: SaberDeck License (source-available, non-commercial).

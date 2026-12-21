# Changelog

All notable changes to SaberDeck are documented here. Versions follow [Semantic Versioning](https://semver.org/).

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

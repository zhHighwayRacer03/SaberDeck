**English** · [Deutsch](README.de.md) · [Français](README.fr.md) · [Español](README.es.md) · [日本語](README.ja.md) · [한국어](README.ko.md)

<p align="center"><img src="docs/SaberDeck-social-preview.png" width="640" alt="SaberDeck – Control OBS Studio from inside Beat Saber"></p>
<p align="center"><img src="docs/SaberDeck-icon.png" width="96" alt="SaberDeck icon"></p>
<p align="center"><sub>Icon: designed by zhHighwayRacer03 with <a href="https://www.canva.com">Canva</a>.</sub></p>

# SaberDeck

[![release](https://img.shields.io/github/v/release/zhHighwayRacer03/SaberDeck?label=release&color=orange)](https://github.com/zhHighwayRacer03/SaberDeck/releases/latest) [![downloads](https://img.shields.io/github/downloads/zhHighwayRacer03/SaberDeck/total?label=downloads)](https://github.com/zhHighwayRacer03/SaberDeck/releases) [![License](https://img.shields.io/badge/License-SaberDeck%20License-green)](LICENSE) [![Beat Saber](https://img.shields.io/badge/Beat%20Saber-1.40.x%20%7C%201.42.x-blue)](#)

**Control OBS Studio from inside Beat Saber with your VR controllers** – scenes, audio, sources, stream and recording,
quick actions and a privacy mode, without taking off the headset.

> ⚠️ **1.2.0** – tested in Beat Saber 1.40.8 (also 1.42.3) with OBS 33.0.3 (one PC, and OBS on a second PC in the LAN) and
> Streamer.bot, see [test results](docs/TESTING.md). Not yet tested during a real public live stream. Use at your own risk.

**Download:** [latest release](https://github.com/zhHighwayRacer03/SaberDeck/releases/latest)

| | |
|---|---|
| Version | 1.2.0 |
| Game | Beat Saber **1.40.0 – 1.40.8** and **1.42.0 – 1.42.3** (PC VR, Steam/BSManager) – tested in 1.40.0, 1.40.8 and 1.42.3, other versions untested |
| OBS | OBS Studio 28+ with the built-in **obs-websocket 5.x** server |
| Requires | BSIPA 4.3+, BeatSaberMarkupLanguage 1.12+, SiraUtil 3.2+ |
| License | SaberDeck License (source-available, non-commercial) |

## Features

**Main menu → Mods → SaberDeck**, tabs in two rows:

- **Dashboard** – connection, OBS version, current scene, stream (LIVE + duration), recording, statistics
  (FPS, CPU, bitrate, skipped frames – only requested while visible).
- **Quick** – your favourite quick actions as big buttons with their live state (e.g. "muted", "REC"), plus privacy mode.
- **Scenes** – all OBS scenes, switch with the controller (success only after OBS confirms). **Studio Mode**: preview
  scene and transition.
- **Audio** – mute/unmute and volume (dB) of every input; **Sources** – show/hide sources incl. groups.
  Filter "Show: scene / all": only what the current scene uses (plus global audio devices) or everything.
- **Outputs** – stream, recording (pause/resume), replay buffer (save), virtual camera. Starting/stopping the stream
  and stopping a recording always ask first.
- **Actions** – quick actions with up to 10 steps: switch scene, mute, source visibility, recording, stream, replay buffer,
  virtual camera, wait (0.1–60 s). Each step is checked against OBS; the action stops at the first failing step.
  Actions that start/stop the stream or a recording always ask for confirmation. No scripts or shell commands.
  **Privacy mode**: switches to your chosen scene, mutes/hides what you listed and restores exactly that afterwards
  (no guarantee that all private content is hidden – only what you configure).
- **Automation** (off by default) – "when the song starts / you pause / continue / clear / fail / leave → run a quick
  action", with test mode. For chat-driven or complex logic, BeatSaberPlus Chat Integrations is the better tool.
- **Panel & HUD** – pause-menu panel (status, privacy, favourites) and an optional status HUD during songs
  (LIVE/REC/PRIVACY/OBS, optional FPS/CPU/skipped frames/bitrate). Both movable (lock icon), optionally also in the
  main menu; shown only when paused or the whole song; visible in the **headset only** (not in the desktop window,
  Camera2 or the stream), in the stream only, or both.
- **New in 1.2:**
  - **Main microphone** in the settings: the HUD shows its level, HUD and pause panel show "MIC muted" when it is muted.
  - **Refresh buttons** in Audio and Sources (Scenes already had one) – reload everything from OBS.
  - HUD, panel and menu switch the language right away (also after a song), the settings list keeps its scroll position.
  - Fix: a stream step set to **toggle** now starts the stream when you are offline.
- **New in 1.1:**
  - **Mic level** in the HUD (optional): live bar with peak in dB, input selectable, "muted" when muted.
  - **Stream warnings** in the HUD while live: skipped frames, network congestion, reconnecting. Optional controller
    vibration (off by default, with a test button).
  - **Chapter per song** (off by default): a chapter marker at every song start (song, artist, mapper, mode,
    difficulty, length) and at the end (played time / length). Only if OBS records in Hybrid MP4/MOV – SaberDeck checks
    the format first and stays off otherwise.
  - **Filter and media steps** for quick actions: turn a source filter on/off, play/pause/stop/restart a media source,
    both picked from a list.
  - **360° / 90° maps:** pause panel and HUD turn smoothly with the play direction, like the game's own HUD
    (option, on by default).
- **Streamer.bot** (optional, off by default) – a quick action step can run a Streamer.bot action, and Streamer.bot
  can run your quick actions or switch privacy mode (only if you allow it). See [Streamer.bot](#streamerbot).
- **Settings** – OBS profiles (e.g. "PC" and "Laptop", each with its own encrypted password), host, port, password,
  test/connect/disconnect, auto connect (off by default), auto reconnect, language, master switch to turn SaberDeck off.
- **About** – version, links to GitHub, Discord (support & community), Twitch, Ko-fi and Linktree.

Beat Saber's **Settings → Mod Settings → SaberDeck** shows the same About page plus the on/off switch for the mod,
always in the game language.

Also: robust connection (timeouts, reconnect 1–30 s, no retry after a wrong password, outdated data marked, actions
locked while OBS is unreachable). SaberDeck never starts or stops your stream or recording on its own.

**Languages:** exactly those Beat Saber offers – English, Deutsch, Français, Español, 日本語, 한국어 – following the
game language. The fr/es/ja/ko translations were created with AI and have not yet been reviewed by native speakers
([details](docs/LANGUAGES.md)).

Just for fun: **UwU English** and **Pirate English** – only selectable by hand in Settings → Language, never chosen
automatically.

## Installation

1. Install the dependencies with your mod manager (BSManager / ModAssistant): **BSIPA, BeatSaberMarkupLanguage, SiraUtil**.
2. Close Beat Saber.
3. Download the ZIP for your game version – `SaberDeck-1.2.0-bs1.40.0-to-1.40.8.zip` or `SaberDeck-1.2.0-bs1.42.0-to-1.42.3.zip` – from the [releases](https://github.com/zhHighwayRacer03/SaberDeck/releases/latest) and extract it into your Beat Saber
   folder (`SaberDeck.dll` goes into `Plugins`).
4. Start the game → main menu → **Mods** (left) → **SaberDeck**.

## OBS setup

1. OBS → *Tools → WebSocket Server Settings* → **Enable WebSocket server**, port **4455**, **Enable authentication**.
2. In SaberDeck → *Settings*: host `127.0.0.1` (same PC) and port `4455`, enable *Use password*.
3. Password: in OBS click *Show Connect Info → Copy* next to the password, then in VR press **Edit** next to
   *Password* → **Paste** → **Apply**. The password is only shown as `***` and cannot be copied back out.
4. Press **Test**, then **Connect**.

OBS on another PC in your LAN: enter that PC's LAN IP (e.g. `192.168.1.20`) and allow TCP port 4455 in its Windows
firewall for private networks only. **No port forwarding or public exposure is needed or recommended.**

### Alternative: set the password in a file

With the game closed, create `<Beat Saber>\UserData\SaberDeck\SaberDeck.secrets.json` with:

```json
{ "obsPasswordPlain": "your-obs-password" }
```

On the next start SaberDeck encrypts it (for the active profile) for your Windows user (DPAPI) and removes the plain text.

## Configuration

| File | Content |
|---|---|
| `UserData\SaberDeck\SaberDeck.json` | settings, profiles (host/port), actions, automations – no secrets, safe to share |
| `UserData\SaberDeck\SaberDeck.secrets.json` | encrypted OBS passwords, one per profile (only valid for your Windows user on this PC) |

Invalid config files are backed up as `SaberDeck.json.invalid-<timestamp>` and replaced with defaults; older config
versions are migrated automatically. Logs: `Logs\SaberDeck\` – passwords, authentication data and your Windows user
name are redacted.

### Streamer.bot

Optional, off by default. In Streamer.bot enable **Servers/Clients → WebSocket Server** (default 127.0.0.1:8080).
In SaberDeck: **Settings → Streamer.bot**: switch on, host/port, password if Streamer.bot uses authentication
(stored encrypted like the OBS password).

- **SaberDeck → Streamer.bot:** in a quick action add the step **Streamer.bot action** and pick one of your actions.
  The step counts as done when Streamer.bot accepts the request; what the action does is up to Streamer.bot.
- **Streamer.bot → SaberDeck** (switch "Streamer.bot may control SaberDeck", off by default): add a sub-action
  *Core → C# → Execute C# Code* with e.g.

  Run a quick action:

  ```csharp
  using System;

  public class CPHInline
  {
      public bool Execute()
      {
          // replace QUICK_ACTION_NAME with the name of your quick action (upper/lower case does not matter)
          CPH.WebsocketBroadcastJson("{\"saberdeck\":\"run\",\"action\":\"QUICK_ACTION_NAME\"}");
          return true;
      }
  }
  ```

  Switch privacy mode:

  ```csharp
  using System;

  public class CPHInline
  {
      public bool Execute()
      {
          // on = switch on, off = switch off, toggle = switch over
          CPH.WebsocketBroadcastJson("{\"saberdeck\":\"privacy\",\"state\":\"on\"}");
          return true;
      }
  }
  ```

  `run` starts the quick action with that name, `privacy` takes `on`, `off` or `toggle`. Quick actions that start/stop
  the stream or a recording, and turning privacy mode **off**, need their own extra switches. Commands are never
  queued: if OBS is not connected they are dropped. The last command and its result are shown in the settings.

## Building from source

Requirements: Windows, [.NET SDK 8](https://dotnet.microsoft.com/download) (`winget install Microsoft.DotNet.SDK.8`),
Git, and a modded Beat Saber 1.40.x or 1.42.x (the build follows the game folder you pass). No NuGet packages are used; references come from your game folder and are never
committed.

```powershell
git clone https://github.com/zhHighwayRacer03/SaberDeck.git
cd SaberDeck
.\Build-SaberDeck.ps1 -BeatSaberDir "C:\path\to\Beat Saber" -Install    # build, test, install (game must be closed)
.\Build-SaberDeck.ps1 -BeatSaberDir "C:\path\to\Beat Saber" -Package    # artifacts\SaberDeck-<version>-bs<game versions>.zip
```

`-BeatSaberDir` can be replaced by the environment variable `BEAT_SABER_DIR`. `-Install` backs up an existing
`SaberDeck.dll` to `UserData\SaberDeck\Backups` and touches no other files. See [docs/TESTING.md](docs/TESTING.md).

### Project layout

```
src/SaberDeck/
  Core/          Unity-free code (unit tested): Obs/, Actions/, Automation/, StreamerBot/, Config/, Localization/, Logging/
  Platform/      BSIPA logger, DPAPI, game language, game event hooks, main-thread hand-off
  Installers/    SiraUtil/Zenject bindings (App, Menu, Player)
  UI/            Menu screen, pause panel, HUD, keyboard, BSML views
  Resources/     Localization tables (en, de, fr, es, ja, ko), icons
tests/SaberDeck.Tests/      test runner + simulated obs-websocket and Streamer.bot servers
```

## Troubleshooting

| Problem | What to check |
|---|---|
| No SaberDeck button | `Logs\_latest.log`: are BSML and SiraUtil loaded? Is the game 1.40.x or 1.42.x, with the matching ZIP? |
| "OBS is not reachable" | OBS running? WebSocket server enabled? Correct host/port/profile? Firewall (LAN only)? |
| "Authentication failed" | Password from *Show Connect Info*; SaberDeck does not retry a wrong password automatically. |
| "Server did not answer like obs-websocket 5" | Wrong port, or an old obs-websocket 4.x plugin. |
| Pause has no effect | OBS recording set to "Same as stream" (*Streamkodierer verwenden*) ignores pause – use a separate encoder. |
| Password lost after moving PC/user | DPAPI data only works for the same Windows user – enter it again. |

## Privacy & safety

- No telemetry, no cloud services; nothing leaves your PC/LAN except the connection to the OBS you configure.
- SaberDeck does not modify gameplay, notes, scores or modifiers; it only talks to OBS.
- The main SaberDeck menu may be visible in your desktop/stream view; the password is never displayed. Pause panel
  and HUD are headset-only by default.
- Streamer.bot is only contacted if you enable it, at the host you enter (default: this PC).

## Roadmap

| Version | Content |
|---|---|
| 1.0.0 | First release – everything listed under Features |
| 1.1.0 | Mic level and stream warnings in the HUD, chapter per song, filter and media steps, 360°/90° fix |
| 1.2.0 | Main microphone setting, joke languages, refresh buttons, language and scroll fixes, stream toggle fix *(current)* |
| later | Improvements and ideas via issues |

## Support

SaberDeck is free. If you would like to support its development, you can do so voluntarily on Ko-fi:
[☕ ko-fi.com/zhhighwayracer03](https://ko-fi.com/zhhighwayracer03)

**Help & contact:** questions, bugs and ideas – best on Discord (support & community) or as a GitHub issue.
[Discord](https://discord.gg/SN7ZnYY952) · [Twitch](https://www.twitch.tv/zhhighwayracer03) · [Linktree](https://linktr.ee/zhhighwayracer03)

## License

SaberDeck License © 2026 zhHighwayRacer03 – see [LICENSE](LICENSE). In short:

- ✅ Use SaberDeck for free (also while streaming or recording, monetized or not).
- ✅ Change the code and use your changed version yourself, locally.
- ❌ Do not publish, re-upload or share SaberDeck or a changed version – it is only distributed via the official repository and its BeatMods page (installers like BSManager may install it from there).
- 💡 Ideas and improvements are welcome as an issue or pull request; what goes into an update is decided within the official project.
- ❌ No selling and no commercial use of the mod itself.

This summary is not the license; the [LICENSE](LICENSE) file applies. Beat Saber, BSIPA, BSML, SiraUtil and OBS are the
property of their respective owners; none of their files are included in this repository.

# Testing SaberDeck

Status of **1.2.0**: all automated tests pass; the 1.2 changes (N) were tested in game in 1.40.8 and 1.42.3.

Status of **1.1.0**: all automated tests pass. The 1.0.0 checklist (A–I) was passed in game; the 1.1 additions (K)
were tested in game on one PC with OBS 33.0.3, offline with test recordings. Not yet tested: a real public live
stream (J) and the stream warnings during a real stream.
Game versions: 1.40.8 fully; 1.40.0 and 1.42.3 with the short check L (1.40.1–1.40.7 and 1.42.0–1.42.2 not tested).

## Test setup

Windows, Beat Saber 1.40.8_7379 (BSManager; also 1.40.0_2229 and 1.42.3_15380 for check L), OBS Studio 33.0.3 / obs-websocket 5.7.6 on the same PC and on a second
PC in the LAN, Streamer.bot with WebSocket server (with and without password).

## Automated tests

```powershell
.\Build-SaberDeck.ps1 -BeatSaberDir "C:\...\Beat Saber"
```

builds SaberDeck and runs all **126** automated tests (no game needed). The integration tests run against a
**simulated** obs-websocket 5 server (`MockObsServer.cs`) and a **simulated** Streamer.bot server – not real OBS or
Streamer.bot.

| File | Covers |
|---|---|
| `UnitTests.cs` | authentication, message parsing, request/response matching, backoff, endpoint validation |
| `ConfigAndSecretTests.cs` | config validation, migration, recovery of broken files, encrypted passwords |
| `LocalizationTests.cs` | all six languages complete, README in six languages consistent, version numbers agree |
| `ConnectionTests.cs` | correct/wrong/missing password, scenes, events, connection loss and reconnect, timeouts |
| `ObsControlTests.cs` | audio, sources, outputs (stream, recording, replay buffer, virtual camera), statistics |
| `QuickActionTests.cs` | quick actions and all step types, privacy mode, studio mode |
| `AutomationTests.cs` | automations: off by default, triggers, test mode, confirmation for stream/recording |
| `ProfileAndHudTests.cs` | OBS profiles with one password each, HUD and panel settings |
| `StreamerBotTests.cs` | Streamer.bot connection, password, action step, remote commands and their switches |
| `MonitorAndStepTests.cs` | 1.1: mic meters, stream warning rules, chapter format check and names, filter and media steps, REC timer after stop |

## Manual checklist

Work offline with a **test recording**; a real stream only deliberately (J).

| # | Area | Test | Result |
|---|---|---|---|
| A1 | Start | Fresh start, auto connect off: no connection, nothing changes in OBS | ✅ |
| A2 | Connection | Connect / Disconnect / Test (Dashboard and Settings), button shows "Connected" | ✅ |
| A3 | Connection | Wrong password: clear message, no retry loop; correct password connects | ✅ |
| A4 | Connection | Close OBS while connected: data marked outdated, buttons locked, reconnect when OBS is back | ✅ |
| A5 | Profiles | PC ↔ laptop (LAN), each with its own password; rename, delete with confirmation | ✅ |
| A6 | Master switch | Off: connections closed, nothing in OBS changes; on: reconnects if auto connect is on | ✅ |
| B7 | Dashboard | Scene, LIVE/REC, statistics only while visible | ✅ |
| B8 | Scenes | Switch, success only after OBS confirms; studio mode preview + transition | ✅ |
| B9 | Audio / Sources | Mute, volume, show/hide incl. groups, filter scene/all | ✅ |
| B10 | Outputs | Recording start/pause/resume/stop, replay buffer, virtual camera; stream asks first | ✅ |
| C11 | Quick actions | Every step type incl. Streamer.bot and wait | ✅ |
| C12 | Quick actions | Move/remove steps, rename, delete, favourites | ✅ |
| C13 | Quick actions | Stream/recording start/stop asks for confirmation | ✅ |
| C14 | Quick actions | Failing step (renamed scene) stops the action with an error | ✅ |
| C15 | Quick actions | Same action twice: runs once; other actions still work | ✅ |
| D16 | Privacy mode | Setup, on/off, restore, exit asks | ✅ |
| E17 | Pause panel | Status, privacy, favourites with paging; move with the lock, position saved | ✅ |
| E18 | HUD | Content, stats line, pause/whole song, visibility headset/stream/both (Camera2) | ✅ |
| E19 | Menu | Panel/HUD in the menu, move, reset position; hidden during songs, back afterwards | ✅ |
| F20 | Automation | Off by default, all triggers, test mode only logs | ✅ |
| F21 | Automation | Stream/recording rule only runs after its own confirmation | ✅ |
| G22 | Streamer.bot | With/without password, wrong password stops, action step, list picker | ✅ |
| G23 | Streamer.bot | Remote `run` / `privacy`: ignored or blocked with switches off, runs with switches on | ✅ |
| H24 | Languages | en, de, fr, es, ja, ko follow the game; scene/source names never translated | ✅ |
| I25 | Safety | No password in `Logs\SaberDeck\`, no secrets in `SaberDeck.json` | ✅ |
| I26 | Safety | Game start/end/reconnect never starts or stops stream/recording | ✅ |
| I27 | Files | Removing `Plugins\SaberDeck.dll` leaves the game working | ✅ |
| J28 | Live | Short real stream: start/stop via SaberDeck, privacy, HUD visibility in the stream | not tested yet |

### 1.1 additions

| # | Area | Test | Result |
|---|---|---|---|
| K29 | Mic level | HUD bar moves with the voice, peak in dB, "muted", input selectable (VR) | ✅ |
| K30 | Stream warnings | Vibration test button vibrates both controllers | ✅ |
| K31 | Stream warnings | Warnings during a real stream (frames, congestion, reconnect) | not tested yet (needs a real stream) |
| K32 | Chapters | MKV: cannot be switched on, explains why; Hybrid MP4: chapters at song start and end (VLC), also in practice mode | ✅ |
| K33 | Filter step | Filter on/off/toggle from the list, confirmed by OBS | ✅ |
| K34 | Media step | Play/pause/stop/restart from the list, confirmed by OBS | ✅ |
| K35 | 360° / 90° | Pause panel and HUD turn with the play direction, smoothly like the game's HUD | ✅ |
| K36 | Regression | 1.0 functions still work; REC disappears after stopping a recording | ✅ |

### Other game versions

1.40.x uses one build (1.40.0 and 1.40.8 have the same BSML 1.12.5 / SiraUtil 3.2.1, and SaberDeck's references to the
game are identical in both). 1.42.x has its own build (BSML 1.14.1, SiraUtil 3.3.1, BSIPA 4.3.8). Both builds pass all
automated tests.

| # | Version | Test | Result |
|---|---|---|---|
| L37 | 1.40.0 | Menu and tabs, connect, scene switch, quick action, song with 360° map (panel/HUD), chapters, Mod Settings | ✅ |
| L38 | 1.42.3 | Same as L37, with attention to lists, pickers and popups (BSML 1.14) | ✅ |

### 1.2 changes

| # | Area | Test | Result |
|---|---|---|---|
| N39 | Main microphone | Choose the microphone in Settings; HUD level and "MIC muted" in HUD and pause panel (1.40.8, 1.42.3) | ✅ |
| N40 | Languages | Switch language in SaberDeck and in the game, also after a song: HUD, panel and menu follow | ✅ |
| N41 | Joke languages | UwU English and Pirate English through all tabs, HUD and panel | ✅ |
| N42 | Settings list | Stays where it is when switching language or microphone, also as the first change after a game start | ✅ |
| N43 | Refresh | Refresh buttons in Audio and Sources reload from OBS | ✅ |
| N44 | Stream step | Stream step in toggle mode starts and stops the stream | ✅ |

1.40.0 was tested with 1.1.0 (L37); 1.2.0 uses the same build for 1.40.x but was not tested in 1.40.0 again.

## Known limitations

- Not yet tested during a real public live stream.
- Mic level bar: not shown in FPFC (desktop test mode); works in VR.
- Chapters need OBS 30.2+ recording in Hybrid MP4 (or Hybrid MOV); other formats have no chapters.
- Recording pause only works if OBS records with its own encoder; with "Same as stream" OBS cannot pause –
  SaberDeck detects and explains this.
- Tested game versions: 1.40.8 (full), 1.40.0 and 1.42.3 (check L). Other versions may not work.

# Testing SaberDeck

Status of **1.0.0**: all automated tests pass, and the full manual checklist (A–I) was passed in game.
Not yet tested: a real public live stream (J).

## Test setup

Windows, Beat Saber 1.40.8_7379 (BSManager), OBS Studio 33.0.3 / obs-websocket 5.7.6 on the same PC and on a second
PC in the LAN, Streamer.bot with WebSocket server (with and without password).

## Automated tests

```powershell
.\Build-SaberDeck.ps1 -BeatSaberDir "C:\...\Beat Saber"
```

builds SaberDeck and runs all **110** automated tests (no game needed). The integration tests run against a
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

## Known limitations

- Not yet tested during a real public live stream.
- 360° / 90° maps: the pause panel and HUD do not turn with the play direction yet (fix planned for the next update).
- Recording pause only works if OBS records with its own encoder; with "Same as stream" OBS cannot pause –
  SaberDeck detects and explains this.
- Only Beat Saber 1.40.8 is tested; other versions may not work.

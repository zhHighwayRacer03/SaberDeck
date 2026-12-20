# Testing SaberDeck 0.1.0-alpha

## 1. Automated tests (no game, no OBS needed)

```powershell
.\Build-SaberDeck.ps1 -BeatSaberDir "C:\Users\<you>\Desktop\BSManager\BSInstances\1.40.8"
```
runs the build plus all automated tests (60 in 0.2.0-alpha):

- **Unit tests** – authentication (incl. the example values from the obs-websocket protocol docs), message parsing,
  request/response matching, backoff, endpoint validation, scene ordering, config validation/migration/recovery,
  encrypted password storage, localization coverage, version consistency.
- **Mock integration tests** – against a *simulated* obs-websocket 5 server (`tests/SaberDeck.Tests/MockObsServer.cs`),
  **not real OBS**: correct/wrong/missing password, scene switching (by UUID and by name), live scene-list and stream
  events, connection loss → stale data → reconnect → refetch, OBS not running, auto-reconnect off, request timeout,
  Test Connection, non-OBS server.

## 2. Real OBS + Beat Saber checklist (manual)

Prepare OBS: *Tools → WebSocket Server Settings* → enable, port 4455, authentication on, copy the password.
Do **not** go live for these tests.

| # | Step | Expected |
|---|------|----------|
| 1 | Start Beat Saber with SaberDeck installed, OBS **closed** | Game starts normally. Log `Logs\SaberDeck\_latest.log` contains `SaberDeck 0.1.0-alpha initialised`. |
| 2 | Main menu → Mods → **SaberDeck** | Screen opens, status `OBS: Disconnected`. No overlapping/clipped text. |
| 3 | Settings → Connect (OBS still closed) | `Reconnecting in N s`, Dashboard shows "OBS is not reachable". Game stays smooth. |
| 4 | Disconnect | Status `Disconnected`, retries stop. |
| 5 | Start OBS; enter wrong password; Connect | `Authentication failed`, no endless retries. |
| 6 | Enter correct password (or use the secrets file, see README); Test connection | `Test OK: OBS 3x.x, obs-websocket 5.x`. |
| 7 | Connect | `Connected`; Scenes tab lists your OBS scenes in OBS order, active one marked `< ACTIVE`. |
| 8 | Select another scene | OBS switches; marker moves only after OBS confirms. |
| 9 | Switch the scene **in OBS** | Marker in VR follows within ~1 s. |
| 10 | Add / rename / delete a scene in OBS | List updates. |
| 11 | Start a **test recording** in OBS | Status line shows `REC 00:00:0x` ticking; stop → `Not recording`. |
| 12 | Close OBS while connected | Data marked outdated, scene selection blocked, automatic reconnect when OBS is back. |
| 13 | Play a song, pause, resume, restart, finish, quit to menu | No SaberDeck interaction during the song, no stutter, no exceptions. |
| 14 | Game language: switch Beat Saber to Deutsch, reopen SaberDeck | German texts. English/Français etc. → English (fr/es/ja/ko pending). |
| 15 | Settings → Language → Deutsch / Follow game | Texts switch immediately. |
| 16 | Quit the game | Clean exit; OBS log shows the client disconnecting. |

Please send `Logs\SaberDeck\_latest.log` (and `Logs\_latest.log` on errors). Logs never contain your password.

## Known limitations of this build

- Built and unit/mock-tested on Linux against the game's DLLs; **not yet run inside Beat Saber or against real OBS**.
- Performance impact not yet measured.

## Results – 0.1.0-alpha (2026-12-19)

Tested on Windows, Beat Saber 1.40.8_7379 (BSManager), OBS Studio 33.0.3 / obs-websocket 5.7.6, same PC.

| Area | Result |
|------|--------|
| BSIPA loads SaberDeck, mod-menu button appears | ✅ |
| Connect with password (entered via keyboard / Paste) | ✅ |
| OBS not running → "Reconnecting in N s", clear error text | ✅ |
| Scene list in OBS order, active scene marked | ✅ |
| Scene switch with the controller, confirmed by OBS | ✅ |
| Test recording → REC + duration shown in the mod | ✅ |
| Song played to the end (pause/restart/finish) with SaberDeck installed | ✅ no issues noticed |
| Settings, keyboard, Copy/Paste | ✅ |
| Language follows the game; all 6 languages switch in place | ✅ (fr/es/ja/ko AI-assisted) |
| Automated tests (unit + simulated obs-websocket server) | ✅ 45/45 |

Not yet tested: going live (real stream), OBS on another PC in the LAN
(SaberDeck does not touch gameplay), performance measurement (Phase 4).

## Checklist – 0.2.0-alpha (Phase 2)

Do **not** go live for these tests; use a test recording. The stream test (step 9) only when you decide to.

| # | Step | Expected |
|---|------|----------|
| 1 | Audio tab | All inputs with audio (mic, desktop, …), no video-only sources. Muted ones show `[MUTED]`. |
| 2 | Select mic → Mute / Unmute | OBS mixer follows; state in VR changes only after OBS confirms. |
| 3 | Mute the mic **in OBS** | VR updates within ~1 s. |
| 4 | Drag the volume slider | OBS fader follows smoothly; no lag in the game; slider does not jump back. |
| 5 | Change the volume in OBS | Slider in VR follows. |
| 6 | Sources tab, `<` / `>` | Program scene and every other scene; group children indented. |
| 7 | Hide/show a source (e.g. camera) | OBS eye icon follows; same-named sources toggle individually. |
| 8 | Outputs: start recording, pause, resume, stop | Stop asks for confirmation; status + duration correct. |
| 9 | (optional, deliberately) Start stream | Confirmation dialog first; Cancel does nothing. |
| 10 | Replay buffer start → Save | "Replay saved (confirmed by OBS)"; with replay buffer disabled in OBS: "Not enabled in OBS". |
| 11 | Virtual camera start/stop | OBS follows. |
| 12 | Dashboard | Statistics line: FPS, CPU, bitrate (while streaming), skipped frames. |
| 13 | Close OBS while on any tab | Data marked outdated, buttons disabled, nothing is sent. |
| 14 | Play a song with SaberDeck open before | No stutter; nothing happens with OBS outputs at song start/end. |

### Results – 0.2.0-alpha first in-game test (2026-12-20)

| Area | Result |
|------|--------|
| Audio mute/unmute, volume list | ✅ (label layout fixed afterwards) |
| Sources show/hide | ✅ |
| Recording start/stop | ✅ |
| Recording pause | ❌ no effect in OBS – the test setup's OBS uses "Use stream encoder" for recording, so OBS cannot pause; now detected and explained |
| Stream start/stop (Twitch bandwidth test mode) | ✅ |
| Virtual camera | ✅ |
| Dashboard statistics (FPS, CPU, bitrate, skipped frames) | ✅ |

### Results – 0.2.0-alpha after fixes (2026-12-20) – Phase 2 accepted

| Area | Result |
|------|--------|
| Volume label layout | ✅ |
| Recording pause/resume from VR (separate recording encoder NVENC H.264) | ✅ |
| Paused state shown correctly, Resume works | ✅ |
| "Starting..." / "Stopping..." feedback and button lock until OBS confirms | ✅ |
| Audio, sources, stream, recording, virtual camera, statistics | ✅ (see first test above) |

Not yet tested: replay buffer (disabled in the OBS of the test setup – shown as "Not enabled in OBS" ✅).


## Checklist – 0.3.0-alpha (Phase 3)

Work offline (recording only, no live stream) unless you deliberately decide otherwise.

| # | Test | Expected |
|---|---|---|
| 1 | Actions → New action → name via keyboard → add steps (scene, mute, source) → Save | Action listed with step count |
| 2 | Run the action | Every step happens in OBS; message "done – confirmed by OBS" |
| 3 | Edit an action that points to a scene you renamed/deleted in OBS, run it | Stops at that step, message says which step and why |
| 4 | Favourite ↔ dashboard buttons | Up to 3 favourites appear on the dashboard and run from there |
| 5 | Up/Down, Delete (with confirmation) | Order/removal saved, survives a game restart |
| 6 | Actions → Set up: pick a privacy scene, add mic, add camera source | Entries listed; nothing changes in OBS yet |
| 7 | Privacy on | Scene switches, mic muted, camera hidden; "PRIVACY" in the status bar |
| 8 | Privacy off (confirm) | Exactly the previous states come back; things that were muted/hidden before stay so |
| 9 | Scenes → Studio Mode, click a scene, Transition, Studio off | Preview changes without going live; Transition puts it live |
| 10 | Play a song, pause | Panel left of the pause menu: status, privacy, favourites; disappears on Continue |
| 11 | Settings → pause panel off, next song, pause | No panel |
| 12 | Language switch while in the Actions tab | Stays on the tab, labels change |
| 13 | Pause → lock icon → drag bar → lock again → next song, pause | Panel stays where you put it |
| 14 | Settings → Pause panel position → Reset | Default position from the next pause |

### Results – 0.3.0-alpha first in-game test (2026-12-20)
Reported by the user: points 1–5 of the first test round OK (quick actions, privacy mode, studio mode, pause panel, layout).
Requested: "Connected" label on the connect button, clearer OBS WebSocket label, movable pause panel – implemented.

### Results – 0.3.0-alpha after fixes (2026-12-20) – Phase 3 accepted
Reported by the user: "Connected" button state, OBS WebSocket label and movable pause panel (lock, drag, position kept) work.
Not tested at that point: real live stream with privacy mode, OBS on another PC, performance measurements.

### Results – OBS on another PC (LAN, 2026-12-20)
Setup: OBS on a laptop (192.168.1.x, Windows firewall rule for TCP 4455 limited to the private profile and local subnet,
no port forwarding), Beat Saber + SaberDeck on the gaming PC. Reported by the user: test/connect, scene switch,
mute, privacy mode and automatic reconnect after closing/reopening OBS all work.

### Checklist – scene filter
| # | Test | Expected |
|---|---|---|
| 1 | Audio tab, "Show: scene" | Only inputs of the current scene + Desktop Audio/Mic from OBS' audio settings |
| 2 | Switch scene in OBS | Audio list follows |
| 3 | Sources tab, "Show: scene" | Arrows locked, program scene shown; "Show: all" unlocks them |
| 4 | Action editor (mute / source step), privacy setup | Pickers follow the same filter; "Switch scene" still offers every scene |

### Results – 0.3.0-alpha second round (2026-12-20)
Reported by the user: Quick tab, live states on buttons, recording action with confirmation, wait step, replay buffer
check/steps, pause panel paging, keyboard upper/lower case, two-row tabs, settings order and "press Connect after editing",
action editor layout (two-line steps, stacked rows, scrollbar spacing) and parallel quick actions – all OK.

## Checklist – 0.4.0-beta (Phase 4, automations)
Work offline (recording only) first.

| # | Test | Expected |
|---|---|---|
| 1 | Automation tab: add rule "Pause → (scene action)", automation still off, play + pause | Nothing happens |
| 2 | Automation on + test mode on, play + pause | Log shows "test only", OBS unchanged |
| 3 | Test mode off, play + pause / continue | Scene switches; log "done" |
| 4 | Rule with a recording-start action | Confirmation when adding; with "Cancel" no rule is added |
| 5 | Song cleared / failed / left via pause menu | Matching rules run once |
| 6 | OBS closed, pause | Log "not connected"; nothing happens after OBS is back |
| 7 | Settings → SaberDeck off | No rule runs |

### Results – 0.4.0-beta (2026-12-20) – Phase 4 accepted
Reported by the user: automation checklist OK (off by default, test mode, rules run, confirmation for recording rules,
song end triggers, two tab rows with 5 + 4 tabs).

## Checklist – 0.5.0-beta (Phase 5, part 1)
| # | Test | Expected |
|---|---|---|
| 1 | After update: Settings → Profile | One profile "OBS" with your previous host/port; password still set |
| 2 | New → enter laptop IP + password → Connect | Connects to the laptop |
| 3 | `<` `>` back to the first profile → Connect | Host/port/password of the PC again, no re-entering |
| 4 | Rename, Delete (confirmation) | Works; the last profile cannot be deleted |
| 5 | Settings → HUD on, play a song with recording | Line "REC 0:00:12" visible; disappears after the song |
| 6 | Pause → open lock → move HUD → next song | HUD stays at the new place |
| 7 | Panel & HUD tab: HUD "headset only" | HUD visible in VR, not in the desktop window / Camera2 |
| 8 | Switch to "headset + stream" (Camera2 UI layer on) | HUD visible in Camera2 too |
| 9 | Turn off single HUD/panel items | They disappear from the next song on |

## Checklist – 0.5.0-beta Streamer.bot

Automated: command parsing, config defaults/validation, encrypted password, connect + authenticate + subscribe +
GetActions, wrong password (no retry), DoAction step without OBS, remote commands off/allowed/blocked – all against a
**simulated** Streamer.bot server, not the real program.

In game (needs Streamer.bot with WebSocket Server on):
1. Settings → Streamer.bot on → status "connected (N actions)". Wrong port → "not reachable", retries.
2. Password: Streamer.bot authentication on, SaberDeck without password → "wrong or missing password", no retry loop.
3. Actions → new action → step "Streamer.bot action" → pick an action → Save → run it from Quick: the action runs in
   Streamer.bot (check its action history).
4. C# sub-action from the README with your action name: first ignored ("control is off"), after enabling it runs.
5. Quick action with "Stream start": blocked until "also stream/recording actions" is on. **Test with a recording
   action first, a real stream only deliberately.**
6. `privacy off` blocked until "also turn privacy mode off" is on.
7. Reset position in Panel & HUD tab: menu panel + HUD jump back immediately.

### Results – 0.5.0-beta Streamer.bot (2026-12-21)

Tested in game against the real Streamer.bot (without password): connection, Streamer.bot action step,
choosing from the list (scrolling with arrows and controller), remote command `run` via C# sub-action, success text
"accepted by Streamer.bot", menu panel/HUD reset position – all OK. With password: connects; a wrong password first
showed an endless "connecting..." – fixed, now "wrong or missing password" and no retry; correct password reconnects – OK.
Remote recording action and `privacy off`: blocked with the extra switch off, run with it on – OK.

## Checklist – 1.0.0 full pass

One complete run of every feature with the final build, offline with a **test recording**. A real stream only
deliberately at the end (section J). Mark each line ✅ / ❌ + note.

**A. Start & connection**
1. Fresh start, auto connect off: no connection, nothing changes in OBS.
2. Connect / Disconnect / Test (Dashboard and Settings): button shows "Connected".
3. Wrong password: "wrong password", no retry loop. Correct password: connects.
4. Close OBS while connected: data marked outdated, buttons locked, reconnect after OBS restarts.
5. Profiles: switch PC ↔ laptop, each with its own password; rename, delete (with confirmation).
6. Master switch off: connections closed, nothing in OBS changes; on again: reconnects if auto connect is on.

**B. Tabs**
7. Dashboard: scene, LIVE/REC, statistics only while visible.
8. Scenes: switch, success only after OBS confirms; studio mode: preview + transition.
9. Audio: mute/unmute, volume; Sources: show/hide incl. groups; filter scene/all.
10. Outputs: recording start/pause/resume/stop, replay save (if enabled), virtual camera; stream start/stop asks first.

**C. Quick actions**
11. New action with each step type (scene, mute, source, recording, stream, replay, virtual camera, Streamer.bot, wait).
12. Up/down/remove step, rename, delete action, favourite on/off.
13. Action with stream/recording start/stop asks for confirmation.
14. A failing step stops the action with an error (e.g. renamed scene).
15. Same action twice quickly: runs once; other actions still work meanwhile.

**D. Privacy mode**
16. Setup: scene, inputs, sources; on/off; "restore" on/off; exit asks (press twice in the pause panel).

**E. Pause panel & HUD**
17. Pause panel in a song: status, privacy, favourites with paging; lock icon → move → position saved.
18. HUD: content switches, stats line, "when" (pause/whole song), visibility headset/stream/both (check Camera2).
19. In the menu: show in menu, move, reset position → jumps back immediately; gone during songs, back afterwards.

**F. Automation**
20. Off by default; rules per trigger (song start, pause, resume, finished, failed, level exit); test mode only logs.
21. Rule with stream/recording only runs after its own confirmation switch.

**G. Streamer.bot**
22. Connect with/without password; step runs a Streamer.bot action; list picker.
23. Remote `run` and `privacy` with the switches off (ignored/blocked) and on (runs).

**H. Languages**
24. Switch game language to en, de, fr, es, ja, ko: SaberDeck follows; scene/source names stay untranslated.

**I. Safety & files**
25. Log (`Logs\SaberDeck\`) contains no password; `SaberDeck.json` has no secrets.
26. Game start/end/reconnect never starts or stops stream/recording by itself.
27. Uninstall test: removing `Plugins\SaberDeck.dll` leaves the game working.

**J. Live test (only with explicit go-ahead)**
28. Short real stream (e.g. unlisted/test): start via SaberDeck with confirmation, privacy on/off, HUD visibility in the
    stream as chosen, stop via SaberDeck.

### Results – 1.0.0 full pass (2026-12-21)

Sections A–I: all ✅ in game (Windows, Beat Saber 1.40.8, OBS, Streamer.bot), offline with a test recording.
Section J (live stream): not done yet – deliberately postponed.

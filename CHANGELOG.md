# Changelog

All notable changes to SaberDeck are documented here. Versions follow [Semantic Versioning](https://semver.org/).

## [0.5.0-beta] – 2026-12-20

Phase 5, part 1.

### Changed
- **License:** from MIT to the **SaberDeck License** (source-available, non-commercial): free use, local changes
  allowed, no publishing/re-uploading of SaberDeck or changed versions, contributions via issue/pull request, no sale.
 **Not yet tested in game.**

### Added
- **Streamer.bot** (optional, off by default; Settings → Streamer.bot): connects to the Streamer.bot WebSocket server
  (host/port, optional password stored encrypted). New quick action step **Streamer.bot action** (picked from the
  actions Streamer.bot reports, with "Choose from list" showing all actions with their full names; runs by id). Streamer.bot can run quick actions by name and switch privacy mode via
  `CPH.WebsocketBroadcastJson` – only with "Streamer.bot may control SaberDeck"; stream/recording actions and turning
  privacy off need extra switches. Commands are never queued; last command + result shown. Actions that consist only of
  Streamer.bot steps and waits also run while OBS is not connected. A wrong Streamer.bot password stops the connection
  (no endless "connecting..."), however Streamer.bot answers it; while retrying the status shows why. Tested only against a simulated server so far.
- **OBS profiles** (Settings → Profile): several saved connections, e.g. "PC" and "Laptop". `<` `>` switches,
  New / Rename / Delete (with confirmation). Each profile has its own encrypted password. Switching closes the current
  connection (nothing changes in OBS); press Connect afterwards. The existing connection becomes the first profile.
- **Status HUD during songs** (Settings, off by default): one read-only line with LIVE/REC (+ time), recording paused,
  PRIVACY or "OBS disconnected". Updated once per second from cached data, no extra OBS requests.
  Move it while paused by opening the lock of the pause panel; reset together with the pause panel position.
- New tab **Panel & HUD**: choose what the pause panel (status, privacy, favourites) and the HUD (LIVE, REC, privacy,
  OBS connection) show, and who may see them: **headset only** (default – not in the desktop window, Camera2 or the
  stream; Beat Saber's HmdOnly layer) or **headset + stream** (Camera2 shows it when its UI layer is enabled).
- "Reset position" now moves the menu panel and menu HUD immediately (before: only after a game restart; a first fix
  made them disappear until restart).
- HUD: wider (no more cut-off text); shows "OBS" (green) when connected; optional second line with OBS FPS, CPU,
  dropped frames and stream bitrate (off by default; statistics are only polled while one of them is on).
- HUD default position: same orientation as the panel, directly above it – in the song and in the menu.
- Visibility per element: headset only, stream only (desktop/Camera2, Beat Saber's DesktopOnly layer) or both;
  and when: pause panel "only when paused" (default) or "whole song", HUD "whole song" (default) or "only when paused".
- Panel and HUD can **also be shown in the main menu** (Panel & HUD tab, off by default) with their own position
  there (movable with the panel's lock); hidden automatically during songs.
- Handle bars of pause panel and HUD: same width on both, a bit narrower than BSML's default.
- "Skipped frames" wording like in OBS.
- New default positions for pause panel and HUD (HUD directly above the panel), taken from in-game placement.
- Stream step: "toggle" is available again (with confirmation like start/stop).
- Config version 5; secrets file now stores one password per profile (old files are converted automatically).

## [0.4.0-beta] – 2026-12-20

Phase 4 (slim version – BeatSaberPlus Chat Integrations already covers complex event handling). Tested in game on 2026-12-20.

### Added
- **Automation** tab: rules "when X happens in the game → run one of your quick actions".
  Triggers: song starts, pause, continue, song cleared, song failed, song left (solo and campaign).
- **Off by default.** Rules only run while "Automation: on".
- **Test mode**: shows what would run (last entries listed in the tab) without sending anything to OBS.
- Rules whose action starts/stops the stream or a recording must be confirmed explicitly when added; otherwise
  they are skipped and logged.
- Nothing is queued or repeated: if OBS is not connected the rule is skipped (logged), not run later.
- Tabs: row 1 Dashboard · Quick · Scenes · Audio · Sources, row 2 Outputs · Actions · Automation · Settings.
- Config version 4 (automation section).

## [0.3.0-alpha] – 2026-12-20

Phase 3. **Experimental.** Accepted after in-game tests. Tested in game on 2026-12-20 – see docs/TESTING.md.

### Added
- **Actions** tab with quick actions: create, rename, edit, reorder, delete (with confirmation). Up to 50 actions with up to
  10 steps each. Step types: switch scene, mute (toggle/mute/unmute), source visibility (toggle/show/hide, also inside groups),
  save replay, recording pause (toggle/pause/resume), virtual camera (toggle/start/stop).
  Each step is verified by reading the state back from OBS (or waiting for OBS' event) with a time limit; the action stops at
  the first failing step. Stream and recording start/stop are intentionally not available as steps.
- **Favourites**: up to 3 on the dashboard, up to 4 in the pause-menu panel.
- **Privacy mode**: configurable scene (empty by default), inputs to mute, sources to hide, optional restore on exit.
  Remembers only what it changed: inputs/sources that were already muted/hidden stay that way, and the scene is only
  switched back if you did not change it yourself. Leaving privacy mode asks for confirmation (pause menu: press twice).
  "PRIVACY" is shown in the status bar while active.
- **Studio mode** in the Scenes tab: on/off, click a scene to set the preview, *Transition* button.
- **Pause-menu panel** (solo and campaign; Settings → can be turned off): OBS status, privacy mode, favourites.
- Pause-menu panel can be moved: press the lock icon, drag the bar below the panel, press the lock again. The position is
  saved; Settings → "Pause panel position" → Reset brings it back.
- Connect button shows "Connected" (and is locked) while connected; the dashboard row is labelled "OBS WebSocket".
- **"Show: scene / all" filter** (Audio, Sources, action editor, privacy setup – one shared setting, default "scene"):
  only inputs/sources used in the current program scene are listed (groups and nested scenes included, up to 3 levels),
  plus OBS' global audio devices (Settings → Audio), which are heard in every scene. "All" shows everything as before.
  "Switch scene" steps can still target any scene.
- **Master switch** Settings → "SaberDeck enabled": off = connection closed, no auto connect, no pause panel.
  Nothing is changed in OBS (stream/recording keep running). The menu button stays so it can be switched on again.
- New **Quick** tab (right of Dashboard): favourites as big buttons (9 per page, paging) + privacy mode;
  the dashboard no longer has favourite buttons.
- Quick action buttons and the action list show the **live state** of the first step that has one
  (muted/on, source on/off, REC/paused, LIVE/offline, replay buffer on/off, virtual camera).
- New step types/modes: **Recording** start/stop/toggle/pause/resume/pause-toggle, **Stream** start/stop,
  **Replay buffer** save/start/stop/toggle (can only be added if the replay buffer is enabled in OBS),
  **Wait** with a duration typed on the keyboard (0.1–60 s).
  Actions that start/stop the stream or a recording always ask first (pause menu: press twice).
- Pause panel: 6 favourites per page with paging (all favourites reachable), larger panel.
- Changing host/port/password closes the old connection right away; press Connect once everything is entered.
- Settings order: host, port, password, clear password, use password.
- Different quick actions can run at the same time (e.g. while one is waiting); only the same action is blocked until done.
- Action editor: steps shown on two lines (what it does / full target name), rows of the step builder stack without gaps.
- Tabs in **two rows** (Dashboard, Quick, Scenes, Audio / Sources, Outputs, Actions, Settings): one long row did not
  fit and the last tab could not be clicked.
- Action editor: only the rows that matter for the chosen step type are visible, but every row keeps its place
  (no jumping); one-line step descriptions (long names no longer overlap); list scrollbar no longer touches the
  fields on the right; filter button next to the name.
- Keyboard keys show lower/upper case according to Shift/Caps (Beat Saber's buttons forced upper case).
- Config version 3: old "recording toggle" (pause) steps are migrated to "pause/resume".
- Config version 2 with automatic migration (existing settings are kept).
- Translations for all new texts in all six languages.

## [0.2.0-alpha] – 2026-12-19

Phase 2. **Experimental.** Tested in game with OBS 33.0.3 – see docs/TESTING.md.

### Added
- **Audio** tab: all OBS inputs with audio (video-only inputs are skipped), mute/unmute and a volume slider in dB
  (-inf … +6 dB). Slider changes are throttled (max. 10 requests/s, last value wins); changes made in OBS appear
  immediately via events.
- **Sources** tab: items of the program scene or any chosen scene, including items inside groups; show/hide by
  scene-item id, so several items with the same source name are handled correctly.
- **Outputs** tab: stream start/stop, recording start/stop/pause/resume, replay buffer start/stop/save, virtual camera.
  Starting/stopping the stream and stopping the recording always ask for confirmation. Outputs that are not
  enabled in OBS (e.g. replay buffer) are shown as such and explained. "Replay saved" only after OBS confirms it;
  the file path is not displayed (stream-safe).
- **Dashboard statistics** (only polled while the dashboard is visible, every 2 s): FPS, CPU, stream bitrate
  (computed from OBS byte counters), skipped/dropped frames for rendering, encoding and stream.
- OBS error codes (already running, not running, disabled, not found, …) are translated into clear messages.
- Translations for all new texts in all six languages.

### Fixed (in-game test, 2026-12-20)
- Volume label no longer wraps letter by letter next to the slider (now its own line above the slider).
- Pause/Resume: OBS accepts PauseRecord even when the recording cannot be paused (recording shares the stream encoder)
  and then does nothing. SaberDeck now checks the real recording state and explains it instead of failing silently.
- Paused recordings were shown as "not recording" because OBS sends `outputActive=false` with the PAUSED event;
  paused/resumed now always count as an active recording, so Resume works from VR.
- Outputs show "Starting..." / "Stopping..." / "Pausing..." right after the click and lock the button until OBS
  confirms (no double clicks); if OBS does not confirm within 20 s, a hint is shown.

 – 2026-12-19

First development build (Phase 1). **Experimental.** Tested in game with OBS 33.0.3 – see docs/TESTING.md.

### Added
- BSIPA plugin for Beat Saber **1.40.8** (dependencies: BSIPA ^4.3.0, BeatSaberMarkupLanguage ^1.12.0, SiraUtil ^3.2.0).
- "SaberDeck" button in the BSML mod menu with three screens: **Dashboard**, **Scenes**, **Settings**.
- OBS WebSocket **5.x** client: Hello/Identify handshake, SHA-256 authentication, request/response matching,
  events, timeouts, bounded reconnect backoff (1–30 s), no automatic retry after a wrong password.
- Connection state shown separately from live/recording state:
  Disconnected, Connecting, Connected, Authentication Failed, Reconnecting.
- Test Connection, Connect, Disconnect, Auto Connect (off by default), Auto Reconnect.
- Dynamic scene list (live updates from OBS events), active program scene marked by text and colour,
  scene switching by controller with confirmation from OBS before success is shown.
- Live stream / recording status with duration; data from before a connection loss is marked as outdated
  and actions are blocked until OBS is reconnected.
- Versioned config `UserData/SaberDeck/SaberDeck.json` with validation, migration and backup of invalid files.
- OBS password stored separately in `UserData/SaberDeck/SaberDeck.secrets.json`, encrypted with Windows DPAPI
  (current user); never logged, never shown in the UI.
- Localization architecture for exactly the six languages Beat Saber 1.40.8 offers
  (English, French, Spanish, German, Japanese, Korean); follows the game language by default.
  All six are translated (fr/es/ja/ko AI-assisted, native review welcome).
- `Build-SaberDeck.ps1` (build, tests, safe install with backup, release ZIP).
- Offline test suite: protocol unit tests and integration tests against a simulated obs-websocket 5 server.

### Fixed (in-game test 1)
- "Invalid BSML: Failed to parse element text-segments": the tab control's `contents` must name the UIValue without `~`.

### Changed (in-game tests)
- Layout rebuilt with BSML tabs, header bar and panel backgrounds (style inspired by BeatSaberPlus / BetterSongList).
- New SaberDeck keyboard: letters, symbol row, number pad, Shift/Caps, Backspace, Clear, **Copy/Paste**.
  Password fields are always masked, cannot be copied and are never pre-filled; the easiest setup is to copy the
  password in OBS on the desktop and press **Paste** in VR.

- Keyboard keys now use Beat Saber's own keyboard key prefab (fallback: BSML buttons); Clear/Copy/Paste grouped in
  the keyboard header, Cancel and OK side by side.
- Language changes apply in place: all labels switch immediately and you stay on the current tab.
- Connect / Disconnect / Test available in both Dashboard and Settings.
- Dashboard text compacted so a long error message no longer overlaps the buttons.
- French, Spanish, Japanese and Korean translations added.
- After a language switch the tab header keeps highlighting the tab you are on.

### Not included yet
- Audio, sources, outputs control, quick actions, automation, Streamer.bot, pause-menu access (later phases).

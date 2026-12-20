# SPEC 2 — the big feature build (Grill answers, 20 Dec 2026)

Supersedes nothing: SPEC-kokoro-and-modelless.md still applies (Kokoro provider + the first batch of
model-less actions, now building). This one is the follow-on Joe asked for.

## Decisions from the grill

| question | answer |
|---|---|
| order | finish Kokoro + local actions first; then the 200+ actions in batches of 20; then the Hermes plugin; then the realtime voice lanes |
| Lemonade | a terminal-emulator dashboard Joe runs Hermes agents in ("+ Agent", agent tabs, a message box) — targeted by its window/UIA tree like any other app |
| Hermes link | plugin runs a local HTTP bridge on 127.0.0.1 that airglide calls; airglide also reads Hermes state files (sessions, holographic DB) directly |
| realtime voice | both, switchable in Voice settings: Gemini Live (key from OilSlick) and the local LFM3 speech-to-speech |
| review policy | words you speak/type run at once unless they can lose work or send/delete; shutdown, empty bin, terminal keys still ask |

## Is it doable?

Yes. Nothing here needs a new driver or admin rights except the flagged rows. The hard parts are
(a) browser element targeting — solved by walking the front browser's UI Automation tree (Chrome,
Edge and Opera expose page links/buttons by name, which is the same machinery NamedClick already uses),
and (b) the Hermes bridge — an HTTP server in the plugin plus reading `holographic`'s SQLite DB and the
session files read-only. Gemini Live reuses the hermes-talk OAuth/API-key plumbing; the stored Gemini
key was dead when the lane was last checked, so a fresh key may be needed.

## Control surfaces on Windows, scored

Score = how much of the desktop it can reach (power) / how safe it is to drive automatically (safety) /
how hard to wire reliably (difficulty, low = easy). All are already reachable from the .NET 8 WPF app
with no new admin rights unless noted.

| # | surface | power | safety | diff | notes |
|---|---|---|---|---|---|
| 1 | Win32 window API (user32: EnumWindows, ShowWindow, SetWindowPos, MonitorFromWindow, SetForegroundWindow) | 10 | 8 | 2 | snap, move, topmost, fullscreen, list, close |
| 2 | UI Automation tree (NativeControl already reads 48 controls) | 10 | 7 | 6 | click/type/read any named element in any app, including browser page links |
| 3 | SendInput / keybd_event (Shortcut table, 43 chords) | 9 | 7 | 3 | every listed chord, media keys, win-key chords we choose to allow |
| 4 | Clipboard (WinForms, CF_HTML / CF_TEXT) | 8 | 9 | 1 | read, write, transforms, paste plain |
| 5 | CoreAudio via NAudio (endpoint volume, mute, per-app sessions) | 8 | 9 | 3 | set volume, mute, per-app volume, list devices |
| 6 | System Media Transport Controls (WinRT SMTC) | 6 | 9 | 6 | play/pause/next/prev, "what's playing" |
| 7 | File system (System.IO) | 9 | 7 | 1 | find, size, zip/unzip, create, move to recycle |
| 8 | Shell COM (Shell.Application, SHEmptyRecycleBin, CopyHere) | 8 | 7 | 3 | desktop toggle, zip, recycle bin, folder open |
| 9 | Screen capture (GDI CopyFromScreen / PrintWindow) + OCR (WinRT) | 8 | 8 | 6 | screenshots, read text on screen without a model |
| 10 | Display control (dxva2 DDC/CI brightness, ChangeDisplaySettings resolution, HDR) | 7 | 8 | 5 | brightness, resolution, primary display |
| 11 | DWM / window styling (topmost, opacity, cloaking) | 7 | 8 | 4 | always-on-top, fade a window |
| 12 | Power & session (LockWorkStation, SetSuspendState, shutdown.exe, powercfg) | 6 | 5 | 2 | lock, sleep, shutdown, screen timeout |
| 13 | WMI / CIM (Win32_Process, Win32_Battery, Win32_LogicalDisk, Win32_OperatingSystem, Win32_NetworkAdapter) | 8 | 8 | 4 | facts that need no extra code path |
| 14 | Performance counters (CPU load, per-process CPU) | 6 | 9 | 4 | "what's hammering the CPU" |
| 15 | Process control (Process API, taskkill) | 9 | 4 | 3 | restart any app, kill, launch with args — flagged |
| 16 | Networking (NetworkInterface, Dns, TcpClient connect, netsh wlan, ping) | 6 | 9 | 3 | IP, Wi-Fi name, is a port open, is a host up |
| 17 | PowerShell / cmd as a tool (anything Windows can do) | 10 | 2 | 2 | red flag in the review line; only explicit approved commands |
| 18 | Registry HKCU (app preferences, wallpaper, night light) | 6 | 5 | 4 | user-scope only |
| 19 | Task Scheduler (schtasks) | 7 | 4 | 4 | "every morning at 9 ..." — flagged |
| 20 | Notifications (NotifyIcon balloon) | 4 | 10 | 1 | timer/alarm/reminder delivery |
| 21 | Virtual desktops (IVirtualDesktopManager COM, Win+Ctrl chords) | 7 | 8 | 7 | new desktop, switch, move window |
| 22 | Browser session control (tabs via Ctrl+1..9, address bar, history/downloads/search) | 8 | 8 | 2 | per-window: another browser is "open a new tab in Opera" |
| 23 | Screen reader surfaces (UIA Text/Value patterns) | 7 | 9 | 5 | read a window's text, "read the page aloud" |
| 24 | Speech in (Whisper / Windows recogniser), speech out (ElevenLabs / Kokoro) | 7 | 9 | 3 | already there |

Not reachable without elevation or third-party drivers: clipboard history (Win+V — opens, can't read
the list), Wi-Fi toggle on most Windows 11 builds (WinRT Radio only), Bluetooth toggling, "night light"
via API, per-monitor HDR toggles beyond registry, kernel-level window management.

## Action inventory, ~230, grouped (each = one parser rule + one runner branch + tests)

### A. Browser & web (30)
A1 open a site by name (youtube, reddit, github ...) · A2 open any domain · A3 open a site in a named
browser ("open youtube in Opera") · A4 open a new tab in a named browser ("open a new tab in Opera",
"new tab in Opera GX") · A5 close a browser tab in a named browser · A6 new window in a browser ·
A7 incognito/private window · A8 search the web for X · A9 search YouTube for X · A10 Google Maps for X ·
A11 open the first video · A12 open the second result · A13 open the video about X (match by title) ·
A14 click the first link · A15 click the link called X · A16 go back a page in Opera · A17 reload the
page · A18 bookmark this page · A19 open browsing history · A20 open downloads page · A21 zoom in/out/
reset · A22 scroll to the bottom of the page · A23 read the page aloud · A24 copy the page URL ·
A25 switch to tab N · A26 next/previous tab · A27 reopen the closed tab · A28 mute this tab ·
A29 open a link in a new tab · A30 close all tabs in a browser (review).

### B. Windows & layout (24)
B1 snap left/right · B2 maximize/restore/minimize · B3 show desktop · B4 task view · B5 next/previous
window · B6 move window to next/previous monitor · B7 full screen · B8 always on top / stop always on
top · B9 resize window to half width exact · B10 centre window on its screen · B11 close the front
window · B12 close all windows of an app · B13 list open windows · B14 switch to window by title word ·
B15 bring a window to front minimised (restore it) · B16 minimise all windows except this app ·
B17 new virtual desktop · B18 switch desktop left/right · B19 move window to next desktop ·
B20 rename the window title? (n/a — skip) · B21 window list filtered by browser ·
B22 focus the address bar · B23 toggle a window's opacity · B24 "put this window on the other screen
and maximise it" (composite).

### C. System: sound, display, power (26)
C1–C4 volume up/down/set/read · C5 mute/unmute · C6 per-app volume ("turn Chrome down to 20%") ·
C7 list audio devices · C8 play/pause · C9 next/previous track · C10 stop media · C11 what's playing ·
C12 brightness up/down/set · C13 brightness read · C14 screen resolution X x Y (review) ·
C15 list display info · C16 lock the PC · C17 sleep · C18 hibernate · C19 shut down (review) ·
C20 restart (review) · C21 cancel shutdown · C22 turn the screen off / wake? (skip wake) · C23 sleep
timer ("sleep in 30 minutes") · C24 keep PC awake for an hour (powercfg requests, no admin) ·
C25 Wi-Fi status / name · C26 network on/off? (flagged: only via netsh, may need admin).

### D. Clipboard & text (22)
D1 read clipboard · D2 read clipboard aloud · D3 clipboard → note · D4 copy last reply ·
D5 word/character/sentence/paragraph count · D6 upper/lower/title/sentence case · D7 sort lines ·
D8 dedupe lines · D9 reverse lines · D10 trim/blank-line remove · D11 find & replace in clipboard ·
D12 strip markdown · D13 to/from JSON pretty print? (skip) · D14 slugify · D15 extract links/emails/
numbers from clipboard · D16 join lines · D17 wrap at N chars · D18 paste as plain text ·
D19 clipboard history → not readable (opens Win+V) · D20 type the date/time into the field ·
D21 type the clipboard into the focused field · D22 OCR: copy text from a screenshot (review).

### E. Files & folders (24)
E1 open downloads/desktop/documents/pictures/music/videos · E2 open the Airglide folder ·
E3 find a file by name · E4 find files modified today · E5 file size / folder size · E6 create folder ·
E7 rename a file (review) · E8 move to recycle bin (review) · E9 zip/unzip · E10 empty recycle bin ·
E11 open recycle bin · E12 show hidden extensions? (skip) · E13 sort a folder by date/size (skip) ·
E14 newest download · E15 permissions? (skip) · E16 total size of a folder tree · E17 count files ·
E18 newest file of a kind (exists) · E19 copy a path · E20 open a path from clipboard ·
E21 disk free space · E22 search inside file contents (rg-style, small dirs) ·
E23 line count of a file · E24 show file properties.

### F. Apps & processes (20)
F1 open a known app · F2 close an app · F3 restart an app ("restart chrome", "restart Opera GX") ·
F4 list running apps · F5 what's using the most memory · F6 what's using the most CPU ·
F7 is X running · F8 kill a process (review) · F9 open an app's folder · F10 pin? (skip) ·
F11 which window has focus · F12 switch to app · F13 launch an app minimised? (skip) ·
F14 start an app with a file · F15 system uptime · F16 boot time · F17 username · F18 hostname ·
F19 list installed apps? (slow registry read — optional) · F20 count of processes.

### G. Time & timers (14)
G1 time · G2 date · G3 what day is <date> · G4 date in N days/weeks/months ·
G5 time in another city · G6 all your timers/reminders · G7 timer N minutes · G8 alarm at HH:MM ·
G9 stopwatch start/stop/read · G10 remind me in N minutes to X · G11 cancel timers ·
G12 human date parsing (next Friday, tomorrow) · G13 hours until a date · G14 week number? (skip).

### H. Maths & conversions (16)
H1 % of · H2 tip · H3 discount · H4 % change · H5 unit conversion (length/mass/volume/speed/time/data/
temperature) · H6 hex↔rgb · H7 random number · H8 dice dN · H9 coin flip · H10 round N places ·
H11 average/median/sum of a list from the clipboard · H12 VAT/GST add · H13 split a bill N ways ·
H14 compound growth? (skip) · H15 convert 12h↔24h time · H16 fraction↔decimal.

### I. Notes, todo, memory (14)
I1 add to note · I2 append line to today's note · I3 read notes aloud · I4 clipboard → note ·
I5 search notes for a word · I6 open the notes file · I7 todo add · I8 todo list · I9 todo done ·
I10 todo clear · I11 cross off everything done · I12 remind me to X (timer) ·
I13 remember that X (→ holographic memory) · I14 remember to X (→ holographic memory).

### J. Hermes bridge & memory (24) — needs the plugin
J1 show me the session · J2 show me what you just did · J3 read my recent sessions ·
J4 search holographic memory for X · J5 show fact #N · J6 make a chart from memory facts ·
J7 diagram the agents? · J8 show all Hermes agents · J9 open the office (pixel office) ·
J10 what's running in Hermes right now · J11 list cron jobs · J12 next scheduled job ·
J13 show the last tool call · J14 replay the last session summary · J15 show token/cost use ·
J16 list installed skills · J17 search skills · J18 list MCP tools · J19 run a Hermes prompt (review) ·
J20 pin a fact · J21 forget a fact (review) · J22 rate a fact helpful/unhelpful ·
J23 what's on my kanban board · J24 show me the board (kanban.json).

### K. Media & vision without a model (10)
K1 screenshot · K2 screenshot of the front window · K3 copy a screenshot to the clipboard ·
K4 last screenshot · K5 read the page aloud · K6 read the selected text aloud ·
K7 OCR the current screen into the clipboard · K8 zoom the screen (magnifier) ·
K9 record the screen for N seconds (ffmpeg, if installed) · K10 stop recording.

### L. Voice & speaking (16)
L1 stop reading · L2 silent mode ("do it without talking", "be quiet") · L3 read the selection ·
L4 read the clipboard · L5 faster/slower voice · L6 voice volume? (n/a) · L7 switch voice provider
to Kokoro/ElevenLabs (review) · L8 pick the Kokoro voice by name · L9 preview voice ·
L10 start listening · L11 stop listening · L12 "what did you hear" · L13 repeat that ·
L14 say that again slower · L15 switch the realtime lane · L16 "who am I talking to" (provider).

### M. Strings, chains and macros (12)
M1 "X and then Y" · M2 "X, then Y" · M3 "after that Y" · M4 "X and Y" (both, in order) ·
M5 "do N times" · M6 "every minute for 5 minutes" · M7 "if X then Y"? (no) ·
M8 remember the last chain as a macro · M9 name a macro · M10 run a named macro ·
M11 list macros · M12 delete a macro (review).

### N. Lemonade dashboard (10)
N1 focus the Lemonade window · N2 type a message to the first agent · N3 second/third/Nth agent ·
N4 add a new agent ("+ Agent", same kind as the open one) · N5 list the agent tabs ·
N6 read the first agent's last output · N7 stop the first agent? · N8 clear the input ·
N9 new tab of the same kind · N10 show Lemonade.

Total: 230.

## Batches of 20

1. A1–A20 · 2. A21–A30 + B1–B10 · 3. B11–B24 + C1–C6 · 4. C7–C26 · 5. D1–D20 · 6. D21–D22 + E1–E18 ·
7. E19–E24 + F1–F14 · 8. F15–F20 + G1–G14 · 9. H1–H16 + I1–I4 · 10. I5–I14 + J1–J10 ·
11. J11–J24 + K1–K6 · 12. K7–K10 + L1–L16 + M1–M4 · 13. M5–M12 + N1–N10.

Each batch: parser rules + tests (xunit), runner branch (Windows), build, batch test run, commit.

## Hermes plugin (`DrGekoz/airglide-hermes`, new plugin dir, junctioned into Hermes plugins)

HTTP bridge on 127.0.0.1 (port 8132) started with the gateway:
- GET /health, /agents, /sessions?limit=N, /session/<id>, /memory/search?q=, /memory/fact/<id>,
  /board (kanban.json), /office (pixel office state), /cron, /skills
- POST /prompt {text} → queues a Hermes prompt (reviewed in airglide), /memory/fact, /memory/feedback
- Airglide side: `Hermes` client in C#, shown in Settings as "Hermes bridge: connected / not found".
- Airglide also reads the holographic SQLite DB read-only (System.Data.SQLite or Microsoft.Data.Sqlite)
  when the bridge is absent, and the Hermes config for the live session list.

## Realtime voice lane

- Provider `gemini-live` (WebSocket, API key from OilSlick's hermes-talk env or the Hermes env file)
  and provider `local-lfm` (the LFM3-Omni-2B bench server at 127.0.0.1:8790), both behind one
  `RealtimeVoice` interface with: send text turn, receive audio + transcript, barge-in stop.
- System prompt for both lanes lists the model-less actions and states: after a model-less action runs,
  its one-line result is injected as a user-role "tool result" message and the model replies with the
  single word "done" (no speech needed) unless the result asks a question.
- Every model-less action returns a `stdout` line (the message the runner already returns). That line
  is what feeds the realtime model.

## Verification

- xunit per parser rule and pure function; a table-driven test per batch of 20 covering at least
  three phrasings each.
- Windows runner branches that touch real windows are covered by the app's DEBUG `[Check]` suite where
  they can be made deterministic (window list, clipboard, notes/todo files, timers) and otherwise by
  manual check with named evidence in the report.
- Build clean, full xunit suite green, README action reference regenerated from the parser tables.

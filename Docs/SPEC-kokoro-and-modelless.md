# SPEC — Local Kokoro voice provider + expanded model-less actions (Windows port)

Repo: DrGekoz/airglide (fork of castor639/airglide, MIT). Work targets the Windows C# port in `Windows/`.
Flow: ultrapowers Grill -> Spec -> Tickets -> Implement -> Review, with general-debug-method for each defect.

## 1. Problem

Airglide's only neural voice is ElevenLabs (network, key, credits). The Windows fallback is the robotic
System.Speech voice. Voice settings expose one provider (ElevenLabs). Separately, the model-less ("no model")
command surface is small: 34 listed shortcuts, arithmetic, a few chart/note/clock/diagram parsers, named
click and app open. Everything else needs an LLM.

## 2. Solution

### 2.1 Kokoro local voice provider
- Provider: **Kokoro via sherpa-onnx, in-process** (`org.k2fsa.sherpa.onnx` 2.0.4 NuGet), model
  `kokoro-en-v0_19` (82M ONNX, 24 kHz, 11 voices) downloaded into `Windows/runtime/kokoro-en-v0_19`
  by `Get-Media.ps1 -Kokoro` (SHA-256 verified, like Whisper).
- Default voice: **bm_lewis** (British male, sid 10). Other male voices selectable: bm_george (9),
  am_michael (6), am_adam (5). Female voices (af_*, bf_*) also selectable so nothing is hidden.
- Settings: `SpeechSettings.Provider` = `elevenlabs` (default, today's behaviour) | `kokoro`.
  Kokoro adds `KokoroVoice` (name), `KokoroSpeed` (0.6–1.6, default 1.0). No API key, no network.
- `KokoroVoice : SpeechSynthesizing` returns a 16-bit mono PCM WAV (24 kHz) that the existing
  `SystemAudioPlayer` already decodes. `SpeechOutput` routes by provider: ElevenLabs path unchanged;
  Kokoro needs no key so `HasValidVoiceID` / `StoredKey` / `ToggleOutput` must be provider-aware.
- Settings UI (Models and voice -> Voice): provider choice, voice list, speed, preview/validate.
- Kokoro synthesis must be cancellable and must not block the UI thread.
- If the model folder is missing, say exactly what to download (Get-Media.ps1 -Kokoro) — never silently
  fall back to ElevenLabs.

### 2.2 Model-less actions
All run with **no model call** when the profile is offline/Windows-tools or (for model profiles) when
desktop actions are on — same routing as today's `Tools.Direct`/`Shortcut.Parse`. New actions are parsed
in platform-neutral `Core/LocalActions.cs` (unit-testable) and executed through a Windows handler behind
the existing `Tools.Perform`/`Step` pipeline so review policy still applies where the action can change
or lose something.

Groups (each action listed with the phrases it accepts):

**A. Apps & windows** — snap window left/right, maximize, restore, show desktop, task view, next/previous
window, move window to next monitor, full screen (F11), close all windows of a named app, list open windows.

**B. System & media** — volume up/down, set volume N%, mute/unmute, read volume, play/pause, next track,
previous track, stop media, brightness up/down/set, lock screen, sleep, shut down, restart, cancel shutdown,
wi-fi status, take a screenshot (file in Airglide folder), battery level, local IP, disk free space,
memory in use, uptime.

**C. Time, timers, reminders** — time, date, what day is <date>, date in N days/weeks, time in <city>,
countdown timer N minutes/seconds (toast + chime + says "time's up"), alarm at HH:MM, stopwatch start/stop/read,
remind me in N minutes to <text>, cancel timers/reminders.

**D. Maths & conversions** — N% of X, tip on X at N%, N% off X, percentage change, unit conversion
(km<->mi, m<->ft, cm<->in, kg<->lb, g<->oz, L<->gal, C<->F, km/h<->mph, hours<->minutes, bytes<->KB/MB/GB),
hex<->rgb, random number between A and B, roll a dice (dN), flip a coin, round to N decimals.

**E. Notes & lists** — append to my note, read my notes aloud, add to my todo list, show my todo list,
mark todo done, clear my todo list, save clipboard to a note.

**F. Files & clipboard** — what's on my clipboard (reply), read my clipboard aloud, copy last reply,
open downloads/desktop/documents/pictures folder, find a file by name, folder size, create folder,
zip a folder, unzip a file, empty the recycle bin (reviewed), open the recycle bin.

**G. Web** — open <site> (bare-domain aware), search the web for <words>, search YouTube for <words>,
directions to <place>, open incognito window, bookmark this page, open history, open downloads page,
zoom reset, paste as plain text.

**H. Speech** — read selection aloud (uses the active voice provider), stop reading, faster, slower.

**I. Text utilities on clipboard/last reply** — word count, character count, uppercase, lowercase,
title case, sort lines, remove duplicate lines, reverse lines.

**J. Shortcut table additions** — Ctrl+Shift+V paste plain, Ctrl+H history, Ctrl+J downloads, Ctrl+D
bookmark, Ctrl+0 zoom reset, Ctrl+G go to line, Ctrl+Shift+S save as, F11 full screen, Ctrl+/ comment.

**K. System info** — username/hostname, what's running (top processes by memory), when did the PC start.

Each new kind gets a `ReviewLine.kinds` row with the correct ActionEffect so harmless local actions never
prompt and content-changing ones do.

## 3. Decisions
- Kokoro in-process (no HTTP server) — Joe, grill.
- Default male voice bm_lewis — Joe, grill.
- All groups + extras — Joe, grill, plus out-of-band "even more".
- SDK: box has .NET 8.0.423; global.json wants 8.0.428 -> installed 8.0.428 to C:\Users\josep\dotnet8
  (user-local, no admin). Build with that dotnet.exe; global.json unchanged.
- Model weights are NOT committed (gitignored runtime/).

## 4. Verification
- `dotnet build Airglide.csproj` clean.
- xunit tests in `Windows/Tests` for every parser and pure function; `dotnet test`.
- A Windows DEBUG `[Check]` that synthesises a sentence with the real Kokoro model, prints duration and
  bytes, and a test that routes a SpeechOutput reply through Kokoro with a recorder player.
- Real run of the app for a screenshot check of the Voice page.

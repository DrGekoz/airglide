# HANDOFF — airglide fork (20 Dec 2026, paused mid wave 1 integration)

Repo: `F:\aaaaaVIBECODING\airglide` (fork `DrGekoz/airglide`, branch `main`).
Build on this box: `cd F:/aaaaaVIBECODING/airglide/Windows && /c/Users/josep/dotnet8/dotnet.exe build Airglide.csproj`
(SDK 8.0.428 lives at `C:\Users\josep\dotnet8`; the box's 8.0.423 does not satisfy `global.json`).
Tests: `/c/Users/josep/dotnet8/dotnet.exe test Tests/Airglide.Tests.csproj`

## Pushed

| commit | what |
|---|---|
| 6433305 | Kokoro local voice provider (sherpa-onnx 1.13.8, `kokoro-en-v0_19` fp32 in `Windows/runtime`, default voice `bm_lewis`, Voice settings UI, `Get-Media.ps1 -Kokoro`) + first model-less grammar (window/system/power/media/timers/clock/maths/notes/clipboard/files/web/info, 9 new shortcuts, "do it without talking" silent mode). 1013 tests green at that commit. |
| 7c76d69 | Area registry: each area of actions owns 3 files (`Core/LocalActions.<Area>.cs`, `Windows/LocalActionsRunner.<Area>.cs`, `Tests/<Area>ActionsTests.cs`) and registers its kind, parser, runner and review row from a `[ModuleInitializer]`. `Docs/SPEC-2-actions-hermes-realtime.md` (230-action inventory in 13 batches of 20, 24 scored control surfaces, Hermes plugin + realtime voice designs) and `Docs/AREA-CONTRACT.md` (the spec subagents write against). |

## In the working tree, not yet committed (wave 1, being integrated)

Four subagents (fast route) wrote these new files for the first 4 areas:

- Browser: `Core/LocalActions.Browser.cs`, `LocalActionsRunner.Browser.cs`, `Tests/BrowserActionsTests.cs`
  (kinds `browser`, `browserclose`; verbs open-site, new-tab, close-tab, new-window, private, search,
  youtube-search, open-first-video, open-nth-video, open-video-about, click-named, click-first-link,
  switch-tab, close-all-tabs, read-aloud, copy-url, scroll-bottom)
- Window layout: `Core/LocalActions.WinLayout.cs`, `LocalActionsRunner.WinLayout.cs`, `Tests/WinLayoutActionsTests.cs`
  (kinds `winlayout`, `winlayoutclose`; 20 verbs: topmost, quarter/centre, monitor by number,
  focus/bring-back window by title, list app windows, virtual desktops, opacity, window size, list screens, …)
- Apps: `Core/LocalActions.Apps.cs`, `LocalActionsRunner.Apps.cs`, `Tests/AppsActionsTests.cs`
  (kinds `apps`, `appsedit`, `appskill`; restart-app, quit-app, force-quit, is-running, list-running,
  top-cpu, focused-app, app-version, app-path, app-uptime, app-responding, open-app-folder,
  app-window-count, start-app)
- Sound/display/power extras: `Core/LocalActions.SndDisp.cs`, `LocalActionsRunner.SndDisp.cs`,
  `Tests/SndDispActionsTests.cs` (kinds `snddisp`, `displayset`; per-app volume/mute, audio devices,
  resolution get/set, display list, hibernate, screen off, sleep timer, keep-awake)

Integration edits I made on top (also uncommitted):

1. `LocalActionsRunner.SndDisp.cs`: added `using NAudio.CoreAudioApi.Interfaces;` (`AudioSessionState`
   lives there) and `(int)session.GetProcessID`.
2. `Core/LocalActions.cs`: `O` is now `const` (a `static readonly` regex-option field was still 0 when
   area files initialised their regexes -> everything was case-sensitive); `namesBrowser` guard makes
   legacy `Web()` yield when the words name a browser ("search for best pizza in Opera",
   "google weather in chrome"); area steps are ignored when `Shortcut.Parse(cleaned)` claims the same
   words (a shortcut phrase stays a shortcut).
3. `Tests/BrowserActionsTests.cs`: the `browserclose` review reason expectation is `"it can lose work"`
   (the framework's reason for CanLoseWork, not the row's own reason string).

## Where it stands

Full xunit suite: **1612 passed, 4 failed of 1616.**

The 4 failures to fix first:

1. `BrowserActionsTests.ClosingOneTabCanLoseWork("close the tab")` and `("close this tab")` — these exact
   words are shortcut phrases (Ctrl+W), so `LocalActions.Parse` now returns null on purpose. Change those
   two test rows: keep named-browser forms ("close the tab in Opera"), and assert the plain form resolves
   to the shortcut instead of to `browser`.
2. `BrowserActionsTests.ScrollingToTheEndOfThePage("scroll to the bottom")` — returns null since the
   shortcut-precedence change. Check whether `Shortcut.Parse("scroll to the bottom")` claims it (the
   "bottom" phrase) — if so the area should drop that phrasing, or the precedence check should only
   apply when the shortcut's words are an exact phrase match (they are), so likely just fix the test row.
3. `DesktopActionsTests.TheWindowsToolsPlannerClicksOpensAndTypesBehindReview` — expected the review
   line `["Click “Save” in Notepad"]` and recorded nothing. Not yet diagnosed (it passed before the areas
   were added). Likely one of the new area grammars claims the test's words ("click the button Save" /
   "type hello into it" / "open Notepad"). Run:
   `/c/Users/josep/dotnet8/dotnet.exe test Tests/Airglide.Tests.csproj --filter "FullyQualifiedName~TheWindowsToolsPlannerClicksOpensAndTypesBehindReview" -v n`
   and check which parser claims them; the area regexes should return null for those sentences.

Then: commit + push the wave 1 areas (include the handoff + Docs), and only then move on.

## Next steps after wave 1 is green

1. Wave 2 of subagents, same contract (`Docs/AREA-CONTRACT.md`), disjoint files per area:
   clipboard/text extras (SPEC-2 §D), files extras (§E), notes/todo extras + OCR (§D22, §K),
   Lemonade dashboard commands (§N — window targeted by title + UI Automation, "+ Agent" button,
   first/second/third agent tabs, type a message), media/vision extras (§K), maths/clock extras (§H, §G).
   Only ONE `delegate_task` unit at a time (a notification kills other in-flight units).
2. Hermes plugin `DrGekoz/airglide-hermes`: HTTP bridge on 127.0.0.1:8132 (/agents, /sessions,
   /memory/search, /board, /office, /cron, /skills), airglide reads the holographic SQLite DB and
   session files directly as fallback; commands: "show me the session", "show all hermes agents",
   "open the office", "remember that X" (stores a fact), "search holographic memory for X".
3. Realtime voice lanes: Gemini Live (key from OilSlick) + local LFM3-Omni-2B (127.0.0.1:8790),
   both behind one `RealtimeVoice` interface; the system prompt lists the model-less actions and after
   one runs its one-line result is injected and the model replies "done".
4. Chains/macros (§M): "X and then Y", named macros.
5. README: regenerate the exhaustive action reference from the parser tables + use cases; CHANGELOG;
   release tag.

## Decisions already taken (from the grill)

- order: finish local actions, then batches of 20, then Hermes plugin, then realtime voice
- Lemonade = the terminal dashboard Joe runs Hermes agents in; target its window/UIA tree
- Hermes link: plugin HTTP bridge on 127.0.0.1 + direct read of Hermes state files
- realtime voice: Gemini Live key from OilSlick may be dead — ask Joe for a fresh key if it 401s
- review policy: person-spoken actions run at once unless they can lose work/send/delete; shutdown,
  empty bin, terminal keys still ask

## Subagent notes worth keeping

- Subagents write code only; the orchestrator builds, fixes compile errors and runs tests.
- Each area must use `const RegexOptions` or the shared `O` (now const) — never a `static readonly`
  options field.
- Register every kind with `ReviewLine.RegisterKind(kind, ActionEffect.X, reason)` or it asks every time.
- `CanLoseWork` always asks with the framework's own reason "it can lose work".

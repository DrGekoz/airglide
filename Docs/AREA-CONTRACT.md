# Adding an area of model-less actions to airglide (read before writing code)

Repo: `F:/aaaaaVIBECODING/airglide/Windows` — C# .NET 8, WPF, x64 Windows.
You **write code only**. You do not build or run tests (the orchestrator builds, runs the suite and
fixes compile errors). You do not edit any existing file.

Create exactly these three new files, `<Area>` = your area name in PascalCase:

    Core/LocalActions.<Area>.cs            parse words into a Step (platform-neutral, unit-testable)
    Windows/LocalActionsRunner.<Area>.cs   carry the Step out on Windows
    Tests/<Area>ActionsTests.cs            xunit tests for the parser (and pure helpers)

## 1. Parser — Core/LocalActions.<Area>.cs

```csharp
using System.Globalization;

namespace Airglide;

static partial class LocalActions
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void RegisterBrowserArea() => RegisterArea("browser", "Browsing", ParseBrowser);

    static Step? ParseBrowser(string text)
    {
        // `text` is already: polite prefix ("please", "can you") stripped, trimmed, trailing . ! ? removed,
        // spoken numbers turned into digits ("five minutes" -> "5 minutes"), original case kept.
        // Your regexes must be built with the shared `O` (CultureInvariant | IgnoreCase).
        if (new-tab-in-browser.Match(text) is { Success: true } m)
            return Act("browser", "new-tab", m.Groups["app"].Value);
        return null;   // always null for words that are not yours — never throw
    }

    static readonly Regex new-tab-in-browser = new(
        @"^(?:open )?(?:a )?new tab in (?<app>.+)$", O);
}
```

Helpers already in `static partial class LocalActions` (same class, so directly callable):
`Act(kind, verb, title, params double[] values)`, `Answer(text)` (returns a plain reply step:
`new Step("answer", Text: text)`), `Format(double)`, `Num(string)`, `Seconds(amount, unit)`,
`Transform(verb, text)`, `SiteAddress(site)`, `Clean(words)`, and the regex option `O`.
`ChartText.Numerals(text)` converts spoken numbers; it has already been applied to `text`.

`Step` fields you set: `Action` = your kind, `Text` = short lowercase verb (e.g. "new-tab"),
`Title` = the argument (app name, query, title), `Values` = numbers. Leave `Message` empty.

Register **several kinds** when actions differ in risk, e.g. `"browser"` (Harmless) and
`"browserclose"` (CanLoseWork for closing tabs/windows). Each kind needs its own `RegisterArea`
call and its own review row.

## 2. Review row — Core/ReviewLine.cs

```csharp
ReviewLine.RegisterKind("browser", ActionEffect.Harmless);
ReviewLine.RegisterKind("browserclose", ActionEffect.CanLoseWork, "it closes a tab or window");
```
`ActionEffect` values: `None` (reply only), `OwnFiles` (Airglide's own files/windows), `Harmless`,
`ChangesContent`, `CanLoseWork`, `Deletes`, `Risky` (asks every time), `Private` (asks every time),
`ReadsSelection` (runs when the person asked). A kind with **no** row asks every time — always register.
Call `RegisterKind` from a module initializer (either file) or the top of the parser.

## 3. Runner — Windows/LocalActionsRunner.<Area>.cs

```csharp
namespace Airglide;

static partial class LocalActionsRunner
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void RegisterBrowserRunner()
    {
        RegisterArea("browser", RunBrowser);
        RegisterArea("browserclose", RunBrowser);
        ReviewLine.RegisterKind("browser", ActionEffect.Harmless);
        ReviewLine.RegisterKind("browserclose", ActionEffect.CanLoseWork, "it closes a tab or window");
    }

    static async Task<string> RunBrowser(Step step, Desktop? desktop, CancellationToken token)
    {
        switch (step.Text)
        {
            case "new-tab": ...
            default: throw new UserIssue("Unknown browser command.");
        }
    }
}
```

The runner returns **one short sentence** — that sentence is the reply and the "stdout" fed to a
realtime voice model later. Throw `new UserIssue("…")` for a failure the person should read.
`desktop` may be null; use it only when you need `desktop.Screen` (the display rect).

What is already available in the project (do not add packages):

* Win32 via P/Invoke (`user32`, `kernel32`, `shell32`, `dxva2` — examples in `LocalActionsRunner.cs`).
* `System.Windows.Forms` (Clipboard needs an STA thread — see `ClipboardTextNow()` in
  `LocalActionsRunner.cs`; `Screen.AllScreens`; `NotifyIcon`), `System.Drawing` (Bitmap, Graphics).
* `NAudio` (CoreAudioApi: `MMDeviceEnumerator`, `AudioEndpointVolume`, `AudioSessionManager`).
* UI Automation: `System.Windows.Automation` (`AutomationElement`, `InvokePattern`, `TreeScope`,
  `ControlType`, `ValuePattern`). `NativeControls.cs` shows how the app already reads another
  window's accessibility tree — `NativeControl.Scan(int pid, CGRect display, string? label, nint window, CancellationToken)`
  returns `List<NativeControl>` with `Name`, `Role`, `Frame`, `Element`.
  `NativeControl.Front()` gives the foreground `(Window, Pid)`.
  Clicking a found element: `(InvokePattern)element.GetCurrentPattern(InvokePattern.Pattern)` then `Invoke()`,
  or fall back to a real click through `desktop?.Perform(new Step("click", X: nx, Y: ny), pid, token)`
  where nx/ny are frame-centre fractions of the display (`Desktop.Perform(Step, int pid, CancellationToken)`
  in `Core/Desktop.cs`).
* Helpers in the same partial class: `Foreground()`, `TitleOf(hwnd)`, `Chord(byte... keys)`, `Open(path)`,
  `Bytes(double)`, `KnownFolder(name)`, `ClipboardTextNow()`, `SetClipboardText(text)`.
* Environment: `Environment.GetFolderPath`, `Environment.UserName`, `Process.GetProcesses()`.

## 4. Tests — Tests/<Area>ActionsTests.cs

```csharp
namespace Airglide;

public class BrowserActionsTests
{
    [Theory]
    [InlineData("open a new tab in Opera", "new-tab", "Opera")]
    [InlineData("new tab in Opera GX", "new-tab", "Opera GX")]
    [InlineData("Opera, new tab", "new-tab", "Opera")]
    public void NewTabInANamedBrowser(string said, string verb, string app)
    {
        var step = LocalActions.Parse(said);
        Assert.NotNull(step);
        Assert.Equal("browser", step!.Action);
        Assert.Equal(verb, step.Text);
        Assert.Equal(app, step.Title);
    }

    [Theory]
    [InlineData("tell me a joke")]
    [InlineData("what is the weather")]
    public void OtherWordsAreNotMine(string said) => Assert.Null(LocalActions.Parse(said));
}
```

The Tests project compiles **Core/**\*.cs only** — tests may only call things that exist in `Core/`
(`LocalActions`, `ReviewLine`, `ChartText`, …). Never reference your runner from a test.
Cover **at least three phrasings per action** plus negative sentences that must return null.
At least 60 assertions per area.

## 5. Rules

* No edits to existing files. No new NuGet packages. Keep to your three files.
* Module initializer method names must be unique per file: `Register<Area>Area`, `Register<Area>Runner`.
* Phrases the person actually says; keep the regexes anchored (`^...$`) and forgiving of
  "please…", "can you…", "the", "my", "this".
* When unsure whether words are yours: return null — a model (or another area) will take them.
* Final message: the kind name(s), file paths written, the verb list, and anything you could not finish.

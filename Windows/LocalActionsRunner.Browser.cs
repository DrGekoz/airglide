using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using Microsoft.Win32;
using Drawing = System.Drawing;
using Element = System.Windows.Automation.AutomationElement;

namespace Airglide;

/// Carries out the browser commands LocalActions reads: tabs and windows in a named browser, a site
/// or search opened there, the first or nth video or result and a named link on the front browser's
/// page, reading the page aloud and copying its address. Every Win32, UI Automation and P/Invoke
/// name here is Browser-prefixed so another area's runner file can keep to its own names.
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

    const string NeedsBrowser = "That needs a browser window in front.";
    const byte BKeyCtrl = 0x11, BKeyReturn = 0x0D, BKeyEscape = 0x1B, BKeyEnd = 0x23;
    const byte BKeyC = 0x43, BKeyL = 0x4C, BKeyN = 0x4E, BKeyT = 0x54, BKeyW = 0x57;
    const uint BInputKeyboard = 1, BKeyUp = 0x0002, BUnicode = 0x0004;

    static async Task<string> RunBrowser(Step step, Desktop? desktop, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        switch (step.Text)
        {
            case "open-site":
                return await BrowserOpen(step.Labels?.FirstOrDefault() ?? "", step.Title ?? "", step.Title ?? "", token);
            case "search":
            {
                string query = step.Title ?? "";
                string url = "https://www.google.com/search?q=" + Uri.EscapeDataString(query);
                return await BrowserOpen(step.Labels?.FirstOrDefault() ?? "", url, $"a web search for “{query}”", token);
            }
            case "youtube-search":
            {
                string query = step.Title ?? "";
                string url = "https://www.youtube.com/results?search_query=" + Uri.EscapeDataString(query);
                return await BrowserOpen(step.Labels?.FirstOrDefault() ?? "", url, $"a YouTube search for “{query}”", token);
            }
            case "new-tab":
                return await BrowserNewTab(step, token);
            case "close-tab":
                return await BrowserCloseTab(step, token);
            case "new-window":
                return await BrowserNewWindow(step, token);
            case "private":
                return await BrowserPrivate(step, token);
            case "open-first-video":
            case "open-nth-video":
            case "open-video-about":
                return await BrowserOpenVideo(step, desktop, token);
            case "click-first-link":
            case "click-named":
                return await BrowserClickLink(step, desktop, token);
            case "switch-tab":
                return await BrowserSwitchTab(step, token);
            case "close-all-tabs":
                return await BrowserCloseAllTabs(step, token);
            case "read-aloud":
                return await BrowserReadAloud(token);
            case "copy-url":
                return await BrowserCopyUrl(token);
            case "scroll-bottom":
                return await BrowserScrollBottom(token);
            default:
                throw new UserIssue("Unknown browser command.");
        }
    }

    // ── opening a site, a search or a tab ──────────────────────────────────────────────────────

    static async Task<string> BrowserOpen(string app, string url, string what, CancellationToken token)
    {
        app = BrowserKnown(app);
        if (TryFrontBrowser(out nint window, out _, out string front) && string.Equals(front, app, StringComparison.OrdinalIgnoreCase))
        {
            // The browser asked for is the window in front: a new tab there, typed into the address bar.
            if (!await BrowserBringToFront(window, token)) throw new UserIssue($"I couldn’t bring {app} to the front.");
            await Task.Delay(150, token);
            Chord(BKeyCtrl, BKeyT);
            await Task.Delay(280, token);
            Chord(BKeyCtrl, BKeyL);
            await Task.Delay(180, token);
            BrowserType(url);
            await Task.Delay(140, token);
            Chord(BKeyReturn);
            await Task.Delay(140, token);
            return $"Opened {what} in a new tab in {app}";
        }
        BrowserLaunch(app, url);
        await Task.Delay(120, token);
        return $"Opened {what} in {app}";
    }

    static async Task<string> BrowserNewTab(Step step, CancellationToken token)
    {
        string app = BrowserKnown(step.Title);
        nint window = BrowserWindow(app);
        if (window == 0)
        {
            BrowserLaunch(app);
            await Task.Delay(150, token);
            return $"Opened {app}";
        }
        if (!await BrowserBringToFront(window, token)) throw new UserIssue($"I couldn’t bring {app} to the front.");
        await Task.Delay(120, token);
        Chord(BKeyCtrl, BKeyT);
        await Task.Delay(160, token);
        return $"Opened a new tab in {app}";
    }

    static async Task<string> BrowserCloseTab(Step step, CancellationToken token)
    {
        string app = step.Title?.Trim() ?? "";
        if (app.Length > 0)
        {
            app = BrowserKnown(app);
            nint window = BrowserWindow(app);
            if (window == 0) throw new UserIssue($"{app} is not open.");
            if (!await BrowserBringToFront(window, token)) throw new UserIssue($"I couldn’t bring {app} to the front.");
        }
        else
        {
            var (window, _, _) = BrowserFront();
            if (!await BrowserBringToFront(window, token)) throw new UserIssue("I couldn’t bring the browser to the front.");
        }
        await Task.Delay(120, token);
        Chord(BKeyCtrl, BKeyW);
        await Task.Delay(160, token);
        return app.Length > 0 ? $"Closed the tab in {app}" : "Closed the tab";
    }

    static async Task<string> BrowserNewWindow(Step step, CancellationToken token)
    {
        string app = BrowserKnown(step.Title);
        nint window = BrowserWindow(app);
        if (window == 0)
        {
            BrowserLaunch(app);
            await Task.Delay(150, token);
            return $"Opened a new {app} window";
        }
        if (!await BrowserBringToFront(window, token)) throw new UserIssue($"I couldn’t bring {app} to the front.");
        await Task.Delay(120, token);
        Chord(BKeyCtrl, BKeyN);
        await Task.Delay(160, token);
        return $"Opened a new {app} window";
    }

    static async Task<string> BrowserPrivate(Step step, CancellationToken token)
    {
        string app = step.Title?.Trim() ?? "";
        if (app.Length == 0) app = BrowserFront().App;
        app = BrowserKnown(app);
        BrowserLaunch(app, BrowserPrivateFlag(app));
        await Task.Delay(150, token);
        return $"Opened a private window in {app}";
    }

    static string BrowserPrivateFlag(string app) => app switch
    {
        "Edge" => "--inprivate",
        "Firefox" => "-private-window",
        "Opera" or "Opera GX" => "--private",
        _ => "--incognito"
    };

    // ── the page in front: videos and links ────────────────────────────────────────────────────

    static async Task<string> BrowserOpenVideo(Step step, Desktop? desktop, CancellationToken token)
    {
        var (window, pid, _) = BrowserFront();
        CGRect display = BrowserDisplay(desktop, window);
        double pageTop = await BrowserPageTop(window, token);
        var controls = await NativeControl.Scan(pid, display, null, window, null, token);
        var results = BrowserResults(controls, pageTop);
        if (results.Count == 0) throw new UserIssue("I couldn’t find any videos on this page.");
        NativeControl chosen;
        if (step.Text == "open-first-video")
        {
            chosen = results[0];
        }
        else if (step.Text == "open-nth-video")
        {
            int nth = (int)Math.Round(step.Values?.FirstOrDefault() ?? 1);
            if (nth < 1) nth = 1;
            if (nth > results.Count) throw new UserIssue($"There aren’t {nth} results on this page.");
            chosen = results[nth - 1];
        }
        else
        {
            string topic = step.Title ?? "";
            chosen = results.FirstOrDefault(control => BrowserMatches(control.Name, topic))
                ?? throw new UserIssue($"I couldn’t find a video about “{topic}” on this page.");
        }
        await BrowserPress(chosen, desktop, pid, display, token);
        return $"Opening “{BrowserClip(chosen.Name, 60)}”";
    }

    static async Task<string> BrowserClickLink(Step step, Desktop? desktop, CancellationToken token)
    {
        var (window, pid, _) = BrowserFront();
        CGRect display = BrowserDisplay(desktop, window);
        double pageTop = await BrowserPageTop(window, token);
        var controls = await NativeControl.Scan(pid, display, null, window, null, token);
        var page = controls.Where(control => BrowserOnPage(control, pageTop)).ToList();
        if (page.Count == 0) throw new UserIssue("I couldn’t find any links on this page.");
        if (step.Text == "click-first-link")
        {
            var links = BrowserLinks(page);
            if (links.Count == 0) throw new UserIssue("I couldn’t find a link on this page.");
            await BrowserPress(links[0], desktop, pid, display, token);
            return $"Clicked “{BrowserClip(links[0].Name, 60)}”";
        }
        string label = step.Title ?? "";
        var matches = page.Where(control => BrowserMatches(control.Name, label))
            .OrderByDescending(control => BrowserRank(control, label))
            .ThenBy(control => control.Frame.MinY).ThenBy(control => control.Frame.MinX).ToList();
        if (matches.Count == 0) throw new UserIssue($"I couldn’t find “{label}” on this page.");
        await BrowserPress(matches[0], desktop, pid, display, token);
        return $"Clicked “{BrowserClip(matches[0].Name, 60)}”";
    }

    // Controls on the page itself: pressable, inside the page below the browser's own bars, and named.
    static bool BrowserOnPage(NativeControl control, double pageTop) =>
        control.Frame.MinY >= pageTop
        && control.Role is "Hyperlink" or "Button" or "ListItem" or "DataItem" or "SplitButton"
        && control.Name.Trim().Length > 0;

    // Controls that read like a video or result title: the page's own links, top to bottom, left to right.
    static List<NativeControl> BrowserResults(List<NativeControl> controls, double pageTop)
    {
        var named = controls.Where(control => BrowserOnPage(control, pageTop) && BrowserPageName(control.Name)).ToList();
        var links = named.Where(control => control.Role == "Hyperlink").ToList();
        var pool = (links.Count > 0 ? links : named)
            .Where(control => control.Name.Trim().Length >= 6)
            .OrderBy(control => control.Frame.MinY).ThenBy(control => control.Frame.MinX).ToList();
        var unique = new List<NativeControl>();
        foreach (var control in pool)
            if (!unique.Any(seen => string.Equals(seen.Name.Trim(), control.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
                unique.Add(control);
        return unique;
    }

    // The links on the page, top to bottom, left to right, with the browser's own names left out.
    static List<NativeControl> BrowserLinks(List<NativeControl> page)
    {
        var named = page.Where(control => control.Name.Trim().Length >= 2 && BrowserPageName(control.Name)).ToList();
        var links = named.Where(control => control.Role == "Hyperlink").ToList();
        return (links.Count > 0 ? links : named)
            .OrderBy(control => control.Frame.MinY).ThenBy(control => control.Frame.MinX).ToList();
    }

    static bool BrowserPageName(string name)
    {
        string text = name.Trim();
        if (text.Length < 2 || BrowserChromeWords.Contains(text)) return false;
        return !text.StartsWith("YouTube ", StringComparison.OrdinalIgnoreCase)
            && !text.Contains("Google Chrome", StringComparison.OrdinalIgnoreCase)
            && !text.Contains("Opera GX", StringComparison.OrdinalIgnoreCase)
            && !text.StartsWith("Open a new", StringComparison.OrdinalIgnoreCase)
            && !text.StartsWith("Customize and control", StringComparison.OrdinalIgnoreCase);
    }

    static int BrowserRank(NativeControl control, string label)
    {
        string name = control.Name.Trim(), said = label.Trim();
        int rank = name.Equals(said, StringComparison.OrdinalIgnoreCase) ? 3
            : name.StartsWith(said, StringComparison.OrdinalIgnoreCase) ? 2 : 1;
        return rank + (control.Role == "Hyperlink" ? 1 : 0);
    }

    // A name that holds what was said, or every word of it in any order: "moon landing" finds "Landing on the Moon".
    static bool BrowserMatches(string name, string said)
    {
        string text = name.Trim();
        string label = said.Trim().Trim('"', '“', '”', '\'');
        if (text.Length == 0 || label.Length == 0) return false;
        if (text.Contains(label, StringComparison.OrdinalIgnoreCase)) return true;
        var words = Regex.Matches(label, @"[\p{L}\p{N}']+").Select(match => match.Value.ToLowerInvariant())
            .Where(word => word.Length > 1 && !BrowserTopicWords.Contains(word)).Distinct().ToList();
        if (words.Count == 0) return false;
        var inName = Regex.Matches(text, @"[\p{L}\p{N}']+").Select(match => match.Value.ToLowerInvariant()).ToList();
        return words.All(word => inName.Any(nameWord => nameWord == word || nameWord.StartsWith(word, StringComparison.Ordinal)));
    }

    static async Task BrowserPress(NativeControl control, Desktop? desktop, int pid, CGRect display, CancellationToken token)
    {
        try
        {
            if (control.Element.GetCurrentPattern(InvokePattern.Pattern) is InvokePattern invoke)
            {
                invoke.Invoke();
                await Task.Delay(160, token);
                return;
            }
        }
        catch (Exception error) when (error is not OperationCanceledException) { }
        // No pattern of its own: a real click at the middle of the control, as the person would.
        if (desktop == null) throw new UserIssue($"I couldn’t click “{BrowserClip(control.Name, 60)}”.");
        double x = (control.Frame.MidX - display.X) / display.Width;
        double y = (control.Frame.MidY - display.Y) / display.Height;
        if (x is < 0 or > 1 || y is < 0 or > 1) throw new UserIssue($"“{BrowserClip(control.Name, 60)}” is off the screen.");
        try { desktop.Perform(new Step("click", X: x, Y: y), pid, token); }
        catch (Exception error) when (error is UserIssue or InvalidOperationException)
        {
            throw new UserIssue($"I couldn’t click “{BrowserClip(control.Name, 60)}”. It may be covered or the page moved.");
        }
        await Task.Delay(160, token);
    }

    // ── tabs by number, closing all tabs, the page itself ──────────────────────────────────────

    static async Task<string> BrowserSwitchTab(Step step, CancellationToken token)
    {
        int number = (int)Math.Round(step.Values?.FirstOrDefault() ?? 1);
        if (number is < 1 or > 9) throw new UserIssue("Say a tab from 1 to 9.");
        var (window, _, app) = BrowserFront();
        if (!await BrowserBringToFront(window, token)) throw new UserIssue($"I couldn’t bring {app} to the front.");
        await Task.Delay(100, token);
        Chord(BKeyCtrl, (byte)('0' + number));
        await Task.Delay(140, token);
        return number == 9 ? $"Switched to the last tab in {app}" : $"Switched to tab {number} in {app}";
    }

    static async Task<string> BrowserCloseAllTabs(Step step, CancellationToken token)
    {
        string app = BrowserKnown(step.Title);
        string stem = Path.GetFileNameWithoutExtension(BrowserExe(app) ?? "");
        int closed = 0;
        Process[] processes;
        try { processes = Process.GetProcessesByName(stem); }
        catch (Exception) { processes = Array.Empty<Process>(); }
        foreach (var process in processes)
        {
            try
            {
                nint handle = process.MainWindowHandle;
                if (handle == 0 || !IsWindowVisible(handle)) continue;
                string title = BrowserTitle(handle);
                if (app == "Opera GX" && !BrowserLooksLikeOperaGx(title)) continue;
                if (app == "Opera" && BrowserLooksLikeOperaGx(title)) continue;
                if (!process.CloseMainWindow()) PostMessage(handle, WM_CLOSE, 0, 0);
                closed++;
                await Task.Delay(200, token);
            }
            catch (Exception) { }
            finally { process.Dispose(); }
        }
        if (closed == 0) return $"No {app} windows are open.";
        await Task.Delay(140, token);
        return $"Closed {closed} {app} window{(closed == 1 ? "" : "s")}";
    }

    static async Task<string> BrowserReadAloud(CancellationToken token)
    {
        var (window, _, app) = BrowserFront();
        string? text = await BrowserDocumentText(window, token);
        if (string.IsNullOrWhiteSpace(text)) throw new UserIssue("I couldn’t read any text from this page.");
        string speech = Regex.Replace(text, @"\s+", " ").Trim();
        if (speech.Length > 1200)
        {
            speech = speech[..1200];
            int space = speech.LastIndexOf(' ');
            if (space > 1000) speech = speech[..space];
        }
        if (speech.Length == 0) throw new UserIssue("I couldn’t read any text from this page.");
        LocalActions.Speak?.Invoke(speech);
        return $"Reading the {app} page aloud";
    }

    static async Task<string> BrowserCopyUrl(CancellationToken token)
    {
        var (window, _, app) = BrowserFront();
        string? url = await BrowserAddressBar(window, token);
        if (string.IsNullOrWhiteSpace(url))
        {
            // Read it the way the person would: the address bar, selected and copied.
            if (!await BrowserBringToFront(window, token)) throw new UserIssue($"I couldn’t bring {app} to the front.");
            await Task.Delay(120, token);
            SetClipboardText("");
            Chord(BKeyCtrl, BKeyL);
            await Task.Delay(200, token);
            Chord(BKeyCtrl, BKeyC);
            await Task.Delay(240, token);
            url = ClipboardTextNow()?.Trim();
            Chord(BKeyEscape);
            await Task.Delay(100, token);
        }
        if (string.IsNullOrWhiteSpace(url)) throw new UserIssue("I couldn’t read the address bar of this page.");
        string address = url.Trim();
        if (!address.Contains("://", StringComparison.Ordinal) && address.Contains('.')) address = "https://" + address;
        SetClipboardText(address);
        return address;
    }

    static async Task<string> BrowserScrollBottom(CancellationToken token)
    {
        var (window, _, _) = BrowserFront();
        if (!await BrowserBringToFront(window, token)) throw new UserIssue("I couldn’t bring the browser to the front.");
        await Task.Delay(90, token);
        Chord(BKeyCtrl, BKeyEnd);
        await Task.Delay(160, token);
        return "Scrolled to the bottom of the page";
    }

    // ── which browser is in front, and which window belongs to a named browser ─────────────────

    static (nint Window, int Pid, string App) BrowserFront()
    {
        var (window, pid) = NativeControl.Front();
        if (window == 0 || pid <= 0) throw new UserIssue(NeedsBrowser);
        string? name = BrowserFromProcess(BrowserProcessName(pid), BrowserTitle(window));
        if (name == null) throw new UserIssue(NeedsBrowser);
        return (window, pid, name);
    }

    static bool TryFrontBrowser(out nint window, out int pid, out string app)
    {
        window = 0; pid = 0; app = "";
        (nint Window, int Pid) front;
        try { front = NativeControl.Front(); }
        catch (Exception) { return false; }
        if (front.Window == 0 || front.Pid <= 0) return false;
        string? name = BrowserFromProcess(BrowserProcessName(front.Pid), BrowserTitle(front.Window));
        if (name == null) return false;
        window = front.Window; pid = front.Pid; app = name;
        return true;
    }

    static string? BrowserProcessName(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return process.ProcessName;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or Win32Exception) { return null; }
    }

    static string? BrowserFromProcess(string? process, string? title)
    {
        switch ((process ?? "").ToLowerInvariant())
        {
            case "opera": return BrowserLooksLikeOperaGx(title ?? "") ? "Opera GX" : "Opera";
            case "chrome": return "Chrome";
            case "msedge": return "Edge";
            case "firefox": return "Firefox";
            case "brave": return "Brave";
            case "vivaldi": return "Vivaldi";
            default: return null;
        }
    }

    // Opera GX runs as opera.exe too, so its windows are told apart by the "GX" in their title.
    static bool BrowserLooksLikeOperaGx(string title) =>
        title.Contains("GX", StringComparison.OrdinalIgnoreCase);

    static string BrowserKnown(string? app)
    {
        string name = (app ?? "").Trim();
        if (name.Length == 0 || BrowserExe(name) == null) throw new UserIssue("I don’t know that browser.");
        return name;
    }

    static string? BrowserExe(string app) => (app ?? "").Trim().ToLowerInvariant() switch
    {
        "opera" or "opera gx" => "opera.exe",
        "chrome" => "chrome.exe",
        "edge" => "msedge.exe",
        "firefox" => "firefox.exe",
        "brave" => "brave.exe",
        "vivaldi" => "vivaldi.exe",
        _ => null
    };

    static string BrowserTitle(nint window)
    {
        int length = GetWindowTextLength(window);
        if (length <= 0) return "";
        var builder = new StringBuilder(length + 1);
        GetWindowText(window, builder, builder.Capacity);
        return builder.ToString();
    }

    // The browser's largest visible window, by its executable and, for Opera, its GX title.
    static nint BrowserWindow(string app)
    {
        string stem = Path.GetFileNameWithoutExtension(BrowserExe(app) ?? "");
        if (stem.Length == 0) return 0;
        Process[] processes;
        try { processes = Process.GetProcessesByName(stem); }
        catch (Exception) { return 0; }
        nint best = 0;
        long bestArea = 0;
        foreach (var process in processes)
        {
            try
            {
                nint handle = process.MainWindowHandle;
                if (handle == 0 || !IsWindowVisible(handle)) continue;
                string title = BrowserTitle(handle);
                if (app == "Opera GX" && !BrowserLooksLikeOperaGx(title)) continue;
                if (app == "Opera" && BrowserLooksLikeOperaGx(title)) continue;
                long area = GetWindowRect(handle, out RECT rect) ? (long)(rect.Right - rect.Left) * Math.Max(1, rect.Bottom - rect.Top) : 0;
                if (best == 0 || area > bestArea) { best = handle; bestArea = area; }
            }
            catch (Exception) { }
            finally { process.Dispose(); }
        }
        return best;
    }

    // ── where a browser's executable lives, and starting it ────────────────────────────────────

    static string? BrowserPath(string app)
    {
        string? exe = BrowserExe(app);
        if (exe == null) return null;
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string program = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string program86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var candidates = new List<string>();
        if (exe == "opera.exe")
        {
            // Opera and Opera GX each have their own folder of the same opera.exe.
            string folder = BrowserLooksLikeOperaGx(app) ? "Opera GX" : "Opera";
            candidates.Add(Path.Combine(local, "Programs", folder, "opera.exe"));
            candidates.Add(Path.Combine(local, "Programs", folder + " Stable", "opera.exe"));
            candidates.Add(Path.Combine(program, folder, "opera.exe"));
            candidates.Add(Path.Combine(program86, folder, "opera.exe"));
        }
        else if (exe == "chrome.exe")
        {
            candidates.Add(Path.Combine(program, "Google", "Chrome", "Application", "chrome.exe"));
            candidates.Add(Path.Combine(program86, "Google", "Chrome", "Application", "chrome.exe"));
            candidates.Add(Path.Combine(local, "Google", "Chrome", "Application", "chrome.exe"));
        }
        else if (exe == "msedge.exe")
        {
            candidates.Add(Path.Combine(program86, "Microsoft", "Edge", "Application", "msedge.exe"));
            candidates.Add(Path.Combine(program, "Microsoft", "Edge", "Application", "msedge.exe"));
            candidates.Add(Path.Combine(local, "Microsoft", "Edge", "Application", "msedge.exe"));
        }
        else if (exe == "firefox.exe")
        {
            candidates.Add(Path.Combine(program, "Mozilla Firefox", "firefox.exe"));
            candidates.Add(Path.Combine(program86, "Mozilla Firefox", "firefox.exe"));
            candidates.Add(Path.Combine(local, "Mozilla Firefox", "firefox.exe"));
        }
        else if (exe == "brave.exe")
        {
            candidates.Add(Path.Combine(program, "BraveSoftware", "Brave-Browser", "Application", "brave.exe"));
            candidates.Add(Path.Combine(program86, "BraveSoftware", "Brave-Browser", "Application", "brave.exe"));
            candidates.Add(Path.Combine(local, "BraveSoftware", "Brave-Browser", "Application", "brave.exe"));
        }
        else if (exe == "vivaldi.exe")
        {
            candidates.Add(Path.Combine(local, "Vivaldi", "Application", "vivaldi.exe"));
            candidates.Add(Path.Combine(program, "Vivaldi", "Application", "vivaldi.exe"));
            candidates.Add(Path.Combine(program86, "Vivaldi", "Application", "vivaldi.exe"));
        }
        if (BrowserAppPaths(exe) is { } registered && File.Exists(registered)) return registered;
        foreach (string candidate in candidates)
            if (File.Exists(candidate)) return candidate;
        return null;
    }

    static string? BrowserAppPaths(string exe)
    {
        foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            foreach (string folder in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\App Paths\" })
            {
                try
                {
                    using var key = root.OpenSubKey(folder + exe);
                    if (key?.GetValue(null) is string path && path.Trim('"').Length > 0) return path.Trim('"');
                }
                catch (Exception error) when (error is System.Security.SecurityException or UnauthorizedAccessException or IOException) { }
            }
        }
        return null;
    }

    static void BrowserLaunch(string app, string? arguments = null)
    {
        string? path = BrowserPath(app) ?? BrowserExe(app);
        if (path == null) throw new UserIssue("I don’t know that browser.");
        try
        {
            var start = new ProcessStartInfo(path) { UseShellExecute = true };
            if (!string.IsNullOrEmpty(arguments)) start.Arguments = arguments;
            using var process = Process.Start(start);
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException or FileNotFoundException or ObjectDisposedException)
        {
            throw new UserIssue($"I couldn’t find {app} on this PC.");
        }
    }

    // ── bringing a window in front, typing, and the display's rectangle ────────────────────────

    static async Task<bool> BrowserBringToFront(nint window, CancellationToken token)
    {
        if (window == 0) return false;
        if (BrowserIsIconic(window)) ShowWindow(window, SW_RESTORE);
        if (GetForegroundWindow() == window) return true;
        // A tap of Alt lets a window behind take the foreground from Airglide.
        keybd_event(VK_MENU, 0, 0, 0);
        keybd_event(VK_MENU, 0, 2, 0);
        BrowserSetForeground(window);
        for (int attempt = 0; attempt < 8 && GetForegroundWindow() != window; attempt++)
            await Task.Delay(60, token);
        return GetForegroundWindow() == window;
    }

    // Text typed as Unicode keys, so an address goes into the address bar without touching the clipboard.
    static void BrowserType(string text)
    {
        foreach (char character in text)
        {
            var inputs = new[]
            {
                new BrowserInput { Type = BInputKeyboard, Key = new BrowserKeyboardInput { Scan = character, Flags = BUnicode } },
                new BrowserInput { Type = BInputKeyboard, Key = new BrowserKeyboardInput { Scan = character, Flags = BUnicode | BKeyUp } }
            };
            BrowserSendInput((uint)inputs.Length, inputs, Marshal.SizeOf<BrowserInput>());
        }
    }

    static CGRect BrowserDisplay(Desktop? desktop, nint window)
    {
        Drawing.Rectangle? screen = desktop?.Screen;
        if (screen.HasValue && screen.Value.Width > 0 && screen.Value.Height > 0)
        {
            Drawing.Rectangle known = screen.Value;
            return new CGRect(known.X, known.Y, known.Width, known.Height);
        }
        Drawing.Rectangle bounds = window != 0 ? Forms.Screen.FromHandle(window).Bounds : Forms.Screen.PrimaryScreen!.Bounds;
        return new CGRect(bounds.X, bounds.Y, bounds.Width, bounds.Height);
    }

    // Where the page itself starts: below the tab strip, address bar and bookmarks bar, or at the
    // top of the page's Document control when the browser says where that is.
    static async Task<double> BrowserPageTop(nint window, CancellationToken token)
    {
        double scale = BrowserScale(window);
        double toolbar = GetWindowRect(window, out RECT rect) ? rect.Top + 100 * scale : double.NegativeInfinity;
        try
        {
            if (await Desktop.Bounded(() => BrowserDocumentTop(window), token, 700) is { } top && !double.IsNaN(top))
                return Math.Max(toolbar, top - 1);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception) { }
        return toolbar;
    }

    static double BrowserDocumentTop(nint window)
    {
        try
        {
            var root = Element.FromHandle(window);
            if (root == null) return double.NaN;
            var found = root.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document));
            if (found == null) return double.NaN;
            var bounds = found.Current.BoundingRectangle;
            return bounds.IsEmpty || double.IsInfinity(bounds.Top) ? double.NaN : bounds.Top;
        }
        catch (Exception) { return double.NaN; }
    }

    static double BrowserScale(nint window)
    {
        try
        {
            uint dpi = BrowserDpi(window);
            return dpi is >= 48 and <= 960 ? dpi / 96.0 : 1.0;
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException) { return 1.0; }
    }

    // ── the page's own text and address, through UI Automation ─────────────────────────────────

    static async Task<string?> BrowserDocumentText(nint window, CancellationToken token)
    {
        try { return await Desktop.Bounded(() => BrowserReadDocument(window), token, 2200); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception) { return null; }
    }

    static string? BrowserReadDocument(nint window)
    {
        try
        {
            var root = Element.FromHandle(window);
            if (root == null) return null;
            string best = "";
            var documents = root.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document));
            int count = Math.Min(documents.Count, 6);
            for (int index = 0; index < count; index++)
            {
                var document = documents[index];
                if (!document.TryGetCurrentPattern(TextPattern.Pattern, out object pattern) || pattern is not TextPattern text) continue;
                string value = text.DocumentRange.GetText(-1) ?? "";
                if (value.Trim().Length > best.Trim().Length) best = value;
            }
            return best;
        }
        catch (Exception) { return null; }
    }

    static async Task<string?> BrowserAddressBar(nint window, CancellationToken token)
    {
        try { return await Desktop.Bounded(() => BrowserReadAddressBar(window), token, 1500); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception) { return null; }
    }

    static string? BrowserReadAddressBar(nint window)
    {
        try
        {
            var root = Element.FromHandle(window);
            if (root == null) return null;
            var edits = root.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit));
            int count = Math.Min(edits.Count, 12);
            for (int index = 0; index < count; index++)
            {
                var edit = edits[index];
                string id = edit.Current.AutomationId ?? "";
                string name = edit.Current.Name ?? "";
                bool address = id.Contains("address", StringComparison.OrdinalIgnoreCase)
                    || id.Contains("urlbar", StringComparison.OrdinalIgnoreCase)
                    || id.Contains("omnibox", StringComparison.OrdinalIgnoreCase)
                    || name.Contains("address bar", StringComparison.OrdinalIgnoreCase)
                    || name.Contains("Address and search", StringComparison.OrdinalIgnoreCase)
                    || name.Contains("Search or enter", StringComparison.OrdinalIgnoreCase)
                    || name.Contains("Search with", StringComparison.OrdinalIgnoreCase);
                if (!address) continue;
                if (edit.TryGetCurrentPattern(ValuePattern.Pattern, out object pattern) && pattern is ValuePattern value &&
                    !string.IsNullOrWhiteSpace(value.Current.Value))
                    return value.Current.Value;
            }
        }
        catch (Exception) { }
        return null;
    }

    static string BrowserClip(string text, int length) =>
        text.Length <= length ? text : text[..length].TrimEnd() + "…";

    // Names the browsers and video pages put on their own controls, never on a video or a link.
    static readonly HashSet<string> BrowserChromeWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "Home", "Search", "Shorts", "Sign in", "Settings", "All", "Videos", "Filters", "Filter", "YouTube",
        "Menu", "More", "Subscriptions", "Library", "Explore", "History", "Trending", "Music", "Gaming", "News",
        "Sport", "Sports", "Live", "Watch later", "Share", "Like", "Dislike", "Back", "Forward", "Reload", "Help",
        "Feedback", "Images", "Maps", "Shopping", "Books", "Flights", "Finance", "Tools", "Create", "Notifications",
        "Personal", "Account", "Profile", "Bookmarks", "Extensions", "Downloads", "New tab", "Open a new tab", "Close",
        "Minimise", "Maximise", "Restore", "Tab search", "Side panel", "Reading list", "Snapshot", "Pin", "Translate",
        "Save", "Copy link", "Sort by", "Relevance", "Upload date", "Type", "Duration", "Features", "Watched",
        "Not interested", "Watch on YouTube", "About", "Press", "Copyright", "Contact us", "Creators", "Advertise",
        "Developers", "Terms", "Privacy", "How YouTube works", "Test new features", "YouTube Premium", "YouTube Music",
        "YouTube Kids", "YouTube Home", "Skip navigation", "Skip to content"
    };

    static readonly HashSet<string> BrowserTopicWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "the", "a", "an", "of", "and", "or", "for", "to", "in", "on", "with", "about", "video", "videos", "youtube",
        "that", "this", "is", "it", "my", "your"
    };

    // ── Win32 ──────────────────────────────────────────────────────────────────────────────────

    [StructLayout(LayoutKind.Sequential)]
    struct BrowserInput
    {
        public uint Type;
        public BrowserKeyboardInput Key;
        public long Padding;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct BrowserKeyboardInput
    {
        public ushort VirtualKey, Scan;
        public uint Flags, Time;
        public nint Extra;
    }

    [DllImport("user32.dll", EntryPoint = "SetForegroundWindow")] static extern bool BrowserSetForeground(nint window);
    [DllImport("user32.dll", EntryPoint = "IsIconic")] static extern bool BrowserIsIconic(nint window);
    [DllImport("user32.dll", EntryPoint = "SendInput")] static extern uint BrowserSendInput(uint count, BrowserInput[] inputs, int size);
    [DllImport("user32.dll", EntryPoint = "GetDpiForWindow")] static extern uint BrowserDpi(nint window);
}

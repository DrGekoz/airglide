using System.Runtime.InteropServices;

namespace Airglide;

/// Carries out the window layout area's commands: always on top, centring and quarters, moving to a
/// numbered display, focusing a window by its title, virtual desktops, opacity, exact sizes and
/// listing displays. Replies name the window in curly quotes, the way the reply line already does.
static partial class LocalActionsRunner
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void RegisterWinLayoutRunner()
    {
        RegisterArea("winlayout", RunWinLayout);
        RegisterArea("winlayoutclose", RunWinLayout);
        ReviewLine.RegisterKind("winlayout", ActionEffect.Harmless);
        ReviewLine.RegisterKind("winlayoutclose", ActionEffect.CanLoseWork, "it closes a window");
    }

    static async Task<string> RunWinLayout(Step step, Desktop? desktop, CancellationToken token)
    {
        switch (step.Text)
        {
            case "always-on-top":
            {
                nint window = Foreground();
                if (window == 0) return "No window in front.";
                WinLayoutTopmost(window, true);
                return $"Keeping {TitleOf(window)} on top";
            }
            case "stop-on-top":
            {
                nint window = Foreground();
                if (window == 0) return "No window in front.";
                WinLayoutTopmost(window, false);
                return $"No longer keeping {TitleOf(window)} on top";
            }
            case "toggle-topmost":
            {
                nint window = Foreground();
                if (window == 0) return "No window in front.";
                bool topmost = WinLayoutIsTopmost(window);
                WinLayoutTopmost(window, !topmost);
                return topmost ? $"No longer keeping {TitleOf(window)} on top" : $"Keeping {TitleOf(window)} on top";
            }
            case "maximise-screen":
            {
                nint window = Foreground();
                if (window == 0) return "No window in front.";
                if (IsZoomed(window)) ShowWindow(window, SW_RESTORE);
                var area = Forms.Screen.FromHandle(window).WorkingArea;
                SetWindowPos(window, 0, area.Left, area.Top, area.Width, area.Height, SWP_NOZORDER | SWP_NOACTIVATE);
                ShowWindow(window, WL_SW_MAXIMIZE);
                await Task.Delay(120, token);
                return $"Maximised {TitleOf(window)} on this screen";
            }
            case "quarter":
            {
                nint window = Foreground();
                if (window == 0) return "No window in front.";
                if (IsZoomed(window)) ShowWindow(window, SW_RESTORE);
                var area = Forms.Screen.FromHandle(window).WorkingArea;
                string corner = step.Title ?? "top-left";
                bool right = corner.EndsWith("right", StringComparison.Ordinal);
                bool bottom = corner.StartsWith("bottom", StringComparison.Ordinal);
                int width = area.Width / 2, height = area.Height / 2;
                int x = right ? area.Left + area.Width - width : area.Left;
                int y = bottom ? area.Top + area.Height - height : area.Top;
                SetWindowPos(window, 0, x, y, width, height, SWP_NOZORDER | SWP_NOACTIVATE);
                return $"Put {TitleOf(window)} in the {corner.Replace('-', ' ')} corner";
            }
            case "centre":
            {
                nint window = Foreground();
                if (window == 0) return "No window in front.";
                if (IsZoomed(window)) ShowWindow(window, SW_RESTORE);
                var area = Forms.Screen.FromHandle(window).WorkingArea;
                var rect = WinLayoutRect(window);
                int width = Math.Min(area.Width, Math.Max(200, rect.Width));
                int height = Math.Min(area.Height, Math.Max(150, rect.Height));
                int x = area.Left + Math.Max(0, (area.Width - width) / 2);
                int y = area.Top + Math.Max(0, (area.Height - height) / 2);
                SetWindowPos(window, 0, x, y, width, height, SWP_NOZORDER | SWP_NOACTIVATE);
                return $"Centred {TitleOf(window)}";
            }
            case "move-monitor-number":
            case "move-and-maximise":
            {
                nint window = Foreground();
                if (window == 0) return "No window in front.";
                var screens = Forms.Screen.AllScreens;
                var current = Forms.Screen.FromHandle(window);
                int index;
                if (step.Title == "other")
                {
                    if (screens.Length < 2) return "Only one display is connected.";
                    int at = Array.IndexOf(screens, current);
                    index = ((at < 0 ? 0 : at) + 1) % screens.Length;
                }
                else
                {
                    int number = (int)(step.Values is { Length: > 0 } values ? values[0] : 0);
                    index = number - 1;
                    if (index < 0 || index >= screens.Length)
                        throw new UserIssue($"This PC has {screens.Length} display{(screens.Length == 1 ? "" : "s")}, so there is no display {number}.");
                }
                var area = screens[index].WorkingArea;
                if (IsZoomed(window)) ShowWindow(window, SW_RESTORE);
                SetWindowPos(window, 0, area.Left, area.Top, area.Width, area.Height, SWP_NOZORDER | SWP_NOACTIVATE);
                ShowWindow(window, WL_SW_MAXIMIZE);
                await Task.Delay(120, token);
                return $"Moved {TitleOf(window)} to display {index + 1} and maximised it";
            }
            case "focus-window":
            case "bring-back":
            {
                string query = (step.Title ?? "").Trim();
                if (query.Length == 0) throw new UserIssue("Say which window to bring up.");
                nint window = WinLayoutFindWindow(query);
                if (window == 0) throw new UserIssue($"No open window has “{query}” in its title.");
                if (WLIsIconic(window)) ShowWindow(window, SW_RESTORE);
                if (!WLSetForegroundWindow(window))
                {
                    ShowWindow(window, WL_SW_SHOW);
                    WLBringWindowToTop(window);
                    WLSetForegroundWindow(window);
                }
                return step.Text == "bring-back" ? $"Brought back {TitleOf(window)}" : $"Switched to {TitleOf(window)}";
            }
            case "list-app-windows":
            {
                string app = (step.Title ?? "").Trim();
                string mapped = ProcessNameFor(app);
                var windows = new List<string>();
                int self = Environment.ProcessId;
                EnumWindows((handle, _) =>
                {
                    if (!IsWindowVisible(handle)) return true;
                    int pid = PidOf(handle);
                    if (pid == self) return true;
                    string title = WinLayoutTitle(handle);
                    if (title.Length == 0 || windows.Contains(title)) return true;
                    string process;
                    try
                    {
                        using var running = Process.GetProcessById(pid);
                        process = running.ProcessName;
                    }
                    catch (Exception error) when (error is ArgumentException or InvalidOperationException) { return true; }
                    if (WinLayoutIsApp(process, app, mapped)) windows.Add(title);
                    return true;
                }, 0);
                if (windows.Count == 0) return $"No {app} windows are open.";
                string list = string.Join(", ", windows.Take(8).Select(title => "“" + title + "”"));
                return $"{app} windows: {list}{(windows.Count > 8 ? $" and {windows.Count - 8} more" : "")}.";
            }
            case "minimise-others":
            {
                nint front = Foreground();
                if (front == 0) return "No window in front.";
                int self = Environment.ProcessId, keep = PidOf(front);
                int count = 0;
                EnumWindows((handle, _) =>
                {
                    if (handle == front || !IsWindowVisible(handle) || WLIsIconic(handle)) return true;
                    int pid = PidOf(handle);
                    if (pid == self || pid == keep) return true;
                    if (WinLayoutTitle(handle).Length == 0) return true;
                    ShowWindow(handle, WL_SW_MINIMIZE);
                    count++;
                    return true;
                }, 0);
                return count == 0 ? "There were no other windows to minimise." : $"Minimised {count} other window{(count == 1 ? "" : "s")}";
            }
            case "new-desktop":
            {
                Chord(VK_LWIN, WL_VK_CONTROL, WL_VK_D);
                await Task.Delay(400, token);
                return "New virtual desktop";
            }
            case "switch-desktop":
            {
                bool left = step.Title == "left";
                Chord(VK_LWIN, WL_VK_CONTROL, left ? WL_VK_LEFT : WL_VK_RIGHT);
                await Task.Delay(350, token);
                return left ? "Previous virtual desktop" : "Next virtual desktop";
            }
            case "close-desktop":
            {
                Chord(VK_LWIN, WL_VK_CONTROL, WL_VK_F4);
                await Task.Delay(500, token);
                return "Closed this virtual desktop";
            }
            case "move-window-desktop":
            {
                nint window = Foreground();
                if (window == 0) return "No window in front.";
                bool left = step.Title == "left";
                Chord(VK_LWIN, WL_VK_CONTROL, VK_LSHIFT, left ? WL_VK_LEFT : WL_VK_RIGHT);
                await Task.Delay(400, token);
                return $"Moved {TitleOf(window)} to the {(left ? "previous" : "next")} desktop";
            }
            case "opacity":
            {
                nint window = Foreground();
                if (window == 0) return "No window in front.";
                long style = WinLayoutStyle(window);
                bool layered = (style & WL_WS_EX_LAYERED) != 0;
                string mode = step.Title ?? "toggle";
                bool seeThrough = mode == "on" || mode == "toggle" && !layered;
                if (seeThrough)
                {
                    WinLayoutSetStyle(window, style | WL_WS_EX_LAYERED);
                    WLSetLayeredWindowAttributes(window, 0, WL_SEE_THROUGH_ALPHA, WL_LWA_ALPHA);
                    return $"Made {TitleOf(window)} see-through";
                }
                WinLayoutSetStyle(window, style & ~WL_WS_EX_LAYERED);
                return $"Made {TitleOf(window)} opaque again";
            }
            case "window-size":
            {
                nint window = Foreground();
                if (window == 0) return "No window in front.";
                double[]? sizes = step.Values;
                int width = (int)(sizes is { Length: > 1 } ? sizes[0] : 0);
                int height = (int)(sizes is { Length: > 1 } ? sizes[1] : 0);
                if (width < 50 || height < 50) throw new UserIssue("Say a width and height, such as “make this window 800 by 600”.");
                if (IsZoomed(window)) ShowWindow(window, SW_RESTORE);
                var rect = WinLayoutRect(window);
                SetWindowPos(window, 0, rect.Left, rect.Top, width, height, SWP_NOZORDER | SWP_NOACTIVATE);
                return $"Resized {TitleOf(window)} to {width} by {height}";
            }
            case "list-screens":
            {
                var screens = Forms.Screen.AllScreens;
                var parts = new List<string>();
                for (int i = 0; i < screens.Length; i++)
                    parts.Add($"{i + 1}: {screens[i].Bounds.Width}×{screens[i].Bounds.Height}{(screens[i].Primary ? " (main)" : "")}");
                return screens.Length == 1 ? $"One display: {parts[0]}." : $"{screens.Length} displays: {string.Join("; ", parts)}.";
            }
            case "front-window-title":
            {
                nint window = Foreground();
                if (window == 0) return "No window is in front.";
                return $"The window in front is {TitleOf(window)}.";
            }
            default:
                throw new UserIssue("Unknown window layout command.");
        }
    }

    static void WinLayoutTopmost(nint window, bool topmost)
    {
        SetWindowPos(window, topmost ? WL_HWND_TOPMOST : WL_HWND_NOTOPMOST, 0, 0, 0, 0, WL_SWP_NOMOVE | WL_SWP_NOSIZE | SWP_NOACTIVATE);
        if (topmost) WLBringWindowToTop(window);
    }

    static bool WinLayoutIsTopmost(nint window) => (WinLayoutStyle(window) & WL_WS_EX_TOPMOST) != 0;

    static long WinLayoutStyle(nint window) => WLGetWindowLongPtr(window, WL_GWL_EXSTYLE).ToInt64();

    static void WinLayoutSetStyle(nint window, long style)
    {
        WLSetWindowLongPtr(window, WL_GWL_EXSTYLE, (nint)style);
        SetWindowPos(window, 0, 0, 0, 0, 0, WL_SWP_NOMOVE | WL_SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | WL_SWP_FRAMECHANGED);
    }

    static System.Drawing.Rectangle WinLayoutRect(nint window)
    {
        if (!GetWindowRect(window, out RECT rect)) return System.Drawing.Rectangle.Empty;
        return new System.Drawing.Rectangle(rect.Left, rect.Top, Math.Max(0, rect.Right - rect.Left), Math.Max(0, rect.Bottom - rect.Top));
    }

    /// A window's title without the curly quotes TitleOf adds.
    static string WinLayoutTitle(nint window)
    {
        int length = GetWindowTextLength(window);
        if (length <= 0) return "";
        var builder = new StringBuilder(length + 1);
        GetWindowText(window, builder, builder.Capacity);
        return builder.ToString().Trim();
    }

    /// The one visible window whose title holds the words asked for: an exact title first, then a single match.
    static nint WinLayoutFindWindow(string query)
    {
        var matches = new List<(nint Window, string Title)>();
        int self = Environment.ProcessId;
        EnumWindows((handle, _) =>
        {
            if (!IsWindowVisible(handle) || PidOf(handle) == self) return true;
            string title = WinLayoutTitle(handle);
            if (title.Length > 0 && title.Contains(query, StringComparison.OrdinalIgnoreCase)) matches.Add((handle, title));
            return true;
        }, 0);
        if (matches.Count == 0) return 0;
        var exact = matches.Where(item => string.Equals(item.Title, query, StringComparison.OrdinalIgnoreCase)).ToList();
        if (exact.Count == 1) return exact[0].Window;
        if (matches.Count == 1) return matches[0].Window;
        string shown = string.Join(", ", matches.Take(4).Select(item => "“" + item.Title + "”"));
        string more = matches.Count > 4 ? $" and {matches.Count - 4} more" : "";
        throw new UserIssue($"More than one window matches “{query}”: {shown}{more}.");
    }

    /// True when a window's process name is the app asked for: its name, its name without spaces, or a matching start.
    static bool WinLayoutIsApp(string process, string app, string mapped)
    {
        static string Bare(string text) => Regex.Replace(text, @"[^a-z0-9]", "");
        string name = Bare(process.ToLowerInvariant());
        if (name.Length == 0) return false;
        if (string.Equals(process, mapped, StringComparison.OrdinalIgnoreCase)) return true;
        string wanted = Bare(app.ToLowerInvariant());
        string guess = Bare(mapped.ToLowerInvariant());
        if (wanted.Length > 0 && string.Equals(name, wanted, StringComparison.Ordinal)) return true;
        if (guess.Length > 0 && string.Equals(name, guess, StringComparison.Ordinal)) return true;
        return name.Length >= 3 && wanted.StartsWith(name, StringComparison.Ordinal) || wanted.Length >= 3 && name.StartsWith(wanted, StringComparison.Ordinal);
    }

    // ── window layout's own Win32 ──────────────────────────────────────────────────────────────

    const int WL_GWL_EXSTYLE = -20;
    const long WL_WS_EX_LAYERED = 0x00080000L, WL_WS_EX_TOPMOST = 0x00000008L;
    const byte WL_SEE_THROUGH_ALPHA = 204;
    const uint WL_LWA_ALPHA = 0x00000002;
    const int WL_SW_SHOW = 5, WL_SW_MAXIMIZE = 3, WL_SW_MINIMIZE = 6;
    const int WL_SWP_NOSIZE = 0x0001, WL_SWP_NOMOVE = 0x0002, WL_SWP_FRAMECHANGED = 0x0020;
    static readonly nint WL_HWND_TOPMOST = -1, WL_HWND_NOTOPMOST = -2;
    const byte WL_VK_CONTROL = 0x11, WL_VK_LEFT = 0x25, WL_VK_RIGHT = 0x27, WL_VK_D = 0x44, WL_VK_F4 = 0x73;

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern nint WLSetWindowLongPtr(nint window, int index, nint value);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern nint WLGetWindowLongPtr(nint window, int index);
    [DllImport("user32.dll", EntryPoint = "SetLayeredWindowAttributes")] static extern bool WLSetLayeredWindowAttributes(nint window, uint key, byte alpha, uint flags);
    [DllImport("user32.dll", EntryPoint = "SetForegroundWindow")] static extern bool WLSetForegroundWindow(nint window);
    [DllImport("user32.dll", EntryPoint = "BringWindowToTop")] static extern bool WLBringWindowToTop(nint window);
    [DllImport("user32.dll", EntryPoint = "IsIconic")] static extern bool WLIsIconic(nint window);
}

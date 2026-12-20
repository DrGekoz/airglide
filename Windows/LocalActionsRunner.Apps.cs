using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Airglide;

/// Carries out the apps-and-processes commands LocalActions.Apps reads: restarting, quitting and
/// force-quitting an app, asking whether one is running, listing what is running, sampling CPU use,
/// the app in front, its version, path, uptime, whether it responds, its folder, its window count
/// and starting a known app.
static partial class LocalActionsRunner
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void RegisterAppsRunner()
    {
        RegisterArea("apps", RunApps);
        RegisterArea("appsedit", RunApps);
        RegisterArea("appskill", RunApps);
        ReviewLine.RegisterKind("apps", ActionEffect.Harmless);
        ReviewLine.RegisterKind("appsedit", ActionEffect.ChangesContent);
        ReviewLine.RegisterKind("appskill", ActionEffect.Risky, "it force-closes an app");
    }

    static async Task<string> RunApps(Step step, Desktop? desktop, CancellationToken token)
    {
        string app = step.Title ?? "";
        switch (step.Text)
        {
            case "restart-app":
                return await RestartApp(app, token);
            case "quit-app":
                return await QuitApp(app, token);
            case "force-quit":
                return await ForceQuitApp(app, token);
            case "is-running":
            {
                var processes = ProcessesFor(app, out _);
                int windows = processes.Sum(process => AppWindows(process.Id).Count);
                if (processes.Count == 0) return $"No, {app} is not running.";
                if (windows == 0) return $"Yes, {app} is running, with no open windows.";
                return $"Yes, {app} is running with {windows} window{(windows == 1 ? "" : "s")}.";
            }
            case "list-running":
            {
                var counts = VisibleWindowCounts();
                var groups = new Dictionary<string, (long Memory, int Windows)>(StringComparer.OrdinalIgnoreCase);
                foreach (var process in Process.GetProcesses())
                {
                    try
                    {
                        string name = process.ProcessName;
                        long memory = SafeMemory(process);
                        counts.TryGetValue(process.Id, out int windows);
                        groups.TryGetValue(name, out var entry);
                        groups[name] = (entry.Memory + memory, entry.Windows + windows);
                    }
                    catch (Exception error) when (error is InvalidOperationException or Win32Exception) { }
                    finally { process.Dispose(); }
                }
                var top = groups
                    .Where(group => !string.IsNullOrWhiteSpace(group.Key) &&
                        group.Key is not ("Idle" or "System" or "Registry" or "Memory Compression"))
                    .OrderByDescending(group => group.Value.Windows > 0)
                    .ThenByDescending(group => group.Value.Memory)
                    .Take(15)
                    .Select(group => group.Key)
                    .ToList();
                if (top.Count == 0) return "No apps are running.";
                return "Running apps: " + string.Join(", ", top) + ".";
            }
            case "top-cpu":
                return await TopCpu(token);
            case "focused-app":
            {
                nint window = Foreground();
                if (window == 0) return "No app window is in front.";
                string name = "An app";
                try
                {
                    using var process = Process.GetProcessById(PidOf(window));
                    name = process.ProcessName;
                }
                catch (Exception error) when (error is ArgumentException or InvalidOperationException or Win32Exception) { }
                string title = TitleOf(window);
                return title == "the window" ? $"{name} is in front." : $"{name} is in front: {title}.";
            }
            case "app-version":
            {
                string path = RunningExe(app) ?? ResolveExePath(app)
                    ?? throw new UserIssue($"Couldn’t find {app} on this PC.");
                if (!File.Exists(path)) throw new UserIssue($"Couldn’t find {app} on this PC.");
                var info = FileVersionInfo.GetVersionInfo(path);
                string version = !string.IsNullOrWhiteSpace(info.ProductVersion)
                    ? info.ProductVersion.Trim()
                    : (info.FileVersion ?? "").Trim();
                if (version.Length == 0) throw new UserIssue($"Couldn’t read the version of {app}.");
                return $"{app} is version {version}.";
            }
            case "app-path":
            {
                string path = RunningExe(app) ?? ResolveExePath(app)
                    ?? throw new UserIssue($"Couldn’t find {app} on this PC.");
                return $"{app} is at {path}.";
            }
            case "app-uptime":
            {
                var processes = ProcessesFor(app, out _);
                if (processes.Count == 0) throw new UserIssue($"{app} is not running.");
                DateTime? earliest = null;
                foreach (var process in processes)
                {
                    try
                    {
                        var started = process.StartTime;
                        if (earliest == null || started < earliest) earliest = started;
                    }
                    catch (Exception error) when (error is Win32Exception or InvalidOperationException) { }
                    finally { process.Dispose(); }
                }
                if (earliest == null) throw new UserIssue($"Couldn’t read when {app} started.");
                var elapsed = DateTime.Now - earliest.Value;
                if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero;
                return $"{app} has been running for {DescribeElapsed(elapsed)}.";
            }
            case "app-responding":
            {
                var processes = ProcessesFor(app, out _);
                if (processes.Count == 0) throw new UserIssue($"{app} is not running.");
                var windowed = processes.Where(process => AppWindows(process.Id).Count > 0).ToList();
                if (windowed.Count == 0) return $"{app} is running but has no open window.";
                bool all = true;
                foreach (var process in windowed)
                {
                    try { if (!process.Responding) all = false; }
                    catch (Exception error) when (error is InvalidOperationException or Win32Exception) { }
                    finally { process.Dispose(); }
                }
                return all ? $"{app} is responding." : $"{app} is not responding.";
            }
            case "open-app-folder":
            {
                string path = RunningExe(app) ?? ResolveExePath(app)
                    ?? throw new UserIssue($"Couldn’t find {app} on this PC.");
                string? folder = Path.GetDirectoryName(path);
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                    throw new UserIssue($"Couldn’t find the folder for {app}.");
                Open(folder);
                return $"Opened the folder for {app}.";
            }
            case "app-window-count":
            {
                var processes = ProcessesFor(app, out _);
                if (processes.Count == 0) return $"No, {app} is not running.";
                int windows = processes.Sum(process => AppWindows(process.Id).Count);
                return windows == 1 ? $"{app} has 1 window open." : $"{app} has {windows} windows open.";
            }
            case "start-app":
            {
                string target = ResolveExePath(app) ?? ExeNameFor(app);
                using var started = StartAppProcess(app, target);
                return $"Started {app}.";
            }
            default:
                throw new UserIssue("Unknown app command.");
        }
    }

    // ── restart, quit, force-quit ──────────────────────────────────────────────────────────────

    static async Task<string> RestartApp(string app, CancellationToken token)
    {
        var running = ProcessesFor(app, out _);
        var oldPids = new HashSet<int>();
        string? exePath = null;
        foreach (var process in running)
        {
            if (AppWindows(process.Id).Count == 0) continue;
            oldPids.Add(process.Id);
            exePath ??= ImagePath(process);
        }

        // Not running: just start it.
        if (oldPids.Count == 0)
        {
            string target = ResolveExePath(app) ?? ExeNameFor(app);
            using var fresh = StartAppProcess(app, target);
            return $"Started {app}.";
        }

        // Start a new one first, so the app is never left closed.
        string startTarget = exePath ?? ResolveExePath(app) ?? ExeNameFor(app);
        using var started = StartAppProcess(app, startTarget);

        // Close the old windows politely: CloseMainWindow and WM_CLOSE, then give them about 2 seconds.
        var oldProcesses = running.Where(process => oldPids.Contains(process.Id)).ToList();
        var oldWindows = new List<nint>();
        foreach (var process in oldProcesses)
        {
            try
            {
                if (process.MainWindowHandle != 0) process.CloseMainWindow();
            }
            catch (Exception error) when (error is InvalidOperationException or Win32Exception) { }
            oldWindows.AddRange(AppWindows(process.Id));
        }
        foreach (nint window in oldWindows) PostMessage(window, WM_CLOSE, 0, 0);

        var deadline = DateTime.UtcNow.AddSeconds(2);
        while (DateTime.UtcNow < deadline && oldPids.Any(IsAlive))
            await Task.Delay(100, token);

        if (oldPids.Any(IsAlive))
        {
            foreach (int pid in oldPids)
                foreach (nint window in AppWindows(pid))
                    PostMessage(window, WM_CLOSE, 0, 0);
            await Task.Delay(300, token);
        }

        return oldPids.Any(IsAlive)
            ? $"Started a new {app} window, but the old one is still open."
            : $"Restarted {app}.";
    }

    static async Task<string> QuitApp(string app, CancellationToken token)
    {
        var processes = ProcessesFor(app, out _);
        var windowsByPid = new Dictionary<int, List<nint>>();
        foreach (var process in processes)
        {
            var windows = AppWindows(process.Id);
            if (windows.Count > 0) windowsByPid[process.Id] = windows;
        }
        if (windowsByPid.Count == 0) throw new UserIssue($"{app} is not running.");

        int closed = 0;
        foreach (var (pid, windows) in windowsByPid)
        {
            var process = processes.FirstOrDefault(candidate => candidate.Id == pid);
            nint main = 0;
            try { main = process?.MainWindowHandle ?? 0; }
            catch (Exception error) when (error is InvalidOperationException or Win32Exception) { }

            if (main != 0 && windows.Contains(main))
            {
                bool asked = false;
                try { asked = process!.CloseMainWindow(); }
                catch (Exception error) when (error is InvalidOperationException or Win32Exception) { }
                if (asked) closed++;
                foreach (nint window in windows.Where(window => window != main))
                    if (PostMessage(window, WM_CLOSE, 0, 0)) closed++;
            }
            else
            {
                foreach (nint window in windows)
                    if (PostMessage(window, WM_CLOSE, 0, 0)) closed++;
            }
        }
        if (closed == 0) closed = windowsByPid.Values.Sum(windows => windows.Count);

        await Task.Delay(200, token);
        return $"Closed {closed} {app} window{(closed == 1 ? "" : "s")}.";
    }

    static async Task<string> ForceQuitApp(string app, CancellationToken token)
    {
        var processes = ProcessesFor(app, out _);
        if (processes.Count == 0) throw new UserIssue($"{app} is not running.");
        int killed = 0;
        foreach (var process in processes)
        {
            try
            {
                process.Kill(entireProcessTree: true);
                killed++;
            }
            catch (Exception error) when (error is Win32Exception or InvalidOperationException or NotSupportedException) { }
            finally { process.Dispose(); }
        }
        await Task.Delay(150, token);
        if (killed == 0) throw new UserIssue($"Couldn’t force-quit {app}.");
        return $"Force-quit {app}.";
    }

    // ── CPU sample ─────────────────────────────────────────────────────────────────────────────

    static async Task<string> TopCpu(CancellationToken token)
    {
        var sample = new Dictionary<string, (List<Process> Processes, double CpuBefore)>(StringComparer.OrdinalIgnoreCase);
        foreach (var process in Process.GetProcesses())
        {
            try
            {
                string name = process.ProcessName;
                if (name is "Idle" or "System" or "" || !TryCpu(process, out double cpu))
                {
                    process.Dispose();
                    continue;
                }
                if (sample.TryGetValue(name, out var entry))
                {
                    entry.Processes.Add(process);
                    sample[name] = (entry.Processes, entry.CpuBefore + cpu);
                }
                else sample[name] = (new List<Process> { process }, cpu);
            }
            catch (Exception error) when (error is InvalidOperationException or Win32Exception)
            {
                process.Dispose();
            }
        }

        await Task.Delay(500, token);

        double total = 0;
        var deltas = new List<(string Name, double Seconds)>();
        foreach (var (name, entry) in sample)
        {
            double after = 0;
            foreach (var process in entry.Processes)
            {
                if (TryCpu(process, out double cpu)) after += cpu;
                process.Dispose();
            }
            double delta = Math.Max(0, after - entry.CpuBefore);
            total += delta;
            if (delta > 0) deltas.Add((name, delta));
        }
        token.ThrowIfCancellationRequested();
        if (total <= 0.0001 || deltas.Count == 0) return "Nothing is using much CPU right now.";
        var top = deltas
            .OrderByDescending(item => item.Seconds)
            .Take(5)
            .Select(item => $"{item.Name} {LocalActions.Format(item.Seconds / total * 100)}%")
            .ToList();
        return "Using the most CPU: " + string.Join(", ", top) + ".";
    }

    static bool TryCpu(Process process, out double seconds)
    {
        seconds = 0;
        try
        {
            seconds = process.TotalProcessorTime.TotalSeconds;
            return true;
        }
        catch (Exception error) when (error is InvalidOperationException or Win32Exception or NotSupportedException)
        {
            return false;
        }
    }

    // ── process helpers ────────────────────────────────────────────────────────────────────────

    static string ExeNameFor(string app) =>
        LocalActions.AppExe.TryGetValue(app, out string? exe) ? exe : app.Trim().ToLowerInvariant().Replace(" ", "") + ".exe";

    static List<Process> ProcessesFor(string app, out string exe)
    {
        exe = ExeNameFor(app);
        var names = new List<string> { Path.GetFileNameWithoutExtension(exe) };
        if (app.Equals("Calculator", StringComparison.OrdinalIgnoreCase)) names.Add("CalculatorApp");
        if (app.Equals("Terminal", StringComparison.OrdinalIgnoreCase)) names.Add("WindowsTerminal");
        if (app.Equals("Outlook", StringComparison.OrdinalIgnoreCase)) names.Add("olk");
        var found = new List<Process>();
        foreach (string name in names.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                foreach (var process in Process.GetProcessesByName(name))
                {
                    if (process.Id == Environment.ProcessId) { process.Dispose(); continue; }
                    found.Add(process);
                }
            }
            catch (Exception error) when (error is InvalidOperationException or Win32Exception) { }
        }
        return found;
    }

    static List<nint> AppWindows(int pid)
    {
        var windows = new List<nint>();
        EnumWindows((handle, _) =>
        {
            if (!IsWindowVisible(handle)) return true;
            if (GetWindowTextLength(handle) <= 0) return true;
            GetWindowThreadProcessId(handle, out int owner);
            if (owner == pid) windows.Add(handle);
            return true;
        }, 0);
        return windows;
    }

    static Dictionary<int, int> VisibleWindowCounts()
    {
        var counts = new Dictionary<int, int>();
        EnumWindows((handle, _) =>
        {
            if (!IsWindowVisible(handle)) return true;
            if (GetWindowTextLength(handle) <= 0) return true;
            GetWindowThreadProcessId(handle, out int pid);
            if (pid != 0) counts[pid] = counts.TryGetValue(pid, out int count) ? count + 1 : 1;
            return true;
        }, 0);
        return counts;
    }

    static long SafeMemory(Process process)
    {
        try { return process.WorkingSet64; }
        catch (Exception error) when (error is InvalidOperationException or Win32Exception or NotSupportedException) { return 0; }
    }

    static bool IsAlive(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return false;
        }
    }

    static string? RunningExe(string app)
    {
        var processes = ProcessesFor(app, out _);
        try
        {
            var ordered = processes.OrderByDescending(process => AppWindows(process.Id).Count > 0).ToList();
            foreach (var process in ordered)
            {
                string? path = ImagePath(process);
                if (!string.IsNullOrEmpty(path) && File.Exists(path)) return path;
            }
            return null;
        }
        finally
        {
            foreach (var process in processes) process.Dispose();
        }
    }

    static string? ImagePath(Process process)
    {
        try
        {
            string? name = process.MainModule?.FileName;
            if (!string.IsNullOrEmpty(name)) return name;
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException or NotSupportedException) { }
        nint handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, process.Id);
        if (handle == 0) return null;
        try
        {
            var builder = new StringBuilder(1024);
            uint size = (uint)builder.Capacity;
            return QueryFullProcessImageName(handle, 0, builder, ref size) ? builder.ToString(0, (int)size) : null;
        }
        finally { CloseHandle(handle); }
    }

    static Process StartAppProcess(string app, string target)
    {
        try
        {
            var info = new ProcessStartInfo(target) { UseShellExecute = false, CreateNoWindow = true };
            if (target.Contains('\\') || target.Contains('/'))
                info.WorkingDirectory = Path.GetDirectoryName(target) ?? "";
            var started = Process.Start(info);
            if (started == null) throw new UserIssue($"Windows couldn’t start {app}.");
            return started;
        }
        catch (UserIssue) { throw; }
        catch (Win32Exception) { throw new UserIssue($"Windows couldn’t find {app} to start it."); }
        catch (InvalidOperationException) { throw new UserIssue($"Windows couldn’t start {app}."); }
    }

    static string DescribeElapsed(TimeSpan elapsed)
    {
        if (elapsed.TotalDays >= 1)
            return $"{(int)elapsed.TotalDays} day{(elapsed.Days == 1 ? "" : "s")} and {elapsed.Hours} hour{(elapsed.Hours == 1 ? "" : "s")}";
        if (elapsed.TotalHours >= 1)
            return $"{elapsed.Hours} hour{(elapsed.Hours == 1 ? "" : "s")} and {elapsed.Minutes} minute{(elapsed.Minutes == 1 ? "" : "s")}";
        if (elapsed.TotalMinutes >= 1)
            return $"{elapsed.Minutes} minute{(elapsed.Minutes == 1 ? "" : "s")}";
        int seconds = (int)Math.Round(elapsed.TotalSeconds);
        return $"{seconds} second{(seconds == 1 ? "" : "s")}";
    }

    /// Where a known app's executable is on this PC: the usual folder under Program Files,
    /// Program Files (x86), LocalAppData, ApplicationData or Windows, or nothing when it is not there.
    static string? ResolveExePath(string app)
    {
        string exe = ExeNameFor(app);
        if (Path.IsPathRooted(exe)) return File.Exists(exe) ? exe : null;

        string pf = Environment.GetEnvironmentVariable("ProgramFiles") ?? "";
        string pf86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)") ?? "";
        string local = Environment.GetEnvironmentVariable("LocalAppData") ?? "";
        string roaming = Environment.GetEnvironmentVariable("ApplicationData") ?? "";
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        string system = Path.Combine(windows, "System32");

        var candidates = new List<string>();
        void Add(string? root, params string[] parts)
        {
            if (string.IsNullOrEmpty(root)) return;
            string path = root;
            foreach (string part in parts) path = Path.Combine(path, part);
            candidates.Add(path);
        }

        switch (exe.ToLowerInvariant())
        {
            case "chrome.exe":
                Add(pf, "Google", "Chrome", "Application", "chrome.exe");
                Add(pf86, "Google", "Chrome", "Application", "chrome.exe");
                Add(local, "Google", "Chrome", "Application", "chrome.exe");
                break;
            case "msedge.exe":
                Add(pf86, "Microsoft", "Edge", "Application", "msedge.exe");
                Add(pf, "Microsoft", "Edge", "Application", "msedge.exe");
                break;
            case "opera.exe":
                if (app.Equals("Opera GX", StringComparison.OrdinalIgnoreCase))
                {
                    Add(local, "Programs", "Opera GX", "opera.exe");
                    Add(local, "Programs", "Opera", "opera.exe");
                    Add(pf, "Opera GX", "opera.exe");
                    Add(pf86, "Opera GX", "opera.exe");
                }
                else
                {
                    Add(local, "Programs", "Opera", "opera.exe");
                    Add(pf, "Opera", "opera.exe");
                    Add(pf86, "Opera", "opera.exe");
                }
                Add(roaming, "Opera", "opera.exe");
                break;
            case "firefox.exe":
                Add(pf, "Mozilla Firefox", "firefox.exe");
                Add(pf86, "Mozilla Firefox", "firefox.exe");
                break;
            case "brave.exe":
                Add(pf, "BraveSoftware", "Brave-Browser", "Application", "brave.exe");
                Add(pf86, "BraveSoftware", "Brave-Browser", "Application", "brave.exe");
                Add(local, "BraveSoftware", "Brave-Browser", "Application", "brave.exe");
                break;
            case "notepad.exe":
                Add(system, "notepad.exe");
                Add(windows, "notepad.exe");
                break;
            case "calc.exe":
                Add(system, "calc.exe");
                break;
            case "mspaint.exe":
                Add(system, "mspaint.exe");
                break;
            case "explorer.exe":
                Add(windows, "explorer.exe");
                break;
            case "winword.exe":
            case "excel.exe":
            case "outlook.exe":
            {
                string officeExe = exe.ToUpperInvariant();
                Add(pf, "Microsoft Office", "root", "Office16", officeExe);
                Add(pf86, "Microsoft Office", "root", "Office16", officeExe);
                Add(pf, "Microsoft Office", "Office16", officeExe);
                Add(pf86, "Microsoft Office", "Office16", officeExe);
                if (exe.Equals("outlook.exe", StringComparison.OrdinalIgnoreCase))
                    Add(local, "Microsoft", "WindowsApps", "olk.exe");
                break;
            }
            case "spotify.exe":
                Add(roaming, "Spotify", "Spotify.exe");
                Add(local, "Microsoft", "WindowsApps", "Spotify.exe");
                break;
            case "discord.exe":
            {
                if (!string.IsNullOrEmpty(local))
                {
                    try
                    {
                        string discordRoot = Path.Combine(local, "Discord");
                        if (Directory.Exists(discordRoot))
                        {
                            string? latest = Directory.GetDirectories(discordRoot, "app-*")
                                .OrderByDescending(folder => folder, StringComparer.OrdinalIgnoreCase)
                                .FirstOrDefault();
                            if (latest != null) candidates.Add(Path.Combine(latest, "Discord.exe"));
                        }
                    }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
                }
                Add(local, "Discord", "Update.exe");
                break;
            }
            case "steam.exe":
                Add(pf86, "Steam", "steam.exe");
                Add(pf, "Steam", "steam.exe");
                break;
            case "code.exe":
                Add(local, "Programs", "Microsoft VS Code", "Code.exe");
                Add(pf, "Microsoft VS Code", "Code.exe");
                Add(pf86, "Microsoft VS Code", "Code.exe");
                break;
            case "wt.exe":
                Add(local, "Microsoft", "WindowsApps", "wt.exe");
                break;
            case "cmd.exe":
                Add(system, "cmd.exe");
                break;
        }
        foreach (string candidate in candidates)
            if (File.Exists(candidate)) return candidate;
        return null;
    }

    // ── Win32 ──────────────────────────────────────────────────────────────────────────────────

    const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(nint process, uint flags, StringBuilder exeName, ref uint size);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern nint OpenProcess(uint access, bool inherit, int pid);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool CloseHandle(nint handle);
}

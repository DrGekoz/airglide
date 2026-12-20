using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using NAudio.CoreAudioApi;

namespace Airglide;

/// Carries out the model-less commands LocalActions reads: window and system control, timers,
/// notes and lists, files, the web and the clipboard. Runs on the Windows side of Tools.Perform.
static partial class LocalActionsRunner
{
    // Action kinds an area file owns (browser, window layout, apps …) register their runner here
    // from a module initializer, so each area keeps to its own files.
    static readonly Dictionary<string, Func<Step, Desktop?, CancellationToken, Task<string>>> Areas = new(StringComparer.Ordinal);

    public static void RegisterArea(string kind, Func<Step, Desktop?, CancellationToken, Task<string>> run) => Areas[kind] = run;

    static Task<string> Area(Step step, Desktop? desktop, CancellationToken token) =>
        Areas.TryGetValue(step.Action, out var handler) ? handler(step, desktop, token)
            : throw new UserIssue("Unknown command.");

    public static async Task<string> Run(Step step, Desktop? desktop, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return step.Action switch
        {
            "window" => await Window(step, token),
            "system" => await SystemState(step, token),
            "power" => Power(step),
            "mediakey" => Media(step),
            "timer" => Timer(step),
            "remind" => Reminder(step),
            "note" => Note(step),
            "todo" => Todo(step),
            "clipboard" => ClipboardRead(step),
            "text" => ClipboardText(step),
            "files" => await Files(step, token),
            "recycle" => Recycle(step),
            "web" => Web(step),
            "info" => Info(step),
            _ => await Area(step, desktop, token)
        };
    }

    // ── windows ────────────────────────────────────────────────────────────────────────────────

    static async Task<string> Window(Step step, CancellationToken token)
    {
        switch (step.Text)
        {
            case "snap":
            {
                var window = Foreground();
                if (window == 0) return "No window in front.";
                string? title = TitleOf(window);
                if (IsZoomed(window)) ShowWindow(window, SW_RESTORE);
                var area = Forms.Screen.FromHandle(window).WorkingArea;
                int half = area.Width / 2;
                SetWindowPos(window, 0, step.Title == "left" ? area.Left : area.Left + half, area.Top, half, area.Height,
                    SWP_NOZORDER | SWP_NOACTIVATE);
                return $"Snapped {title} {(step.Title == "left" ? "left" : "right")}";
            }
            case "restore":
            {
                var window = Foreground();
                if (window == 0) return "No window in front.";
                ShowWindow(window, SW_RESTORE);
                return $"Restored {TitleOf(window)}";
            }
            case "show-desktop":
            {
                ToggleDesktop();
                return "Showing the desktop";
            }
            case "task-view":
            {
                Chord(VK_LWIN, VK_TAB);
                await Task.Delay(150, token);
                return "Task view";
            }
            case "next":
            {
                Chord(VK_MENU, VK_TAB);
                await Task.Delay(150, token);
                return "Next window";
            }
            case "previous":
            {
                Chord(VK_MENU, VK_LSHIFT, VK_TAB);
                await Task.Delay(150, token);
                return "Previous window";
            }
            case "move-monitor":
            {
                var window = Foreground();
                if (window == 0) return "No window in front.";
                var screens = Forms.Screen.AllScreens;
                if (screens.Length < 2) return "Only one display is connected.";
                var current = Forms.Screen.FromHandle(window);
                int index = Array.IndexOf(screens, current);
                int next = ((index + (step.Title == "-1" ? -1 : 1)) % screens.Length + screens.Length) % screens.Length;
                var area = screens[next].WorkingArea;
                if (IsZoomed(window)) ShowWindow(window, SW_RESTORE);
                SetWindowPos(window, 0, area.Left + 40, area.Top + 40, Math.Max(320, area.Width - 80), Math.Max(240, area.Height - 80),
                    SWP_NOZORDER | SWP_NOACTIVATE);
                return $"Moved {TitleOf(window)} to {screens[next].DeviceName}";
            }
            case "fullscreen":
            {
                var window = Foreground();
                if (window == 0) return "No window in front.";
                Chord(VK_F11);
                await Task.Delay(100, token);
                return $"Full screen in {TitleOf(window)}";
            }
            case "close-app":
            {
                string app = step.Title;
                string process = ProcessNameFor(app);
                var processes = Process.GetProcessesByName(process);
                int closed = 0;
                foreach (var candidate in processes)
                {
                    var handle = candidate.MainWindowHandle;
                    if (handle == 0) continue;
                    PostMessage(handle, WM_CLOSE, 0, 0);
                    closed++;
                }
                if (closed == 0) return $"No {app} window is open.";
                await Task.Delay(120, token);
                return $"Closed {closed} {app} window{(closed == 1 ? "" : "s")}";
            }
            case "list":
            {
                var windows = OpenWindows();
                if (windows.Count == 0) return "No windows are open.";
                return "Open windows: " + string.Join(", ", windows.Take(12)) + (windows.Count > 12 ? $" and {windows.Count - 12} more." : ".");
            }
            default:
                throw new UserIssue("Unknown window command.");
        }
    }

    static string ProcessNameFor(string app)
    {
        string name = app.Trim().ToLowerInvariant();
        return name switch
        {
            "edge" => "msedge", "chrome" or "google chrome" => "chrome", "firefox" => "firefox",
            "notepad" => "notepad", "calculator" => "CalculatorApp", "word" => "WINWORD", "excel" => "EXCEL",
            "outlook" => "OUTLOOK", "powershell" => "powershell", "cmd" or "command prompt" => "cmd",
            "terminal" or "windows terminal" => "WindowsTerminal", "excel" or "mail" => "olk",
            "explorer" or "file explorer" => "explorer", "paint" => "mspaint", "vs code" or "vscode" or "code" => "Code",
            _ => name.Replace(" ", "")
        };
    }

    static List<string> OpenWindows()
    {
        var titles = new List<string>();
        EnumWindows((handle, _) =>
        {
            if (!IsWindowVisible(handle)) return true;
            int length = GetWindowTextLength(handle);
            if (length <= 0) return true;
            var builder = new StringBuilder(length + 1);
            GetWindowText(handle, builder, builder.Capacity);
            string title = builder.ToString().Trim();
            if (title.Length > 0 && !titles.Contains(title)) titles.Add(title);
            return true;
        }, 0);
        return titles;
    }

    // ── system ─────────────────────────────────────────────────────────────────────────────────

    static async Task<string> SystemState(Step step, CancellationToken token)
    {
        switch (step.Text)
        {
            case "volume-up":
            case "volume-down":
            {
                using var device = DefaultOutput();
                if (device == null) throw new UserIssue("No audio output was found.");
                var volume = device.AudioEndpointVolume;
                if (volume.Mute) volume.Mute = false;
                double amount = step.Values is { Length: > 0 } values && values[0] > 0 ? values[0] / 100 : 0.1;
                double next = Math.Clamp(volume.MasterVolumeLevelScalar + (step.Text == "volume-up" ? amount : -amount), 0, 1);
                volume.MasterVolumeLevelScalar = (float)next;
                return $"Volume {Percent(next)}";
            }
            case "volume-set":
            {
                using var device = DefaultOutput();
                if (device == null) throw new UserIssue("No audio output was found.");
                double level = Math.Clamp(step.Values?[0] ?? 50, 0, 100) / 100;
                device.AudioEndpointVolume.MasterVolumeLevelScalar = (float)level;
                device.AudioEndpointVolume.Mute = false;
                return $"Volume {Percent(level)}";
            }
            case "volume-get":
            {
                using var device = DefaultOutput();
                if (device == null) throw new UserIssue("No audio output was found.");
                var volume = device.AudioEndpointVolume;
                return volume.Mute ? "Muted" : $"Volume is {Percent(volume.MasterVolumeLevelScalar)}.";
            }
            case "mute":
            {
                using var device = DefaultOutput();
                if (device == null) throw new UserIssue("No audio output was found.");
                device.AudioEndpointVolume.Mute = true;
                return "Muted";
            }
            case "unmute":
            {
                using var device = DefaultOutput();
                if (device == null) throw new UserIssue("No audio output was found.");
                device.AudioEndpointVolume.Mute = false;
                return "Unmuted";
            }
            case "brightness-up":
            case "brightness-down":
            case "brightness-set":
            {
                if (!TryBrightness(out uint low, out uint current, out uint high) || high <= low)
                    throw new UserIssue("This display does not report a brightness control.");
                double stepSize = step.Values is { Length: > 0 } values && values[0] > 0 ? values[0] : 10;
                double percent = step.Text == "brightness-set" ? step.Values?[0] ?? 50
                    : current * 100.0 / (high - low) + (step.Text == "brightness-up" ? stepSize : -stepSize);
                percent = Math.Clamp(percent, 0, 100);
                SetBrightness((uint)Math.Round(low + (high - low) * percent / 100));
                return $"Brightness {Percent(percent / 100)}";
            }
            case "lock":
                LockWorkStation();
                return "Locked";
            case "sleep":
                Forms.Application.SetSuspendState(Forms.PowerState.Suspend, false, false);
                return "Sleeping";
            case "screenshot":
            case "screenshot-window":
                return Screenshot(step.Text == "screenshot-window");
            case "wifi":
                return await WifiStatus(token);
            case "battery":
            {
                var status = Forms.SystemInformation.PowerStatus;
                if (status.BatteryChargeStatus.HasFlag(Forms.BatteryChargeStatus.NoSystemBattery))
                    return "This PC has no battery.";
                bool charging = status.PowerLineStatus == Forms.PowerLineStatus.Online;
                return $"Battery {Percent(status.BatteryLifePercent)}{(charging ? ", on power" : "")}.";
            }
            case "ip":
                return LocalAddresses();
            case "disk":
                return DiskSpace();
            case "memory":
                return MemoryUse();
            case "uptime":
            {
                var uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
                return uptime.TotalDays >= 1
                    ? $"This PC has been on for {(int)uptime.TotalDays} day{(uptime.Days == 1 ? "" : "s")} and {uptime.Hours} hour{(uptime.Hours == 1 ? "" : "s")}."
                    : $"This PC has been on for {uptime.Hours} hour{(uptime.Hours == 1 ? "" : "s")} and {uptime.Minutes} minute{(uptime.Minutes == 1 ? "" : "s")}.";
            }
            default:
                throw new UserIssue("Unknown system command.");
        }
    }

    static string Percent(double scalar) => Math.Round(Math.Clamp(scalar, 0, 1) * 100) + "%";

    static MMDevice? DefaultOutput()
    {
        try
        {
            var enumerator = new MMDeviceEnumerator();
            return enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        }
        catch (Exception error) when (error is COMException or InvalidOperationException)
        {
            return null;
        }
    }

    static string Screenshot(bool windowOnly)
    {
        var bounds = Forms.Screen.PrimaryScreen!.Bounds;
        if (windowOnly)
        {
            var handle = Foreground();
            if (handle != 0 && GetWindowRect(handle, out RECT rect) && rect.Right > rect.Left && rect.Bottom > rect.Top)
                bounds = new System.Drawing.Rectangle(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
        }
        using var bitmap = new System.Drawing.Bitmap(bounds.Width, bounds.Height);
        using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
            graphics.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bitmap.Size);
        string folder = Tools.AirglideOutputFolder();
        string name = $"screenshot {DateTime.Now:yyyy-MM-dd HHmmss}.png";
        string path = Path.Combine(folder, name);
        bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        return "Saved " + name + " in " + folder;
    }

    static async Task<string> WifiStatus(CancellationToken token)
    {
        bool wireless = NetworkInterface.GetAllNetworkInterfaces().Any(n =>
            n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211);
        string ssid = "";
        try
        {
            var info = new ProcessStartInfo("netsh", "wlan show interfaces")
            {
                RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true
            };
            using var process = Process.Start(info);
            if (process != null)
            {
                string output = await process.StandardOutput.ReadToEndAsync(token);
                await process.WaitForExitAsync(token);
                foreach (string line in output.Split('\n'))
                {
                    string trimmed = line.Trim();
                    if (trimmed.StartsWith("SSID", StringComparison.OrdinalIgnoreCase) && !trimmed.StartsWith("BSSID", StringComparison.OrdinalIgnoreCase))
                    {
                        int colon = trimmed.IndexOf(':');
                        if (colon > 0) ssid = trimmed[(colon + 1)..].Trim();
                    }
                }
            }
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException) { }
        if (!wireless) return "This PC is not connected to Wi-Fi.";
        return ssid.Length > 0 ? $"Connected to Wi-Fi “{ssid}”." : "Connected to Wi-Fi.";
    }

    static string LocalAddresses()
    {
        var addresses = new List<string>();
        foreach (var network in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (network.OperationalStatus != OperationalStatus.Up || network.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
            foreach (var unicast in network.GetIPProperties().UnicastAddresses)
            {
                if (unicast.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                string text = unicast.Address.ToString();
                if (text.StartsWith("169.254.", StringComparison.Ordinal)) continue;
                addresses.Add(text);
            }
        }
        return addresses.Count == 0 ? "No network address was found." : "Your IP address is " + string.Join(", ", addresses.Distinct()) + ".";
    }

    static string DiskSpace()
    {
        var parts = new List<string>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            if (!drive.IsReady || drive.DriveType != DriveType.Fixed) continue;
            parts.Add($"{drive.Name.TrimEnd('\\')} {Bytes(drive.AvailableFreeSpace)} free of {Bytes(drive.TotalSize)}");
        }
        return parts.Count == 0 ? "No fixed drive was found." : "Disk space: " + string.Join("; ", parts) + ".";
    }

    /// Bytes as a short size: 512 B, 34.2 KB, 1.4 GB, 2.1 TB.
    public static string Bytes(double bytes)
    {
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        int unit = 0;
        while (bytes >= 1024 && unit < units.Length - 1) { bytes /= 1024; unit++; }
        return unit == 0 ? $"{bytes:0} B" : $"{bytes:0.#} {units[unit]}";
    }

    static string MemoryUse()
    {
        var status = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref status)) return "Memory use could not be read.";
        double total = status.ullTotalPhys, available = status.ullAvailPhys, used = total - available;
        return $"{Bytes(used)} of memory in use ({used * 100 / total:0}% of {Bytes(total)}).";
    }

    static bool TryBrightness(out uint low, out uint current, out uint high)
    {
        low = current = high = 0;
        var handle = GetForegroundWindow();
        var monitor = MonitorFromWindow(handle == 0 ? GetDesktopWindow() : handle, MONITOR_DEFAULTTOPRIMARY);
        if (monitor == 0) return false;
        if (!GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, out uint count) || count == 0) return false;
        var monitors = new PHYSICAL_MONITOR[count];
        if (!GetPhysicalMonitorsFromHMONITOR(monitor, count, monitors)) return false;
        try
        {
            foreach (var physical in monitors)
                if (GetMonitorBrightness(physical.hPhysicalMonitor, out low, out current, out high)) return true;
            return false;
        }
        finally
        {
            foreach (var physical in monitors) DestroyPhysicalMonitor(physical.hPhysicalMonitor);
        }
    }

    static void SetBrightness(uint percentOfRange)
    {
        var handle = GetForegroundWindow();
        var monitor = MonitorFromWindow(handle == 0 ? GetDesktopWindow() : handle, MONITOR_DEFAULTTOPRIMARY);
        if (!GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, out uint count) || count == 0) return;
        var monitors = new PHYSICAL_MONITOR[count];
        if (!GetPhysicalMonitorsFromHMONITOR(monitor, count, monitors)) return;
        try
        {
            foreach (var physical in monitors)
                if (GetMonitorBrightness(physical.hPhysicalMonitor, out _, out _, out _))
                {
                    SetMonitorBrightness((int)physical.hPhysicalMonitor, percentOfRange);
                    return;
                }
        }
        finally
        {
            foreach (var physical in monitors) DestroyPhysicalMonitor(physical.hPhysicalMonitor);
        }
    }

    // ── power and media ────────────────────────────────────────────────────────────────────────

    static string Power(Step step)
    {
        switch (step.Text)
        {
            case "shutdown":
                Shutdown("/s /t 0");
                return "Shutting down";
            case "restart":
                Shutdown("/r /t 0");
                return "Restarting";
            case "cancel-shutdown":
                Shutdown("/a");
                return "Shutdown cancelled";
            default:
                throw new UserIssue("Unknown power command.");
        }
    }

    static void Shutdown(string arguments)
    {
        using var process = Process.Start(new ProcessStartInfo("shutdown.exe", arguments)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true
        });
        process?.WaitForExit(4000);
    }

    static string Media(Step step)
    {
        byte key = step.Text switch
        {
            "next" => 0xB0, "previous" => 0xB1, "stop" => 0xB2, _ => 0xB3
        };
        keybd_event(key, 0, 0, 0);
        keybd_event(key, 0, 2, 0);
        return step.Text switch
        {
            "next" => "Next track",
            "previous" => "Previous track",
            "stop" => "Stopped",
            _ => "Play and pause"
        };
    }

    // ── timers, alarms, stopwatch, reminders ───────────────────────────────────────────────────

    sealed record Pending(string Label, string Message, System.Threading.Timer Handle);

    static readonly List<Pending> PendingTimers = new();
    static readonly object TimerGate = new();
    static readonly Stopwatch Watch = new();

    static string Timer(Step step)
    {
        switch (step.Text)
        {
            case "timer":
            {
                double seconds = step.Values?[0] ?? 0;
                return Schedule(seconds, "Timer", "Time's up. Your timer is done.", $"{Describe(seconds)} timer set");
            }
            case "alarm":
            {
                double seconds = step.Values?[0] ?? 0;
                var at = DateTime.Now.AddSeconds(seconds);
                return Schedule(seconds, "Alarm", $"Alarm. It's {at:h:mm tt}.", $"Alarm set for {at:h:mm tt}");
            }
            case "stopwatch-start":
                Watch.Restart();
                return "Stopwatch started";
            case "stopwatch-stop":
            {
                if (!Watch.IsRunning) return "The stopwatch is not running.";
                Watch.Stop();
                return $"Stopwatch stopped at {Elapsed()}";
            }
            case "stopwatch-read":
                return Watch.IsRunning || Watch.Elapsed > TimeSpan.Zero ? $"Stopwatch: {Elapsed()}" : "The stopwatch is not running.";
            case "cancel":
            {
                int cancelled;
                lock (TimerGate)
                {
                    cancelled = PendingTimers.Count;
                    foreach (var pending in PendingTimers) pending.Handle.Dispose();
                    PendingTimers.Clear();
                }
                return cancelled == 0 ? "No timers to cancel." : $"Cancelled {cancelled} timer{(cancelled == 1 ? "" : "s")}";
            }
            default:
                throw new UserIssue("Unknown timer command.");
        }
    }

    static string Elapsed()
    {
        var elapsed = Watch.Elapsed;
        if (elapsed.TotalHours >= 1) return $"{(int)elapsed.TotalHours}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";
        return elapsed.TotalMinutes >= 1 ? $"{elapsed.Minutes} minute{(elapsed.Minutes == 1 ? "" : "s")} {elapsed.Seconds} second{(elapsed.Seconds == 1 ? "" : "s")}"
            : $"{elapsed.TotalSeconds:0.#} seconds";
    }

    static string Describe(double seconds)
    {
        if (seconds >= 3600 && seconds % 3600 == 0) return $"{(int)(seconds / 3600)} hour{(seconds == 3600 ? "" : "s")}";
        if (seconds >= 60 && seconds % 60 == 0) return $"{(int)(seconds / 60)} minute{(seconds == 60 ? "" : "s")}";
        return $"{seconds:0} second{(seconds == 1 ? "" : "s")}";
    }

    static string Schedule(double seconds, string title, string message, string confirmation)
    {
        if (seconds <= 0) throw new UserIssue("Say how long, such as “set a timer for 5 minutes”.");
        var pending = new Pending(title, message, null!);
        var handle = new System.Threading.Timer(_ => Ring(pending), null, TimeSpan.FromSeconds(seconds), Timeout.InfiniteTimeSpan);
        var entry = pending with { Handle = handle };
        lock (TimerGate)
        {
            PendingTimers.RemoveAll(item => !item.Handle.Change(Timeout.Infinite, Timeout.Infinite));
            PendingTimers.Add(entry);
        }
        return confirmation;
    }

    static void Ring(Pending pending)
    {
        lock (TimerGate) PendingTimers.RemoveAll(item => ReferenceEquals(item.Handle, pending.Handle));
        try
        {
            LocalActions.Speak?.Invoke(pending.Message);
            Chime();
            Forms.NotifyIcon? icon = null;
            try
            {
                icon = new Forms.NotifyIcon { Icon = System.Drawing.SystemIcons.Information, Visible = true, Text = "Airglide" };
                icon.ShowBalloonTip(8000, $"Airglide · {pending.Label}", pending.Message, Forms.ToolTipIcon.Info);
                Thread.Sleep(8500);
            }
            finally { icon?.Dispose(); }
        }
        catch (Exception) { }
    }

    static void Chime()
    {
        try
        {
            var format = new NAudio.Wave.WaveFormat(22050, 16, 1);
            using var stream = new MemoryStream();
            using (var writer = new NAudio.Wave.WaveFileWriter(new NAudio.Utils.IgnoreDisposeStream(stream), format))
            {
                for (int i = 0; i < format.SampleRate * 2; i++)
                {
                    double t = (double)i / format.SampleRate;
                    double envelope = Math.Min(1, t * 40) * Math.Max(0, 1 - t / 2);
                    writer.WriteSample((float)(envelope * 0.35 * Math.Sin(2 * Math.PI * (t < 0.25 ? 880 : 1175) * t)));
                }
            }
            Speaker.Play(stream.ToArray(), null, CancellationToken.None).GetAwaiter().GetResult();
        }
        catch (Exception) { }
    }

    static string Reminder(Step step)
    {
        double seconds = step.Values?[0] ?? 0;
        string text = step.Title;
        return Schedule(seconds, "Reminder", "Reminder: " + text, $"Reminder set: {text}");
    }

    // ── notes and the todo list ────────────────────────────────────────────────────────────────

    static string NotesPath => Path.Combine(Tools.AirglideOutputFolder(), "Notes.md");
    static string TodoPath => Path.Combine(Tools.AirglideOutputFolder(), "Todo.txt");

    static string Note(Step step)
    {
        switch (step.Text)
        {
            case "append":
                File.AppendAllText(NotesPath, $"- {DateTime.Now:yyyy-MM-dd HH:mm} — {step.Title}\n");
                return "Saved to your notes";
            case "clipboard":
            {
                string text = ClipboardTextNow() ?? throw new UserIssue("The clipboard is empty.");
                File.AppendAllText(NotesPath, $"- {DateTime.Now:yyyy-MM-dd HH:mm} — {text.Replace("\r\n", " ")}\n");
                return "Saved the clipboard to your notes";
            }
            case "read":
            {
                if (!File.Exists(NotesPath)) return "Your notes are empty.";
                string all = File.ReadAllText(NotesPath).Trim();
                if (all.Length == 0) return "Your notes are empty.";
                LocalActions.Speak?.Invoke(all);
                return "Reading your notes aloud";
            }
            default:
                throw new UserIssue("Unknown note command.");
        }
    }

    static string Todo(Step step)
    {
        var lines = File.Exists(TodoPath) ? File.ReadAllLines(TodoPath).Where(line => line.Trim().Length > 0).ToList() : new List<string>();
        switch (step.Text)
        {
            case "add":
                if (!lines.Any(line => line.EndsWith("] " + step.Title, StringComparison.OrdinalIgnoreCase)))
                    lines.Add("- [ ] " + step.Title);
                File.WriteAllLines(TodoPath, lines);
                return $"Added to your todo list: {step.Title}";
            case "list":
            {
                if (lines.Count == 0) return "Your todo list is empty.";
                return "Todo list:\n" + string.Join("\n", lines);
            }
            case "done":
            {
                int index = lines.FindIndex(line => line.Contains(step.Title, StringComparison.OrdinalIgnoreCase));
                if (index < 0) return $"“{step.Title}” is not on your todo list.";
                lines[index] = "- [x] " + lines[index].Replace("- [ ] ", "").Replace("- [x] ", "");
                File.WriteAllLines(TodoPath, lines);
                return $"Marked done: {step.Title}";
            }
            case "clear":
                File.WriteAllLines(TodoPath, Array.Empty<string>());
                return "Cleared your todo list";
            default:
                throw new UserIssue("Unknown todo command.");
        }
    }

    // ── the clipboard ──────────────────────────────────────────────────────────────────────────

    static string? ClipboardTextNow()
    {
        string? text = null;
        var thread = new Thread(() =>
        {
            try { text = Forms.Clipboard.GetText(); }
            catch (Exception) { }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join(TimeSpan.FromSeconds(3));
        return text;
    }

    static bool SetClipboardText(string text)
    {
        bool ok = false;
        var thread = new Thread(() =>
        {
            try
            {
                Forms.Clipboard.SetText(text);
                ok = true;
            }
            catch (Exception) { }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join(TimeSpan.FromSeconds(3));
        return ok;
    }

    static string ClipboardRead(Step step)
    {
        string text = ClipboardTextNow() ?? "";
        if (text.Trim().Length == 0) return "The clipboard is empty.";
        if (step.Text == "read-aloud")
        {
            LocalActions.Speak?.Invoke(text);
            return "Reading the clipboard aloud";
        }
        if (step.Text == "words") return $"{CountWords(text)} word{(CountWords(text) == 1 ? "" : "s")} on the clipboard.";
        if (step.Text == "characters") return $"{text.Length} character{(text.Length == 1 ? "" : "s")} on the clipboard.";
        string shown = text.Length > 2000 ? text[..2000] + "…" : text;
        return shown;
    }

    static int CountWords(string text) =>
        text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

    static string ClipboardText(Step step)
    {
        string text = ClipboardTextNow() ?? "";
        if (text.Length == 0) return "The clipboard is empty.";
        string changed = LocalActions.Transform(step.Text, text);
        if (!SetClipboardText(changed)) return "The clipboard could not be changed.";
        return step.Text switch
        {
            "upper" => "Clipboard in capitals",
            "lower" => "Clipboard in lowercase",
            "title" => "Clipboard in title case",
            "sort" => "Clipboard lines sorted",
            "dedupe" => "Duplicate lines removed from the clipboard",
            "reverse" => "Clipboard lines reversed",
            _ => "Clipboard changed"
        };
    }

    // ── files ──────────────────────────────────────────────────────────────────────────────────

    static async Task<string> Files(Step step, CancellationToken token)
    {
        switch (step.Text)
        {
            case "open-airglide":
                Open(Tools.AirglideOutputFolder());
                return "Opened the Airglide folder";
            case "open-folder":
            {
                string path = KnownFolder(step.Title) ?? throw new UserIssue("That folder was not found.");
                if (!Directory.Exists(path)) throw new UserIssue("That folder was not found.");
                Open(path);
                return "Opened " + step.Title;
            }
            case "find":
                return await FindFile(step.Title, token);
            case "size":
                return await FolderSize(step.Title, token);
            case "mkdir":
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string path = Path.Combine(desktop, step.Title);
                if (Directory.Exists(path)) return $"“{step.Title}” is already on the Desktop.";
                Directory.CreateDirectory(path);
                return $"Created “{step.Title}” on the Desktop";
            }
            default:
                throw new UserIssue("Unknown file command.");
        }
    }

    static string? KnownFolder(string name) => name.ToLowerInvariant() switch
    {
        "downloads" => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
        "desktop" => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        "documents" => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        "pictures" => Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        "music" => Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
        "videos" => Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
        "airglide" => Tools.AirglideOutputFolder(),
        _ => Directory.Exists(name) ? name : null
    };

    static void Open(string path)
    {
        using var process = Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
    }

    static async Task<string> FindFile(string name, CancellationToken token)
    {
        string query = name.Trim().Trim('"');
        if (query.Length == 0) throw new UserIssue("Say the name of the file to find.");
        var roots = new[]
        {
            KnownFolder("downloads"), KnownFolder("desktop"), KnownFolder("documents"), KnownFolder("pictures"), KnownFolder("airglide")
        }.Where(folder => folder != null && Directory.Exists(folder)).Select(folder => folder!).Distinct().ToArray();
        string? found = await Task.Run(() =>
        {
            foreach (string root in roots)
            {
                try
                {
                    foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                    {
                        token.ThrowIfCancellationRequested();
                        if (Path.GetFileName(file).Contains(query, StringComparison.OrdinalIgnoreCase)) return file;
                    }
                }
                catch (Exception error) when (error is UnauthorizedAccessException or IOException) { }
            }
            return null;
        }, token);
        if (found == null) throw new UserIssue($"No file called “{query}” was found in Downloads, Desktop, Documents, Pictures or the Airglide folder.");
        FileReveal.Select(found);
        return "Found " + Path.GetFileName(found);
    }

    static async Task<string> FolderSize(string name, CancellationToken token)
    {
        string path = KnownFolder(name) ?? throw new UserIssue($"There is no folder called “{name}” in the usual places.");
        if (!Directory.Exists(path)) throw new UserIssue($"There is no folder called “{name}” in the usual places.");
        var (bytes, files) = await Task.Run(() =>
        {
            long total = 0, count = 0;
            try
            {
                foreach (string file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                {
                    token.ThrowIfCancellationRequested();
                    try { total += new FileInfo(file).Length; count++; }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
                }
            }
            catch (Exception error) when (error is UnauthorizedAccessException or IOException) { }
            return (total, count);
        }, token);
        return $"{Path.GetFileName(path)} holds {Bytes(bytes)} in {files} file{(files == 1 ? "" : "s")}.";
    }

    static string Recycle(Step step)
    {
        if (step.Text == "open")
        {
            using var process = Process.Start(new ProcessStartInfo("explorer.exe", "shell:RecycleBinFolder") { UseShellExecute = true });
            return "Opened the Recycle Bin";
        }
        SHEmptyRecycleBin(0, null, 7);
        return "Emptied the Recycle Bin";
    }

    // ── the web ────────────────────────────────────────────────────────────────────────────────

    static string Web(Step step)
    {
        string url = step.Text switch
        {
            "open" => step.Title,
            "search" => "https://www.google.com/search?q=" + Uri.EscapeDataString(step.Title),
            "youtube" => "https://www.youtube.com/results?search_query=" + Uri.EscapeDataString(step.Title),
            "maps" => "https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString(step.Title),
            _ => throw new UserIssue("Unknown web command.")
        };
        using var process = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        return step.Text switch
        {
            "search" => $"Searching the web for “{step.Title}”",
            "youtube" => $"Searching YouTube for “{step.Title}”",
            "maps" => $"Showing “{step.Title}” on the map",
            _ => "Opened " + step.Title
        };
    }

    // ── this PC's own facts ────────────────────────────────────────────────────────────────────

    static string Info(Step step)
    {
        switch (step.Text)
        {
            case "user":
                return $"You are signed in as {Environment.UserDomainName}\\{Environment.UserName}.";
            case "host":
                return $"This PC is called {Environment.MachineName}.";
            case "top":
            {
                var top = Process.GetProcesses()
                    .Select(process =>
                    {
                        try { return (process.ProcessName, Memory: process.WorkingSet64); }
                        catch (Exception) { return (process.ProcessName, Memory: 0L); }
                        finally { process.Dispose(); }
                    })
                    .Where(item => item.Memory > 0)
                    .OrderByDescending(item => item.Memory)
                    .Take(5)
                    .Select(item => $"{item.ProcessName} {Bytes(item.Memory)}");
                return "Using the most memory: " + string.Join(", ", top) + ".";
            }
            default:
                throw new UserIssue("Unknown info command.");
        }
    }

    // ── Win32 ──────────────────────────────────────────────────────────────────────────────────

    static readonly Forms.Screen[] Screens = Forms.Screen.AllScreens;

    static nint Foreground()
    {
        var window = GetForegroundWindow();
        return window != 0 && PidOf(window) == Environment.ProcessId ? 0 : window;
    }

    static int PidOf(nint window)
    {
        GetWindowThreadProcessId(window, out int pid);
        return pid;
    }

    static string TitleOf(nint window)
    {
        int length = GetWindowTextLength(window);
        if (length <= 0) return "the window";
        var builder = new StringBuilder(length + 1);
        GetWindowText(window, builder, builder.Capacity);
        return "“" + builder + "”";
    }

    static void ToggleDesktop()
    {
        try
        {
            var type = Type.GetTypeFromProgID("Shell.Application");
            if (type == null) return;
            dynamic shell = Activator.CreateInstance(type)!;
            shell.ToggleDesktop();
            Marshal.ReleaseComObject(shell);
        }
        catch (Exception) { }
    }

    static void Chord(params byte[] keys)
    {
        foreach (byte key in keys) keybd_event(key, 0, 0, 0);
        for (int i = keys.Length - 1; i >= 0; i--) keybd_event(keys[i], 0, 2, 0);
    }

    const byte VK_TAB = 0x09, VK_MENU = 0x12, VK_LSHIFT = 0xA0, VK_LWIN = 0x5B, VK_F11 = 0x7A;
    const int SW_RESTORE = 9, SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010, WM_CLOSE = 0x0010;
    const uint MONITOR_DEFAULTTOPRIMARY = 1;

    delegate bool EnumWindowsProc(nint window, nint parameter);

    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern nint GetDesktopWindow();
    [DllImport("user32.dll")] static extern bool ShowWindow(nint window, int command);
    [DllImport("user32.dll")] static extern bool IsZoomed(nint window);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint window, nint insertAfter, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint window, out RECT rect);
    [DllImport("user32.dll")] static extern bool PostMessage(nint window, uint message, nint wParam, nint lParam);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc callback, nint parameter);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(nint window, StringBuilder text, int count);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextLength(nint window);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint window, out int pid);
    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, nint extra);
    [DllImport("user32.dll")] static extern bool LockWorkStation();
    [DllImport("user32.dll")] static extern nint MonitorFromWindow(nint window, uint flags);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX status);
    [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(nint monitor, out uint count);
    [DllImport("dxva2.dll")] static extern bool GetPhysicalMonitorsFromHMONITOR(nint monitor, uint count, [Out] PHYSICAL_MONITOR[] monitors);
    [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(nint monitor, out uint min, out uint current, out uint max);
    [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(nint monitor, uint level);
    [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitor(nint monitor);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern uint SHEmptyRecycleBin(nint window, string? root, uint flags);

    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PHYSICAL_MONITOR
    {
        public nint hPhysicalMonitor;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szPhysicalMonitorDescription;
    }
}

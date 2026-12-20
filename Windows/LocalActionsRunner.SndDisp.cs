using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace Airglide;

/// Carries out the sound, display and power-extra commands of the snddisp and displayset areas:
/// per-app volume and mute, audio devices, screen resolution and displays, hibernation, turning
/// the screen off, a sleep timer and keeping the PC awake.
static partial class LocalActionsRunner
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void RegisterSndDispRunner()
    {
        RegisterArea("snddisp", RunSndDisp);
        RegisterArea("displayset", RunSndDisp);
        ReviewLine.RegisterKind("snddisp", ActionEffect.Harmless);
        ReviewLine.RegisterKind("displayset", ActionEffect.ChangesContent, "it changes the display");
    }

    static Task<string> RunSndDisp(Step step, Desktop? desktop, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        return Task.FromResult(SndDisp(step));
    }

    static string SndDisp(Step step)
    {
        switch (step.Text)
        {
            case "app-volume": return SetAppVolume(step);
            case "app-mute": return MuteApp(step);
            case "app-volume-get": return GetAppVolume(step);
            case "audio-devices": return ListAudioDevices();
            case "audio-default": return DefaultAudioDevice();
            case "resolution-get": return GetResolution();
            case "resolution-set": return SetResolution(step);
            case "display-list": return ListDisplays();
            case "hibernate": return SndDispHibernate();
            case "screen-off": return SndDispScreenOff();
            case "sleep-timer": return SndDispSleepTimer(step);
            case "keep-awake": return SndDispKeepAwake(step);
            case "keep-awake-stop": return SndDispStopKeepAwake();
            default: throw new UserIssue("Unknown sound or display command.");
        }
    }

    // ── per-app volume and mute ───────────────────────────────────────────────────────────────

    static string SetAppVolume(Step step)
    {
        string app = step.Title ?? "";
        double level = Math.Clamp(step.Values is { Length: > 0 } values ? values[0] : 50, 0, 100) / 100;
        using var device = DefaultOutput();
        if (device == null) throw new UserIssue("No audio output was found.");
        var sessions = SndDispSessions(device, app);
        if (sessions.Count == 0) throw new UserIssue($"{SndDispName(app)} is not playing any audio.");
        int applied = 0;
        foreach (var session in sessions)
        {
            try
            {
                var volume = session.SimpleAudioVolume;
                if (volume == null) continue;
                volume.Volume = (float)level;
                volume.Mute = false;
                applied++;
            }
            catch (COMException) { }
        }
        if (applied == 0) throw new UserIssue($"{SndDispName(app)} is not playing any audio.");
        return $"{SndDispName(app)} volume {Percent(level)}";
    }

    static string MuteApp(Step step)
    {
        string app = step.Title ?? "";
        bool muted = step.Values is not { Length: > 0 } values || values[0] != 0;
        using var device = DefaultOutput();
        if (device == null) throw new UserIssue("No audio output was found.");
        var sessions = SndDispSessions(device, app);
        if (sessions.Count == 0) throw new UserIssue($"{SndDispName(app)} is not playing any audio.");
        int applied = 0;
        foreach (var session in sessions)
        {
            try
            {
                var volume = session.SimpleAudioVolume;
                if (volume == null) continue;
                volume.Mute = muted;
                applied++;
            }
            catch (COMException) { }
        }
        if (applied == 0) throw new UserIssue($"{SndDispName(app)} is not playing any audio.");
        return muted ? $"{SndDispName(app)} muted" : $"{SndDispName(app)} unmuted";
    }

    static string GetAppVolume(Step step)
    {
        string app = step.Title ?? "";
        using var device = DefaultOutput();
        if (device == null) throw new UserIssue("No audio output was found.");
        var sessions = SndDispSessions(device, app);
        if (sessions.Count == 0) throw new UserIssue($"{SndDispName(app)} is not playing any audio.");
        try
        {
            var volume = sessions[0].SimpleAudioVolume;
            if (volume == null) throw new UserIssue($"{SndDispName(app)} is not playing any audio.");
            return volume.Mute
                ? $"{SndDispName(app)} is muted."
                : $"{SndDispName(app)} volume is {Percent(volume.Volume)}.";
        }
        catch (COMException)
        {
            throw new UserIssue($"{SndDispName(app)} is not playing any audio.");
        }
    }

    static string SndDispName(string app)
    {
        string name = (app ?? "").Trim();
        if (name.Length == 0) return "That app";
        return char.ToUpperInvariant(name[0]) + name[1..];
    }

    static List<AudioSessionControl> SndDispSessions(MMDevice device, string app)
    {
        var found = new List<AudioSessionControl>();
        string wanted = (app ?? "").Trim();
        if (wanted.Length == 0) return found;
        try
        {
            var manager = device.AudioSessionManager;
            manager.RefreshSessions();
            var sessions = manager.Sessions;
            int count = sessions.Count;
            for (int i = 0; i < count; i++)
            {
                AudioSessionControl? session;
                try { session = sessions[i]; }
                catch (Exception) { continue; }
                if (session == null) continue;
                try
                {
                    if (session.State == AudioSessionState.AudioSessionStateExpired) continue;
                    if (SndDispSessionMatches(session, wanted)) found.Add(session);
                }
                catch (Exception) { }
            }
        }
        catch (Exception error) when (error is COMException or InvalidOperationException or UnauthorizedAccessException) { }
        return found;
    }

    static bool SndDispSessionMatches(AudioSessionControl session, string app)
    {
        string wanted = app.Trim();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            wanted, wanted.Replace(" ", ""), ProcessNameFor(wanted)
        };
        foreach (string suffix in new[] { " gx", " browser", " app", " desktop" })
        {
            if (!wanted.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) || wanted.Length <= suffix.Length) continue;
            string shorter = wanted[..^suffix.Length].Trim();
            names.Add(shorter);
            names.Add(shorter.Replace(" ", ""));
            names.Add(ProcessNameFor(shorter));
        }
        try
        {
            int pid = (int)session.GetProcessID;
            if (pid > 0)
            {
                using var process = Process.GetProcessById(pid);
                string processName = process.ProcessName ?? "";
                if (processName.Length > 0 && names.Contains(processName)) return true;
            }
        }
        catch (Exception) { }
        string display = "";
        try { display = session.DisplayName ?? ""; }
        catch (Exception) { }
        if (display.Length > 0)
        {
            if (names.Contains(display)) return true;
            if (!display.StartsWith("@", StringComparison.Ordinal))
            {
                string stem = Path.GetFileNameWithoutExtension(display);
                if (stem.Length > 0 && names.Contains(stem)) return true;
            }
            if (display.IndexOf(wanted, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        }
        return false;
    }

    // ── audio devices ─────────────────────────────────────────────────────────────────────────

    static string ListAudioDevices()
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            string? defaultName = null;
            try
            {
                using var current = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                defaultName = current?.FriendlyName;
            }
            catch (Exception error) when (error is COMException or InvalidOperationException or NullReferenceException) { }
            var collection = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
            var names = new List<string>();
            for (int i = 0; i < collection.Count; i++)
            {
                MMDevice? device = null;
                try
                {
                    device = collection[i];
                    if (device == null || device.State != DeviceState.Active) continue;
                    string name = device.FriendlyName ?? "";
                    if (name.Length == 0) continue;
                    bool isDefault = defaultName != null && string.Equals(name, defaultName, StringComparison.OrdinalIgnoreCase);
                    names.Add(isDefault ? $"{name} (default)" : name);
                }
                catch (COMException) { }
                finally { device?.Dispose(); }
            }
            if (names.Count == 0) throw new UserIssue("No audio output devices were found.");
            return "Audio outputs: " + string.Join(", ", names) + ".";
        }
        catch (Exception error) when (error is COMException or InvalidOperationException)
        {
            throw new UserIssue("No audio output devices were found.");
        }
    }

    static string DefaultAudioDevice()
    {
        using var device = DefaultOutput();
        if (device == null) throw new UserIssue("No audio output was found.");
        try
        {
            return $"The default audio output is {device.FriendlyName}.";
        }
        catch (COMException)
        {
            throw new UserIssue("No audio output was found.");
        }
    }

    // ── displays and resolution ───────────────────────────────────────────────────────────────

    static string GetResolution()
    {
        var screen = Forms.Screen.PrimaryScreen;
        if (screen == null) throw new UserIssue("This display could not be read.");
        var bounds = screen.Bounds;
        double scale = SndDispDpi() / 96.0;
        int percent = (int)Math.Round(scale * 100);
        return percent == 100
            ? $"Screen resolution is {bounds.Width}x{bounds.Height}."
            : $"Screen resolution is {bounds.Width}x{bounds.Height} at {percent}% scaling.";
    }

    static int SndDispDpi()
    {
        try
        {
            uint dpi = GetDpiForSystem();
            if (dpi > 0) return (int)dpi;
        }
        catch (Exception error) when (error is EntryPointNotFoundException or DllNotFoundException) { }
        try
        {
            using var graphics = System.Drawing.Graphics.FromHwnd(0);
            return (int)Math.Round(graphics.DpiX);
        }
        catch (Exception) { return 96; }
    }

    static string SetResolution(Step step)
    {
        int width = (int)Math.Round(step.Values is { Length: > 0 } w ? w[0] : 0);
        int height = (int)Math.Round(step.Values is { Length: > 1 } h ? h[1] : 0);
        if (width < 320 || height < 200 || width > 10000 || height > 10000)
            throw new UserIssue("Say the resolution like 1920x1080.");
        var modes = SndDispModes();
        if (modes.Count == 0) throw new UserIssue("This display did not report any available resolutions.");
        var available = modes.Select(mode => (Width: mode.dmPelsWidth, Height: mode.dmPelsHeight)).Distinct().ToList();
        if (!available.Any(mode => mode.Width == width && mode.Height == height))
        {
            string sample = string.Join(", ", available
                .OrderByDescending(mode => (long)mode.Width * mode.Height)
                .Take(3)
                .Select(mode => $"{mode.Width}x{mode.Height}"));
            throw new UserIssue($"This display does not support {width}x{height}. Available modes include {sample}.");
        }
        var chosen = modes
            .Where(mode => mode.dmPelsWidth == width && mode.dmPelsHeight == height)
            .OrderByDescending(mode => mode.dmBitsPerPel)
            .ThenByDescending(mode => mode.dmDisplayFrequency)
            .First();
        chosen.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_BITSPERPEL;
        int result;
        try
        {
            result = ChangeDisplaySettingsEx(null, ref chosen, 0, CDS_UPDATEREGISTRY, 0);
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException)
        {
            throw new UserIssue("This display's resolution could not be changed.");
        }
        if (result == 0 || result == 1) return $"Screen resolution set to {width}x{height}";
        throw new UserIssue($"Windows would not change the resolution to {width}x{height}.");
    }

    static List<DEVMODE> SndDispModes()
    {
        var modes = new List<DEVMODE>();
        var mode = new DEVMODE { dmDeviceName = "", dmFormName = "" };
        mode.dmSize = (short)Marshal.SizeOf<DEVMODE>();
        for (int i = 0; i < 5000; i++)
        {
            if (!EnumDisplaySettings(null, i, ref mode)) break;
            if (mode.dmBitsPerPel >= 24 && mode.dmPelsWidth > 0 && mode.dmPelsHeight > 0) modes.Add(mode);
        }
        return modes;
    }

    static string ListDisplays()
    {
        var screens = Forms.Screen.AllScreens;
        if (screens == null || screens.Length == 0) throw new UserIssue("No displays were found.");
        var parts = new List<string>();
        foreach (var screen in screens)
        {
            var bounds = screen.Bounds;
            parts.Add($"{screen.DeviceName} {bounds.Width}x{bounds.Height}{(screen.Primary ? " (primary)" : "")}");
        }
        return "Displays: " + string.Join("; ", parts) + ".";
    }

    // ── power extras ──────────────────────────────────────────────────────────────────────────

    static string SndDispHibernate()
    {
        if (!Forms.Application.SetSuspendState(Forms.PowerState.Hibernate, false, false))
            throw new UserIssue("This PC could not hibernate.");
        return "Hibernating";
    }

    static string SndDispScreenOff()
    {
        SendMessage((nint)0xFFFF, WM_SYSCOMMAND, SC_MONITORPOWER, MONITOR_OFF);
        return "Screen off";
    }

    static System.Threading.Timer? SndDispSleepTimerHandle;

    static string SndDispSleepTimer(Step step)
    {
        double seconds = step.Values is { Length: > 0 } values ? values[0] : 0;
        if (seconds <= 0 || double.IsNaN(seconds) || double.IsInfinity(seconds))
            throw new UserIssue("Say how long, such as “sleep in 30 minutes”.");
        try
        {
            SndDispSleepTimerHandle?.Dispose();
            SndDispSleepTimerHandle = null;
            SndDispSleepTimerHandle = new System.Threading.Timer(_ =>
            {
                try
                {
                    SndDispSleepTimerHandle?.Dispose();
                    SndDispSleepTimerHandle = null;
                    Forms.Application.SetSuspendState(Forms.PowerState.Suspend, false, false);
                }
                catch (Exception) { }
            }, null, TimeSpan.FromSeconds(seconds), Timeout.InfiniteTimeSpan);
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new UserIssue("That sleep timer is too long.");
        }
        return $"Sleeping in {Describe(seconds)}";
    }

    static CancellationTokenSource? SndDispKeepAwakeCancel;
    static readonly object SndDispKeepAwakeGate = new();

    static string SndDispKeepAwake(Step step)
    {
        double seconds = step.Values is { Length: > 0 } values ? values[0] : 0;
        if (seconds <= 0 || double.IsNaN(seconds) || double.IsInfinity(seconds))
            throw new UserIssue("Say how long, such as “keep the pc awake for 2 hours”.");
        lock (SndDispKeepAwakeGate)
        {
            SndDispReleaseKeepAwake();
            var cancel = new CancellationTokenSource();
            SndDispKeepAwakeCancel = cancel;
            var wait = cancel.Token.WaitHandle;
            var thread = new Thread(() =>
            {
                SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED);
                try { wait.WaitOne(TimeSpan.FromSeconds(seconds)); }
                catch (Exception) { }
                finally { SetThreadExecutionState(ES_CONTINUOUS); }
            })
            {
                IsBackground = true,
                Name = "Airglide keep awake"
            };
            thread.Start();
        }
        return $"Keeping this PC awake for {Describe(seconds)}";
    }

    static string SndDispStopKeepAwake()
    {
        lock (SndDispKeepAwakeGate)
        {
            if (SndDispKeepAwakeCancel == null) return "This PC is not being kept awake.";
            SndDispReleaseKeepAwake();
        }
        return "Stopped keeping this PC awake";
    }

    static void SndDispReleaseKeepAwake()
    {
        var cancel = SndDispKeepAwakeCancel;
        SndDispKeepAwakeCancel = null;
        if (cancel == null) return;
        try { cancel.Cancel(); }
        catch (ObjectDisposedException) { }
        cancel.Dispose();
    }

    // ── Win32 ──────────────────────────────────────────────────────────────────────────────────

    const uint WM_SYSCOMMAND = 0x0112;
    const int SC_MONITORPOWER = 0xF170, MONITOR_OFF = 2;
    const int DM_BITSPERPEL = 0x40000, DM_PELSWIDTH = 0x80000, DM_PELSHEIGHT = 0x100000;
    const uint CDS_UPDATEREGISTRY = 0x00000001;
    const uint ES_CONTINUOUS = 0x80000000, ES_SYSTEM_REQUIRED = 0x00000001;

    [DllImport("user32.dll")] static extern nint SendMessage(nint window, uint message, nint wParam, nint lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool EnumDisplaySettings(string? deviceName, int modeNum, ref DEVMODE devMode);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int ChangeDisplaySettingsEx(string? deviceName, ref DEVMODE devMode, nint hwnd, uint flags, nint lParam);
    [DllImport("user32.dll")] static extern uint GetDpiForSystem();
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion;
        public short dmDriverVersion;
        public short dmSize;
        public short dmDriverExtra;
        public int dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public int dmDisplayOrientation;
        public int dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel;
        public int dmPelsWidth;
        public int dmPelsHeight;
        public int dmDisplayFlags;
        public int dmDisplayFrequency;
        public int dmICMMethod;
        public int dmICMIntent;
        public int dmMediaType;
        public int dmDitherType;
        public int dmReserved1;
        public int dmReserved2;
        public int dmPanningWidth;
        public int dmPanningHeight;
    }
}

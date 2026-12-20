using System.Globalization;

namespace Airglide;

/// Apps and processes: restart, quit and force-quit an app, ask whether one is running, list what is
/// running, find what is using the most CPU, which app is in front, its version, path, uptime, whether
/// it is responding, its install folder, its window count, and starting a known app.
/// Three kinds: "apps" (Harmless: looks and starts), "appsedit" (ChangesContent: narrated restart/quit),
/// "appskill" (Risky: force-closes an app).
static partial class LocalActions
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void RegisterAppsArea()
    {
        RegisterArea("apps", "Checking apps", ParseApps);
        RegisterArea("appsedit", "Working with apps", static _ => null);
        RegisterArea("appskill", "Force-quitting an app", static _ => null);
    }

    /// Spoken names and aliases for the apps this area knows, to the name a Step carries.
    internal static readonly Dictionary<string, string> AppNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["chrome"] = "Chrome", ["google chrome"] = "Chrome",
        ["edge"] = "Edge", ["microsoft edge"] = "Edge", ["ms edge"] = "Edge",
        ["opera"] = "Opera", ["opera browser"] = "Opera",
        ["opera gx"] = "Opera GX", ["opera gx browser"] = "Opera GX",
        ["firefox"] = "Firefox", ["mozilla firefox"] = "Firefox",
        ["brave"] = "Brave", ["brave browser"] = "Brave",
        ["notepad"] = "Notepad",
        ["calculator"] = "Calculator", ["calc"] = "Calculator", ["windows calculator"] = "Calculator",
        ["paint"] = "Paint", ["ms paint"] = "Paint", ["microsoft paint"] = "Paint",
        ["explorer"] = "File Explorer", ["file explorer"] = "File Explorer", ["windows explorer"] = "File Explorer",
        ["word"] = "Word", ["microsoft word"] = "Word", ["ms word"] = "Word",
        ["excel"] = "Excel", ["microsoft excel"] = "Excel", ["ms excel"] = "Excel",
        ["outlook"] = "Outlook", ["microsoft outlook"] = "Outlook",
        ["spotify"] = "Spotify",
        ["discord"] = "Discord",
        ["steam"] = "Steam",
        ["code"] = "Visual Studio Code", ["vs code"] = "Visual Studio Code", ["vscode"] = "Visual Studio Code",
        ["visual studio code"] = "Visual Studio Code",
        ["terminal"] = "Terminal", ["windows terminal"] = "Terminal",
        ["cmd"] = "Command Prompt", ["command prompt"] = "Command Prompt"
    };

    /// Each known app's executable, the one the Windows half starts and looks for.
    internal static readonly Dictionary<string, string> AppExe = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Chrome"] = "chrome.exe",
        ["Edge"] = "msedge.exe",
        ["Opera"] = "opera.exe",
        ["Opera GX"] = "opera.exe",
        ["Firefox"] = "firefox.exe",
        ["Brave"] = "brave.exe",
        ["Notepad"] = "notepad.exe",
        ["Calculator"] = "calc.exe",
        ["Paint"] = "mspaint.exe",
        ["File Explorer"] = "explorer.exe",
        ["Word"] = "winword.exe",
        ["Excel"] = "excel.exe",
        ["Outlook"] = "outlook.exe",
        ["Spotify"] = "spotify.exe",
        ["Discord"] = "discord.exe",
        ["Steam"] = "steam.exe",
        ["Visual Studio Code"] = "Code.exe",
        ["Terminal"] = "wt.exe",
        ["Command Prompt"] = "cmd.exe"
    };

    /// The known app a spoken name means, or nothing when the words are not one of ours.
    static string? KnownAppName(string raw)
    {
        string name = Regex.Replace(raw.Trim(), @"\s+", " ");
        name = Regex.Replace(name, @"^(?:the|my|this|that)\s+", "", O);
        name = Regex.Replace(name, @"\s+(?:app|application|program)$", "", O);
        return AppNames.TryGetValue(name, out string? canonical) ? canonical : null;
    }

    static Step? ParseApps(string text)
    {
        if (restartApp.Match(text) is { Success: true } restart && KnownAppName(restart.Groups["app"].Value) is { } restartName)
            return Act("appsedit", "restart-app", restartName);
        if (forceQuitApp.Match(text) is { Success: true } force && KnownAppName(force.Groups["app"].Value) is { } forceName)
            return Act("appskill", "force-quit", forceName);
        if (quitApp.Match(text) is { Success: true } quit && KnownAppName(quit.Groups["app"].Value) is { } quitName)
            return Act("appsedit", "quit-app", quitName);
        if (startApp.Match(text) is { Success: true } start && KnownAppName(start.Groups["app"].Value) is { } startName)
            return Act("apps", "start-app", startName);
        if (focusedApp1.IsMatch(text) || focusedApp2.IsMatch(text) || focusedApp3.IsMatch(text) || focusedApp4.IsMatch(text))
            return Act("apps", "focused-app");
        if (listRunning1.IsMatch(text) || listRunning2.IsMatch(text) || listRunning3.IsMatch(text) || listRunning4.IsMatch(text))
            return Act("apps", "list-running");
        if (topCpu1.IsMatch(text) || topCpu2.IsMatch(text) || topCpu3.IsMatch(text) || topCpu4.IsMatch(text))
            return Act("apps", "top-cpu");
        if (appVersion1.Match(text) is { Success: true } version1 && KnownAppName(version1.Groups["app"].Value) is { } versionName1)
            return Act("apps", "app-version", versionName1);
        if (appVersion2.Match(text) is { Success: true } version2 && KnownAppName(version2.Groups["app"].Value) is { } versionName2)
            return Act("apps", "app-version", versionName2);
        if (appVersion3.Match(text) is { Success: true } version3 && KnownAppName(version3.Groups["app"].Value) is { } versionName3)
            return Act("apps", "app-version", versionName3);
        if (appVersion4.Match(text) is { Success: true } version4 && KnownAppName(version4.Groups["app"].Value) is { } versionName4)
            return Act("apps", "app-version", versionName4);
        if (appUptime1.Match(text) is { Success: true } uptime1 && KnownAppName(uptime1.Groups["app"].Value) is { } uptimeName1)
            return Act("apps", "app-uptime", uptimeName1);
        if (appUptime2.Match(text) is { Success: true } uptime2 && KnownAppName(uptime2.Groups["app"].Value) is { } uptimeName2)
            return Act("apps", "app-uptime", uptimeName2);
        if (appUptime3.Match(text) is { Success: true } uptime3 && KnownAppName(uptime3.Groups["app"].Value) is { } uptimeName3)
            return Act("apps", "app-uptime", uptimeName3);
        if (appUptime4.Match(text) is { Success: true } uptime4 && KnownAppName(uptime4.Groups["app"].Value) is { } uptimeName4)
            return Act("apps", "app-uptime", uptimeName4);
        if (appUptime5.Match(text) is { Success: true } uptime5 && KnownAppName(uptime5.Groups["app"].Value) is { } uptimeName5)
            return Act("apps", "app-uptime", uptimeName5);
        if (appResponding1.Match(text) is { Success: true } responding && KnownAppName(responding.Groups["app"].Value) is { } respondingName)
            return Act("apps", "app-responding", respondingName);
        if (isRunning1.Match(text) is { Success: true } running1 && KnownAppName(running1.Groups["app"].Value) is { } runningName1)
            return Act("apps", "is-running", runningName1);
        if (isRunning2.Match(text) is { Success: true } running2 && KnownAppName(running2.Groups["app"].Value) is { } runningName2)
            return Act("apps", "is-running", runningName2);
        if (isRunning3.Match(text) is { Success: true } running3 && KnownAppName(running3.Groups["app"].Value) is { } runningName3)
            return Act("apps", "is-running", runningName3);
        if (isRunning4.Match(text) is { Success: true } running4 && KnownAppName(running4.Groups["app"].Value) is { } runningName4)
            return Act("apps", "is-running", runningName4);
        if (appPath1.Match(text) is { Success: true } path1 && KnownAppName(path1.Groups["app"].Value) is { } pathName1)
            return Act("apps", "app-path", pathName1);
        if (appPath2.Match(text) is { Success: true } path2 && KnownAppName(path2.Groups["app"].Value) is { } pathName2)
            return Act("apps", "app-path", pathName2);
        if (appPath3.Match(text) is { Success: true } path3 && KnownAppName(path3.Groups["app"].Value) is { } pathName3)
            return Act("apps", "app-path", pathName3);
        if (appPath4.Match(text) is { Success: true } path4 && KnownAppName(path4.Groups["app"].Value) is { } pathName4)
            return Act("apps", "app-path", pathName4);
        if (appPath5.Match(text) is { Success: true } path5 && KnownAppName(path5.Groups["app"].Value) is { } pathName5)
            return Act("apps", "app-path", pathName5);
        if (appPath6.Match(text) is { Success: true } path6 && KnownAppName(path6.Groups["app"].Value) is { } pathName6)
            return Act("apps", "app-path", pathName6);
        if (openAppFolder1.Match(text) is { Success: true } folder1 && KnownAppName(folder1.Groups["app"].Value) is { } folderName1)
            return Act("apps", "open-app-folder", folderName1);
        if (openAppFolder2.Match(text) is { Success: true } folder2 && KnownAppName(folder2.Groups["app"].Value) is { } folderName2)
            return Act("apps", "open-app-folder", folderName2);
        if (openAppFolder3.Match(text) is { Success: true } folder3 && KnownAppName(folder3.Groups["app"].Value) is { } folderName3)
            return Act("apps", "open-app-folder", folderName3);
        if (openAppFolder4.Match(text) is { Success: true } folder4 && KnownAppName(folder4.Groups["app"].Value) is { } folderName4)
            return Act("apps", "open-app-folder", folderName4);
        if (openAppFolder5.Match(text) is { Success: true } folder5 && KnownAppName(folder5.Groups["app"].Value) is { } folderName5)
            return Act("apps", "open-app-folder", folderName5);
        if (openAppFolder6.Match(text) is { Success: true } folder6 && KnownAppName(folder6.Groups["app"].Value) is { } folderName6)
            return Act("apps", "open-app-folder", folderName6);
        if (openAppFolder7.Match(text) is { Success: true } folder7 && KnownAppName(folder7.Groups["app"].Value) is { } folderName7)
            return Act("apps", "open-app-folder", folderName7);
        if (openAppFolder8.Match(text) is { Success: true } folder8 && KnownAppName(folder8.Groups["app"].Value) is { } folderName8)
            return Act("apps", "open-app-folder", folderName8);
        if (openAppFolder9.Match(text) is { Success: true } folder9 && KnownAppName(folder9.Groups["app"].Value) is { } folderName9)
            return Act("apps", "open-app-folder", folderName9);
        if (windowCount1.Match(text) is { Success: true } count1 && KnownAppName(count1.Groups["app"].Value) is { } countName1)
            return Act("apps", "app-window-count", countName1);
        if (windowCount2.Match(text) is { Success: true } count2 && KnownAppName(count2.Groups["app"].Value) is { } countName2)
            return Act("apps", "app-window-count", countName2);
        if (windowCount3.Match(text) is { Success: true } count3 && KnownAppName(count3.Groups["app"].Value) is { } countName3)
            return Act("apps", "app-window-count", countName3);
        return null;
    }

    // ── restart, force-quit, quit, start ──────────────────────────────────────────────────────

    static readonly Regex restartApp = new(
        @"^(?:restart|reboot|reopen|relaunch|close and (?:re)?open|quit and (?:re)?open|close and restart)\s+(?:(?:the|my|this)\s+)?(?<app>.+?)(?:\s+(?:app|application|program))?\??$", O);

    static readonly Regex forceQuitApp = new(
        @"^(?:force[- ]?(?:quit|close|kill)|kill|terminate|end task|end)\s+(?:(?:the|my|this)\s+)?(?<app>.+?)(?:\s+(?:app|application|program))?\??$", O);

    static readonly Regex quitApp = new(
        @"^(?:quit|exit|close down|close|shut down|shutdown)\s+(?:(?:the|my|this)\s+)?(?<app>.+?)(?:\s+(?:app|application|program))?\??$", O);

    static readonly Regex startApp = new(
        @"^(?:start|launch)(?:\s+up)?\s+(?:(?:the|my|this)\s+)?(?<app>.+?)(?:\s+(?:app|application|program))?\??$", O);

    // ── which app is in front / what is running / what is using the CPU ───────────────────────

    static readonly Regex focusedApp1 = new(
        @"^(?:what|which)\s+(?:app|application|program|window|process)\s+(?:is|has)\s+(?:in\s+the\s+front|in\s+front|active|focused|in\s+focus|focus|in\s+the\s+foreground|in\s+foreground)\??$", O);

    static readonly Regex focusedApp2 = new(
        @"^(?:what|which)(?:'s|\s+is)\s+(?:in\s+the\s+front|in\s+front|active|focused|in\s+focus|in\s+the\s+foreground|the\s+active\s+window|the\s+front\s+window|the\s+focused\s+window)\??$", O);

    static readonly Regex focusedApp3 = new(
        @"^(?:active|focused|front)\s+(?:window|app|application)\??$", O);

    static readonly Regex focusedApp4 = new(
        @"^show\s+me\s+the\s+(?:active|focused|front)\s+(?:window|app|application)\??$", O);

    static readonly Regex listRunning1 = new(
        @"^(?:list|show)(?:\s+me)?(?:\s+all|\s+the)?\s+(?:running|open|active)\s+(?:apps|applications|programs|processes)\??$", O);

    static readonly Regex listRunning2 = new(
        @"^(?:what|which)\s+(?:apps|applications|programs|processes)\s+are\s+(?:currently\s+)?(?:running|open)(?:\s+right\s+now|\s+now)?\??$", O);

    static readonly Regex listRunning3 = new(
        @"^(?:what's|what\s+is|whats)\s+currently\s+running\??$", O);

    static readonly Regex listRunning4 = new(
        @"^(?:running|open)\s+(?:apps|applications|programs|processes)\??$", O);

    static readonly Regex topCpu1 = new(
        @"^(?:what's|what\s+is|whats)\s+(?:using|eating|hammering|hogging|pegging|maxing\s+out|taking\s+up)\s+(?:up\s+)?(?:all\s+)?(?:the\s+)?(?:most\s+)?(?:cpu|processor)(?:\s+right\s+now|\s+usage|\s+time)?\??$", O);

    static readonly Regex topCpu2 = new(
        @"^(?:top|show|list)(?:\s+me)?(?:\s+the)?(?:\s+top)?(?:\s+\d+)?\s+(?:cpu|processor)(?:\s+processes|\s+apps|\s+hogs|\s+usage)?\??$", O);

    static readonly Regex topCpu3 = new(
        @"^(?:what|which)\s+(?:app|apps|application|applications|program|programs|process|processes)\s+(?:is|are)?\s*(?:using|eating|hammering|hogging|pegging)\s+(?:the\s+)?most\s+(?:cpu|processor)(?:\s+right\s+now)?\??$", O);

    static readonly Regex topCpu4 = new(
        @"^(?:(?:what's|what\s+is|whats)\s+the\s+)?(?:cpu|processor)\s+usage\??$", O);

    // ── version ────────────────────────────────────────────────────────────────────────────────

    static readonly Regex appVersion1 = new(
        @"^(?:what|which)\s+version\s+(?:of\s+)?(?<app>.+?)\s+(?:is\s+(?:this|it|installed|running|on\s+this\s+pc)|do\s+i\s+have|am\s+i\s+running)\??$", O);

    static readonly Regex appVersion2 = new(
        @"^(?:what|which)\s+version\s+is\s+(?<app>.+?)(?:\s+running|\s+installed)?\??$", O);

    static readonly Regex appVersion3 = new(
        @"^(?:what's|what\s+is|whats)\s+the\s+(?<app>.+?)\s+version\??$", O);

    static readonly Regex appVersion4 = new(
        @"^(?<app>.+?)\s+version\??$", O);

    // ── uptime ─────────────────────────────────────────────────────────────────────────────────

    static readonly Regex appUptime1 = new(
        @"^how\s+long\s+has\s+(?:(?:the|my|this)\s+)?(?<app>.+?)\s+been\s+(?:running|open|up|on|started|loaded)(?:\s+for)?\??$", O);

    static readonly Regex appUptime2 = new(
        @"^when\s+did\s+(?:i|you)?\s*(?:start|open|launch|run)\s+(?:(?:the|my|this)\s+)?(?<app>.+?)\??$", O);

    static readonly Regex appUptime3 = new(
        @"^when\s+did\s+(?<app>.+?)\s+(?:start|open|launch)\??$", O);

    static readonly Regex appUptime4 = new(
        @"^what\s+time\s+did\s+(?:i|you)?\s*(?:start|open|launch)\s+(?:(?:the|my|this)\s+)?(?<app>.+?)\??$", O);

    static readonly Regex appUptime5 = new(
        @"^(?<app>.+?)\s+uptime\??$", O);

    // ── responding and running ─────────────────────────────────────────────────────────────────

    static readonly Regex appResponding1 = new(
        @"^(?:is|are)\s+(?:(?:the|my|this)\s+)?(?<app>.+?)\s+(?:still\s+)?(?:responding|not\s+responding|hung|frozen|unresponsive|stuck|frozen\s+up|hung\s+up|working|alive)(?:\s+right\s+now)?\??$", O);

    static readonly Regex isRunning1 = new(
        @"^(?:is|are)\s+(?:(?:the|my|this)\s+)?(?<app>.+?)(?:\s+app)?\s+(?:currently\s+)?(?:running|open|up|on|loaded|started|active)(?:\s+right\s+now)?\??$", O);

    static readonly Regex isRunning2 = new(
        @"^(?:do|does)\s+(?:i|we)\s+have\s+(?:(?:the|my|this)\s+)?(?<app>.+?)(?:\s+app)?\s+(?:running|open|on|started|loaded)(?:\s+right\s+now)?\??$", O);

    static readonly Regex isRunning3 = new(
        @"^(?:have|has)\s+i\s+got\s+(?:(?:the|my|this)\s+)?(?<app>.+?)\s+(?:running|open)\??$", O);

    static readonly Regex isRunning4 = new(
        @"^am\s+i\s+(?:running|using)\s+(?:(?:the|my|this)\s+)?(?<app>.+?)\??$", O);

    // ── where an app lives ─────────────────────────────────────────────────────────────────────

    static readonly Regex appPath1 = new(
        @"^where\s+(?:is|are)\s+(?:(?:the|my|this)\s+)?(?<app>.+?)\s+(?:installed|located|stored|saved)(?:\s+on\s+(?:this|my)\s+(?:pc|computer))?\??$", O);

    static readonly Regex appPath2 = new(
        @"^where\s+(?:is|are)\s+(?:(?:the|my|this)\s+)?(?<app>.+?)\??$", O);

    static readonly Regex appPath3 = new(
        @"^(?:what's|what\s+is|whats|where's)\s+the\s+(?:path|file|location|exe|executable)(?:\s+(?:to|of|for))?\s+(?:(?:the|my|this)\s+)?(?<app>.+?)\??$", O);

    static readonly Regex appPath4 = new(
        @"^where's\s+(?:(?:the|my|this)\s+)?(?<app>.+?)(?:\s+installed|\s+located)?\??$", O);

    static readonly Regex appPath5 = new(
        @"^(?:path|file\s+path|location|exe\s+path)(?:\s+(?:to|of|for))?\s+(?:(?:the|my|this)\s+)?(?<app>.+?)\??$", O);

    static readonly Regex appPath6 = new(
        @"^where\s+can\s+i\s+find\s+(?:(?:the|my|this)\s+)?(?<app>.+?)(?:\s+installed|\s+located|\s+on\s+this\s+pc)?\??$", O);

    static readonly Regex openAppFolder1 = new(
        @"^where\s+does\s+(?:(?:the|my|this)\s+)?(?<app>.+?)\s+live(?:\s+on\s+(?:this|my)\s+(?:pc|computer))?\??$", O);

    static readonly Regex openAppFolder2 = new(
        @"^open\s+(?:the\s+|a\s+)?(?:install(?:ation)?\s+|program\s+|app\s+)?folder\s+(?:for|of)\s+(?:(?:the|my|this)\s+)?(?<app>.+?)\??$", O);

    static readonly Regex openAppFolder3 = new(
        @"^open\s+(?:(?:the|my|this)\s+)?(?<app>.+?)['’]s\s+(?:install(?:ation)?\s+)?folder\??$", O);

    static readonly Regex openAppFolder4 = new(
        @"^open\s+(?:(?:the|my|this)\s+)?(?<app>.+?)\s+(?:install(?:ation)?\s+)?folder\??$", O);

    static readonly Regex openAppFolder5 = new(
        @"^open\s+(?:the\s+)?(?:install(?:ation)?|program|file)\s+(?:folder|location|directory)\s+(?:for|of)\s+(?:(?:the|my|this)\s+)?(?<app>.+?)\??$", O);

    static readonly Regex openAppFolder6 = new(
        @"^show(?:\s+me)?\s+(?:the\s+)?(?:install(?:ation)?\s+)?folder\s+(?:for|of)\s+(?:(?:the|my|this)\s+)?(?<app>.+?)\??$", O);

    static readonly Regex openAppFolder7 = new(
        @"^show(?:\s+me)?\s+(?:(?:the|my|this)\s+)?(?<app>.+?)\s+in\s+(?:file\s+)?explorer\??$", O);

    static readonly Regex openAppFolder8 = new(
        @"^open\s+(?:the\s+)?folder\s+(?:where|that)\s+(?:(?:the|my|this)\s+)?(?<app>.+?)\s+is\s+(?:installed|located)\??$", O);

    static readonly Regex openAppFolder9 = new(
        @"^show(?:\s+me)?\s+(?:the\s+)?(?<app>.+?)\s+(?:install(?:ation)?\s+)?folder\??$", O);

    // ── window count ───────────────────────────────────────────────────────────────────────────

    static readonly Regex windowCount1 = new(
        @"^how\s+many\s+(?:open\s+)?(?:(?:the|my|this)\s+)?(?<app>.+?)\s+windows(?:\s+(?:are|is)\s+(?:open|there|currently\s+open))?\??$", O);

    static readonly Regex windowCount2 = new(
        @"^how\s+many\s+(?:open\s+)?windows\s+(?:does|do)\s+(?:(?:the|my|this)\s+)?(?<app>.+?)\s+have(?:\s+open)?\??$", O);

    static readonly Regex windowCount3 = new(
        @"^(?:count|number\s+of)\s+(?:open\s+)?(?:(?:the|my|this)\s+)?(?<app>.+?)\s+windows\??$", O);
}

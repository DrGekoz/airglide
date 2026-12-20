namespace Airglide;

/// The apps-and-processes grammar: three kinds, "apps" (Harmless looks and starts),
/// "appsedit" (ChangesContent restart/quit) and "appskill" (Risky force-quit).
public class AppsActionsTests
{
    static void Expect(string said, string kind, string verb, string app)
    {
        var step = LocalActions.Parse(said);
        Assert.NotNull(step);
        Assert.Equal(kind, step!.Action);
        Assert.Equal(verb, step.Text);
        Assert.Equal(app, step.Title);
    }

    static void ExpectNoApp(string said, string kind, string verb)
    {
        var step = LocalActions.Parse(said);
        Assert.NotNull(step);
        Assert.Equal(kind, step!.Action);
        Assert.Equal(verb, step.Text);
        Assert.True(string.IsNullOrEmpty(step.Title));
    }

    // ── restart-app (appsedit) ────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("restart chrome", "Chrome")]
    [InlineData("restart Opera GX", "Opera GX")]
    [InlineData("restart notepad", "Notepad")]
    [InlineData("reboot spotify", "Spotify")]
    [InlineData("close and reopen chrome", "Chrome")]
    [InlineData("restart the calculator", "Calculator")]
    [InlineData("reopen vs code", "Visual Studio Code")]
    [InlineData("restart microsoft word", "Word")]
    [InlineData("quit and reopen discord", "Discord")]
    [InlineData("relaunch firefox", "Firefox")]
    public void RestartApp(string said, string app) => Expect(said, "appsedit", "restart-app", app);

    // ── quit-app (appsedit) ───────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("quit spotify", "Spotify")]
    [InlineData("close chrome", "Chrome")]
    [InlineData("exit notepad", "Notepad")]
    [InlineData("close the calculator", "Calculator")]
    [InlineData("quit opera gx", "Opera GX")]
    [InlineData("close down spotify", "Spotify")]
    [InlineData("exit discord", "Discord")]
    [InlineData("shut down steam", "Steam")]
    public void QuitApp(string said, string app) => Expect(said, "appsedit", "quit-app", app);

    // ── force-quit (appskill) ─────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("force quit chrome", "Chrome")]
    [InlineData("kill chrome", "Chrome")]
    [InlineData("force close spotify", "Spotify")]
    [InlineData("force-quit opera gx", "Opera GX")]
    [InlineData("terminate notepad", "Notepad")]
    [InlineData("end task steam", "Steam")]
    [InlineData("kill the calculator", "Calculator")]
    [InlineData("force kill discord", "Discord")]
    public void ForceQuitApp(string said, string app) => Expect(said, "appskill", "force-quit", app);

    // ── is-running (apps) ─────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("is chrome running", "Chrome")]
    [InlineData("is spotify open", "Spotify")]
    [InlineData("do I have opera open", "Opera")]
    [InlineData("is the calculator open", "Calculator")]
    [InlineData("is opera gx running right now", "Opera GX")]
    [InlineData("is edge active", "Edge")]
    [InlineData("do i have discord open", "Discord")]
    [InlineData("am i running steam", "Steam")]
    [InlineData("have i got firefox open", "Firefox")]
    public void IsRunning(string said, string app) => Expect(said, "apps", "is-running", app);

    // ── list-running (apps) ───────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("list running apps")]
    [InlineData("show me the running apps")]
    [InlineData("which apps are running")]
    [InlineData("what programs are running")]
    [InlineData("what is currently running")]
    [InlineData("running apps")]
    public void ListRunning(string said) => ExpectNoApp(said, "apps", "list-running");

    // ── top-cpu (apps) ────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("what's hammering the cpu")]
    [InlineData("what is hammering the cpu")]
    [InlineData("top cpu processes")]
    [InlineData("what is hogging the CPU")]
    [InlineData("which app is using the most cpu")]
    [InlineData("show top cpu processes")]
    [InlineData("what's eating cpu")]
    public void TopCpu(string said) => ExpectNoApp(said, "apps", "top-cpu");

    // ── focused-app (apps) ────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("what app is in front")]
    [InlineData("which window is active")]
    [InlineData("what's in front")]
    [InlineData("what is the active window")]
    [InlineData("what app has focus")]
    [InlineData("which window is in the foreground")]
    [InlineData("what program is focused")]
    public void FocusedApp(string said) => ExpectNoApp(said, "apps", "focused-app");

    // ── app-version (apps) ────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("what version of chrome is this", "Chrome")]
    [InlineData("what version is opera gx", "Opera GX")]
    [InlineData("what version of chrome do i have", "Chrome")]
    [InlineData("what version of spotify is installed", "Spotify")]
    [InlineData("what's the firefox version", "Firefox")]
    [InlineData("chrome version", "Chrome")]
    [InlineData("which version is visual studio code", "Visual Studio Code")]
    public void AppVersion(string said, string app) => Expect(said, "apps", "app-version", app);

    // ── app-path (apps) ───────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("where is chrome installed", "Chrome")]
    [InlineData("what's the path to notepad", "Notepad")]
    [InlineData("where is opera gx located", "Opera GX")]
    [InlineData("where's edge installed", "Edge")]
    [InlineData("where can i find spotify", "Spotify")]
    [InlineData("path to chrome", "Chrome")]
    [InlineData("where is chrome", "Chrome")]
    public void AppPath(string said, string app) => Expect(said, "apps", "app-path", app);

    // ── app-uptime (apps) ─────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("how long has chrome been running", "Chrome")]
    [InlineData("how long has opera gx been open", "Opera GX")]
    [InlineData("when did I start spotify", "Spotify")]
    [InlineData("when did you open chrome", "Chrome")]
    [InlineData("how long has spotify been open for", "Spotify")]
    [InlineData("when did chrome start", "Chrome")]
    [InlineData("what time did you launch discord", "Discord")]
    public void AppUptime(string said, string app) => Expect(said, "apps", "app-uptime", app);

    // ── app-responding (apps) ─────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("is chrome responding", "Chrome")]
    [InlineData("is spotify hung", "Spotify")]
    [InlineData("is chrome not responding", "Chrome")]
    [InlineData("is opera gx frozen", "Opera GX")]
    [InlineData("is edge unresponsive", "Edge")]
    [InlineData("is notepad stuck", "Notepad")]
    public void AppResponding(string said, string app) => Expect(said, "apps", "app-responding", app);

    // ── open-app-folder (apps) ────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("open the folder for chrome", "Chrome")]
    [InlineData("where does chrome live", "Chrome")]
    [InlineData("open chrome's folder", "Chrome")]
    [InlineData("open the installation folder for chrome", "Chrome")]
    [InlineData("open file location of chrome", "Chrome")]
    [InlineData("show me the folder for spotify", "Spotify")]
    [InlineData("show chrome in explorer", "Chrome")]
    [InlineData("open the folder where chrome is installed", "Chrome")]
    public void OpenAppFolder(string said, string app) => Expect(said, "apps", "open-app-folder", app);

    // ── app-window-count (apps) ───────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("how many chrome windows are open", "Chrome")]
    [InlineData("how many opera gx windows are open", "Opera GX")]
    [InlineData("how many windows does chrome have open", "Chrome")]
    [InlineData("how many chrome windows", "Chrome")]
    [InlineData("count chrome windows", "Chrome")]
    [InlineData("how many open spotify windows are there", "Spotify")]
    public void AppWindowCount(string said, string app) => Expect(said, "apps", "app-window-count", app);

    // ── start-app (apps) ──────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("start chrome", "Chrome")]
    [InlineData("launch spotify", "Spotify")]
    [InlineData("launch opera gx", "Opera GX")]
    [InlineData("start notepad", "Notepad")]
    [InlineData("start the calculator", "Calculator")]
    [InlineData("launch visual studio code", "Visual Studio Code")]
    [InlineData("start up discord", "Discord")]
    public void StartApp(string said, string app) => Expect(said, "apps", "start-app", app);

    // ── words that are not this area ──────────────────────────────────────────────────────────

    [Theory]
    [InlineData("tell me a joke")]
    [InlineData("what is the weather like")]
    [InlineData("write me a poem")]
    [InlineData("translate good morning into french")]
    [InlineData("summarize this page")]
    [InlineData("play some jazz")]
    [InlineData("what is the capital of france")]
    public void OtherWordsAreNotMine(string said) => Assert.Null(LocalActions.Parse(said));

    [Theory]
    [InlineData("restart the printer")]
    [InlineData("is the coffee machine running")]
    [InlineData("quit my job")]
    [InlineData("where is my coffee")]
    [InlineData("kill time")]
    [InlineData("launch a rocket")]
    [InlineData("how long has the toaster been running")]
    [InlineData("what version is love")]
    [InlineData("open the flux capacitor folder")]
    [InlineData("how many windows are open")]
    public void UnknownAppsAreNotMine(string said) => Assert.Null(LocalActions.Parse(said));

    // ── commands already owned by an earlier grammar still go to it ─────────────────────────────

    [Theory]
    [InlineData("restart the computer", "power")]
    [InlineData("restart my pc", "power")]
    [InlineData("close all edge windows", "window")]
    [InlineData("open youtube", "web")]
    [InlineData("what apps are running", "info")]
    [InlineData("what is using the most cpu", "info")]
    public void LegacyCommandsKeepTheirKind(string said, string action)
    {
        var step = LocalActions.Parse(said);
        Assert.NotNull(step);
        Assert.Equal(action, step!.Action);
    }
}

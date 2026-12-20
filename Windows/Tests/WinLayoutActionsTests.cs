namespace Airglide;

/// The window layout area of the model-less grammar: always on top, centring, quarters, numbered
/// displays, focusing a window by its title, virtual desktops, opacity, exact sizes, listing
/// displays and the title of the window in front. Parser only; the runner is never touched here.
public class WinLayoutActionsTests
{
    static Step Layout(string said, string verb)
    {
        var step = LocalActions.Parse(said);
        Assert.NotNull(step);
        Assert.Equal("winlayout", step!.Action);
        Assert.Equal(verb, step.Text);
        return step;
    }

    static Step Closing(string said, string verb)
    {
        var step = LocalActions.Parse(said);
        Assert.NotNull(step);
        Assert.Equal("winlayoutclose", step!.Action);
        Assert.Equal(verb, step.Text);
        return step;
    }

    [Theory]
    [InlineData("keep this window on top")]
    [InlineData("pin this window on top")]
    [InlineData("always on top")]
    [InlineData("keep it on top")]
    [InlineData("Always On Top")]
    [InlineData("Keep This Window On Top")]
    [InlineData("make this window always on top")]
    [InlineData("please pin this window on top")]
    [InlineData("Pin this window on top.")]
    [InlineData("put this window on top")]
    [InlineData("keep the window on top of everything")]
    [InlineData("always keep this window on top")]
    public void AlwaysOnTop(string said) => Assert.Equal("", Layout(said, "always-on-top").Title);

    [Theory]
    [InlineData("stop keeping this window on top")]
    [InlineData("unpin this window")]
    [InlineData("always on top off")]
    [InlineData("turn off always on top")]
    [InlineData("Stop Keeping This Window On Top")]
    [InlineData("unpin the window")]
    [InlineData("stop keeping it on top")]
    [InlineData("stop pinning this window")]
    [InlineData("Unpin This Window.")]
    public void StopKeepingOnTop(string said) => Assert.Equal("", Layout(said, "stop-on-top").Title);

    [Theory]
    [InlineData("toggle always on top")]
    [InlineData("toggle this window always on top")]
    [InlineData("toggle this window on top")]
    [InlineData("Toggle Always On Top")]
    [InlineData("toggle topmost")]
    [InlineData("switch always on top")]
    public void ToggleTopmost(string said) => Layout(said, "toggle-topmost");

    [Theory]
    [InlineData("centre this window")]
    [InlineData("center the window")]
    [InlineData("put this window in the middle")]
    [InlineData("Centre This Window")]
    [InlineData("centre the window on the screen")]
    [InlineData("move this window to the centre")]
    [InlineData("center it")]
    [InlineData("put the window in the middle of the screen")]
    [InlineData("Center This Window.")]
    public void CentreTheWindow(string said) => Layout(said, "centre");

    [Theory]
    [InlineData("put this window in the top left corner", "top-left")]
    [InlineData("snap this window to the top right", "top-right")]
    [InlineData("bottom left corner", "bottom-left")]
    [InlineData("bottom right", "bottom-right")]
    [InlineData("Put This Window In The Top Left Corner", "top-left")]
    [InlineData("move this window to the bottom right corner", "bottom-right")]
    [InlineData("put it in the upper left corner", "top-left")]
    [InlineData("put the window in the lower right", "bottom-right")]
    [InlineData("snap this window to the bottom left corner of the screen", "bottom-left")]
    [InlineData("put this window in the top right quarter", "top-right")]
    public void QuartersOfTheScreen(string said, string corner) =>
        Assert.Equal(corner, Layout(said, "quarter").Title);

    [Theory]
    [InlineData("move this window to monitor 2", "", 2)]
    [InlineData("put this window on the second screen", "", 2)]
    [InlineData("send it to the other display", "other", 0)]
    [InlineData("move this window to the third monitor", "", 3)]
    [InlineData("put this window on the first screen", "", 1)]
    [InlineData("Put This Window On The Second Screen", "", 2)]
    [InlineData("put this window on the other screen", "other", 0)]
    [InlineData("move the window to monitor 4", "", 4)]
    [InlineData("send it to the second display", "", 2)]
    [InlineData("move this window to the 1st screen", "", 1)]
    [InlineData("shift this window over to the third display", "", 3)]
    public void MoveWindowToANumberedDisplay(string said, string title, double number)
    {
        var step = Layout(said, "move-monitor-number");
        Assert.Equal(title, step.Title);
        Assert.NotNull(step.Values);
        Assert.Equal(number, step.Values![0]);
    }

    [Theory]
    [InlineData("move this window to the other screen and maximise it", "other", 0)]
    [InlineData("put it on the second monitor fullscreen", "", 2)]
    [InlineData("move this window to the other monitor and maximise", "other", 0)]
    [InlineData("send this window to monitor 2 and maximise it", "", 2)]
    [InlineData("move this window to the next monitor and maximise it", "other", 0)]
    [InlineData("put this window on the third screen and maximise it", "", 3)]
    [InlineData("Move This Window To The Other Screen And Maximise It", "other", 0)]
    [InlineData("send it to the second screen and maximise", "", 2)]
    public void MoveWindowToTheOtherScreenAndMaximise(string said, string title, double number)
    {
        var step = Layout(said, "move-and-maximise");
        Assert.Equal(title, step.Title);
        Assert.NotNull(step.Values);
        Assert.Equal(number, step.Values![0]);
    }

    [Theory]
    [InlineData("switch to the window about github", "github")]
    [InlineData("focus the window called x", "x")]
    [InlineData("bring up the window with the spreadsheet", "spreadsheet")]
    [InlineData("switch to the spreadsheet window", "spreadsheet")]
    [InlineData("Focus The Window Called X", "X")]
    [InlineData("switch to the github window", "github")]
    [InlineData("focus on the notepad window", "notepad")]
    [InlineData("activate the window titled budget", "budget")]
    [InlineData("show me the window about github", "github")]
    [InlineData("Switch To The Window About GitHub.", "GitHub")]
    public void FocusAWindowByTitle(string said, string query) =>
        Assert.Equal(query, Layout(said, "focus-window").Title);

    [Theory]
    [InlineData("bring back the window about x", "x")]
    [InlineData("restore x window", "x")]
    [InlineData("bring back the spreadsheet window", "spreadsheet")]
    [InlineData("restore the window called notes", "notes")]
    [InlineData("bring the spreadsheet window back", "spreadsheet")]
    [InlineData("Bring Back The Window About X", "X")]
    [InlineData("bring back the window with the spreadsheet", "spreadsheet")]
    [InlineData("restore the window about budget", "budget")]
    public void BringBackAWindow(string said, string query) =>
        Assert.Equal(query, Layout(said, "bring-back").Title);

    [Theory]
    [InlineData("what chrome windows are open", "chrome")]
    [InlineData("list opera gx windows", "opera gx")]
    [InlineData("which notepad windows are open", "notepad")]
    [InlineData("What Chrome Windows Are Open", "Chrome")]
    [InlineData("show me the opera gx windows", "opera gx")]
    [InlineData("list the open chrome windows", "chrome")]
    [InlineData("list the windows of chrome", "chrome")]
    [InlineData("show me open edge windows", "edge")]
    public void ListAnAppsWindows(string said, string app) =>
        Assert.Equal(app, Layout(said, "list-app-windows").Title);

    [Theory]
    [InlineData("minimise everything except this")]
    [InlineData("hide all other windows")]
    [InlineData("minimise all other windows")]
    [InlineData("minimise everything except this window")]
    [InlineData("Minimise Everything Except This")]
    [InlineData("minimise all windows except this")]
    [InlineData("hide everything except this")]
    [InlineData("minimise the rest")]
    [InlineData("hide everything but this")]
    public void MinimiseEveryOtherWindow(string said) => Layout(said, "minimise-others");

    [Theory]
    [InlineData("new virtual desktop")]
    [InlineData("create a desktop")]
    [InlineData("new desktop")]
    [InlineData("create a new virtual desktop")]
    [InlineData("New Virtual Desktop")]
    [InlineData("make a desktop")]
    [InlineData("open a new desktop")]
    [InlineData("add a virtual desktop")]
    [InlineData("another desktop")]
    public void NewVirtualDesktop(string said) => Layout(said, "new-desktop");

    [Theory]
    [InlineData("next desktop", "right")]
    [InlineData("go to the next virtual desktop", "right")]
    [InlineData("previous desktop", "left")]
    [InlineData("switch desktop", "right")]
    [InlineData("desktop left", "left")]
    [InlineData("desktop right", "right")]
    [InlineData("switch to the previous desktop", "left")]
    [InlineData("Desktop Left", "left")]
    [InlineData("switch to the desktop on the right", "right")]
    [InlineData("move to the previous virtual desktop", "left")]
    [InlineData("go to desktop on the left", "left")]
    public void SwitchVirtualDesktop(string said, string direction) =>
        Assert.Equal(direction, Layout(said, "switch-desktop").Title);

    [Theory]
    [InlineData("close this virtual desktop")]
    [InlineData("remove this desktop")]
    [InlineData("close the desktop")]
    [InlineData("Close This Virtual Desktop")]
    [InlineData("delete this virtual desktop")]
    [InlineData("remove the current desktop")]
    public void CloseTheVirtualDesktop(string said) => Closing(said, "close-desktop");

    [Theory]
    [InlineData("move this window to the next desktop", "right")]
    [InlineData("send this window to the next virtual desktop", "right")]
    [InlineData("move this window to the previous desktop", "left")]
    [InlineData("send this window to the desktop on the right", "right")]
    [InlineData("move this window to the desktop on the left", "left")]
    [InlineData("Move This Window To The Next Desktop", "right")]
    [InlineData("move this window to the previous virtual desktop", "left")]
    [InlineData("send this window to the other desktop", "right")]
    public void MoveAWindowToAnotherDesktop(string said, string direction) =>
        Assert.Equal(direction, Layout(said, "move-window-desktop").Title);

    [Theory]
    [InlineData("make this window see-through", "on")]
    [InlineData("fade this window", "on")]
    [InlineData("make this window transparent", "on")]
    [InlineData("fade it", "on")]
    [InlineData("Make This Window See-Through", "on")]
    [InlineData("make this window opaque again", "off")]
    [InlineData("turn off transparency", "off")]
    [InlineData("unfade this window", "off")]
    [InlineData("make this window solid again", "off")]
    [InlineData("Make This Window Opaque Again", "off")]
    [InlineData("toggle transparency", "toggle")]
    [InlineData("toggle this window's transparency", "toggle")]
    [InlineData("Toggle Transparency", "toggle")]
    [InlineData("toggle this window opacity", "toggle")]
    public void WindowOpacity(string said, string mode) =>
        Assert.Equal(mode, Layout(said, "opacity").Title);

    [Theory]
    [InlineData("make this window 800 by 600", 800, 600)]
    [InlineData("resize this window to 1200x800", 1200, 800)]
    [InlineData("make this window 640x480", 640, 480)]
    [InlineData("Resize This Window To 1600x900", 1600, 900)]
    [InlineData("set the window to 1000 by 700", 1000, 700)]
    [InlineData("make this window 1920 by 1080 pixels", 1920, 1080)]
    [InlineData("resize this window to 1024 x 768", 1024, 768)]
    public void WindowSize(string said, double width, double height)
    {
        var step = Layout(said, "window-size");
        Assert.NotNull(step.Values);
        Assert.Equal(width, step.Values![0]);
        Assert.Equal(height, step.Values[1]);
    }

    [Theory]
    [InlineData("maximise on this screen")]
    [InlineData("maximise this window on this screen")]
    [InlineData("maximise this window on the current screen")]
    [InlineData("maximise the window on this monitor")]
    [InlineData("Maximise On This Screen")]
    [InlineData("fill this screen")]
    [InlineData("maximise this window to this screen")]
    public void MaximiseOnThisScreen(string said) => Layout(said, "maximise-screen");

    [Theory]
    [InlineData("how many monitors do i have")]
    [InlineData("How Many Monitors Do I Have")]
    [InlineData("how many screens do i have")]
    [InlineData("how many displays do i have")]
    [InlineData("list all my monitors")]
    [InlineData("show me all the displays")]
    [InlineData("what monitors are attached")]
    [InlineData("which screens are connected")]
    [InlineData("what displays are attached")]
    [InlineData("how many displays are attached")]
    [InlineData("list all the displays")]
    public void ListTheDisplays(string said) => Layout(said, "list-screens");

    [Theory]
    [InlineData("what window is in front of me")]
    [InlineData("what is the current window")]
    [InlineData("which window has the focus")]
    [InlineData("what window has the focus")]
    [InlineData("what window is on top")]
    [InlineData("Which Window Is On Top")]
    [InlineData("what's on top")]
    [InlineData("what's the current window")]
    [InlineData("what app has the focus")]
    [InlineData("which application is in front of me")]
    public void NameTheWindowInFront(string said) => Layout(said, "front-window-title");

    [Fact]
    public void TheKindsHaveTheirReviewRows()
    {
        Assert.True(LocalActions.Handled("winlayout"));
        Assert.True(LocalActions.Handled("winlayoutclose"));
        Assert.Equal("Arranging windows", LocalActions.Progress("winlayout"));
        Assert.Equal("Closing a desktop", LocalActions.Progress("winlayoutclose"));
        Assert.Equal(ActionEffect.Harmless, ReviewLine.EffectOf(new ReviewFacts(Chooser.Person, "winlayout", "")));
        Assert.Equal(ActionEffect.CanLoseWork, ReviewLine.EffectOf(new ReviewFacts(Chooser.Person, "winlayoutclose", "")));
        Assert.Equal(ReviewNeed.Proceed, ReviewLine.Decide(new ReviewFacts(Chooser.Person, "winlayout", "")).Need);
        Assert.Equal(ReviewNeed.Ask, ReviewLine.Decide(new ReviewFacts(Chooser.Person, "winlayoutclose", "")).Need);
        // The first window grammar keeps its own kind and rows.
        Assert.Equal(ActionEffect.Harmless, ReviewLine.EffectOf(new ReviewFacts(Chooser.Person, "window", "")));
    }

    [Theory]
    [InlineData("tell me a joke")]
    [InlineData("make a bar chart with a 2, b 3")]
    [InlineData("what is the weather")]
    [InlineData("make this window bigger")]
    [InlineData("focus on my work")]
    [InlineData("show me the weather")]
    [InlineData("list my files")]
    [InlineData("create a new document")]
    [InlineData("switch to the next tab")]
    [InlineData("resize the image")]
    [InlineData("play some music")]
    [InlineData("maximise this window")]
    [InlineData("what's the weather like")]
    [InlineData("tell me what's on my screen")]
    [InlineData("move to the next song")]
    public void OtherWordsAreNotMine(string said) => Assert.Null(LocalActions.Parse(said));
}

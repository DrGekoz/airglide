namespace Airglide;

/// The browser grammar of LocalActions, read through LocalActions.Parse only: every verb with at
/// least three ways of saying it, the browsers by name and alias in any case, and words that are not
/// this area's to take.
public class BrowserActionsTests
{
    static Step Browser(string said)
    {
        var step = LocalActions.Parse(said);
        Assert.NotNull(step);
        Assert.True(step!.Action is "browser" or "browserclose", $"“{said}” read as {step.Action}");
        return step;
    }

    // ── 1. a site in a named browser ───────────────────────────────────────────────────────────

    [Theory]
    [InlineData("open youtube in Opera", "https://www.youtube.com", "Opera")]
    [InlineData("open reddit.com in Opera GX", "https://reddit.com", "Opera GX")]
    [InlineData("go to github in chrome", "https://github.com", "Chrome")]
    [InlineData("show me facebook in opera", "https://www.facebook.com", "Opera")]
    [InlineData("OPEN YOUTUBE IN OPERA", "https://www.youtube.com", "Opera")]
    [InlineData("visit bunnings in Firefox", "https://www.bunnings.com.au", "Firefox")]
    [InlineData("open youtube in google chrome", "https://www.youtube.com", "Chrome")]
    [InlineData("open youtube in microsoft edge", "https://www.youtube.com", "Edge")]
    [InlineData("open youtube in ms edge", "https://www.youtube.com", "Edge")]
    [InlineData("open youtube in mozilla firefox", "https://www.youtube.com", "Firefox")]
    [InlineData("open youtube in opera browser", "https://www.youtube.com", "Opera")]
    [InlineData("open youtube in Brave", "https://www.youtube.com", "Brave")]
    [InlineData("open youtube in Vivaldi", "https://www.youtube.com", "Vivaldi")]
    [InlineData("in opera, open youtube", "https://www.youtube.com", "Opera")]
    [InlineData("open news in edge", "https://news.google.com", "Edge")]
    [InlineData("open github.com/nousresearch in chrome", "https://github.com/nousresearch", "Chrome")]
    public void ASiteInANamedBrowser(string said, string url, string app)
    {
        var step = Browser(said);
        Assert.Equal("browser", step.Action);
        Assert.Equal("open-site", step.Text);
        Assert.Equal(url, step.Title);
        Assert.Equal(app, Assert.Single(step.Labels!));
    }

    // ── 2. a new tab ───────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("open a new tab in Opera", "Opera")]
    [InlineData("new tab in Opera GX", "Opera GX")]
    [InlineData("Opera new tab", "Opera")]
    [InlineData("in opera, open a new tab", "Opera")]
    [InlineData("opera: new tab", "Opera")]
    [InlineData("give me a new tab in chrome", "Chrome")]
    [InlineData("Open a New Tab in Edge", "Edge")]
    [InlineData("a new tab in firefox", "Firefox")]
    [InlineData("new tab in brave", "Brave")]
    [InlineData("new tab in vivaldi", "Vivaldi")]
    [InlineData("can i have a new tab in opera gx", "Opera GX")]
    [InlineData("Opera, new tab", "Opera")]
    public void ANewTabInANamedBrowser(string said, string app)
    {
        var step = Browser(said);
        Assert.Equal("browser", step.Action);
        Assert.Equal("new-tab", step.Text);
        Assert.Equal(app, step.Title);
    }

    // ── 3. closing one tab (can lose work) ─────────────────────────────────────────────────────

    [Theory]
    [InlineData("close the tab in Opera", "Opera")]
    [InlineData("close this tab in opera gx", "Opera GX")]
    [InlineData("close this tab", "")]
    [InlineData("close the tab", "")]
    [InlineData("CLOSE THE TAB IN CHROME", "Chrome")]
    [InlineData("in firefox, close this tab", "Firefox")]
    public void ClosingOneTabCanLoseWork(string said, string app)
    {
        var step = Browser(said);
        Assert.Equal("browserclose", step.Action);
        Assert.Equal("close-tab", step.Text);
        Assert.Equal(app, step.Title);
    }

    // ── 4. a new window ────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("open a new window in Chrome", "Chrome")]
    [InlineData("new opera window", "Opera")]
    [InlineData("open a new firefox window", "Firefox")]
    [InlineData("new window in edge", "Edge")]
    [InlineData("give me a new window in opera gx", "Opera GX")]
    [InlineData("in chrome, open a new window", "Chrome")]
    [InlineData("new vivaldi window", "Vivaldi")]
    public void ANewWindowInANamedBrowser(string said, string app)
    {
        var step = Browser(said);
        Assert.Equal("browser", step.Action);
        Assert.Equal("new-window", step.Text);
        Assert.Equal(app, step.Title);
    }

    // ── 5. a private or incognito window ───────────────────────────────────────────────────────

    [Theory]
    [InlineData("open an incognito window in Chrome", "Chrome")]
    [InlineData("private window in opera", "Opera")]
    [InlineData("incognito in opera gx", "Opera GX")]
    [InlineData("open a private window in firefox", "Firefox")]
    [InlineData("opera incognito", "Opera")]
    [InlineData("INCOGNITO IN CHROME", "Chrome")]
    [InlineData("private window in brave", "Brave")]
    [InlineData("inprivate window in edge", "Edge")]
    public void APrivateWindowInANamedBrowser(string said, string app)
    {
        var step = Browser(said);
        Assert.Equal("browser", step.Action);
        Assert.Equal("private", step.Text);
        Assert.Equal(app, step.Title);
    }

    // ── 6. a web search in a named browser ─────────────────────────────────────────────────────

    [Theory]
    [InlineData("search best pizza in opera", "best pizza", "Opera")]
    [InlineData("look up best pizza in opera", "best pizza", "Opera")]
    [InlineData("web search for best pizza in chrome", "best pizza", "Chrome")]
    [InlineData("in firefox, look up best pizza", "best pizza", "Firefox")]
    [InlineData("Search Best Pizza in Opera", "Best Pizza", "Opera")]
    [InlineData("find best pizza in edge", "best pizza", "Edge")]
    public void AWebSearchInANamedBrowser(string said, string query, string app)
    {
        var step = Browser(said);
        Assert.Equal("browser", step.Action);
        Assert.Equal("search", step.Text);
        Assert.Equal(query, step.Title);
        Assert.Equal(app, Assert.Single(step.Labels!));
    }

    // ── 7. a YouTube search in a named browser ─────────────────────────────────────────────────

    [Theory]
    [InlineData("search youtube lofi in opera", "lofi", "Opera")]
    [InlineData("in opera search youtube for lofi", "lofi", "Opera")]
    [InlineData("in chrome, search youtube for jazz", "jazz", "Chrome")]
    [InlineData("in edge, youtube lofi", "lofi", "Edge")]
    [InlineData("SEARCH YOUTUBE LOFI IN CHROME", "LOFI", "Chrome")]
    [InlineData("in firefox, search youtube for space documentaries", "space documentaries", "Firefox")]
    public void AYouTubeSearchInANamedBrowser(string said, string query, string app)
    {
        var step = Browser(said);
        Assert.Equal("browser", step.Action);
        Assert.Equal("youtube-search", step.Text);
        Assert.Equal(query, step.Title);
        Assert.Equal(app, Assert.Single(step.Labels!));
    }

    // ── 8. the first video in front ────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("open the first video")]
    [InlineData("play the first video")]
    [InlineData("click the first video")]
    [InlineData("start the first video")]
    [InlineData("watch the first video")]
    [InlineData("open the first result")]
    [InlineData("open the 1st video")]
    [InlineData("PLAY THE FIRST VIDEO")]
    public void TheFirstVideoInFront(string said)
    {
        var step = Browser(said);
        Assert.Equal("browser", step.Action);
        Assert.Equal("open-first-video", step.Text);
        Assert.Equal("", step.Title);
    }

    // ── 9. the nth video in front ──────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("open the second video", 2)]
    [InlineData("click the third video", 3)]
    [InlineData("open the fourth result", 4)]
    [InlineData("play the 5th video", 5)]
    [InlineData("open the 2nd result", 2)]
    [InlineData("watch the tenth video", 10)]
    [InlineData("play the fifth video", 5)]
    [InlineData("open the 3rd video", 3)]
    [InlineData("PLAY THE SIXTH VIDEO", 6)]
    public void TheNthVideoInFront(string said, int nth)
    {
        var step = Browser(said);
        Assert.Equal("browser", step.Action);
        Assert.Equal("open-nth-video", step.Text);
        Assert.Equal((double)nth, Assert.Single(step.Values!));
    }

    // ── 10. the video about something ──────────────────────────────────────────────────────────

    [Theory]
    [InlineData("open the video about rust", "rust")]
    [InlineData("play the video about the moon landing", "moon landing")]
    [InlineData("click the video called Rocket Engines", "Rocket Engines")]
    [InlineData("open the video titled Rust in 100 seconds", "Rust in 100 seconds")]
    [InlineData("watch the video named Foo Bar", "Foo Bar")]
    [InlineData("START THE VIDEO ABOUT RUST", "RUST")]
    [InlineData("open the result about the titanic", "titanic")]
    public void TheVideoAboutSomething(string said, string topic)
    {
        var step = Browser(said);
        Assert.Equal("browser", step.Action);
        Assert.Equal("open-video-about", step.Text);
        Assert.Equal(topic, step.Title);
    }

    // ── 11. a link or button by its name ───────────────────────────────────────────────────────

    [Theory]
    [InlineData("click the link called Contact", "Contact")]
    [InlineData("click the link Docs", "Docs")]
    [InlineData("click the button Downloads", "Downloads")]
    [InlineData("click on the link called Sign in", "Sign in")]
    [InlineData("click the link that says Pricing", "Pricing")]
    [InlineData("press the button Submit", "Submit")]
    [InlineData("click the Docs link", "Docs")]
    [InlineData("CLICK THE LINK CALLED CONTACT", "CONTACT")]
    public void ALinkOrButtonByItsName(string said, string label)
    {
        var step = Browser(said);
        Assert.Equal("browser", step.Action);
        Assert.Equal("click-named", step.Text);
        Assert.Equal(label, step.Title);
    }

    // ── 12. the first link in front ────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("click the first link")]
    [InlineData("open the first link")]
    [InlineData("follow the first link")]
    [InlineData("press the first link")]
    [InlineData("CLICK THE FIRST LINK")]
    public void TheFirstLinkInFront(string said)
    {
        var step = Browser(said);
        Assert.Equal("browser", step.Action);
        Assert.Equal("click-first-link", step.Text);
        Assert.Equal("", step.Title);
    }

    // ── 13. a tab by its number ────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("switch to tab 3", 3)]
    [InlineData("go to tab two", 2)]
    [InlineData("tab 4", 4)]
    [InlineData("switch to the 3rd tab", 3)]
    [InlineData("go to the third tab", 3)]
    [InlineData("SWITCH TO TAB 2", 2)]
    [InlineData("switch to tab three", 3)]
    [InlineData("go to tab 7", 7)]
    public void ATabByItsNumber(string said, int number)
    {
        var step = Browser(said);
        Assert.Equal("browser", step.Action);
        Assert.Equal("switch-tab", step.Text);
        Assert.Equal("", step.Title);
        Assert.Equal((double)number, Assert.Single(step.Values!));
    }

    // ── 14. closing every tab of a browser (can lose work) ─────────────────────────────────────

    [Theory]
    [InlineData("close all tabs in Opera", "Opera")]
    [InlineData("close every opera tab", "Opera")]
    [InlineData("close all opera tabs", "Opera")]
    [InlineData("close every tab in chrome", "Chrome")]
    [InlineData("close all the tabs in firefox", "Firefox")]
    [InlineData("Close All Tabs in Edge", "Edge")]
    [InlineData("close every tab in opera gx", "Opera GX")]
    public void ClosingEveryTabCanLoseWork(string said, string app)
    {
        var step = Browser(said);
        Assert.Equal("browserclose", step.Action);
        Assert.Equal("close-all-tabs", step.Text);
        Assert.Equal(app, step.Title);
    }

    // ── 15. reading the page aloud ─────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("read the page aloud")]
    [InlineData("read this page to me")]
    [InlineData("read the page")]
    [InlineData("read aloud this page")]
    [InlineData("read this page out loud")]
    [InlineData("READ THE PAGE ALOUD")]
    public void ReadingThePageAloud(string said)
    {
        var step = Browser(said);
        Assert.Equal("browser", step.Action);
        Assert.Equal("read-aloud", step.Text);
        Assert.Equal("", step.Title);
    }

    // ── 16. copying the page's address ─────────────────────────────────────────────────────────

    [Theory]
    [InlineData("copy the page url")]
    [InlineData("copy this link")]
    [InlineData("copy the url")]
    [InlineData("copy the link address")]
    [InlineData("copy the url of the page")]
    [InlineData("COPY THE PAGE URL")]
    public void CopyingThePageAddress(string said)
    {
        var step = Browser(said);
        Assert.Equal("browser", step.Action);
        Assert.Equal("copy-url", step.Text);
        Assert.Equal("", step.Title);
    }

    // ── 18. scrolling to the end of the page ───────────────────────────────────────────────────

    [Theory]
    [InlineData("scroll to the bottom of the page")]
    [InlineData("go to the end of the page")]
    [InlineData("scroll down to the bottom of the page")]
    [InlineData("scroll to the bottom")]
    [InlineData("go to the bottom of this page")]
    [InlineData("SCROLL TO THE BOTTOM OF THE PAGE")]
    public void ScrollingToTheEndOfThePage(string said)
    {
        var step = Browser(said);
        Assert.Equal("browser", step.Action);
        Assert.Equal("scroll-bottom", step.Text);
        Assert.Equal("", step.Title);
    }

    // ── words that are not this area's ─────────────────────────────────────────────────────────

    [Theory]
    [InlineData("tell me a joke")]
    [InlineData("open notepad")]
    [InlineData("what is the weather")]
    [InlineData("play the guitar")]
    [InlineData("tell me about the moon landing")]
    [InlineData("new tab in Figma")]
    [InlineData("open youtube in Figma")]
    [InlineData("open a new window in Figma")]
    [InlineData("close the tab in Figma")]
    [InlineData("close the door")]
    [InlineData("open a new tab in my head")]
    public void OtherWordsAreNotMine(string said) => Assert.Null(LocalActions.Parse(said));

    [Fact]
    public void MathIsAnsweredElsewhere()
    {
        // "what is 15% of 80" is a sum the shared grammar answers, so it is never a browser command.
        var step = LocalActions.Parse("what is 15% of 80");
        Assert.NotEqual("browser", step?.Action);
        Assert.NotEqual("browserclose", step?.Action);
        Assert.Equal("answer", step?.Action);
    }

    // ── the two kinds and their review rows ────────────────────────────────────────────────────

    [Fact]
    public void TheKindsAreRegisteredWithTheirRisk()
    {
        Assert.True(LocalActions.Handled("browser"));
        Assert.True(LocalActions.Handled("browserclose"));
        Assert.Equal("Browsing", LocalActions.Progress("browser"));
        Assert.Equal("Browsing", LocalActions.Progress("browserclose"));

        var looking = new ReviewFacts(Chooser.Person, "browser", "");
        Assert.Equal(ActionEffect.Harmless, ReviewLine.EffectOf(looking));
        Assert.Equal(ReviewNeed.Proceed, ReviewLine.Decide(looking).Need);

        var closing = new ReviewFacts(Chooser.Person, "browserclose", "");
        Assert.Equal(ActionEffect.CanLoseWork, ReviewLine.EffectOf(closing));
        Assert.Equal(ReviewNeed.Ask, ReviewLine.Decide(closing).Need);
        Assert.Equal("it can lose work", ReviewLine.Decide(closing).Reason);
    }
}

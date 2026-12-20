using System.Globalization;

namespace Airglide;

/// The browser commands: a site or a search in a named browser, tabs and windows, the first or nth
/// video or result on the front browser's page, a video or link found by its title, and reading or
/// copying the page. Parsed here; carried out in LocalActionsRunner.Browser.cs.
static partial class LocalActions
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void RegisterBrowserArea()
    {
        RegisterArea("browser", "Browsing", ParseBrowser);
        RegisterArea("browserclose", "Browsing", ParseBrowser);
        ReviewLine.RegisterKind("browser", ActionEffect.Harmless);
        ReviewLine.RegisterKind("browserclose", ActionEffect.CanLoseWork, "it closes a tab or window");
    }

    // The browsers a person names, longest first so "opera gx" is never read as "opera".
    const string BrowserWords = @"(?:opera gx|opera|google chrome|chrome|microsoft edge|ms ?edge|edge|mozilla firefox|firefox|brave|vivaldi)(?: browser)?";
    const string BrowserApp = @"(?<app>" + BrowserWords + @")";

    /// The one name the runner knows a browser by, read from the way it was said; null for anything else.
    internal static string? BrowserName(string? said)
    {
        string name = Regex.Replace((said ?? "").Trim().ToLowerInvariant(), @"\s+", " ");
        if (name.EndsWith(" browser", StringComparison.Ordinal)) name = name[..^" browser".Length].Trim();
        return name switch
        {
            "opera" => "Opera",
            "opera gx" => "Opera GX",
            "chrome" or "google chrome" => "Chrome",
            "edge" or "microsoft edge" or "ms edge" or "msedge" => "Edge",
            "firefox" or "mozilla firefox" => "Firefox",
            "brave" => "Brave",
            "vivaldi" => "Vivaldi",
            _ => null
        };
    }

    // A command with a named browser and one more argument: the argument is Title, the browser is Labels[0].
    static Step BrowserJob(string kind, string verb, string app, string argument) =>
        new(kind, Text: verb, Title: argument, Labels: new[] { app });

    static string? BrowserAppFrom(Regex rule, string text) =>
        rule.Match(text) is { Success: true } match && BrowserName(match.Groups["app"].Value) is { } app ? app : (string?)null;

    static (string App, string Arg)? BrowserJobFrom(Regex rule, string text)
    {
        if (rule.Match(text) is not { Success: true } match) return null;
        if (BrowserName(match.Groups["app"].Value) is not { } app) return null;
        string argument = match.Groups["q"].Value.Trim();
        return argument.Length == 0 ? ((string App, string Arg)?)null : (app, argument);
    }

    static Step? ParseBrowser(string text)
    {
        // Tabs: "open a new tab in Opera", "new tab in Opera GX", "Opera new tab", "in opera, open a new tab", "opera: new tab".
        if (BrowserAppFrom(newTabIn, text) is { } tabIn) return Act("browser", "new-tab", tabIn);
        if (BrowserAppFrom(newTabFirst, text) is { } tabFirst) return Act("browser", "new-tab", tabFirst);
        if (BrowserAppFrom(newTabAfter, text) is { } tabAfter) return Act("browser", "new-tab", tabAfter);

        // Closing every tab of one browser: "close all tabs in Opera", "close every opera tab".
        if (BrowserAppFrom(closeAllTabsOf, text) is { } allOf) return Act("browserclose", "close-all-tabs", allOf);
        if (BrowserAppFrom(closeAllTabsIn, text) is { } allIn) return Act("browserclose", "close-all-tabs", allIn);

        // Closing one tab: "close the tab in Opera", "close this tab in opera gx", "close this tab".
        if (closeTab.Match(text) is { Success: true } closing)
        {
            string said = closing.Groups["app"].Success ? closing.Groups["app"].Value : closing.Groups["trail"].Value;
            string? app = said.Length == 0 ? "" : BrowserName(said);
            if (app != null) return Act("browserclose", "close-tab", app);
        }

        // Windows: "open a new window in Chrome", "new opera window".
        if (BrowserAppFrom(newWindowIn, text) is { } windowIn) return Act("browser", "new-window", windowIn);
        if (BrowserAppFrom(newWindowFirst, text) is { } windowFirst) return Act("browser", "new-window", windowFirst);
        if (BrowserAppFrom(newWindowFor, text) is { } windowFor) return Act("browser", "new-window", windowFor);

        // Private or incognito: "open an incognito window in Chrome", "private window in opera", "incognito in opera gx".
        if (privateOpen.Match(text) is { Success: true } privateMatch)
        {
            string? app = privateMatch.Groups["app"].Success ? BrowserName(privateMatch.Groups["app"].Value) : "";
            if (app != null) return Act("browser", "private", app);
        }
        if (BrowserAppFrom(privateApp, text) is { } privateName) return Act("browser", "private", privateName);

        // YouTube in a named browser: "search youtube lofi in opera", "in opera search youtube for lofi".
        if (BrowserJobFrom(youtubeIn, text) is { } youIn) return BrowserJob("browser", "youtube-search", youIn.App, youIn.Arg);
        if (BrowserJobFrom(youtubeFrom, text) is { } youFrom) return BrowserJob("browser", "youtube-search", youFrom.App, youFrom.Arg);

        // A web search in a named browser: "search best pizza in opera", "google weather in chrome".
        if (BrowserJobFrom(googleIn, text) is { } google) return BrowserJob("browser", "search", google.App, google.Arg);
        if (BrowserJobFrom(searchIn, text) is { } search) return BrowserJob("browser", "search", search.App, search.Arg);
        if (BrowserJobFrom(searchFrom, text) is { } searchAfter) return BrowserJob("browser", "search", searchAfter.App, searchAfter.Arg);

        // A site in a named browser: "open youtube in Opera", "open reddit.com in Opera GX", "go to github in chrome".
        if (openSiteIn.Match(text) is { Success: true } siteIn && BrowserName(siteIn.Groups["app"].Value) is { } siteApp &&
            SiteAddress(siteIn.Groups["site"].Value) is { } siteUrl)
            return BrowserJob("browser", "open-site", siteApp, siteUrl);
        if (openSiteFrom.Match(text) is { Success: true } siteFrom && BrowserName(siteFrom.Groups["app"].Value) is { } fromApp &&
            SiteAddress(siteFrom.Groups["site"].Value) is { } fromUrl)
            return BrowserJob("browser", "open-site", fromApp, fromUrl);

        // The first, nth or named video on the front browser's page.
        if (firstVideo.IsMatch(text)) return Act("browser", "open-first-video");
        if (nthVideo.Match(text) is { Success: true } nth && BrowserOrdinal(nth.Groups["n"].Value) is { } place)
        {
            if (place == 1) return Act("browser", "open-first-video");
            if (place is >= 2 and <= 50) return Act("browser", "open-nth-video", "", place);
        }
        if (videoAbout.Match(text) is { Success: true } about && BrowserTopic(about.Groups["q"].Value) is { } topic)
            return Act("browser", "open-video-about", topic);

        // The first link, or a link or button by its name: "click the first link", "click the link called Contact".
        if (firstLink.IsMatch(text)) return Act("browser", "click-first-link");
        if (clickNamed.Match(text) is { Success: true } named && BrowserLabel(named.Groups["q"].Value) is { } label)
            return Act("browser", "click-named", label);
        if (clickNamedBefore.Match(text) is { Success: true } before && BrowserLabel(before.Groups["q"].Value) is { } earlier)
            return Act("browser", "click-named", earlier);

        // A tab by its place: "switch to tab 3", "go to tab two", "tab 4".
        if (tabNumber.Match(text) is { Success: true } tab && BrowserTabNumber(tab) is { } target)
            return Act("browser", "switch-tab", "", target);

        // The page itself: "read the page aloud", "copy the page url", "scroll to the bottom of the page".
        if (readPage.IsMatch(text)) return Act("browser", "read-aloud");
        if (copyUrl.IsMatch(text)) return Act("browser", "copy-url");
        if (scrollBottom.IsMatch(text)) return Act("browser", "scroll-bottom");
        return null;
    }

    // ── tabs ───────────────────────────────────────────────────────────────────────────────────

    static readonly Regex newTabIn = new(
        @"^(?:(?:open|give|get|show|make|create|start|add|have|i want|i need|i'd like|can i have|can i get)(?: me| us)?(?: (?:a|an|another|one|the))?(?: (?:new|fresh|blank))?(?: browser)? )?(?:(?:a|an|another|one|the) )?(?:(?:new|fresh|blank) )?(?:browser )?tab (?:in|on|for|with) " + BrowserApp + @"$", O);
    static readonly Regex newTabFirst = new(
        @"^in " + BrowserApp + @"[ ,]+(?:(?:open|give me|get me|show me|make|create|add)(?: (?:a|an|another|the))?(?: (?:new|fresh))? )?(?:(?:a|an|another|the) )?(?:(?:new|fresh) )?(?:browser )?tab$", O);
    static readonly Regex newTabAfter = new(
        @"^" + BrowserApp + @"[ ,:]+(?:(?:open|give me|get me|show me|make|create|add)(?: (?:a|an|another|the))?(?: (?:new|fresh))? )?(?:(?:a|an|another|the) )?(?:(?:new|fresh) )?(?:browser )?tab$", O);

    // "close the tab in Opera", "close this tab in opera gx", "close this tab".
    static readonly Regex closeTab = new(
        @"^(?:(?:in|on) " + BrowserApp + @"[ ,]+)?close (?:this |the |my |current |active |a )?tab(?: (?:in|on|for|of) (?<trail>" + BrowserWords + @"))?$", O);

    // "close all tabs in Opera", "close every opera tab" (the kind that can lose work).
    static readonly Regex closeAllTabsOf = new(
        @"^close (?:all|every)(?: of)?(?: the| my| your)?(?: open)? (?:browser )?tabs? (?:in|on|for|of) " + BrowserApp + @"$", O);
    static readonly Regex closeAllTabsIn = new(
        @"^close (?:all|every|all of the|all the)(?: open| browser)? " + BrowserApp + @" tabs?$", O);

    // "switch to tab 3", "go to tab 2", "go to the third tab", "switch to the 3rd tab", "tab 4".
    static readonly Regex tabNumber = new(
        @"^(?:switch|go|jump|move|change)(?: over)? to (?:the )?(?:browser )?(?:tab )?(?<n>\d{1,2})(?:st|nd|rd|th)?(?: tab)?$|^(?:switch|go|jump|move)(?: over)? to (?:the )?(?:browser )?(?<w>first|second|third|fourth|fifth|sixth|seventh|eighth|ninth|tenth) tab$|^(?:switch to )?tab (?<bare>\d{1,2})$", O);

    static int? BrowserTabNumber(Match match)
    {
        string said = match.Groups["n"].Success ? match.Groups["n"].Value
            : match.Groups["bare"].Success ? match.Groups["bare"].Value : match.Groups["w"].Value;
        return BrowserOrdinal(said) is { } number && number is >= 1 and <= 99 ? number : (int?)null;
    }

    // ── windows ────────────────────────────────────────────────────────────────────────────────

    // "open a new window in Chrome", "new window in edge", "in chrome, open a new window".
    static readonly Regex newWindowIn = new(
        @"^(?:(?:open|give|get|show|make|create|start|add|have|i want|i need|i'd like|can i have|can i get)(?: me| us)?(?: (?:a|an|another|one|the))?(?: (?:new|fresh|blank))?(?: browser)? )?(?:(?:a|an|another|one|the) )?(?:(?:new|fresh|blank) )?(?:browser )?window (?:in|on|for|with) " + BrowserApp + @"$", O);
    static readonly Regex newWindowFirst = new(
        @"^in " + BrowserApp + @"[ ,]+(?:(?:open|give me|get me|show me|make|create)(?: (?:a|an|another|the))?(?: (?:new|fresh))? )?(?:(?:a|an|another|the) )?(?:(?:new|fresh) )?(?:browser )?window$", O);
    // "new opera window", "open a new chrome window".
    static readonly Regex newWindowFor = new(
        @"^(?:(?:(?:open|give me|get me|show me|make|create|start|i want|i need)(?: (?:a|an|another|one|the))?(?: (?:new|fresh))?|(?:new|fresh)) )?" + BrowserApp + @" (?:browser )?window$", O);

    // "open an incognito window in Chrome", "private window in opera", "incognito in opera gx".
    static readonly Regex privateOpen = new(
        @"^(?:(?:open|launch|start|give me|get me|show me)(?: (?:a|an|another|new|one|the))* )?(?<mode>incognito|private|inprivate)(?: (?:browsing )?(?:window|tab|mode))?(?: (?:in|on|for|with) " + BrowserApp + @")?$", O);
    // "opera private window", "chrome incognito", "opera gx private".
    static readonly Regex privateApp = new(
        @"^(?:in )?" + BrowserApp + @"[ ,:]+(?:in |with )?(?<mode>incognito|private|inprivate)(?: (?:browsing )?(?:window|tab|mode))?$", O);

    // ── sites and searches in a named browser ──────────────────────────────────────────────────

    // "search best pizza in opera", "look up best pizza in opera", "web search for best pizza in chrome".
    static readonly Regex searchIn = new(
        @"^(?:search|look up|find|web search|do a web search)(?: the web| the internet| online)?(?: for)? (?<q>.+?) (?:in|on|with|using) " + BrowserApp + @"$", O);
    // "google weather in chrome", "search google for weather in chrome".
    static readonly Regex googleIn = new(
        @"^(?:google|search google)(?: for)? (?<q>.+?) (?:in|on|with|using) " + BrowserApp + @"$", O);
    // "in firefox, look up best pizza", "in chrome, google the weather".
    static readonly Regex searchFrom = new(
        @"^(?:in|on|with|using) " + BrowserApp + @"[ ,]+(?:search|look up|look for|google|find)(?: the web| the internet| online)?(?: for)? (?<q>.+)$", O);

    // "search youtube lofi in opera", "youtube lofi in chrome".
    static readonly Regex youtubeIn = new(
        @"^(?:search youtube|youtube search|youtube|find on youtube|youtube find|search on youtube)(?: for)? (?<q>.+?) (?:in|on|with|using) " + BrowserApp + @"$", O);
    // "in opera search youtube for lofi", "in chrome, youtube lofi".
    static readonly Regex youtubeFrom = new(
        @"^(?:in|on|with|using) " + BrowserApp + @"[ ,]+(?:search youtube|youtube search|youtube|search on youtube)(?: for)? (?<q>.+)$", O);

    // "open youtube in Opera", "go to github in chrome", "show me facebook in opera".
    static readonly Regex openSiteIn = new(
        @"^(?:open|go to|goto|visit|load|show(?: me)?|launch|pull up) (?:the )?(?:website |site |page )?(?<site>.+?) (?:in|on|with|using) " + BrowserApp + @"$", O);
    static readonly Regex openSiteFrom = new(
        @"^(?:in|on|with|using) " + BrowserApp + @"[ ,]+(?:open|go to|goto|visit|load|show(?: me)?|pull up) (?:the )?(?:website |site |page )?(?<site>.+)$", O);

    // ── the page in front ──────────────────────────────────────────────────────────────────────

    // "open the first video", "play the first video", "click the first video".
    static readonly Regex firstVideo = new(
        @"^(?:open|play|click|start|watch|launch|select|tap) (?:the |that )?first (?:video|result)$", O);
    // "open the second video", "click the third video", "open the fourth result", "play the 5th video".
    static readonly Regex nthVideo = new(
        @"^(?:open|play|click|start|watch|launch|select|tap) (?:the |that )?(?<n>\d{1,2}(?:st|nd|rd|th)?|second|third|fourth|fifth|sixth|seventh|eighth|ninth|tenth) (?:video|result)$", O);
    // "open the video about rust", "play the video about the moon landing", "click the video called X", "open the video titled X".
    static readonly Regex videoAbout = new(
        @"^(?:open|play|click|start|watch|launch|select|tap) (?:the |that )?(?:video|result) (?:about|called|named|titled|with the title|by the name) (?<q>.+)$", O);

    // "click the first link", "open the first link", "follow the first link".
    static readonly Regex firstLink = new(
        @"^(?:click|open|follow|press|tap|select) (?:the |that )?first link$", O);
    // "click the link called Contact", "click the link Docs", "click the button Downloads", "click the link that says Pricing".
    static readonly Regex clickNamed = new(
        @"^(?:click|press|tap|follow|open) (?:on )?the (?<what>link|button|item|menu option|option|result) (?:called|named|labelled|labeled|titled|that says|saying|reading)? ?(?<q>.+)$", O);
    // "click the Docs link", "press the Downloads button".
    static readonly Regex clickNamedBefore = new(
        @"^(?:click|press|tap)(?: on)? (?:the )?(?<q>[^,]+?) (?:link|button)$", O);

    // "read the page aloud", "read this page to me", "read aloud this page".
    static readonly Regex readPage = new(
        @"^read (?:me )?(?:(?:the|this|that|my|current) )?(?:page|site|website|article|tab)(?: (?:aloud|out loud|to me|for me|out|to me aloud))?$|^(?:read|speak) (?:aloud |out loud )?(?:the|this|that) (?:page|site|website|article|tab)(?: (?:aloud|out loud|to me|for me))?$", O);
    // "copy the page url", "copy this link", "copy the url of the page".
    static readonly Regex copyUrl = new(
        @"^copy (?:me )?(?:(?:the|this|that|current|page|tab|site|web) ){0,2}(?:url|link|link address|address|web address|address bar)(?: to the clipboard)?$|^copy (?:me )?(?:(?:the|this|that) )?(?:url|link|address) (?:of|for) (?:the |this )?(?:page|tab|site)$|^copy (?:me )?(?:the|this|that) (?:page|tab|site)'s? (?:url|link|address)$", O);
    // "scroll to the bottom of the page", "go to the end of the page".
    static readonly Regex scrollBottom = new(
        @"^(?:scroll|go|jump|move)(?: down)?(?: to)? (?:the |this )?(?:bottom|end)(?: of (?:the |this )?(?:page|site|article|document))?$", O);

    // ── small readers for the numbers and names above ──────────────────────────────────────────

    /// A spoken ordinal as a number: "third" is 3, "3rd" is 3, "5th" is 5.
    internal static int? BrowserOrdinal(string? word)
    {
        string text = (word ?? "").Trim().ToLowerInvariant();
        switch (text)
        {
            case "first": return 1;
            case "second": return 2;
            case "third": return 3;
            case "fourth": return 4;
            case "fifth": return 5;
            case "sixth": return 6;
            case "seventh": return 7;
            case "eighth": return 8;
            case "ninth": return 9;
            case "tenth": return 10;
        }
        return Regex.Match(text, @"\A(\d{1,3})(?:st|nd|rd|th)?\z") is { Success: true } digits &&
            int.TryParse(digits.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int value) ? value : (int?)null;
    }

    // "the video about the moon landing": the topic without its leading article.
    static string? BrowserTopic(string said)
    {
        string topic = said.Trim().Trim('"', '“', '”', '\'', ' ');
        if (topic.StartsWith("the ", StringComparison.OrdinalIgnoreCase) && topic.Length > 4) topic = topic[4..].Trim();
        else if (topic.StartsWith("a ", StringComparison.OrdinalIgnoreCase) && topic.Length > 2) topic = topic[2..].Trim();
        else if (topic.StartsWith("an ", StringComparison.OrdinalIgnoreCase) && topic.Length > 3) topic = topic[3..].Trim();
        return topic.Length is > 0 and <= 120 ? topic : null;
    }

    static readonly HashSet<string> NotLabels = new(StringComparer.OrdinalIgnoreCase)
    {
        "called", "named", "titled", "labeled", "labelled", "saying", "that says", "reading", "the", "a", "an", "this", "that"
    };

    static string? BrowserLabel(string said)
    {
        string label = said.Trim().Trim('"', '“', '”', '\'', ' ', '.', ',');
        return label.Length is > 0 and <= 80 && !NotLabels.Contains(label) ? label : null;
    }
}

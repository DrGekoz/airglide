using System.Globalization;

namespace Airglide;

/// Window layout commands beyond the first window grammar: keeping a window on top, centring it,
/// putting it in a quarter of the screen, moving it to a numbered display, focusing a window by its
/// title, virtual desktops, opacity, exact sizes, listing displays and naming the window in front.
static partial class LocalActions
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void RegisterWinLayoutArea()
    {
        RegisterArea("winlayout", "Arranging windows", ParseWinLayout);
        RegisterArea("winlayoutclose", "Closing a desktop", ParseWinLayout);
        ReviewLine.RegisterKind("winlayout", ActionEffect.Harmless);
        ReviewLine.RegisterKind("winlayoutclose", ActionEffect.CanLoseWork, "it closes a window");
    }

    static Step? ParseWinLayout(string text)
    {
        if (wlAlwaysOnTop.IsMatch(text)) return Act("winlayout", "always-on-top");
        if (wlStopOnTop.IsMatch(text)) return Act("winlayout", "stop-on-top");
        if (wlToggleTopmost.IsMatch(text)) return Act("winlayout", "toggle-topmost");
        if (wlMaximiseScreen.IsMatch(text)) return Act("winlayout", "maximise-screen");
        if (wlQuarter.Match(text) is { Success: true } corner) return Act("winlayout", "quarter", WLCorner(corner));
        if (wlCentre.IsMatch(text)) return Act("winlayout", "centre");
        if (wlSize.Match(text) is { Success: true } size)
        {
            int width = int.Parse(size.Groups["w"].Value, CultureInfo.InvariantCulture);
            int height = int.Parse(size.Groups["h"].Value, CultureInfo.InvariantCulture);
            if (width is < 100 or > 10000 || height is < 100 or > 10000) return null;
            return Act("winlayout", "window-size", "", width, height);
        }
        if (wlOpacityToggle.IsMatch(text)) return Act("winlayout", "opacity", "toggle");
        if (wlOpacityOff.IsMatch(text)) return Act("winlayout", "opacity", "off");
        if (wlOpacityOn.IsMatch(text)) return Act("winlayout", "opacity", "on");
        if (wlNewDesktop.IsMatch(text)) return Act("winlayout", "new-desktop");
        if (wlCloseDesktop.IsMatch(text)) return Act("winlayoutclose", "close-desktop");
        if (wlMoveWindowDesktop.Match(text) is { Success: true } across)
            return Act("winlayout", "move-window-desktop", WLSide(across));
        if (wlSwitchDesktop.Match(text) is { Success: true } turn)
            return Act("winlayout", "switch-desktop", WLSide(turn));
        if (wlMoveMaximise.Match(text) is { Success: true } both && WLDisplayTarget(both) is { } bothTarget)
            return Act("winlayout", "move-and-maximise", bothTarget.Title, bothTarget.Number);
        if (wlMoveMonitor.Match(text) is { Success: true } placed && WLDisplayTarget(placed) is { } placedTarget)
            return Act("winlayout", "move-monitor-number", placedTarget.Title, placedTarget.Number);
        if (wlMinimiseOthers.IsMatch(text)) return Act("winlayout", "minimise-others");
        if (wlBringBack.Match(text) is { Success: true } back && WLQuery(back) is { Length: > 0 } backQuery)
            return Act("winlayout", "bring-back", backQuery);
        if (wlFocus.Match(text) is { Success: true } aimed && WLQuery(aimed) is { Length: > 0 } focusQuery)
            return Act("winlayout", "focus-window", focusQuery);
        if (wlListApp.Match(text) is { Success: true } listed)
        {
            string app = listed.Groups["app"].Value.Trim();
            if (app.Length > 0 && app.ToLowerInvariant() is not ("all" or "the" or "these" or "those" or "my" or "open" or "any"))
                return Act("winlayout", "list-app-windows", app);
        }
        if (wlListScreens.IsMatch(text)) return Act("winlayout", "list-screens");
        if (wlFrontWindow.IsMatch(text)) return Act("winlayout", "front-window-title");
        return null;
    }

    // The window a layout command acts on: "this window", "the window", "my window", "window" or "it".
    const string WLObj = @"(?:(?:this |the |my |current |the current |this current )?(?:window|it) ?)?";

    /// The corner a quarter command names, as "top-left", "top-right", "bottom-left" or "bottom-right".
    static string WLCorner(Match match)
    {
        string vertical = match.Groups["v"].Value.ToLowerInvariant();
        string horizontal = match.Groups["h"].Value.ToLowerInvariant();
        return (vertical is "top" or "upper" ? "top" : "bottom") + "-" + (horizontal == "left" ? "left" : "right");
    }

    /// Left or right, whichever way the words point: next is right, previous is left.
    static string WLSide(Match match)
    {
        string direction = match.Groups["d"].Value.ToLowerInvariant();
        return direction is "left" or "previous" or "prev" or "last" or "prior" ? "left" : "right";
    }

    /// The window a focus or bring-back command describes, without its quotes. Every capture group in
    /// those two patterns holds the query, so the first one that took part is the answer.
    static string WLQuery(Match match)
    {
        string value = "";
        for (int index = 1; index < match.Groups.Count; index++)
        {
            if (match.Groups[index].Success) { value = match.Groups[index].Value; break; }
        }
        return value.Trim().Trim('"', '“', '”', '\'', ' ');
    }

    /// The display a move names: "other" for the next display on from the window's own, or a 1-based number.
    static (string Title, double Number)? WLDisplayTarget(Match match)
    {
        string raw = match.Groups["target"].Value.Trim().ToLowerInvariant();
        if (raw.Length == 0) return null;
        int number;
        switch (raw)
        {
            case "first" or "1st": number = 1; break;
            case "second" or "2nd": number = 2; break;
            case "third" or "3rd": number = 3; break;
            case "fourth" or "4th": number = 4; break;
            case "fifth" or "5th": number = 5; break;
            case "sixth" or "6th": number = 6; break;
            case "other" or "next" or "another": return ("other", 0);
            default:
                if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out number)) return null;
                break;
        }
        if (number is < 1 or > 16) return null;
        return ("", number);
    }

    // ── always on top ──────────────────────────────────────────────────────────────────────────

    static readonly Regex wlAlwaysOnTop = new(
        @"^(?:always on top|turn on always on top|pin (?:this |the |my )?window(?: on top)?)$" +
        @"|^(?:always )?(?:keep|pin|put|set|make|lock|stick|hold) (?:this |the |my |current |the current )?(?:window|it|that|this)? ?(?:always )?on top(?: of everything| above everything)?$", O);

    static readonly Regex wlStopOnTop = new(
        @"^(?:unpin|unstick)(?: (?:this |the |my )?(?:window|it))?$" +
        @"|^(?:always on top|pin) off$" +
        @"|^(?:turn|switch) off (?:always on top|pin(?:ning)?)$" +
        @"|^(?:stop|quit|don't|dont|do not) (?:keep(?:ing)?|pin(?:ning)?|holding|putting) (?:this |the |my )?(?:window|it)? ?(?:always )?on top$" +
        @"|^(?:stop|quit) (?:keep(?:ing)?|pin(?:ning)?|holding|putting) (?:this |the |my )?(?:window|it)$" +
        @"|^(?:take|remove|pull) (?:this |the |my )?(?:window|it) (?:off|down from) (?:the )?top$" +
        @"|^(?:stop|no more) always on top$", O);

    static readonly Regex wlToggleTopmost = new(
        @"^toggle (?:always on top|pin(?:ning)?|topmost|(?:this |the |my )?window(?:'s)? (?:always )?on top|(?:always )?on top)$" +
        @"|^toggle (?:this |the |my )?window (?:always on top|topmost)$" +
        @"|^switch (?:always on top|topmost)$", O);

    // ── maximised on this screen ───────────────────────────────────────────────────────────────

    static readonly Regex wlMaximiseScreen = new(
        @"^(?:maximi[sz]e|fill) (?:this |the |my )?(?:window )?(?:on|to|into|in|across) (?:this|the current|the|its|my) (?:screen|monitor|display)$" +
        @"|^(?:fill|maximi[sz]e|use) (?:this|the current|the|my|its) (?:screen|monitor|display)$", O);

    // ── quarters and centring ──────────────────────────────────────────────────────────────────

    static readonly Regex wlQuarter = new(
        @"^(?:(?:put|move|snap|push|send|place|stick) )?" + WLObj + @"(?:(?:to|into|in|at|on) )?(?:the )?" +
        @"(?:(?<v>top|upper|bottom|lower)[ -]?(?<h>left|right)|(?<h>left|right)[ -]?(?<v>top|bottom))" +
        @"(?: corner| quarter| quadrant| part| side| section)?(?: of (?:the|this|my) (?:screen|monitor|display))?$", O);

    static readonly Regex wlCentre = new(
        @"^(?:centre|center)(?: (?:this |the |my |current )?(?:window|it))?(?: (?:on|in|to|at) (?:the |this |that |its )?(?:screen|monitor|display|middle|centre|center))?$" +
        @"|^(?:put|move|place|bring|set|shift) (?:this |the |my |current )?(?:window|it) (?:in|to|at|into) (?:the )?(?:centre|center|middle)(?: of (?:the |this |its )?(?:screen|monitor|display))?$", O);

    // ── displays by number, and other display ──────────────────────────────────────────────────

    const string WLTarget =
        @"(?:(?:monitor|screen|display) (?<target>\d{1,2}|first|second|third|fourth|fifth|sixth|1st|2nd|3rd|4th|5th|6th)" +
        @"|(?<target>first|second|third|fourth|fifth|sixth|1st|2nd|3rd|4th|5th|6th|other|next|another) (?:monitor|screen|display))";

    static readonly Regex wlMoveMaximise = new(
        @"^(?:move|send|put|take|shift|transfer|throw) (?:this |the |my |current )?(?:window|it) (?:to|onto|on|into|over to) (?:the |my |a )?" + WLTarget +
        @"(?: (?:and|then|, then) (?:maximi[sz]e|maximi[sz]ed|full[- ]?screen)(?: it| that| the window)?" +
        @"| (?:maximi[sz]ed|full[- ]?screen|and maximi[sz]ed))$", O);

    static readonly Regex wlMoveMonitor = new(
        @"^(?:move|send|put|take|shift|transfer|throw) (?:this |the |my |current )?(?:window|it) (?:to|onto|on|into|over to) (?:the |my |a )?" + WLTarget + "$", O);

    // ── virtual desktops ───────────────────────────────────────────────────────────────────────

    static readonly Regex wlNewDesktop = new(
        @"^(?:create|make|open|add|start) (?:a |an )?(?:new )?(?:virtual )?desktop$" +
        @"|^(?:new|another) (?:virtual )?desktop$", O);

    static readonly Regex wlCloseDesktop = new(
        @"^(?:close|remove|delete|dismiss|kill) (?:this |the |the current |current |my )?(?:virtual )?desktop$", O);

    static readonly Regex wlMoveWindowDesktop = new(
        @"^(?:move|send|push|shift|throw) (?:this |the |my |current )?(?:window|it) (?:to|onto|over to) (?:the )?(?:" +
        @"(?:virtual )?desktop(?: to the| on the)? (?<d>left|right)" +
        @"|(?<d>next|previous|prev|last|other)(?: virtual)? desktop" +
        @"|(?:virtual )?desktop (?<d>next|previous|prev|left|right))$", O);

    static readonly Regex wlSwitchDesktop = new(
        @"^(?:(?:go to|switch(?: over)? to|move to|take me to|show(?: me)?) )?(?:the )?(?:virtual )?desktop(?: to the| on the)? (?<d>left|right)$" +
        @"|^(?:(?:go to|switch(?: over)? to|move to|change to|take me to) )?(?:the )?(?<d>next|previous|prev|last|prior|other) (?:virtual )?desktop$" +
        @"|^(?:(?:go to|switch(?: over)? to|move to) )?(?:the )?(?:virtual )?desktop (?<d>next|previous|prev|left|right)$" +
        @"|^(?:switch|cycle) (?:the )?(?:virtual )?desktop$" +
        @"|^(?:next|previous|prev) desktop$", O);

    // ── opacity ────────────────────────────────────────────────────────────────────────────────

    static readonly Regex wlOpacityToggle = new(
        @"^toggle (?:transparency|opacity|see[- ]?through|ghosting)$" +
        @"|^toggle (?:this |the |my )?window(?:'s)? (?:transparency|opacity|see[- ]?through)$", O);

    static readonly Regex wlOpacityOff = new(
        @"^(?:make|turn|set|put) (?:this |the |my )?(?:window|it) (?:opaque|solid)(?: again)?$" +
        @"|^(?:unfade|un-fade) (?:this |the |my )?(?:window|it)$" +
        @"|^(?:stop|turn off|end) (?:the )?(?:fade|fading|transparency|see[- ]?through)(?: on (?:this|the) window)?$", O);

    static readonly Regex wlOpacityOn = new(
        @"^(?:make|turn|set|put) (?:this |the |my )?(?:window|it) (?:see[- ]?through|transparent|translucent|semi[- ]?transparent)$" +
        @"|^fade (?:this |the |my )?(?:window|it)(?: out| down)?$", O);

    // ── exact size ─────────────────────────────────────────────────────────────────────────────

    static readonly Regex wlSize = new(
        @"^(?:make|resize|set|size|shrink|grow) (?:this |the |my |current )?(?:window|it) (?:to )?" +
        @"(?<w>\d{2,4}) ?(?:by|x|×|,)? ?(?<h>\d{2,4})(?: ?px| pixels?)?$", O);

    // ── every other window ─────────────────────────────────────────────────────────────────────

    const string WLExceptThis = @"(?:this|this window|the current(?: window)?|the front(?: window)?|the foreground(?: window)?)";

    static readonly Regex wlMinimiseOthers = new(
        @"^(?:minimi[sz]e|hide|iconify|put away) (?:" +
        @"(?:all )?other windows|(?:all )?the other windows|all of the other windows|everything else|the rest(?: of the windows)?" +
        @"|everything(?: else)? except " + WLExceptThis +
        @"|everything but " + WLExceptThis +
        @"|all but " + WLExceptThis +
        @"|all(?: of)?(?: the)?(?: other)? windows except " + WLExceptThis + @")$", O);

    // ── focusing a window by its title ─────────────────────────────────────────────────────────

    const string WLTitleWords = @"(?:about|called|named|titled|with|for|showing|containing|that says|that has|that's about)";

    static readonly Regex wlBringBack = new(
        @"^(?:bring back|bring|restore|reopen|summon) (?:the )?(?:(?:window )?" + WLTitleWords + @" (?:the )?(?<q>.+?)(?: window)?|(?<q2>.+?) window)(?: back)?$" +
        @"|^bring (?:the )?(?<q3>.+?) window back$", O);

    static readonly Regex wlFocus = new(
        @"^(?:switch(?: over)? to|go to|focus(?: on)?|bring up|activate|jump to|pull up|show(?: me)?|take me to) (?:the )?(?:" +
        @"(?:window )?" + WLTitleWords + @" (?:the )?(?<q>.+?)(?: window)?|(?<q2>.+?) window)$", O);

    static readonly Regex wlListApp = new(
        @"^(?:what|which) (?<app>.+?) windows (?:are |is )?open\??$" +
        @"|^(?:list|show(?: me)?)(?: the)?(?: open)? (?<app>.+?) windows\??$" +
        @"|^(?:list|show(?: me)?) (?:the )?(?:open )?windows (?:of|for|from) (?<app>.+?)\??$", O);

    // ── displays and the window in front ───────────────────────────────────────────────────────

    static readonly Regex wlListScreens = new(
        @"^how many (?:monitors|screens|displays)(?: (?:do i have|are (?:there|connected|attached)|have i got))?\??$" +
        @"|^(?:list|show(?: me)?)(?: (?:my|the|all|all my|all the))? (?:monitors|screens|displays)(?: (?:connected|attached))?\??$" +
        @"|^(?:what|which) (?:monitors|screens|displays)(?: (?:are|do i have|do i|have i got))(?: (?:connected|attached|there))?\??$", O);

    static readonly Regex wlFrontWindow = new(
        @"^(?:what|which)(?:'s| is)? (?:the )?(?:window|app|application) (?:is )?(?:in front(?: of me)?|in the front|active|focused|in focus|on top)\??$" +
        @"|^(?:what|which) (?:window|app|application) has (?:focus|the focus)\??$" +
        @"|^(?:what|which)(?:'s| is)? (?:in front|on top|active|focused)\??$" +
        @"|^(?:what|which)(?:'s| is) (?:the )?(?:front|active|current|focused) (?:window|app|application)\??$", O);
}

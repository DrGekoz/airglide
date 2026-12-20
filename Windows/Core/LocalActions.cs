using System.Globalization;

namespace Airglide;

/// Requests that run on this PC with no model call: window and system control, timers,
/// conversions, notes and lists, files, the web and the clipboard. Parsed here, on the
/// platform-neutral side, and carried out by the Windows half.
static partial class LocalActions
{
    /// The kinds of action Direct returns besides the ones Tools already knows.
    public static readonly string[] Kinds =
    {
        "window", "system", "power", "mediakey", "timer", "remind", "note", "todo", "clipboard", "files", "recycle", "web", "info", "text"
    };

    public static bool Handled(string action) => Array.IndexOf(Kinds, action) >= 0 || AreaKinds.ContainsKey(action);

    // Areas of commands added after the first grammar (browser, window layout, apps …) live in their own
    // partial files and register here from a module initializer, so no two areas edit the same file.
    static readonly List<(string Kind, Func<string, Step?> Parse)> AreaParsers = new();
    static readonly Dictionary<string, string> AreaKinds = new(StringComparer.Ordinal);

    /// One area registers its kind, the label the bar shows while it runs, and the parser for its words.
    public static void RegisterArea(string kind, string label, Func<string, Step?> parse)
    {
        if (AreaKinds.TryAdd(kind, label)) AreaParsers.Add((kind, parse));
    }

    static string AreaLabel(string action) => AreaKinds.TryGetValue(action, out string? label) ? label : "Answering";

    /// What the bar says while one of these runs.
    public static string Progress(string action) => action switch
    {
        "window" => "Arranging windows",
        "system" => "Changing this PC",
        "power" => "Power",
        "mediakey" => "Media keys",
        "timer" or "remind" => "Setting a reminder",
        "note" or "todo" => "Saving to your notes",
        "clipboard" => "Reading the clipboard",
        "files" => "Working with your files",
        "recycle" => "Recycle Bin",
        "web" => "Opening the web",
        "info" => "Reading this PC",
        "text" => "Changing the clipboard",
        _ => AreaLabel(action)
    };

    static Step Act(string kind, string verb, string title = "", params double[] values) =>
        new(kind, Text: verb, Title: title, Values: values.Length == 0 ? null : values);

    /// Set by the app: reads text aloud through the voice in use, for "read my notes aloud".
    public static Action<string>? Speak;

    /// The speaking commands, which the session runs because it owns the voice: stop reading,
    /// read the selection, and a faster or slower Kokoro voice. Nothing when the words are not one.
    public static string? Speech(string words)
    {
        string text = Clean(words).ToLowerInvariant().TrimEnd('.', '!', '?');
        return text switch
        {
            "stop reading" or "stop talking" or "stop speaking" or "stop the reading" or "stop speaking now"
                or "stop the voice" or "stop talking now" => "stop",
            "be quiet" or "be silent" or "silence" or "quiet" or "shut up" or "shut up and do it" or "shut up and do that"
                or "don't talk" or "dont talk" or "do not talk" or "don't speak" or "dont speak" or "do not speak"
                or "don't say anything" or "dont say anything" or "no talking" or "no talking please"
                or "do it without talking" or "do that without talking" or "do it silently" or "do that silently"
                or "without talking" or "silent mode" or "silence mode" or "go silent" or "answer silently"
                or "just do it without talking" or "just do it quietly" or "don't talk back" or "dont talk back" => "silent",
            "speak faster" or "read faster" or "talk faster" or "speak up a bit" or "speed up the voice" => "faster",
            "speak slower" or "read slower" or "talk slower" or "slow down the voice" or "slow the voice down" => "slower",
            "read the selection aloud" or "read the selection" or "read my selection aloud" or "read my selection"
                or "read this aloud" or "read that selection aloud" => "selection",
            _ => null
        };
    }

    static Step Answer(string text) => new("answer", Text: text);

    // A const, not a static field: area files build their regexes in field initializers and a partial
    // class initializes its static fields in file order, so a readonly field could still be 0 there.
    const RegexOptions O = RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;

    static string Clean(string words)
    {
        string text = Regex.Replace(words.Trim().TrimEnd('.', '!', '?', ' '), @"\s+", " ");
        text = Regex.Replace(text,
            @"\A(?:(?:please|can you|could you|would you|will you|hey airglide|airglide)[ ,]+)+|[ ,]+please\z",
            "", O | RegexOptions.IgnoreCase);
        return text.Trim();
    }

    static double Num(string text) => double.Parse(text.Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture);

    /// A number a reply shows: whole numbers stay whole, others keep up to four decimals.
    public static string Format(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return value.ToString(CultureInfo.InvariantCulture);
        double rounded = Math.Round(value, 4, MidpointRounding.AwayFromZero);
        return Math.Abs(rounded - Math.Round(rounded)) < 1e-9
            ? Math.Round(rounded).ToString("0", CultureInfo.InvariantCulture)
            : rounded.ToString("0.####", CultureInfo.InvariantCulture);
    }

    /// Every model-less request this grammar knows how to read, or nothing so that a model can have it.
    public static Step? Parse(string words)
    {
        string cleaned = Clean(words);
        if (cleaned.Length == 0) return null;
        // Spoken numbers become digits, the way the chart grammar already reads them.
        string text = ChartText.Numerals(cleaned);
        Step? known = Window(text) ?? System(text) ?? Power(text) ?? Media(text) ?? Timer(text) ?? Time(text) ??
            MathOrConvert(text) ?? Notes(text) ?? Clipboard(text) ?? Files(text) ?? Web(text) ?? Info(text);
        if (known != null) return known;
        foreach (var area in AreaParsers)
            if (area.Parse(text) is { } step)
                // A phrase the fixed shortcut table already owns ("close this tab", "new tab") stays a
                // shortcut: the area only takes words the shortcuts do not claim.
                return Shortcut.Parse(cleaned) is null ? step : null;
        return null;
    }

    // ── windows ────────────────────────────────────────────────────────────────────────────────

    static readonly Regex snap = new(@"^(?:snap|push|move|put) (?:this |the |my )?(?:current )?window(?: to(?: the)?)? (left|right)(?: half| side)?$", O);
    static readonly Regex snapShort = new(@"^snap (?:it |this )?(left|right)$|^snap (?:the )?window (left|right)$", O);
    static readonly Regex restoreWindow = new(@"^(?:restore|unmaximi[sz]e) (?:this |the |my )?window$", O);
    static readonly Regex showDesktop = new(@"^(?:show(?: me)? (?:the |my )?desktop|hide all windows|minimi[sz]e (?:everything|all windows|all))$", O);
    static readonly Regex taskView = new(@"^(?:task view|show task view|show all (?:open )?windows|see all (?:open )?windows|all windows)$", O);
    static readonly Regex nextWindow = new(@"^(?:next|other) window$|^switch (?:to (?:the )?)?next window$|^alt ?tab$", O);
    static readonly Regex previousWindow = new(@"^(?:previous|last) window$|^switch (?:to (?:the )?)?previous window$|^alt ?shift ?tab$", O);
    static readonly Regex moveMonitor = new(@"^(?:move|send) (?:this |the |my )?window (?:to )?(?:the )?(next|other|second|previous|last) (?:monitor|screen|display)$", O);
    static readonly Regex fullscreen = new(@"^(?:full ?screen|go full ?screen|toggle full ?screen|full ?screen mode)$", O);
    static readonly Regex closeAppWindows = new(@"^close (?:all )?(?:the )?(?:open )?(?<app>[a-z][a-z0-9 .+-]{1,30}?) windows$", O);
    static readonly Regex listWindows = new(@"^(?:what|which) (?:windows|apps) (?:are |is )?open\??$|^(?:list|show)(?: me)?(?: the)? open (?:windows|apps)$|^what's open\??$", O);

    static Step? Window(string text)
    {
        if (snap.Match(text) is { Success: true } side) return Act("window", "snap", side.Groups[1].Value);
        if (snapShort.Match(text) is { Success: true } shortSide) return Act("window", "snap", shortSide.Groups[1].Value);
        if (restoreWindow.IsMatch(text)) return Act("window", "restore");
        if (showDesktop.IsMatch(text)) return Act("window", "show-desktop");
        if (taskView.IsMatch(text)) return Act("window", "task-view");
        if (nextWindow.IsMatch(text)) return Act("window", "next");
        if (previousWindow.IsMatch(text)) return Act("window", "previous");
        if (moveMonitor.Match(text) is { Success: true } monitor)
            return Act("window", "move-monitor", monitor.Groups[1].Value == "previous" || monitor.Groups[1].Value == "last" ? "-1" : "1");
        if (fullscreen.IsMatch(text)) return Act("window", "fullscreen");
        if (closeAppWindows.Match(text) is { Success: true } closer &&
            closer.Groups["app"].Value.ToLowerInvariant() is not ("this" or "the" or "my" or "all" or "open"))
            return Act("window", "close-app", closer.Groups["app"].Value.Trim());
        if (listWindows.IsMatch(text)) return Act("window", "list");
        return null;
    }

    // ── system ─────────────────────────────────────────────────────────────────────────────────

    static readonly Regex volumeStep = new(@"^(?:volume|sound) (up|down)(?: (?:by )?(\d+))?$|^(?:turn|put|make) (?:the )?(?:volume|sound|it) (up|down)(?: (?:by )?(\d+))?$|^(louder|quieter)$|^(increase|raise|lower|decrease) (?:the )?(?:volume|sound)(?: by (\d+))?$", O);
    static readonly Regex volumeSet = new(@"^(?:set|put|turn) (?:the )?(?:volume|sound) (?:to )?(\d{1,3})(?: ?%| percent)?$|^volume (?:to )?(\d{1,3})(?: ?%| percent)?$", O);
    static readonly Regex muteOn = new(@"^(?:mute|mute (?:the )?(?:sound|audio|volume|it)|turn (?:the )?(?:sound|volume) off)$", O);
    static readonly Regex muteOff = new(@"^(?:unmute|unmute (?:the )?(?:sound|audio|volume|it)|turn (?:the )?(?:sound|volume) (?:back )?on)$", O);
    static readonly Regex volumeGet = new(@"^(?:what's|whats|what is) (?:the )?volume(?: level)?\??$|^volume(?: level)?$", O);
    static readonly Regex brightStep = new(@"^(?:brightness|screen brightness) (up|down)(?: (?:by )?(\d+))?$|^(?:increase|raise|lower|decrease|turn up|turn down) (?:the )?brightness(?: (?:by )?(\d+))?$", O);
    static readonly Regex brightSet = new(@"^(?:set|put|turn) (?:the )?brightness (?:to )?(\d{1,3})(?: ?%| percent)?$", O);
    static readonly Regex lockPc = new(@"^(?:lock|lock (?:the|my) (?:computer|pc|screen|windows|desktop))$", O);
    static readonly Regex sleepPc = new(@"^(?:sleep|sleep (?:the|my) (?:computer|pc)|put (?:the|my) (?:computer|pc) to sleep|go to sleep)$", O);
    static readonly Regex screenshot = new(@"^(?:take a )?screenshot(?: (?:of )?(?:this |the |my )?window)?$|^capture (?:the )?screen$|^screenshot (?:this|the) window$", O);
    static readonly Regex wifiStatus = new(@"^(?:what's|whats|what is) (?:my |the )?(?:wifi|wi-fi|network)(?: (?:status|name|connection))?\??$|^am i (?:connected to )?(?:the )?(?:wifi|wi-fi|internet)\??$", O);
    static readonly Regex battery = new(@"^(?:what's|whats|what is) (?:my |the )?battery(?: level| percentage)?\??$|^battery(?: level)?$", O);
    static readonly Regex ipAddress = new(@"^(?:what's|whats|what is) my ip(?: address)?\??$|^my ip(?: address)?$", O);
    static readonly Regex disk = new(@"^(?:how much )?(?:disk|drive) (?:space|storage)(?: is (?:free|left))?\??$|^free (?:disk )?space\??$|^how much (?:free )?space (?:is |do i have )?(?:left|free)?\??$|^(?:disk|drive) (?:free|usage)$", O);
    static readonly Regex memory = new(@"^(?:how much )?(?:memory|ram)(?: is)?(?: in use| used| free| usage)?\??$|^(?:memory|ram) (?:usage|use)$", O);
    static readonly Regex uptime = new(@"^uptime\??$|^how long has (?:this |the )?(?:computer|pc) been (?:on|up)\??$|^when did (?:this |the )?(?:computer|pc) (?:start|boot)(?: up)?\??$", O);

    static Step? System(string text)
    {
        if (volumeStep.Match(text) is { Success: true } step)
        {
            string direction = (step.Groups[1].Value + step.Groups[3].Value + step.Groups[5].Value).ToLowerInvariant();
            if (direction.Length == 0) direction = step.Groups[6].Value.ToLowerInvariant() is "increase" or "raise" ? "up" : "down";
            string amount = step.Groups[2].Value + step.Groups[4].Value + step.Groups[7].Value;
            bool up = direction is "up" or "louder" or "increase" or "raise";
            return Act("system", up ? "volume-up" : "volume-down", "", amount.Length > 0 ? Num(amount) : 0);
        }
        if (volumeSet.Match(text) is { Success: true } set && (set.Groups[1].Value + set.Groups[2].Value) is { Length: > 0 } level)
            return Act("system", "volume-set", "", Math.Clamp(Num(level), 0, 100));
        if (muteOn.IsMatch(text)) return Act("system", "mute");
        if (muteOff.IsMatch(text)) return Act("system", "unmute");
        if (volumeGet.IsMatch(text)) return Act("system", "volume-get");
        if (brightStep.Match(text) is { Success: true } bright)
        {
            string direction = (bright.Groups[1].Value + bright.Groups[4].Value).ToLowerInvariant();
            string amount = bright.Groups[2].Value + bright.Groups[3].Value + bright.Groups[5].Value;
            bool up = direction is "up" or "turn up" or "increase" or "raise";
            return Act("system", up ? "brightness-up" : "brightness-down", "", amount.Length > 0 ? Num(amount) : 0);
        }
        if (brightSet.Match(text) is { Success: true } brightSetMatch)
            return Act("system", "brightness-set", "", Math.Clamp(Num(brightSetMatch.Groups[1].Value), 0, 100));
        if (lockPc.IsMatch(text)) return Act("system", "lock");
        if (sleepPc.IsMatch(text)) return Act("system", "sleep");
        if (screenshot.IsMatch(text)) return Act("system", text.Contains("window", StringComparison.OrdinalIgnoreCase) ? "screenshot-window" : "screenshot");
        if (wifiStatus.IsMatch(text)) return Act("system", "wifi");
        if (battery.IsMatch(text)) return Act("system", "battery");
        if (ipAddress.IsMatch(text)) return Act("system", "ip");
        if (disk.IsMatch(text)) return Act("system", "disk");
        if (memory.IsMatch(text)) return Act("system", "memory");
        if (uptime.IsMatch(text)) return Act("system", "uptime");
        return null;
    }

    // ── power ──────────────────────────────────────────────────────────────────────────────────

    static readonly Regex shutdown = new(@"^(?:shut ?down|shut ?down (?:the|my) (?:computer|pc|windows)|turn off (?:the|my) (?:computer|pc))$", O);
    static readonly Regex restart = new(@"^(?:restart|reboot)(?: (?:the|my) (?:computer|pc|windows))?$", O);
    static readonly Regex cancelShutdown = new(@"^(?:cancel|abort|stop) (?:the )?(?:shutdown|restart|power ?off)$", O);

    static Step? Power(string text)
    {
        if (shutdown.IsMatch(text)) return Act("power", "shutdown");
        if (restart.IsMatch(text)) return Act("power", "restart");
        if (cancelShutdown.IsMatch(text)) return Act("power", "cancel-shutdown");
        return null;
    }

    // ── media ──────────────────────────────────────────────────────────────────────────────────

    static readonly Regex playPause = new(@"^(?:play ?pause|play|pause)(?: (?:the )?(?:music|media|video|song|track|it))?$", O);
    static readonly Regex nextTrack = new(@"^(?:next|skip)(?: (?:the )?(?:song|track|video|media))?$|^(?:next|skip) (?:song|track|video)$", O);
    static readonly Regex previousTrack = new(@"^(?:previous|last) (?:song|track|video)$|^(?:previous|back) track$", O);
    static readonly Regex stopMedia = new(@"^stop (?:the )?(?:music|media|playback|song|video)$", O);

    static Step? Media(string text)
    {
        if (playPause.IsMatch(text)) return Act("mediakey", "play-pause");
        if (nextTrack.IsMatch(text)) return Act("mediakey", "next");
        if (previousTrack.IsMatch(text)) return Act("mediakey", "previous");
        if (stopMedia.IsMatch(text)) return Act("mediakey", "stop");
        return null;
    }

    // ── timers, alarms, stopwatch, reminders ───────────────────────────────────────────────────

    static readonly Regex timerSet = new(@"^(?:set )?(?:a )?(?:timer|countdown)(?: for)? (\d+) ?(seconds?|secs?|minutes?|mins?|hours?|hrs?)$|^(\d+) ?(seconds?|secs?|minutes?|mins?|hours?|hrs?) (?:timer|countdown)$", O);
    static readonly Regex alarmSet = new(@"^(?:set )?(?:an? )?alarm(?: for| at)? (\d{1,2})(?::(\d{2}))? ?(am|pm)?$", O);
    static readonly Regex stopwatchStart = new(@"^start (?:a |the )?stopwatch$", O);
    static readonly Regex stopwatchStop = new(@"^stop (?:the )?stopwatch$", O);
    static readonly Regex stopwatchRead = new(@"^(?:how long has (?:it|that|the stopwatch) been (?:going|running)|read (?:the )?stopwatch|stopwatch|elapsed)$", O);
    static readonly Regex remind = new(@"^remind me (?:in (\d+) ?(seconds?|secs?|minutes?|mins?|hours?|hrs?)|at (\d{1,2})(?::(\d{2}))? ?(am|pm)?) to (.+)$|^remind me to (.+?) in (\d+) ?(seconds?|secs?|minutes?|mins?|hours?|hrs?)$", O);
    static readonly Regex cancelTimers = new(@"^(?:cancel|clear|stop|remove) (?:the |all |my )?(?:timers?|alarms?|reminders?)$|^cancel (?:everything you|all) (?:timers?|alarms?|reminders?)$", O);

    /// Seconds in a spoken duration such as 90 seconds, 5 minutes or 2 hours.
    public static double Seconds(double amount, string unit)
    {
        string word = unit.ToLowerInvariant();
        return word.StartsWith("hour", StringComparison.Ordinal) || word.StartsWith("hr", StringComparison.Ordinal) ? amount * 3600
            : word.StartsWith("min", StringComparison.Ordinal) ? amount * 60
            : amount;
    }

    static Step? Timer(string text)
    {
        if (timerSet.Match(text) is { Success: true } timer)
        {
            var (amount, unit) = timer.Groups[1].Success ? (timer.Groups[1].Value, timer.Groups[2].Value) : (timer.Groups[3].Value, timer.Groups[4].Value);
            double seconds = Seconds(Num(amount), unit);
            if (seconds is <= 0 or > 24 * 3600) return null;
            return Act("timer", "timer", "", seconds);
        }
        if (alarmSet.Match(text) is { Success: true } alarm)
        {
            if (Alarm(text) is { } when) return Act("timer", "alarm", "", when);
            return null;
        }
        if (stopwatchStart.IsMatch(text)) return Act("timer", "stopwatch-start");
        if (stopwatchStop.IsMatch(text)) return Act("timer", "stopwatch-stop");
        if (stopwatchRead.IsMatch(text)) return Act("timer", "stopwatch-read");
        if (remind.Match(text) is { Success: true } reminder)
        {
            bool trailing = reminder.Groups[7].Success;
            string message = trailing ? reminder.Groups[7].Value : reminder.Groups[6].Value;
            double seconds;
            if (trailing) seconds = Seconds(Num(reminder.Groups[8].Value), reminder.Groups[9].Value);
            else if (reminder.Groups[1].Success) seconds = Seconds(Num(reminder.Groups[1].Value), reminder.Groups[2].Value);
            else if (Alarm(text) is { } at) seconds = at;
            else return null;
            message = message.Trim();
            if (message.Length == 0) return null;
            return Act("remind", "remind", message, seconds);
        }
        if (cancelTimers.IsMatch(text)) return Act("timer", "cancel");
        return null;
    }

    /// An alarm time said as 7:30 am, 19:45 or 7 pm, as the seconds from now until that time next comes around.
    internal static double? Alarm(string text)
    {
        var match = alarmSet.Match(text);
        if (!match.Success) return null;
        if (!int.TryParse(match.Groups[1].Value, out int hour) || hour is < 0 or > 23) return null;
        int minute = match.Groups[2].Success ? int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture) : 0;
        if (minute is < 0 or > 59) return null;
        string meridiem = match.Groups[3].Value.ToLowerInvariant();
        if (meridiem.Length > 0)
        {
            if (hour is < 1 or > 12) return null;
            if (meridiem == "pm" && hour != 12) hour += 12;
            if (meridiem == "am" && hour == 12) hour = 0;
        }
        var now = DateTime.Now;
        var when = new DateTime(now.Year, now.Month, now.Day, hour, minute, 0, DateTimeKind.Local);
        if (when <= now) when = when.AddDays(1);
        return (when - now).TotalSeconds;
    }

    // ── the clock ──────────────────────────────────────────────────────────────────────────────

    static readonly Regex whatTime = new(@"^(?:what time is it|what's the time|whats the time|time)\??$", O);
    static readonly Regex whatDate = new(@"^(?:what's the date|whats the date|what is the date|what(?:'s| is)? (?:today's )?date|what day is it|today's date|date)\??$", O);
    static readonly Regex dayOf = new(@"^what day (?:is|was) (?:the )?(.+?)\??$", O);
    static readonly Regex dateIn = new(@"^(?:what's|whats|what is) the date (?:in|after) (\d+) (days?|weeks?|months?)$|^what (?:day|date) (?:will it be|is it) (?:in|after) (\d+) (days?|weeks?|months?)$", O);
    static readonly Regex timeIn = new(@"^(?:what(?:'s| is) the time in|what time is it in) ([a-z .'-]+?)\??$", O);
    static readonly Regex clockOnly = new(@"^(?:the )?clock$", O);

    /// A few well-known places and the Windows time zone each one reads.
    static readonly Dictionary<string, string> Zones = new(StringComparer.OrdinalIgnoreCase)
    {
        ["london"] = "GMT Standard Time", ["uk"] = "GMT Standard Time", ["manchester"] = "GMT Standard Time",
        ["dublin"] = "GMT Standard Time", ["lisbon"] = "GMT Standard Time",
        ["paris"] = "Romance Standard Time", ["berlin"] = "W. Europe Standard Time", ["amsterdam"] = "W. Europe Standard Time",
        ["rome"] = "W. Europe Standard Time", ["madrid"] = "Romance Standard Time", ["frankfurt"] = "W. Europe Standard Time",
        ["zurich"] = "W. Europe Standard Time", ["stockholm"] = "W. Europe Standard Time", ["oslo"] = "W. Europe Standard Time",
        ["copenhagen"] = "W. Europe Standard Time", ["vienna"] = "W. Europe Standard Time", ["warsaw"] = "Central European Standard Time",
        ["athens"] = "GTB Standard Time", ["istanbul"] = "Turkey Standard Time",
        ["moscow"] = "Russian Standard Time", ["dubai"] = "Arabian Standard Time", ["mumbai"] = "India Standard Time",
        ["delhi"] = "India Standard Time", ["bangkok"] = "SE Asia Standard Time", ["singapore"] = "Singapore Standard Time",
        ["hong kong"] = "China Standard Time", ["shanghai"] = "China Standard Time", ["beijing"] = "China Standard Time",
        ["tokyo"] = "Tokyo Standard Time", ["osaka"] = "Tokyo Standard Time", ["seoul"] = "Korea Standard Time",
        ["sydney"] = "AUS Eastern Standard Time", ["melbourne"] = "AUS Eastern Standard Time", ["brisbane"] = "E. Australia Standard Time",
        ["perth"] = "W. Australia Standard Time", ["adelaide"] = "Cen. Australia Standard Time", ["auckland"] = "New Zealand Standard Time",
        ["honolulu"] = "Hawaiian Standard Time", ["anchorage"] = "Alaskan Standard Time",
        ["los angeles"] = "Pacific Standard Time", ["san francisco"] = "Pacific Standard Time", ["seattle"] = "Pacific Standard Time",
        ["las vegas"] = "Pacific Standard Time", ["vancouver"] = "Pacific Standard Time",
        ["denver"] = "Mountain Standard Time", ["phoenix"] = "US Mountain Standard Time",
        ["chicago"] = "Central Standard Time", ["dallas"] = "Central Standard Time", ["houston"] = "Central Standard Time",
        ["new york"] = "Eastern Standard Time", ["washington"] = "Eastern Standard Time", ["boston"] = "Eastern Standard Time",
        ["miami"] = "Eastern Standard Time", ["toronto"] = "Eastern Standard Time", ["atlanta"] = "Eastern Standard Time",
        ["mexico city"] = "Central Standard Time (Mexico)", ["sao paulo"] = "E. South America Standard Time",
        ["buenos aires"] = "Argentina Standard Time", ["cape town"] = "South Africa Standard Time",
        ["johannesburg"] = "South Africa Standard Time"
    };

    // ── the clock ──────────────────────────────────────────────────────────────────────────────

    static Step? Time(string text)
    {
        var now = DateTime.Now;
        if (whatTime.IsMatch(text) || clockOnly.IsMatch(text))
            return Answer("It's " + now.ToString("h:mm tt", CultureInfo.InvariantCulture) + ".");
        if (whatDate.IsMatch(text))
            return Answer("It's " + now.ToString("dddd, d MMMM yyyy", CultureInfo.InvariantCulture) + ".");
        if (dayOf.Match(text) is { Success: true } day && TryDate(day.Groups[1].Value, out var date))
            return Answer($"{date.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)} is a {date.DayOfWeek}.");
        if (dateIn.Match(text) is { Success: true } later)
        {
            var (amountText, unitText) = later.Groups[1].Success ? (later.Groups[1].Value, later.Groups[2].Value) : (later.Groups[3].Value, later.Groups[4].Value);
            int amount = int.Parse(amountText, CultureInfo.InvariantCulture);
            string unit = unitText.ToLowerInvariant();
            var then = unit.StartsWith("week", StringComparison.Ordinal) ? now.AddDays(7 * amount)
                : unit.StartsWith("month", StringComparison.Ordinal) ? now.AddMonths(amount) : now.AddDays(amount);
            return Answer("In " + amountText + " " + unitText + " it will be " +
                then.ToString("dddd, d MMMM yyyy", CultureInfo.InvariantCulture) + ".");
        }
        if (timeIn.Match(text) is { Success: true } place && ZoneOf(place.Groups[1].Value) is { } zone)
        {
            var there = TimeZoneInfo.ConvertTime(now, zone);
            return Answer("It's " + there.ToString("h:mm tt", CultureInfo.InvariantCulture) + " in " +
                CultureInfo.InvariantCulture.TextInfo.ToTitleCase(place.Groups[1].Value.Trim()) + ".");
        }
        return null;
    }

    /// The zone a place name reads, when this PC knows that zone.
    static TimeZoneInfo? ZoneOf(string city)
    {
        string name = city.Trim().TrimEnd('?', '.', ' ');
        if (!Zones.TryGetValue(name, out string? id))
        {
            // "in Melbourne, Australia" or "in New York City": only the first place name counts.
            name = name.Split(',')[0].Trim();
            if (!Zones.TryGetValue(name, out id)) return null;
        }
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (Exception error) when (error is TimeZoneNotFoundException or InvalidTimeZoneException) { return null; }
    }

    static readonly Regex[] dateForms =
    {
        new(@"\A(\d{4})-(\d{1,2})-(\d{1,2})\z", O),
        new(@"\A(\d{1,2})[/.](\d{1,2})[/.](\d{4})\z", O),
        new(@"\A(?:the )?(\d{1,2})(?:st|nd|rd|th)? (?:of )?([a-z]+)(?: (\d{4}))?\z", O),
        new(@"\A([a-z]+) (?:the )?(\d{1,2})(?:st|nd|rd|th)?(?:,)?(?: (\d{4}))?\z", O),
        new(@"\A(\d{1,2})(?:st|nd|rd|th)?\z", O),
        new(@"\A([a-z]+)\z", O)
    };

    static readonly string[] months =
    {
        "january", "february", "march", "april", "may", "june", "july", "august", "september", "october", "november", "december"
    };

    /// A day said as a date: 25 December, December 25, 2026-12-25, the 25th, or a month name.
    internal static bool TryDate(string phrase, out DateTime date)
    {
        date = default;
        string text = phrase.Trim().TrimEnd('.', '?', ' ');
        var today = DateTime.Now;
        if (text.Length == 0 || text.Length > 40) return false;
        // 2026-12-25
        if (dateForms[0].Match(text) is { Success: true } iso &&
            int.TryParse(iso.Groups[1].Value, out int y) && int.TryParse(iso.Groups[2].Value, out int m1) && int.TryParse(iso.Groups[3].Value, out int d1) &&
            m1 is >= 1 and <= 12 && d1 is >= 1 and <= 31 && y is >= 1900 and <= 2999)
        {
            try { date = new DateTime(y, m1, d1); return true; } catch (ArgumentOutOfRangeException) { return false; }
        }
        // 25/12/2026, in the order this PC writes dates
        if (dateForms[1].Match(text) is { Success: true } local &&
            int.TryParse(local.Groups[1].Value, out int a) && int.TryParse(local.Groups[2].Value, out int b) && int.TryParse(local.Groups[3].Value, out int yy))
        {
            int day = a, month = b;
            if (!CultureInfo.CurrentCulture.DateTimeFormat.ShortDatePattern.StartsWith("M", StringComparison.Ordinal)) { day = a; month = b; }
            else { month = a; day = b; }
            try { date = new DateTime(yy, month, day); return true; } catch (ArgumentOutOfRangeException) { return false; }
        }
        // 25 December [2026], the 25th of December
        if (dateForms[2].Match(text) is { Success: true } dayMonth &&
            int.TryParse(dayMonth.Groups[1].Value, out int day2) && Month(dayMonth.Groups[2].Value) is { } month2)
        {
            int year = dayMonth.Groups[3].Success ? int.Parse(dayMonth.Groups[3].Value, CultureInfo.InvariantCulture) : today.Year;
            try { date = new DateTime(year, month2, day2); return true; } catch (ArgumentOutOfRangeException) { return false; }
        }
        // December 25 [2026]
        if (dateForms[3].Match(text) is { Success: true } monthDay &&
            Month(monthDay.Groups[1].Value) is { } month3 && int.TryParse(monthDay.Groups[2].Value, out int day3))
        {
            int year = monthDay.Groups[3].Success ? int.Parse(monthDay.Groups[3].Value, CultureInfo.InvariantCulture) : today.Year;
            try { date = new DateTime(year, month3, day3); return true; } catch (ArgumentOutOfRangeException) { return false; }
        }
        // the 25th: the next one of that day of the month
        if (dateForms[4].Match(text) is { Success: true } ordinal && int.TryParse(ordinal.Groups[1].Value, out int day4) && day4 is >= 1 and <= 31)
        {
            var guess = new DateTime(today.Year, today.Month, 1);
            for (int i = 0; i < 13; i++)
            {
                var month = guess.AddMonths(i);
                if (day4 > DateTime.DaysInMonth(month.Year, month.Month)) continue;
                var candidate = new DateTime(month.Year, month.Month, day4);
                if (candidate >= today.Date) { date = candidate; return true; }
            }
            return false;
        }
        // a month name: the first of that month next
        if (dateForms[5].Match(text) is { Success: true } named && Month(named.Groups[1].Value) is { } month5)
        {
            date = new DateTime(today.Year, month5, 1);
            if (date < today.Date) date = date.AddYears(1);
            return true;
        }
        return false;
    }

    static int? Month(string name)
    {
        int index = Array.IndexOf(months, name.ToLowerInvariant());
        if (index >= 0) return index + 1;
        for (int i = 0; i < months.Length; i++)
            if (months[i].Length >= 3 && months[i].StartsWith(name.ToLowerInvariant(), StringComparison.Ordinal)) return i + 1;
        return null;
    }

    // ── maths and conversions ──────────────────────────────────────────────────────────────────

    static readonly Regex percentOf = new(@"^(?:(?:what is|what's|whats|calculate|work out|how much is) )?(\d+(?:\.\d+)?) ?(?:%|percent) of (\d+(?:\.\d+)?)\??$", O);
    static readonly Regex tipOn = new(@"^(?:what's the )?tip on \$?(\d+(?:\.\d+)?)(?: at (\d+(?:\.\d+)?) ?(?:%|percent))?$|^(\d+(?:\.\d+)?) ?(?:%|percent) tip on \$?(\d+(?:\.\d+)?)$", O);
    static readonly Regex discountOff = new(@"^(?:(?:what is|what's|whats) )?(\d+(?:\.\d+)?) ?(?:%|percent) off \$?(\d+(?:\.\d+)?)\??$", O);
    static readonly Regex percentChange = new(@"^(?:what(?:'s| is) (?:the )?)?(?:percent|percentage) (?:change|increase|decrease|difference) from (\d+(?:\.\d+)?) to (\d+(?:\.\d+)?)\??$", O);
    static readonly Regex convertUnit = new(@"^(?:convert )?(\d+(?:\.\d+)?) ?(degrees? )?([a-z°]+) ?(?:to|in|into|as) (degrees? )?([a-z°]+)\??$", O);
    static readonly Regex hexToRgb = new(@"^(?:convert )?#?([0-9a-f]{6}) (?:to|in) rgb$|^hex #?([0-9a-f]{6}) (?:to|in) rgb$", O);
    static readonly Regex rgbToHex = new(@"^(?:convert )?rgb ?\(?(\d{1,3}) ?,? ?(\d{1,3}) ?,? ?(\d{1,3})\)? (?:to|in) hex$", O);
    static readonly Regex randomNumber = new(@"^(?:give me |pick |choose |pick me )?(?:a )?random number(?: between)? (\d+) (?:and|to) (\d+)$", O);
    static readonly Regex diceRoll = new(@"^(?:roll|throw|cast) (?:a |the |me )?(?:d(\d{1,3})|(\d{1,3})[- ]sided (?:die|dice)|dice|die|d6|d20)$|^roll a die$", O);
    static readonly Regex coinFlip = new(@"^(?:flip|toss) (?:a )?coin$|^coin flip$", O);
    static readonly Regex roundNumber = new(@"^round (\d+(?:\.\d+)?) to (\d+) (?:decimal places?|decimals?|dp)$", O);

    static Step? MathOrConvert(string text)
    {
        if (percentOf.Match(text) is { Success: true } pct)
            return Answer($"{pct.Groups[1].Value}% of {pct.Groups[2].Value} is {Format(Num(pct.Groups[2].Value) * Num(pct.Groups[1].Value) / 100)}.");
        if (tipOn.Match(text) is { Success: true } tip)
        {
            bool percentFirst = tip.Groups[3].Success;
            double percent = percentFirst ? Num(tip.Groups[3].Value) : tip.Groups[2].Success ? Num(tip.Groups[2].Value) : 15;
            double amount = percentFirst ? Num(tip.Groups[4].Value) : Num(tip.Groups[1].Value);
            double tipValue = amount * percent / 100;
            return Answer($"A {Format(percent)}% tip on {Format(amount)} is {Format(tipValue)}, so {Format(amount + tipValue)} in total.");
        }
        if (discountOff.Match(text) is { Success: true } off)
        {
            double percent = Num(off.Groups[1].Value), amount = Num(off.Groups[2].Value);
            double saving = amount * percent / 100;
            return Answer($"{Format(percent)}% off {Format(amount)} is {Format(amount - saving)} (you save {Format(saving)}).");
        }
        if (percentChange.Match(text) is { Success: true } change)
        {
            double from = Num(change.Groups[1].Value), to = Num(change.Groups[2].Value);
            if (from == 0) return Answer("The change from zero has no percentage.");
            double difference = (to - from) / Math.Abs(from) * 100;
            if (difference == 0) return Answer($"From {Format(from)} to {Format(to)} is no change.");
            return Answer($"From {Format(from)} to {Format(to)} is {(difference > 0 ? "an increase" : "a decrease")} of {Format(Math.Abs(difference))}%.");
        }
        if (hexToRgb.Match(text) is { Success: true } hexText)
        {
            string hex = hexText.Groups[1].Success ? hexText.Groups[1].Value : hexText.Groups[2].Value;
            int value = int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return Answer($"#{hex.ToLowerInvariant()} is rgb({value >> 16 & 255}, {value >> 8 & 255}, {value & 255}).");
        }
        if (rgbToHex.Match(text) is { Success: true } rgb)
        {
            if (!int.TryParse(rgb.Groups[1].Value, out int r) || !int.TryParse(rgb.Groups[2].Value, out int g) || !int.TryParse(rgb.Groups[3].Value, out int b) ||
                r > 255 || g > 255 || b > 255) return null;
            return Answer($"rgb({r}, {g}, {b}) is #{r:x2}{g:x2}{b:x2}.");
        }
        if (convertUnit.Match(text) is { Success: true } unit && unit.Groups[3].Value is not ("" or "percent") &&
            Units.ContainsKey(unit.Groups[3].Value) && Units.ContainsKey(unit.Groups[5].Value) &&
            UnitAnswer(Num(unit.Groups[1].Value), unit.Groups[3].Value, unit.Groups[5].Value) is { } unitResult)
            return Answer(unitResult);
        if (randomNumber.Match(text) is { Success: true } range &&
            int.TryParse(range.Groups[1].Value, out int low) && int.TryParse(range.Groups[2].Value, out int high) && high >= low)
            return Answer("It's " + Random.Shared.Next(low, high + 1) + ".");
        if (diceRoll.Match(text) is { Success: true } roll)
        {
            int sides = roll.Groups[1].Success ? int.Parse(roll.Groups[1].Value, CultureInfo.InvariantCulture)
                : roll.Groups[2].Success ? int.Parse(roll.Groups[2].Value, CultureInfo.InvariantCulture) : 6;
            if (sides < 2) sides = 6;
            return Answer($"You rolled a {Random.Shared.Next(1, sides + 1)} on a d{sides}.");
        }
        if (coinFlip.IsMatch(text)) return Answer(Random.Shared.Next(2) == 0 ? "Heads." : "Tails.");
        if (roundNumber.Match(text) is { Success: true } round &&
            int.TryParse(round.Groups[2].Value, out int places) && places is >= 0 and <= 12)
            return Answer($"{round.Groups[1].Value} rounded to {places} decimal places is {Math.Round(Num(round.Groups[1].Value), places, MidpointRounding.AwayFromZero).ToString("0." + new string('0', places), CultureInfo.InvariantCulture)}.");
        return null;
    }

    sealed record UnitDef(string Family, double Factor, string One, string Many);

    static readonly Dictionary<string, UnitDef> Units = BuildUnits();

    static Dictionary<string, UnitDef> BuildUnits()
    {
        var map = new Dictionary<string, UnitDef>(StringComparer.OrdinalIgnoreCase);
        void Add(string family, double factor, string one, string many, params string[] names)
        {
            var def = new UnitDef(family, factor, one, many);
            foreach (string name in names) map[name] = def;
        }
        // length, in metres
        Add("length", 0.001, "millimetre", "millimetres", "mm", "millimetre", "millimetres", "millimeter", "millimeters");
        Add("length", 0.01, "centimetre", "centimetres", "cm", "centimetre", "centimetres", "centimeter", "centimeters");
        Add("length", 1, "metre", "metres", "m", "metre", "metres", "meter", "meters");
        Add("length", 1000, "kilometre", "kilometres", "km", "kilometre", "kilometres", "kilometer", "kilometers");
        Add("length", 0.0254, "inch", "inches", "in", "inch", "inches");
        Add("length", 0.3048, "foot", "feet", "ft", "foot", "feet");
        Add("length", 0.9144, "yard", "yards", "yd", "yard", "yards");
        Add("length", 1609.344, "mile", "miles", "mi", "mile", "miles");
        // mass, in grams
        Add("mass", 0.001, "milligram", "milligrams", "mg", "milligram", "milligrams");
        Add("mass", 1, "gram", "grams", "g", "gram", "grams");
        Add("mass", 1000, "kilogram", "kilograms", "kg", "kilo", "kilos", "kilogram", "kilograms");
        Add("mass", 28.349523125, "ounce", "ounces", "oz", "ounce", "ounces");
        Add("mass", 453.59237, "pound", "pounds", "lb", "lbs", "pound", "pounds");
        Add("mass", 6350.29318, "stone", "stone", "st", "stone", "stones");
        Add("mass", 1000000, "tonne", "tonnes", "t", "tonne", "tonnes", "ton", "tons");
        // volume, in litres
        Add("volume", 0.001, "millilitre", "millilitres", "ml", "millilitre", "millilitres", "milliliter", "milliliters");
        Add("volume", 1, "litre", "litres", "l", "litre", "litres", "liter", "liters");
        Add("volume", 3.785411784, "gallon", "gallons", "gal", "gallon", "gallons");
        Add("volume", 0.946352946, "quart", "quarts", "qt", "quart", "quarts");
        Add("volume", 0.473176473, "pint", "pints", "pt", "pint", "pints");
        Add("volume", 0.2365882365, "cup", "cups", "cup", "cups");
        // speed, in kilometres an hour
        Add("speed", 1, "kilometre an hour", "kilometres an hour", "kph", "kmh", "km/h");
        Add("speed", 1.609344, "mile an hour", "miles an hour", "mph", "mi/h", "mi/hr");
        Add("speed", 3.6, "metre a second", "metres a second", "m/s", "mps");
        Add("speed", 1.852, "knot", "knots", "kn", "knot", "knots");
        // time, in seconds
        Add("time", 1, "second", "seconds", "s", "sec", "secs", "second", "seconds");
        Add("time", 60, "minute", "minutes", "min", "mins", "minute", "minutes");
        Add("time", 3600, "hour", "hours", "h", "hr", "hrs", "hour", "hours");
        Add("time", 86400, "day", "days", "d", "day", "days");
        Add("time", 604800, "week", "weeks", "wk", "week", "weeks");
        // data, in bytes
        Add("data", 1, "byte", "bytes", "b", "byte", "bytes");
        Add("data", 1024, "kilobyte", "kilobytes", "kb", "k", "kilobyte", "kilobytes");
        Add("data", 1048576, "megabyte", "megabytes", "mb", "megabyte", "megabytes");
        Add("data", 1073741824, "gigabyte", "gigabytes", "gb", "gigabyte", "gigabytes");
        Add("data", 1099511627776.0, "terabyte", "terabytes", "tb", "terabyte", "terabytes");
        // temperature
        Add("temperature", 1, "degree Celsius", "degrees Celsius", "c", "°c", "celsius", "centigrade");
        Add("temperature", 1, "degree Fahrenheit", "degrees Fahrenheit", "f", "°f", "fahrenheit");
        Add("temperature", 1, "kelvin", "kelvin", "k", "kelvin");
        return map;
    }

    /// "5 km" in miles: the converted amount with its unit, or nothing when the two units do not mix.
    internal static string? UnitAnswer(double value, string fromUnit, string toUnit)
    {
        if (!Units.TryGetValue(fromUnit.Trim(), out var from) || !Units.TryGetValue(toUnit.Trim(), out var to)) return null;
        if (from.Family != to.Family) return null;
        double answer;
        if (from.Family == "temperature")
        {
            double celsius = from.One == "degree Celsius" ? value : from.One == "degree Fahrenheit" ? (value - 32) * 5 / 9 : value - 273.15;
            answer = to.One == "degree Celsius" ? celsius : to.One == "degree Fahrenheit" ? celsius * 9 / 5 + 32 : celsius + 273.15;
        }
        else answer = value * from.Factor / to.Factor;
        string unit = Math.Abs(answer - 1) < 1e-9 ? to.One : to.Many;
        return $"{Format(value)} {from.Many} is {Format(answer)} {unit}.";
    }
    // ── notes and lists ────────────────────────────────────────────────────────────────────────

    static readonly Regex todoAdd = new(@"^(?:add|put) (.+?) (?:to|on) my (?:todo|to-do|to do) list$|^add (?:a |an )?(?:todo|to-do|task)(?: item)?\s*:? ?(.+)$|^(?:todo|to-do)\s*: ?(.+)$", O);
    static readonly Regex todoList = new(@"^(?:show|what's on|whats on|what is on|read|list)(?: me)?(?: my)? (?:todo|to-do|to do) list\??$|^my (?:todos|to-dos|to dos)\??$|^(?:todo|to-do) list\??$", O);
    static readonly Regex todoDone = new(@"^(?:mark|cross off|tick|check off|complete|finish) (.+?)(?: (?:as )?(?:done|off|complete|finished))?$|^(.+?) is done$", O);
    static readonly Regex todoClear = new(@"^clear (?:my |the )?(?:todo|to-do|to do) list$", O);
    static readonly Regex noteAppend1 = new(@"^(?:add|append) (?:this )?to my notes?\s*:? ?(.+)$", O);
    static readonly Regex noteAppend2 = new(@"^append (.+?) to my notes?$|^add (.+?) to my notes?$", O);
    static readonly Regex noteRead = new(@"^read(?: me)? my notes?(?: aloud)?$|^read(?: me)? the notes? aloud$", O);

    static Step? Notes(string text)
    {
        if (todoClear.IsMatch(text)) return Act("todo", "clear");
        if (todoList.IsMatch(text)) return Act("todo", "list");
        if (todoAdd.Match(text) is { Success: true } add)
        {
            string item = (add.Groups[1].Value + add.Groups[2].Value + add.Groups[3].Value).Trim();
            if (item.Length > 0) return Act("todo", "add", item);
        }
        if (todoDone.Match(text) is { Success: true } done)
        {
            string item = (done.Groups[1].Value + done.Groups[2].Value).Trim().TrimEnd('.', ',', '!');
            if (item.Length > 0) return Act("todo", "done", item);
        }
        if (noteRead.IsMatch(text)) return Act("note", "read");
        if (noteAppend1.Match(text) is { Success: true } first) return Act("note", "append", first.Groups[1].Value.Trim());
        if (noteAppend2.Match(text) is { Success: true } second)
            return Act("note", "append", (second.Groups[1].Value + second.Groups[2].Value).Trim());
        return null;
    }

    // ── the clipboard and its text ─────────────────────────────────────────────────────────────

    static readonly Regex clipRead = new(@"^(?:what's|whats|what is) (?:in |on )?my clipboard\??$|^what's on my clipboard\??$|^read (?:out )?my clipboard$|^my clipboard$|^clipboard$", O);
    static readonly Regex clipAloud = new(@"^read (?:my |the )?clipboard aloud$|^speak (?:my |the )?clipboard$|^say (?:my |the )?clipboard$", O);
    static readonly Regex clipWords = new(@"^(?:how many )?words(?:\s+(?:are|is))?(?:\s+there)?(?:\s+in)?(?:\s+(?:my|the))?\s+clipboard\??$|^word count\??$|^how many words\??$", O);
    static readonly Regex clipChars = new(@"^(?:how many )?(?:characters?|chars?|letters)(?:\s+(?:are|is))?(?:\s+there)?(?:\s+in)?(?:\s+(?:my|the))?\s+clipboard\??$|^character count\??$|^how many characters\??$", O);
    static readonly Regex textUpper = new(@"^(?:make|set|convert|change|put) (?:my |the )?clipboard (?:to )?(?:all )?(?:upper ?case|capitals?|caps)$|^upper ?case (?:my |the )?clipboard$", O);
    static readonly Regex textLower = new(@"^(?:make|set|convert|change|put) (?:my |the )?clipboard (?:to )?(?:all )?lower ?case$|^lower ?case (?:my |the )?clipboard$", O);
    static readonly Regex textTitle = new(@"^(?:make|set|convert|change) (?:my |the )?clipboard (?:to )?title ?case$|^title ?case (?:my |the )?clipboard$", O);
    static readonly Regex textSort = new(@"^sort (?:the lines(?: of)? )?(?:my |the )?clipboard$|^sort (?:my |the )?clipboard lines?$", O);
    static readonly Regex textDedupe = new(@"^(?:remove|drop|delete) (?:the )?(?:duplicate|repeated|repeat) lines (?:from|in) (?:my |the )?clipboard$|^dedupe (?:my |the )?clipboard$", O);
    static readonly Regex textReverse = new(@"^(?:reverse|flip) (?:the )?(?:lines|order)(?: of)? (?:my |the )?clipboard$", O);
    static readonly Regex clipToNote = new(@"^(?:save|put|copy|add) (?:my |the )?clipboard to (?:a |my )?note$|^note what's on my clipboard$", O);

    static Step? Clipboard(string text)
    {
        if (clipAloud.IsMatch(text)) return Act("clipboard", "read-aloud");
        if (clipToNote.IsMatch(text)) return Act("note", "clipboard");
        if (clipRead.IsMatch(text)) return Act("clipboard", "read");
        if (clipWords.IsMatch(text)) return Act("clipboard", "words");
        if (clipChars.IsMatch(text)) return Act("clipboard", "characters");
        if (textUpper.IsMatch(text)) return Act("text", "upper");
        if (textLower.IsMatch(text)) return Act("text", "lower");
        if (textTitle.IsMatch(text)) return Act("text", "title");
        if (textSort.IsMatch(text)) return Act("text", "sort");
        if (textDedupe.IsMatch(text)) return Act("text", "dedupe");
        if (textReverse.IsMatch(text)) return Act("text", "reverse");
        return null;
    }

    /// The clipboard text with each line trimmed of trailing spaces, for the text commands.
    public static string Transform(string verb, string original)
    {
        string ending = original.Contains("\r\n") ? "\r\n" : "\n";
        var lines = original.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n').ToList();
        switch (verb)
        {
            case "upper": return original.ToUpperInvariant();
            case "lower": return original.ToLowerInvariant();
            case "title": return Regex.Replace(original.ToLowerInvariant(), @"\b\p{L}", match => match.Value.ToUpperInvariant());
            case "sort": return string.Join(ending, lines.Where(line => line.Length > 0).OrderBy(line => line, StringComparer.CurrentCultureIgnoreCase));
            case "dedupe": return string.Join(ending, lines.Where((line, index) => lines.FindIndex(other => other == line) == index));
            case "reverse": return string.Join(ending, lines.AsEnumerable().Reverse());
            default: return original;
        }
    }

    // ── files ──────────────────────────────────────────────────────────────────────────────────

    static readonly Regex openFolder = new(@"^open (?:my |the )?(downloads|desktop|documents|pictures|photos|music|videos)(?: folder| directory)?$", O);
    static readonly Regex findFile = new(@"^find (?:me )?(?:a |the )?file (?:called|named) (.+)$|^find (?:the )?file (?:called|named) (.+)$|^search for (?:a |the )?file (?:called|named) (.+)$", O);
    static readonly Regex folderSize = new(@"^(?:how big is|what(?:'s| is) the size of|size of) (?:the )?(.+?)(?: folder| directory)?\??$", O);
    static readonly Regex makeFolder = new(@"^(?:make|create)(?: a)?(?: new)? folder(?: (?:called|named) (.+?))?(?: on (?:the )?desktop)?$", O);
    static readonly Regex openRecycle = new(@"^open (?:the )?recycle bin$", O);
    static readonly Regex emptyRecycle = new(@"^empty (?:the )?recycle bin$|^clear (?:the )?recycle bin$", O);
    static readonly Regex openAirglide = new(@"^(?:open|show) (?:the |my )?airglide folder$|^(?:show|open) what airglide (?:saved|made)$", O);

    static Step? Files(string text)
    {
        if (openRecycle.IsMatch(text)) return Act("recycle", "open");
        if (emptyRecycle.IsMatch(text)) return Act("recycle", "empty");
        if (openAirglide.IsMatch(text)) return Act("files", "open-airglide");
        if (openFolder.Match(text) is { Success: true } folder) return Act("files", "open-folder", folder.Groups[1].Value == "photos" ? "pictures" : folder.Groups[1].Value);
        if (findFile.Match(text) is { Success: true } find)
        {
            string name = (find.Groups[1].Value + find.Groups[2].Value + find.Groups[3].Value).Trim().Trim('"', '“', '”');
            if (name.Length > 0) return Act("files", "find", name);
        }
        if (makeFolder.Match(text) is { Success: true } made)
        {
            string name = made.Groups[1].Value.Trim().Trim('"', '“', '”');
            if (name.Length > 0) return Act("files", "mkdir", name);
        }
        if (folderSize.Match(text) is { Success: true } sized) return Act("files", "size", sized.Groups[1].Value.Trim());
        return null;
    }

    // ── the web ────────────────────────────────────────────────────────────────────────────────

    static readonly Regex openSite = new(@"^(?:open|go to|visit) (?:the )?(?:website |site |page )?(.+)$", O);
    static readonly Regex searchWeb = new(@"^(?:search|look)(?: the web| online)? for (.+)$|^google (?:for )?(.+)$|^search google for (.+)$", O);
    static readonly Regex searchYouTube = new(@"^(?:search youtube for|youtube search for|youtube) (.+)$|^search for (.+?) on youtube$", O);
    static readonly Regex mapsQuery = new(@"^(?:directions to|map of|maps search for) (.+)$|^show (?:me )?(.+?) on (?:the )?map$", O);

    static readonly Dictionary<string, string> Sites = new(StringComparer.OrdinalIgnoreCase)
    {
        ["youtube"] = "https://www.youtube.com", ["google"] = "https://www.google.com", ["gmail"] = "https://mail.google.com",
        ["maps"] = "https://maps.google.com", ["github"] = "https://github.com", ["reddit"] = "https://www.reddit.com",
        ["wikipedia"] = "https://www.wikipedia.org", ["chatgpt"] = "https://chatgpt.com", ["amazon"] = "https://www.amazon.com.au",
        ["netflix"] = "https://www.netflix.com", ["spotify"] = "https://open.spotify.com", ["twitter"] = "https://x.com",
        ["x"] = "https://x.com", ["facebook"] = "https://www.facebook.com", ["instagram"] = "https://www.instagram.com",
        ["linkedin"] = "https://www.linkedin.com", ["ebay"] = "https://www.ebay.com.au", ["bunnings"] = "https://www.bunnings.com.au",
        ["outlook"] = "https://outlook.live.com", ["hotmail"] = "https://outlook.live.com", ["whatsapp"] = "https://web.whatsapp.com",
        ["discord"] = "https://discord.com/app", ["twitch"] = "https://www.twitch.tv", ["tiktok"] = "https://www.tiktok.com",
        ["pinterest"] = "https://www.pinterest.com", ["stack overflow"] = "https://stackoverflow.com",
        ["abc news"] = "https://www.abc.net.au/news", ["news"] = "https://news.google.com"
    };

    /// The address a spoken site name means: a known site, an address with a dot, or nothing.
    internal static string? SiteAddress(string target)
    {
        string name = target.Trim().TrimEnd('.', '?', ' ');
        if (name.Length == 0 || name.Length > 120) return null;
        if (name.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || name.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return name;
        if (Sites.TryGetValue(name, out string? known)) return known;
        if (name.StartsWith("www.", StringComparison.OrdinalIgnoreCase) || Regex.IsMatch(name, @"\A[a-z0-9-]+(\.[a-z0-9-]+)+(/\S*)?\z"))
            return "https://" + name;
        return null;
    }

    // Words that name a browser belong to the browser area: "search for X in Opera", "google X in chrome".
    static readonly Regex namesBrowser = new(
        @"\b(?:in|on|with|using|from)\s+(?:opera(?:\s+gx)?|opera browser|chrome|google chrome|edge|microsoft edge|firefox|mozilla firefox|brave|vivaldi)\b", O);

    static Step? Web(string text)
    {
        if (namesBrowser.IsMatch(text)) return null;
        if (searchYouTube.Match(text) is { Success: true } video)
        {
            string query = (video.Groups[1].Value + video.Groups[2].Value).Trim();
            if (query.Length > 0) return Act("web", "youtube", query);
        }
        if (mapsQuery.Match(text) is { Success: true } maps)
        {
            string query = (maps.Groups[1].Value + maps.Groups[2].Value).Trim();
            if (query.Length > 0) return Act("web", "maps", query);
        }
        if (searchWeb.Match(text) is { Success: true } search)
        {
            string query = (search.Groups[1].Value + search.Groups[2].Value + search.Groups[3].Value).Trim();
            if (query.Length > 0) return Act("web", "search", query);
        }
        if (openSite.Match(text) is { Success: true } site && SiteAddress(site.Groups[1].Value) is { } address)
            return Act("web", "open", address);
        return null;
    }

    // ── who and what is on this PC ─────────────────────────────────────────────────────────────

    static readonly Regex userName = new(@"^(?:what's|what is|whats) my (?:username|user name|account name)\??$|^who am i\??$", O);
    static readonly Regex machineName = new(@"^(?:what's|what is|whats) my (?:computer name|hostname|pc name|machine name|device name)\??$", O);
    static readonly Regex topProcesses = new(@"^(?:what's|what is|whats) (?:using (?:the )?most (?:memory|cpu)|running)(?: right now)?\??$|^top processes$|^what apps are (?:using|running)(?: the most memory)?\??$", O);

    static Step? Info(string text)
    {
        if (userName.IsMatch(text)) return Act("info", "user");
        if (machineName.IsMatch(text)) return Act("info", "host");
        if (topProcesses.IsMatch(text)) return Act("info", "top");
        return null;
    }
}

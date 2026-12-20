using System.Globalization;

namespace Airglide;

/// Sound, displays and power extras without a model: per-app volume and mute, audio devices,
/// screen resolution and displays, hibernation, turning the screen off, a sleep timer and keeping
/// the PC awake. Parsed here; carried out on Windows in LocalActionsRunner.SndDisp.cs.
static partial class LocalActions
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void RegisterSndDispArea()
    {
        RegisterArea("snddisp", "Sound and display", ParseSndDisp);
        RegisterArea("displayset", "Changing the display", ParseSndDisp);
    }

    // The same flags as the shared O, as a constant so this file's regex fields do not depend on
    // which partial file the compiler initialises first.
    const RegexOptions Flags = RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;

    const string AppPattern = @"(?<app>[a-z0-9][a-z0-9 .+&'’-]{0,30}?)";
    const string LevelPattern = @"(?<level>\d{1,3}|half|full|max(?:imum)?|zero)(?: ?%| ?percent)?";
    const string DurationPattern = @"(?<n>\d{1,3}|an?) ?(?<unit>seconds?|secs?|minutes?|mins?|hours?|hrs?)";

    static Step? ParseSndDisp(string text)
    {
        if (resolutionSet.Match(text) is { Success: true } mode)
        {
            string widthText = mode.Groups["w"].Success ? mode.Groups["w"].Value : mode.Groups["w2"].Value;
            string heightText = mode.Groups["h"].Success ? mode.Groups["h"].Value : mode.Groups["h2"].Value;
            if (int.TryParse(widthText, out int width) && int.TryParse(heightText, out int height) &&
                width is >= 320 and <= 10000 && height is >= 200 and <= 10000)
                return Act("displayset", "resolution-set", "", width, height);
            return null;
        }
        if (resolutionGet.IsMatch(text)) return Act("snddisp", "resolution-get");
        if (displayList.IsMatch(text)) return Act("snddisp", "display-list");
        if (audioDevices.IsMatch(text)) return Act("snddisp", "audio-devices");
        if (audioDefault.IsMatch(text)) return Act("snddisp", "audio-default");

        if (appVolumeGet.Match(text) is { Success: true } loud && NamedApp(loud.Groups["app"].Value) is { } loudApp)
            return Act("snddisp", "app-volume-get", loudApp);
        if (appMuteOf.Match(text) is { Success: true } muteOf && NamedApp(muteOf.Groups["app"].Value) is { } muteOfApp)
            return Act("snddisp", "app-mute", muteOfApp, MuteLevel(muteOf.Groups["act"].Value));
        if (appMute.Match(text) is { Success: true } mute && NamedApp(mute.Groups["app"].Value) is { } muteApp)
            return Act("snddisp", "app-mute", muteApp, MuteLevel(mute.Groups["act"].Value));
        if (AppVolumeStep(text) is { } volume) return volume;

        if (sleepTimer.Match(text) is { Success: true } timer && DurationSeconds(timer) is { } sleepSeconds)
            return Act("snddisp", "sleep-timer", "", sleepSeconds);
        if (keepAwakeStop.IsMatch(text)) return Act("snddisp", "keep-awake-stop");
        if (keepAwake.Match(text) is { Success: true } awake && DurationSeconds(awake) is { } awakeSeconds)
            return Act("snddisp", "keep-awake", "", awakeSeconds);
        if (hibernate.IsMatch(text)) return Act("snddisp", "hibernate");
        if (screenOff.IsMatch(text)) return Act("snddisp", "screen-off");
        return null;
    }

    // ── per-app volume and mute ───────────────────────────────────────────────────────────────

    static readonly Regex appVolumeGet = new(
        @"^how loud is " + AppPattern + @"(?: right now| at the moment| currently)?$" +
        @"|^what(?:'s| is|s) " + AppPattern + @"(?:'s|’s)? (?:volume|audio|sound)(?: level| set to)?$" +
        @"|^what(?:'s| is|s) the (?:volume|audio|sound)(?: level)? (?:of|for) " + AppPattern + @"(?:'s|’s)?$" +
        @"|^what volume is " + AppPattern + @" (?:at|set to)$", Flags);

    static readonly Regex appMuteOf = new(
        @"^(?<act>mute|unmute|un-mute) (?:the |my )?(?:audio|sound|volume) (?:for|of) " + AppPattern + @"(?:'s|’s)?$", Flags);

    static readonly Regex appMute = new(
        @"^(?<act>mute|unmute|un-mute) (?:the |my )?" + AppPattern + @"(?:'s|’s)?(?: (?:audio|sound|volume))?$", Flags);

    static readonly Regex appVolumeFor = new(
        @"^(?:set|put|change|adjust|lower|drop|reduce|turn|bring) (?:the |my )?(?:volume|audio|sound) (?:for|of) " +
        AppPattern + @"(?:'s|’s)?(?: (?:down|up))? (?:to|at) " + LevelPattern + "$", Flags);

    static readonly Regex appVolumeTurn = new(
        @"^(?:turn|bring|take|put|push|drop|lower|set|make) (?:the |my )?" + AppPattern +
        @"(?:'s|’s)? (?:volume |audio |sound )?(?:down|up) to " + LevelPattern + "$", Flags);

    static readonly Regex appVolumeTo = new(
        @"^(?:set|put|change|adjust|turn|lower|drop|reduce|bring|take) (?:the |my )?" + AppPattern +
        @"(?:'s|’s)? (?:volume |audio |sound )?(?:to|at) " + LevelPattern + "$", Flags);

    static Step? AppVolumeStep(string text)
    {
        foreach (var rule in new[] { appVolumeFor, appVolumeTurn, appVolumeTo })
            if (rule.Match(text) is { Success: true } match && NamedApp(match.Groups["app"].Value) is { } app &&
                VolumeLevel(match.Groups["level"].Value) is { } percent)
                return Act("snddisp", "app-volume", app, percent);
        return null;
    }

    static double MuteLevel(string act) => string.Equals(act, "mute", StringComparison.OrdinalIgnoreCase) ? 1 : 0;

    static double? VolumeLevel(string word)
    {
        string value = word.ToLowerInvariant();
        if (value == "half") return 50;
        if (value is "full" or "max" or "maximum") return 100;
        if (value == "zero") return 0;
        if (!double.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out double number)) return null;
        return Math.Clamp(number, 0, 100);
    }

    static readonly HashSet<string> NotAnApp = new(StringComparer.OrdinalIgnoreCase)
    {
        "the", "a", "an", "my", "this", "that", "it", "them", "me", "you", "volume", "sound", "audio", "level",
        "speakers", "speaker", "output", "outputs", "pc", "computer", "laptop", "machine", "system", "screen",
        "display", "monitor", "music", "media", "bass", "treble", "everything", "all", "default", "down", "up",
        "on", "off", "half", "full", "zero"
    };

    /// The app a phrase names, or nothing when it names a thing rather than an app.
    static string? NamedApp(string raw)
    {
        string app = raw.Trim();
        if (app.EndsWith("'s", StringComparison.Ordinal) || app.EndsWith("’s", StringComparison.Ordinal))
            app = app[..^2].Trim();
        if (app.Length is 0 or > 32) return null;
        string lower = app.ToLowerInvariant();
        if (NotAnApp.Contains(lower)) return null;
        if (NotAnApp.Contains(lower.Split(' ')[0])) return null;
        if (lower.StartsWith("the ", StringComparison.Ordinal) || lower.StartsWith("my ", StringComparison.Ordinal) ||
            lower.Contains(" volume") || lower.Contains(" sound") || lower.Contains(" audio") ||
            lower.Contains(" down") || lower.Contains(" up") ||
            lower.Contains(" of ") || lower.Contains(" for ") || lower.Contains(" to "))
            return null;
        return app;
    }

    // ── audio devices ─────────────────────────────────────────────────────────────────────────

    static readonly Regex audioDevices = new(
        @"^(?:what|which) (?:audio|sound|playback|speaker|output) (?:devices?|outputs?|speakers?)(?: (?:do i have|are there|are connected|do i have connected))?\??$" +
        @"|^(?:what|which) speakers?(?: (?:do i have|are there|are connected|do i have connected))?\??$" +
        @"|^(?:list|show)(?: me)?(?: all| my| the)? (?:audio|sound|playback|speaker|output) (?:devices?|outputs?|speakers?)$" +
        @"|^(?:list|show)(?: me)?(?: my| the| all)? (?:speakers?|output devices?|audio devices?|sound devices?)$", Flags);

    static readonly Regex audioDefault = new(
        @"^(?:which|what) (?:audio |sound |playback )?(?:speaker|device|output|output device|playback device|audio device|speaker output)(?: is)?(?: the| my)? default(?: (?:speaker|device|output|output device|playback device))?\??$" +
        @"|^what(?:'s| is|s) (?:my|the) (?:default )?(?:audio |sound |playback )?(?:output|speaker|device|output device|playback device|audio device)(?: set to| in use| is it)?\??$", Flags);

    // ── displays and resolution ───────────────────────────────────────────────────────────────

    static readonly Regex resolutionGet = new(
        @"^(?:what(?:'s| is|s)?) (?:my |the |this |current )?(?:screen |display |monitor )?resolution(?: (?:now|currently|set to|on this display))?\??$" +
        @"|^what(?:'s| is|s)? the (?:screen |display |monitor )?resolution of (?:my|this|the) (?:screen|display|monitor)\??$" +
        @"|^what resolution is (?:my|this|the) (?:screen|display|monitor)(?: set to| running at| at)?\??$" +
        @"|^what resolution (?:is|am i) (?:running|using|at|on)(?: at)?\??$", Flags);

    static readonly Regex resolutionSet = new(
        @"^(?:set|change|switch|put|make) (?:the |my |this )?(?:screen |display |monitor )?(?:resolution|display mode)(?: (?:of|for) (?:my|this|the) (?:screen|display|monitor))? (?:to )?(?<w>\d{3,5})\s*(?:x|×|by|\*)\s*(?<h>\d{3,5})(?: ?(?:p|px|pixels))?$" +
        @"|^(?:set|change|switch|put|make) (?:the |my |this )?(?:screen|display|monitor) (?:resolution )?(?:to )?(?<w2>\d{3,5})\s*(?:x|×|by|\*)\s*(?<h2>\d{3,5})(?: ?(?:p|px|pixels))?$", Flags);

    static readonly Regex displayList = new(
        @"^(?:list|show)(?: me)?(?: my| the| all)? (?:displays?|screens?|monitors?)$" +
        @"|^what (?:displays?|screens?|monitors?)(?: do i have| are there| are connected| have i got)?\??$" +
        @"|^how many (?:monitors|screens|displays)$" +
        @"|^how many (?:monitors|screens|displays) (?:are there|are connected|have i got)\??$", Flags);

    // ── power extras ──────────────────────────────────────────────────────────────────────────

    static readonly Regex hibernate = new(
        @"^hibernate(?: (?:the|my|this) (?:computer|pc|laptop|machine|system))?$" +
        @"|^(?:put|send|place|move) (?:the|my|this) (?:computer|pc|laptop|machine|system) (?:into|in|to) hibernation$" +
        @"|^hibernation$|^(?:go into|enter) hibernation$", Flags);

    static readonly Regex screenOff = new(
        @"^(?:turn|switch|shut) (?:the |my |this )?(?:screen|display|monitor) off$" +
        @"|^(?:turn|switch|shut) off (?:the |my |this )?(?:screen|display|monitor)$" +
        @"|^(?:screen|display|monitor) off$" +
        @"|^turn (?:the |my )?screen (?:to )?black$", Flags);

    static readonly Regex sleepTimer = new(
        @"^(?:sleep(?: (?:the |my |this )?(?:computer|pc|laptop|machine))?|go to sleep|put (?:the |my |this )?(?:computer|pc|laptop|machine) to sleep|set (?:a )?sleep timer|sleep timer)" +
        @"(?: (?:in|for|after))? " + DurationPattern + "$", Flags);

    static readonly Regex keepAwakeStop = new(
        @"^(?:stop|end|cancel) keeping (?:the |my |this )?(?:(?:pc|computer|laptop|machine|system|screen) )?(?:it )?(?:awake|on)$" +
        @"|^(?:stop|cancel) keep[- ]?awake$" +
        @"|^(?:allow|let) (?:the |my |this )?(?:pc|computer|laptop|machine) (?:to |go back to )?sleep(?: again)?$" +
        @"|^stop keeping (?:the |my |this )?(?:screen|display|monitor) on$", Flags);

    static readonly Regex keepAwake = new(
        @"^(?:keep (?:the |my |this )?(?:pc|computer|laptop|machine|system|screen) (?:awake|on)|keep awake|stay awake" +
        @"|(?:don'?t|do not) let (?:the |my |this )?(?:pc|computer|laptop|machine|screen|it) (?:go to |fall )?sleep" +
        @"|prevent (?:the )?(?:(?:pc|computer|laptop) )?sleep(?:ing)?" +
        @"|block sleep|stop (?:the |my )?(?:pc|computer) from sleeping) (?:for )?" + DurationPattern + "$", Flags);

    /// Seconds for a duration said with a number or "a"/"an", or nothing when it is out of range.
    static double? DurationSeconds(Match match)
    {
        string amount = match.Groups["n"].Value;
        double value = double.TryParse(amount, NumberStyles.Integer, CultureInfo.InvariantCulture, out double number) ? number : 1;
        double seconds = Seconds(value, match.Groups["unit"].Value);
        if (seconds is > 0 and <= 24 * 3600) return seconds;
        return null;
    }
}

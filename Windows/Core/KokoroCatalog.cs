namespace Airglide;

/// One voice of the Kokoro English model, kokoro-en-v0_19. The speaker id is the model's own index.
sealed record KokoroSpeaker(string Name, int Sid, bool Male, string Description)
{
    /// The name with its accent and gender, the way the settings list shows it.
    public string Label => $"{Name} · {Description}";
}

/// The eleven voices of kokoro-en-v0_19, with the four male voices first so a male voice is one click away.
static class KokoroCatalog
{
    public const string Default = "bm_lewis";
    public const double MinSpeed = 0.5;
    public const double MaxSpeed = 2.0;

    public static readonly IReadOnlyList<KokoroSpeaker> All = new[]
    {
        new KokoroSpeaker("bm_lewis", 10, true, "British male"),
        new KokoroSpeaker("bm_george", 9, true, "British male"),
        new KokoroSpeaker("am_michael", 6, true, "American male"),
        new KokoroSpeaker("am_adam", 5, true, "American male"),
        new KokoroSpeaker("af_bella", 1, false, "American female"),
        new KokoroSpeaker("af_sarah", 3, false, "American female"),
        new KokoroSpeaker("af_nicole", 2, false, "American female"),
        new KokoroSpeaker("af_sky", 4, false, "American female"),
        new KokoroSpeaker("af", 0, false, "American female, the model’s own default"),
        new KokoroSpeaker("bf_emma", 7, false, "British female"),
        new KokoroSpeaker("bf_isabella", 8, false, "British female")
    };

    public static KokoroSpeaker? Find(string? name) =>
        All.FirstOrDefault(voice => string.Equals(voice.Name, (name ?? "").Trim(), StringComparison.OrdinalIgnoreCase));

    /// The model's speaker id for a voice name, falling back to the default voice.
    public static int SidOf(string? name) => (Find(name) ?? Find(Default)!).Sid;

    /// Clamps a speed the way the settings window and the synthesizer both read it.
    public static double Speed(double value) => Math.Round(
        Math.Clamp(double.IsFinite(value) ? value : 1.0, MinSpeed, MaxSpeed), 2);
}

namespace Airglide;

/// The local Kokoro voice, as far as it runs without the Windows app: the settings it reads,
/// its voice list, and the way SpeechOutput routes a reply to it instead of ElevenLabs.
public class KokoroVoiceTests
{
    sealed class KokoroStub : SpeechSynthesizing
    {
        public readonly List<(string Text, string Voice, double Speed)> Requests = new();
        public int Calls;

        // Plays the part of the ElevenLabs loader where a test only needs a synthesizer.
        public Task<SpeechSynthesizing> Loader() => Task.FromResult<SpeechSynthesizing>(this);

        public Task<byte[]> Audio(string text, SpeechSettings settings, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            Calls++;
            Requests.Add((text, settings.KokoroVoice, settings.KokoroSpeed));
            return Task.FromResult(System.Text.Encoding.UTF8.GetBytes("RIFF-kokoro:" + text));
        }
    }

    // Settings the provider choice lives in

    [Fact]
    public void SettingsDefaultToElevenLabsAndKeepTheChoiceAfterNormalizing()
    {
        var legacy = Json.Decode<SpeechSettings>("""{"enabled":true,"voiceID":"legacy_voice"}""")!;
        Assert.Equal(SpeechSettings.ElevenLabsProvider, legacy.Provider);
        Assert.False(legacy.UsesKokoro);
        Assert.Equal(KokoroCatalog.Default, legacy.KokoroVoice);
        Assert.Equal(1.0, legacy.KokoroSpeed);

        var kokoro = new SpeechSettings { Provider = " kokoro ", KokoroVoice = " BM_LEWIS ", KokoroSpeed = 9 };
        var normalized = kokoro.Normalized();
        Assert.True(normalized.UsesKokoro);
        Assert.Equal("bm_lewis", normalized.KokoroVoice);
        Assert.Equal(KokoroCatalog.MaxSpeed, normalized.KokoroSpeed);

        var unknown = new SpeechSettings { Provider = SpeechSettings.KokoroProvider, KokoroVoice = "not_a_voice", KokoroSpeed = 0.01 };
        var cleaned = unknown.Normalized();
        Assert.Equal(KokoroCatalog.Default, cleaned.KokoroVoice);
        Assert.Equal(KokoroCatalog.MinSpeed, cleaned.KokoroSpeed);
        Assert.Equal(1.0, new SpeechSettings { KokoroSpeed = double.NaN }.Normalized().KokoroSpeed);

        // The old key stays valid: a Kokoro setup says nothing about ElevenLabs' voice ID.
        Assert.False(new SpeechSettings { Provider = SpeechSettings.KokoroProvider, VoiceID = "" }.HasValidVoiceID);
    }

    // The voice list of kokoro-en-v0_19

    [Fact]
    public void CatalogListsTheElevenVoicesWithTheFourMaleVoicesFirstAndLewisAsDefault()
    {
        Assert.Equal(11, KokoroCatalog.All.Count);
        Assert.Equal(KokoroCatalog.Default, "bm_lewis");
        Assert.Equal(10, KokoroCatalog.SidOf("bm_lewis"));
        Assert.Equal(9, KokoroCatalog.SidOf("bm_george"));
        Assert.Equal(6, KokoroCatalog.SidOf("am_michael"));
        Assert.Equal(5, KokoroCatalog.SidOf("am_adam"));
        Assert.Equal(10, KokoroCatalog.SidOf("unknown voice"));
        Assert.Equal(10, KokoroCatalog.SidOf(null));
        Assert.Equal(10, KokoroCatalog.SidOf("BM_LEWIS"));

        var male = KokoroCatalog.All.Where(voice => voice.Male).ToList();
        Assert.Equal(4, male.Count);
        Assert.All(male, voice => Assert.True(voice.Sid >= 5));
        // The male voices are the first four rows the settings page offers.
        Assert.Equal(male.Select(voice => voice.Name), KokoroCatalog.All.Take(4).Select(voice => voice.Name));
        Assert.Equal(11, KokoroCatalog.All.Select(voice => voice.Sid).Distinct().Count());
        Assert.All(KokoroCatalog.All, voice => Assert.False(string.IsNullOrWhiteSpace(voice.Description)));
        Assert.True(KokoroCatalog.Find("bm_lewis")!.Label.StartsWith("bm_lewis · British male"));
    }

    // SpeechOutput routes to Kokoro without a key, a voice ID or a network call

    [Fact]
    public void KokoroRepliesGoToTheLocalVoiceAndNeverLoadElevenLabs() => MainActor.Run(async () =>
    {
        var kokoro = new KokoroStub();
        var player = new KokoroPlayer();
        int elevenLabsLoads = 0;
        var settings = new SpeechSettings
        {
            Enabled = true,
            Provider = SpeechSettings.KokoroProvider,
            KokoroVoice = "bm_lewis",
            KokoroSpeed = 1.1,
            // A Kokoro setup needs no ElevenLabs key or voice ID.
            VoiceID = "",
            FallbackToLocalSpeech = false
        };
        var output = new SpeechOutput(settings, new UserDefaults(),
            () => { elevenLabsLoads++; return Task.FromException<SpeechSynthesizing>(new UserIssue("Enter your ElevenLabs API key in Voice settings.")); },
            player, cooldown: TimeSpan.Zero, kokoroSynthesizer: kokoro);

        Assert.True(output.SpeakReply("Hello from Kokoro."));
        await output.WaitUntilIdle();

        Assert.Equal(0, elevenLabsLoads);
        Assert.Equal(1, kokoro.Calls);
        Assert.Equal(("Hello from Kokoro.", "bm_lewis", 1.1), kokoro.Requests.Single());
        Assert.Single(player.Played);
        Assert.Null(output.LastError);
    });

    [Fact]
    public void KokoroToggleNeedsNoStoredKeyAndRespectsSettingsChanges() => MainActor.Run(async () =>
    {
        var kokoro = new KokoroStub();
        var listener = new KokoroLocal();
        var settings = new SpeechSettings { Enabled = false, Provider = SpeechSettings.KokoroProvider };
        var output = new SpeechOutput(settings, new UserDefaults(), new KokoroStub().Loader,
            new KokoroPlayer(), listener, cooldown: TimeSpan.Zero, kokoroSynthesizer: kokoro);

        int opened = 0;
        Assert.True(output.ToggleOutput(() => false, () => opened++));
        Assert.Equal(0, opened);
        Assert.True(output.Settings.Enabled);

        // Switching back to ElevenLabs puts the saved key back in charge.
        output.SetSettings(output.Settings with { Provider = SpeechSettings.ElevenLabsProvider, Enabled = false });
        Assert.False(output.ToggleOutput(() => false, () => opened++));
        Assert.Equal(1, opened);

        // A preview still plays through Kokoro while replies are muted.
        output.SetSettings(new SpeechSettings { Enabled = false, Provider = SpeechSettings.KokoroProvider });
        Assert.True(output.Enqueue(new SpeechItem("Preview", SpeechSource.Preview)));
        await output.WaitUntilIdle();
        Assert.Equal("Preview", kokoro.Requests.Last().Text);
    });

    [Fact]
    public void MissingKokoroVoiceReportsAnErrorInsteadOfFallingBackWhenFallbackIsOff() => MainActor.Run(async () =>
    {
        var errors = new List<string>();
        var settings = new SpeechSettings { Enabled = true, Provider = SpeechSettings.KokoroProvider };
        var output = new SpeechOutput(settings, new UserDefaults(), new KokoroStub().Loader, new KokoroPlayer(),
            cooldown: TimeSpan.Zero, kokoroSynthesizer: new FailingKokoro());
        output.OnError = errors.Add;

        Assert.True(output.SpeakReply("No model installed."));
        await output.WaitUntilIdle();

        Assert.Single(errors);
        Assert.Contains("Kokoro", errors[0]);
        Assert.Equal(new SpeechOutputState.Idle(), output.State);
    });

    sealed class FailingKokoro : SpeechSynthesizing
    {
        public Task<byte[]> Audio(string text, SpeechSettings settings, CancellationToken token = default) =>
            Task.FromException<byte[]>(new UserIssue("Kokoro voice needs its model."));
    }

    sealed class KokoroStubHolder { }

    sealed class KokoroPlayer : AudioPlaying
    {
        public readonly List<byte[]> Played = new();
        public Task Play(byte[] data, Action<double> onLevel, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            Played.Add(data);
            onLevel(0.5);
            onLevel(0);
            return Task.CompletedTask;
        }
    }

    sealed class KokoroLocal : LocalSpeechPlaying
    {
        public readonly List<string> Spoken = new();
        public Task Speak(string text, Action<double> onLevel, CancellationToken token = default)
        {
            Spoken.Add(text);
            onLevel(0.3);
            onLevel(0);
            return Task.CompletedTask;
        }
        public void Stop() { }
    }
}

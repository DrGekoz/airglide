using NAudio.Wave;
using SherpaOnnx;

namespace Airglide;

/// Kokoro-82M on this PC, through sherpa-onnx. No key, no network and no server: a reply is
/// turned into 24 kHz mono WAV here and handed to the same player ElevenLabs clips use.
sealed class KokoroVoice : SpeechSynthesizing
{
    public const string FolderName = "kokoro-en-v0_19";
    public const string Missing = "Kokoro voice needs its model. Run Get-Media.ps1 -Kokoro in the Airglide folder, then try again.";

    /// Where Get-Media.ps1 -Kokoro puts the model: beside Airglide.exe under runtime.
    public static string ModelFolder => Path.Combine(AppContext.BaseDirectory, "runtime", FolderName);

    public static bool Installed =>
        File.Exists(Path.Combine(ModelFolder, "model.onnx")) &&
        File.Exists(Path.Combine(ModelFolder, "voices.bin")) &&
        File.Exists(Path.Combine(ModelFolder, "tokens.txt")) &&
        Directory.Exists(Path.Combine(ModelFolder, "espeak-ng-data"));

    /// The engine is loaded once and kept; creating it reads a 345 MB model.
    static readonly object gate = new();
    static OfflineTts? engine;

    /// How many threads Kokoro may use. More than eight stops paying off on a talking PC.
    public static int Threads { get; set; } = Math.Clamp(Environment.ProcessorCount, 2, 8);

    static OfflineTts Engine()
    {
        if (engine != null) return engine;
        if (!Installed) throw new UserIssue(Missing);
        string dir = ModelFolder;
        var config = new OfflineTtsConfig();
        config.Model.Kokoro.Model = Path.Combine(dir, "model.onnx");
        config.Model.Kokoro.Voices = Path.Combine(dir, "voices.bin");
        config.Model.Kokoro.Tokens = Path.Combine(dir, "tokens.txt");
        config.Model.Kokoro.DataDir = Path.Combine(dir, "espeak-ng-data");
        config.Model.NumThreads = Threads;
        config.Model.Debug = 0;
        config.Model.Provider = "cpu";
        config.MaxNumSentences = 1;
        config.SilenceScale = 0.2f;
        try
        {
            engine = new OfflineTts(config);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            throw new UserIssue(Missing, error);
        }
        return engine;
    }

    /// Drops the loaded model, so a check or a settings change can measure a cold start again.
    public static void Unload()
    {
        lock (gate)
        {
            engine?.Dispose();
            engine = null;
        }
    }

    public Task<byte[]> Audio(string text, SpeechSettings settings, CancellationToken token = default) =>
        Task.Run(() => Synthesize(text, settings, token), token);

    /// Renders the text to WAV bytes with the chosen voice and speed. Needs no audio device.
    public static byte[] Synthesize(string text, SpeechSettings settings, CancellationToken token = default)
    {
        string trimmed = (text ?? "").Trim();
        if (trimmed.Length == 0) throw new UserIssue("There is no text selected to speak.");
        token.ThrowIfCancellationRequested();
        var generation = new OfflineTtsGenerationConfig
        {
            Sid = KokoroCatalog.SidOf(settings.KokoroVoice),
            Speed = (float)KokoroCatalog.Speed(settings.KokoroSpeed),
            SilenceScale = 0.2f
        };
        OfflineTtsGeneratedAudio audio;
        lock (gate)
        {
            token.ThrowIfCancellationRequested();
            audio = Engine().GenerateWithConfig(trimmed, generation, null);
        }
        token.ThrowIfCancellationRequested();
        if (audio.Samples == null || audio.Samples.Length == 0)
            throw new UserIssue("Kokoro produced no audio for that text.");
        return Wav(audio.Samples, audio.SampleRate > 0 ? audio.SampleRate : 24000);
    }

    /// The samples as a 16-bit mono WAV, the shape Speaker.Decode already plays.
    static byte[] Wav(float[] samples, int sampleRate)
    {
        var format = new WaveFormat(sampleRate, 16, 1);
        using var stream = new MemoryStream();
        using (var writer = new WaveFileWriter(new NAudio.Utils.IgnoreDisposeStream(stream), format))
            foreach (float sample in samples)
                writer.WriteSample(float.IsFinite(sample) ? Math.Clamp(sample, -1f, 1f) : 0f);
        return stream.ToArray();
    }
}

#if DEBUG
/// The checks for the local Kokoro voice. They need the model in runtime\kokoro-en-v0_19 and skip without it.
static class KokoroChecks
{
    sealed class Recorder : AudioPlaying
    {
        public readonly List<byte[]> Played = new();
        public Task Play(byte[] data, Action<double> onLevel, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            Played.Add(data);
            using var reader = Speaker.Decode(data);
            var meter = new Speaker.Meter(reader.ToSampleProvider());
            var buffer = new float[4096];
            double peak = 0;
            while (meter.Read(buffer, 0, buffer.Length) > 0) peak = Math.Max(peak, meter.Level);
            onLevel(peak);
            onLevel(0);
            return Task.CompletedTask;
        }
    }

    [Check]
    static async Task KokoroVoiceRendersOnThisPcAndPlaysThroughSpeechOutput()
    {
        if (!KokoroVoice.Installed)
        {
            Checks.Skip("Kokoro voice: no model in runtime\\" + KokoroVoice.FolderName + " (run Get-Media.ps1 -Kokoro)");
            return;
        }
        const string sentence = "Hello, this is Airglide speaking with Kokoro on this computer.";
        var settings = new SpeechSettings
        {
            Enabled = true,
            Provider = SpeechSettings.KokoroProvider,
            KokoroVoice = "bm_lewis",
            KokoroSpeed = 1.0
        };
        var clock = Stopwatch.StartNew();
        byte[] clip = KokoroVoice.Synthesize(sentence, settings);
        double first = clock.Elapsed.TotalMilliseconds;
        using (var reader = Speaker.Decode(clip))
        {
            double seconds = reader.TotalTime.TotalSeconds;
            Checks.Check(reader.WaveFormat.SampleRate == 24000 && reader.WaveFormat.Channels == 1 && seconds > 1,
                $"Kokoro renders {seconds:F2} s of 24 kHz mono WAV in {first:F0} ms");
            Note($"Kokoro bm_lewis: {seconds:F2} s of audio, {clip.Length} bytes, {first:F0} ms cold ({first / 1000 / seconds:F3}x realtime)");
        }
        clock.Restart();
        KokoroVoice.Synthesize(sentence, settings with { KokoroVoice = "am_michael", KokoroSpeed = 1.3 });
        double warm = clock.Elapsed.TotalMilliseconds;
        Checks.Check(warm < 15_000, $"A warm Kokoro render finishes in {warm:F0} ms");

        // A reply with the Kokoro provider reaches the player as WAV without touching ElevenLabs.
        var player = new Recorder();
        var output = new SpeechOutput(settings, new UserDefaults(),
            () => Task.FromException<SpeechSynthesizing>(new UserIssue("Enter your ElevenLabs API key in Voice settings.")),
            player, cooldown: TimeSpan.Zero, kokoroSynthesizer: new KokoroVoice());
        var errors = new List<string>();
        output.OnError = errors.Add;
        Checks.Check(output.SpeakReply("The local voice reads the reply."), "A reply is queued for Kokoro");
        await output.WaitUntilIdle().WaitAsync(TimeSpan.FromSeconds(60));
        Checks.Check(errors.Count == 0 && player.Played.Count == 1 && output.LastError == null,
            "SpeechOutput speaks a reply through Kokoro with no ElevenLabs key");
    }

    static void Note(string line)
    {
        string folder = Path.Combine(Environment.CurrentDirectory, "artifacts");
        Directory.CreateDirectory(folder);
        File.AppendAllText(Path.Combine(folder, "kokoro.txt"), line + "\n");
    }
}
#endif

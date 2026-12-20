namespace Airglide;

/// The parser side of the sound, display and power-extra commands: only LocalActions.Parse is
/// exercised here, never the Windows runner.
public class SndDispActionsTests
{
    static Step Parsed(string said)
    {
        var step = LocalActions.Parse(said);
        Assert.NotNull(step);
        return step!;
    }

    [Fact]
    public void TheAreaRegistersItsKinds()
    {
        Assert.True(LocalActions.Handled("snddisp"));
        Assert.True(LocalActions.Handled("displayset"));
        Assert.Equal("Sound and display", LocalActions.Progress("snddisp"));
        Assert.Equal("Changing the display", LocalActions.Progress("displayset"));
    }

    // ── per-app volume ────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("turn chrome down to 20%", "chrome", 20)]
    [InlineData("turn chrome down to 20 percent", "chrome", 20)]
    [InlineData("set spotify volume to 50", "spotify", 50)]
    [InlineData("set opera's volume to 30 percent", "opera", 30)]
    [InlineData("lower chrome to half", "chrome", 50)]
    [InlineData("lower chrome down to half", "chrome", 50)]
    [InlineData("set the volume for chrome to 15%", "chrome", 15)]
    [InlineData("lower the volume of opera to 40", "opera", 40)]
    [InlineData("bring spotify down to 80%", "spotify", 80)]
    [InlineData("put chrome volume at 20", "chrome", 20)]
    [InlineData("turn chrome's audio down to 10%", "chrome", 10)]
    [InlineData("set my opera volume to 100", "opera", 100)]
    [InlineData("turn chrome's volume down to 20%", "chrome", 20)]
    [InlineData("turn the volume of spotify down to 45%", "spotify", 45)]
    [InlineData("set the game volume to 25", "game", 25)]
    [InlineData("turn chrome down to twenty percent", "chrome", 20)]
    [InlineData("please turn chrome down to 20%", "chrome", 20)]
    public void PerAppVolumeIsRead(string said, string app, int percent)
    {
        var step = Parsed(said);
        Assert.Equal("snddisp", step.Action);
        Assert.Equal("app-volume", step.Text);
        Assert.Equal(app, step.Title);
        Assert.NotNull(step.Values);
        Assert.Equal(percent, (int)step.Values![0]);
    }

    // ── per-app mute ──────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("mute chrome", "chrome", 1)]
    [InlineData("mute spotify", "spotify", 1)]
    [InlineData("unmute chrome", "chrome", 0)]
    [InlineData("mute opera's audio", "opera", 1)]
    [InlineData("unmute opera's sound", "opera", 0)]
    [InlineData("mute chrome's audio", "chrome", 1)]
    [InlineData("mute the audio of opera", "opera", 1)]
    [InlineData("unmute the sound for chrome", "chrome", 0)]
    [InlineData("mute the game", "game", 1)]
    [InlineData("please mute spotify", "spotify", 1)]
    public void PerAppMuteIsRead(string said, string app, int muted)
    {
        var step = Parsed(said);
        Assert.Equal("snddisp", step.Action);
        Assert.Equal("app-mute", step.Text);
        Assert.Equal(app, step.Title);
        Assert.NotNull(step.Values);
        Assert.Equal(muted, (int)step.Values![0]);
    }

    // ── per-app volume read ───────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("how loud is chrome", "chrome")]
    [InlineData("what's chrome's volume", "chrome")]
    [InlineData("what is spotify's volume", "spotify")]
    [InlineData("what's the volume of chrome", "chrome")]
    [InlineData("how loud is spotify right now", "spotify")]
    [InlineData("what volume is chrome at", "chrome")]
    [InlineData("what's opera's volume level", "opera")]
    [InlineData("what's the audio level of spotify", "spotify")]
    public void PerAppVolumeIsReadBack(string said, string app)
    {
        var step = Parsed(said);
        Assert.Equal("snddisp", step.Action);
        Assert.Equal("app-volume-get", step.Text);
        Assert.Equal(app, step.Title);
    }

    // ── audio devices ─────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("what speakers do I have")]
    [InlineData("list audio devices")]
    [InlineData("what audio outputs are there")]
    [InlineData("list my speakers")]
    [InlineData("what sound devices do I have")]
    [InlineData("show playback devices")]
    [InlineData("which speakers are there")]
    public void AudioDevicesAreListed(string said)
    {
        var step = Parsed(said);
        Assert.Equal("snddisp", step.Action);
        Assert.Equal("audio-devices", step.Text);
    }

    [Theory]
    [InlineData("which speaker is the default")]
    [InlineData("what's my audio output")]
    [InlineData("what is my default speaker")]
    [InlineData("what's the default audio output")]
    [InlineData("which audio device is default")]
    [InlineData("what's my default playback device")]
    public void TheDefaultAudioDeviceIsRead(string said)
    {
        var step = Parsed(said);
        Assert.Equal("snddisp", step.Action);
        Assert.Equal("audio-default", step.Text);
    }

    // ── displays and resolution ───────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("what's my screen resolution")]
    [InlineData("what resolution is this display")]
    [InlineData("what's the resolution")]
    [InlineData("what is my display resolution")]
    [InlineData("what resolution am I running")]
    [InlineData("what resolution is my screen")]
    [InlineData("what's the screen resolution")]
    public void TheScreenResolutionIsRead(string said)
    {
        var step = Parsed(said);
        Assert.Equal("snddisp", step.Action);
        Assert.Equal("resolution-get", step.Text);
    }

    [Theory]
    [InlineData("set the resolution to 1920x1080", 1920, 1080)]
    [InlineData("change the screen resolution to 2560 by 1440", 2560, 1440)]
    [InlineData("set resolution to 1920 x 1080", 1920, 1080)]
    [InlineData("change the resolution to 1280x720", 1280, 720)]
    [InlineData("set my display resolution to 3840x2160", 3840, 2160)]
    [InlineData("set the screen to 1600x900", 1600, 900)]
    [InlineData("change the screen resolution to 1920 by 1200", 1920, 1200)]
    [InlineData("set the display mode to 1920x1080", 1920, 1080)]
    public void AResolutionChangeIsRead(string said, int width, int height)
    {
        var step = Parsed(said);
        Assert.Equal("displayset", step.Action);
        Assert.Equal("resolution-set", step.Text);
        Assert.NotNull(step.Values);
        Assert.Equal(width, (int)step.Values![0]);
        Assert.Equal(height, (int)step.Values![1]);
    }

    [Theory]
    [InlineData("list my displays")]
    [InlineData("what screens do I have")]
    [InlineData("how many monitors")]
    [InlineData("list displays")]
    [InlineData("what displays are there")]
    [InlineData("show my screens")]
    [InlineData("how many screens")]
    public void DisplaysAreListed(string said)
    {
        var step = Parsed(said);
        Assert.Equal("snddisp", step.Action);
        Assert.Equal("display-list", step.Text);
    }

    // ── hibernate and screen off ──────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("hibernate the computer")]
    [InlineData("hibernate the pc")]
    [InlineData("hibernate")]
    [InlineData("hibernate my computer")]
    [InlineData("put the computer into hibernation")]
    [InlineData("put the pc in hibernation")]
    public void HibernateIsRead(string said)
    {
        var step = Parsed(said);
        Assert.Equal("snddisp", step.Action);
        Assert.Equal("hibernate", step.Text);
    }

    [Theory]
    [InlineData("turn the screen off")]
    [InlineData("turn off the display")]
    [InlineData("turn off my screen")]
    [InlineData("switch the screen off")]
    [InlineData("turn the display off")]
    [InlineData("screen off")]
    public void ScreenOffIsRead(string said)
    {
        var step = Parsed(said);
        Assert.Equal("snddisp", step.Action);
        Assert.Equal("screen-off", step.Text);
    }

    // ── sleep timer and keep awake ────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("sleep in 30 minutes", 1800)]
    [InlineData("put the pc to sleep in 2 hours", 7200)]
    [InlineData("sleep in 45 seconds", 45)]
    [InlineData("sleep the computer in 10 minutes", 600)]
    [InlineData("go to sleep in 20 minutes", 1200)]
    [InlineData("set a sleep timer for 15 minutes", 900)]
    [InlineData("sleep timer 5 minutes", 300)]
    [InlineData("sleep in 1 hour", 3600)]
    [InlineData("sleep in an hour", 3600)]
    [InlineData("sleep in thirty minutes", 1800)]
    public void TheSleepTimerIsRead(string said, int seconds)
    {
        var step = Parsed(said);
        Assert.Equal("snddisp", step.Action);
        Assert.Equal("sleep-timer", step.Text);
        Assert.NotNull(step.Values);
        Assert.Equal(seconds, (int)step.Values![0]);
    }

    [Theory]
    [InlineData("keep the pc awake for 2 hours", 7200)]
    [InlineData("don't let the computer sleep for an hour", 3600)]
    [InlineData("keep the computer awake for 30 minutes", 1800)]
    [InlineData("don't let the pc sleep for 2 hours", 7200)]
    [InlineData("keep my pc awake for 1 hour", 3600)]
    [InlineData("dont let the computer sleep for 45 minutes", 2700)]
    [InlineData("do not let the laptop sleep for 10 minutes", 600)]
    [InlineData("prevent sleep for 1 hour", 3600)]
    [InlineData("keep the screen on for an hour", 3600)]
    [InlineData("keep awake for 30 minutes", 1800)]
    [InlineData("don't let the pc go to sleep for an hour", 3600)]
    [InlineData("keep the pc awake for two hours", 7200)]
    public void KeepingAwakeIsRead(string said, int seconds)
    {
        var step = Parsed(said);
        Assert.Equal("snddisp", step.Action);
        Assert.Equal("keep-awake", step.Text);
        Assert.NotNull(step.Values);
        Assert.Equal(seconds, (int)step.Values![0]);
    }

    [Theory]
    [InlineData("stop keeping the pc awake")]
    [InlineData("stop keeping the computer awake")]
    [InlineData("stop keeping awake")]
    [InlineData("allow the pc to sleep again")]
    [InlineData("let the computer sleep again")]
    [InlineData("stop keep awake")]
    [InlineData("cancel keep-awake")]
    [InlineData("allow the pc to sleep")]
    public void StoppingKeepAwakeIsRead(string said)
    {
        var step = Parsed(said);
        Assert.Equal("snddisp", step.Action);
        Assert.Equal("keep-awake-stop", step.Text);
    }

    // ── words that are not this area's ────────────────────────────────────────────────────────

    [Theory]
    [InlineData("tell me a joke")]
    [InlineData("what's the weather")]
    [InlineData("write a poem about the sea")]
    [InlineData("summarize this article")]
    [InlineData("book a table for two at seven")]
    [InlineData("turn on the lights")]
    public void OtherWordsAreNotMine(string said) => Assert.Null(LocalActions.Parse(said));

    [Theory]
    [InlineData("open youtube")]
    [InlineData("how many words are in my clipboard")]
    [InlineData("set the volume to 50")]
    [InlineData("mute")]
    [InlineData("unmute")]
    [InlineData("sleep")]
    [InlineData("sleep the pc")]
    [InlineData("put the pc to sleep")]
    [InlineData("brightness up")]
    [InlineData("what's the time")]
    public void EarlierGrammarKeepsItsOwnWords(string said)
    {
        var step = LocalActions.Parse(said);
        Assert.NotNull(step);
        Assert.NotEqual("snddisp", step!.Action);
        Assert.NotEqual("displayset", step.Action);
    }

    [Theory]
    [InlineData("how many monitors do I have")]
    [InlineData("what's my volume")]
    [InlineData("turn the volume down to 20 percent")]
    [InlineData("mute the audio")]
    public void NearMissesAreLeftForOtherAreasOrAModel(string said)
    {
        var step = LocalActions.Parse(said);
        Assert.True(step == null || step.Action is not ("snddisp" or "displayset"));
    }
}

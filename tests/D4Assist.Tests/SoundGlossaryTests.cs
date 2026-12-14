using D4Assist.Config;
using D4Assist.Navigation;
using D4Assist.Speech;
using D4Assist.Strings;

namespace D4Assist.Tests;

public class SoundGlossaryTests
{
    private sealed class Spoken : ISpeechSink
    {
        public readonly List<string> Said = [];
        public string BackendName => "test";
        public void Speak(string text, bool interrupt) => Said.Add(text);
        public void Dispose() { }
    }

    private static readonly SettingsStrings English = SettingsStrings.For(SpeechLanguage.English);

    [Fact]
    public void Next_says_each_sound_by_group_and_name_and_plays_it_and_wraps()
    {
        var (speech, played) = (new Spoken(), new List<SoundCue>());
        var glossary = new SoundGlossary(speech, () => English, played.Add, delayMs: 0);

        for (int i = 0; i <= SoundGlossary.Cues.Count; i++) glossary.Next();

        Assert.Equal([.. SoundGlossary.Cues, SoundGlossary.Cues[0]], played);
        Assert.Equal(SoundGlossary.Name(SoundCue.RadarExit, English), speech.Said[0]);
        Assert.Equal($"{English.Groups[SoundGroup.Objects]}: {English.Cues[SoundCue.Chest]}.", speech.Said[SoundGlossary.Cues.ToList().IndexOf(SoundCue.Chest)]);
    }

    [Fact]
    public void Previous_starts_from_the_last_sound_and_steps_back()
    {
        var played = new List<SoundCue>();
        var glossary = new SoundGlossary(new Spoken(), () => English, played.Add, delayMs: 0);

        glossary.Previous();
        glossary.Previous();
        glossary.Next();

        Assert.Equal([SoundGlossary.Cues[^1], SoundGlossary.Cues[^2], SoundGlossary.Cues[^1]], played);
    }

    [Fact]
    public void Every_language_names_every_sound()
    {
        foreach (var language in Enum.GetValues<SpeechLanguage>())
            foreach (var cue in SoundGlossary.Cues)
                Assert.False(string.IsNullOrWhiteSpace(SoundGlossary.Name(cue, SettingsStrings.For(language))), $"{language} {cue}");
    }
}

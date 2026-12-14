using D4Assist.Config;
using D4Assist.Speech;
using D4Assist.Strings;

namespace D4Assist;

/// <summary>
/// Every sound the app makes, one at a time, each said by its group and name and then played (player request 2026-12-13: the
/// eight examples on the digits leave most sounds unexplained). Ctrl+Alt+Shift+9 steps to the next, Ctrl+Alt+Shift+0 to the
/// one before; the names are the settings window's, so every language has them.
/// </summary>
/// <param name="play">Plays a cue at its designed level (CuePreview.PlayFull): on the preview voice, heard in menus too.</param>
/// <param name="delayMs">How long after the name starts the sound plays.</param>
public sealed class SoundGlossary(ISpeechSink speech, Func<SettingsStrings> text, Action<SoundCue> play, int delayMs = SoundGlossary.DefaultDelayMs)
{
    public const int DefaultDelayMs = 700;

    public static readonly IReadOnlyList<SoundCue> Cues = Enum.GetValues<SoundCue>();

    private readonly object _gate = new();
    private int _index = -1, _step;

    public void Next() => Step(1);

    public void Previous() => Step(-1);

    /// <summary>What is said for a cue: its group and its name.</summary>
    public static string Name(SoundCue cue, SettingsStrings text) => $"{text.Groups[SoundCatalog.GroupOf(cue)]}: {text.Cues[cue]}.";

    private void Step(int by)
    {
        SoundCue cue;
        int step;
        lock (_gate)
        {
            _index = _index < 0 ? (by > 0 ? 0 : Cues.Count - 1) : ((_index + by) % Cues.Count + Cues.Count) % Cues.Count;
            cue = Cues[_index];
            step = ++_step;
        }
        speech.Speak(Name(cue, text()), interrupt: true);
        if (delayMs <= 0) { play(cue); return; }
        // A key pressed again meanwhile moves on: only the sound of the last name plays.
        Task.Delay(delayMs).ContinueWith(_ =>
        {
            lock (_gate) if (step != _step) return;
            play(cue);
        });
    }
}

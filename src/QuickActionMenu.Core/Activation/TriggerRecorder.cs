namespace QuickActionMenu.Core.Activation;

/// <summary>
/// Turns raw key events from a recording field into a trigger (spec QAM-002 "record a trigger directly from input").
/// Modifiers plus a key produce a chord; tapping Alt, Ctrl, Shift or Win twice produces a double tap. Keys that would make
/// an invalid trigger, such as a plain letter, are ignored. Cancellation (Escape) is left to the caller.
/// </summary>
public sealed class TriggerRecorder
{
    private readonly DoubleTapDetector[] _taps;
    private TriggerModifiers _held;

    public TriggerRecorder(TimeProvider time, TimeSpan? interval = null)
    {
        ArgumentNullException.ThrowIfNull(time);
        _taps =
        [
            new DoubleTapDetector(VirtualKeys.Alt, time, interval),
            new DoubleTapDetector(VirtualKeys.Control, time, interval),
            new DoubleTapDetector(VirtualKeys.Shift, time, interval),
            new DoubleTapDetector(VirtualKeys.LeftWindows, time, interval),
        ];
    }

    /// <summary>
    /// The last complete chord that was refused because it would take over typing or a well-known shortcut (see
    /// <see cref="ActivationTrigger.IsReserved"/>), so the caller can say why nothing was recorded; cleared by the next
    /// key press.
    /// </summary>
    public ActivationTrigger? Rejected { get; private set; }

    /// <summary>Processes a key event and returns the recorded trigger once complete, otherwise <see langword="null"/>.</summary>
    public ActivationTrigger? Process(int key, bool isDown)
    {
        ActivationTrigger? result = null;
        if (isDown)
        {
            Rejected = null;
        }

        foreach (var tap in _taps)
        {
            if (tap.Process(key, isDown) && _held == TriggerModifiers.None)
            {
                result = ActivationTrigger.DoubleTap(tap.Key);
            }
        }

        var modifier = VirtualKeys.ToModifier(key);
        if (modifier != TriggerModifiers.None)
        {
            _held = isDown ? _held | modifier : _held & ~modifier;
            if (isDown && _held != modifier)
            {
                // Two modifiers held together is the start of a chord, not a tap.
                Array.ForEach(_taps, static tap => tap.Reset());
            }
        }
        else if (isDown)
        {
            var chord = ActivationTrigger.Chord(_held, VirtualKeys.Normalise(key));
            result = chord.IsValid ? chord : null;
            Rejected = chord.IsReserved ? chord : null;
        }

        if (result is not null)
        {
            Reset();
        }

        return result;
    }

    public void Reset()
    {
        Rejected = null;
        _held = TriggerModifiers.None;
        Array.ForEach(_taps, static tap => tap.Reset());
    }
}

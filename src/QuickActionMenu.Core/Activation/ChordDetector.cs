namespace QuickActionMenu.Core.Activation;

/// <summary>What a keyboard hook should do with a key event.</summary>
public enum KeyDisposition
{
    /// <summary>Let the event reach the system and other applications.</summary>
    PassThrough,

    /// <summary>Swallow the event: the auto-repeat or release of a key that activated the trigger.</summary>
    Suppress,

    /// <summary>Swallow the event and activate the trigger.</summary>
    Activate,
}

/// <summary>
/// Detects a chord from a low-level keyboard hook, for chords Windows does not let applications register, such as
/// Win+P. The key press that completes the chord, its auto-repeats and its release are swallowed so the system
/// shortcut does not also run. Modifiers are read by the caller, so a missed release cannot leave one stuck. Not
/// thread-safe; feed it from one thread.
/// </summary>
public sealed class ChordDetector
{
    private bool _keyHeld;

    public ChordDetector(ActivationTrigger trigger)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        if (trigger.Kind != TriggerKind.Chord || !trigger.IsValid)
        {
            throw new ArgumentException("A valid chord is required.", nameof(trigger));
        }

        Trigger = trigger;
    }

    public ActivationTrigger Trigger { get; }

    /// <summary>Processes one key event.</summary>
    /// <param name="key">Virtual-key code.</param>
    /// <param name="isDown">Key down (including auto-repeat) or key up.</param>
    /// <param name="held">The modifiers held when the event occurred, not counting this key.</param>
    public KeyDisposition Process(int key, bool isDown, TriggerModifiers held)
    {
        if (VirtualKeys.Normalise(key) != Trigger.Key)
        {
            return KeyDisposition.PassThrough;
        }

        if (!isDown)
        {
            var wasHeld = _keyHeld;
            _keyHeld = false;
            return wasHeld ? KeyDisposition.Suppress : KeyDisposition.PassThrough;
        }

        if (_keyHeld)
        {
            return KeyDisposition.Suppress;
        }

        if (held != Trigger.Modifiers)
        {
            return KeyDisposition.PassThrough;
        }

        _keyHeld = true;
        return KeyDisposition.Activate;
    }

    /// <summary>Forgets a held chord key, for example while the listener is paused.</summary>
    public void Reset() => _keyHeld = false;
}

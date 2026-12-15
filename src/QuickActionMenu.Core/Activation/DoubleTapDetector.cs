namespace QuickActionMenu.Core.Activation;

/// <summary>
/// Detects a modifier key tapped twice (spec §5.1: Idle → Pressed → Released → Activated). Each tap must be released
/// within <see cref="Interval"/>, and the second press must follow the first release within <see cref="Interval"/>.
/// Any other key resets the gesture, so chords such as Alt+Tab never count as taps. Not thread-safe; feed it from
/// one thread.
/// </summary>
public sealed class DoubleTapDetector
{
    /// <summary>Proposed initial double-tap interval (spec QAM-002).</summary>
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromMilliseconds(300);

    /// <summary>Shortest allowed interval: below it a deliberate double tap is hard to make.</summary>
    public static readonly TimeSpan MinimumInterval = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// Longest allowed interval: beyond it two separate presses count as a double tap, and Win+Win holds back the Start
    /// menu for too long.
    /// </summary>
    public static readonly TimeSpan MaximumInterval = TimeSpan.FromMilliseconds(1000);

    private readonly TimeProvider _time;
    private State _state;
    private long _since;

    public DoubleTapDetector(int key, TimeProvider time, TimeSpan? interval = null)
    {
        ArgumentNullException.ThrowIfNull(time);
        Key = VirtualKeys.Normalise(key);
        _time = time;
        var value = interval ?? DefaultInterval;
        ArgumentOutOfRangeException.ThrowIfLessThan(value, MinimumInterval, nameof(interval));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, MaximumInterval, nameof(interval));
        Interval = value;
    }

    /// <summary>Limits a configured interval to the allowed range.</summary>
    public static TimeSpan ClampInterval(TimeSpan interval) => interval < MinimumInterval
        ? MinimumInterval
        : interval > MaximumInterval ? MaximumInterval : interval;

    /// <summary>The generic key being watched.</summary>
    public int Key { get; }

    public TimeSpan Interval { get; }

    /// <summary>
    /// Whether the last event released a first tap and a second press within <see cref="Interval"/> would activate.
    /// The Win double tap uses this to hold back the Start menu until the gesture is decided.
    /// </summary>
    public bool IsAwaitingSecondTap => _state == State.Released;

    /// <summary>Processes one key event and returns <see langword="true"/> once when the second tap is pressed.</summary>
    /// <param name="key">Virtual-key code; left/right variants are accepted.</param>
    /// <param name="isDown">Key down (including auto-repeat) or key up.</param>
    public bool Process(int key, bool isDown)
    {
        var now = _time.GetTimestamp();
        if (VirtualKeys.Normalise(key) != Key)
        {
            if (isDown)
            {
                _state = State.Idle;
            }

            return false;
        }

        switch (_state, isDown)
        {
            case (State.Idle, true):
                Enter(State.Pressed, now);
                return false;
            case (State.Pressed, false):
                if (_time.GetElapsedTime(_since, now) <= Interval)
                {
                    Enter(State.Released, now);
                }
                else
                {
                    _state = State.Idle;
                }

                return false;
            case (State.Released, true):
                if (_time.GetElapsedTime(_since, now) <= Interval)
                {
                    _state = State.Activated;
                    return true;
                }

                Enter(State.Pressed, now);
                return false;
            case (State.Activated, false):
                _state = State.Idle;
                return false;
            default:
                // Auto-repeat while pressed, or a release without a tracked press.
                return false;
        }
    }

    /// <summary>Abandons any gesture in progress.</summary>
    public void Reset() => _state = State.Idle;

    private void Enter(State state, long timestamp)
    {
        _state = state;
        _since = timestamp;
    }

    private enum State
    {
        Idle,
        Pressed,
        Released,
        Activated,
    }
}

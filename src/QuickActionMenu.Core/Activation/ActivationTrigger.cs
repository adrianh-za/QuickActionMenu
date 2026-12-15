using System.Diagnostics.CodeAnalysis;

namespace QuickActionMenu.Core.Activation;

/// <summary>Modifier keys of a key combination. Values match the Win32 <c>RegisterHotKey</c> modifier flags.</summary>
[Flags]
public enum TriggerModifiers
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Windows = 8,
}

public enum TriggerKind
{
    /// <summary>Modifiers plus one key pressed together, for example Ctrl+Shift+K.</summary>
    Chord,

    /// <summary>The same modifier key tapped twice in quick succession, for example Alt+Alt or Win+Win.</summary>
    DoubleTap,
}

/// <summary>
/// A global activation trigger (spec QAM-002). Keys are Windows virtual-key codes, which are plain numbers and
/// match <c>Windows.System.VirtualKey</c>. Persisted as readable text such as <c>Alt+Alt</c> or <c>Ctrl+Shift+K</c>.
/// </summary>
/// <param name="Kind">Chord or double tap.</param>
/// <param name="Modifiers">Chord modifiers; <see cref="TriggerModifiers.None"/> for a double tap.</param>
/// <param name="Key">The chord key, or the generic modifier key (Alt, Ctrl, Shift or Win) tapped twice.</param>
public sealed record ActivationTrigger(TriggerKind Kind, TriggerModifiers Modifiers, int Key)
{
    /// <summary>The default trigger: tap Alt twice.</summary>
    public static ActivationTrigger Default { get; } = DoubleTap(VirtualKeys.Alt);

    public static ActivationTrigger DoubleTap(int modifierKey) => new(TriggerKind.DoubleTap, TriggerModifiers.None, modifierKey);

    public static ActivationTrigger Chord(TriggerModifiers modifiers, int key) => new(TriggerKind.Chord, modifiers, key);

    /// <summary>
    /// Whether the trigger can be registered. Double taps must use Alt, Ctrl, Shift or Win. Chords need a non-modifier key
    /// with a name, and must not take over ordinary typing or a well-known shortcut, because a registered trigger swallows
    /// its keys in every app: keys other than F13 to F24 need Ctrl, Alt or Win (Shift alone still types), and the
    /// shortcuts in <see cref="IsReserved"/> are refused.
    /// </summary>
    public bool IsValid => Kind switch
    {
        TriggerKind.DoubleTap => Modifiers == TriggerModifiers.None && VirtualKeys.IsTappableModifier(Key),
        TriggerKind.Chord => IsWellFormedChord && !IsReserved,
        _ => false,
    };

    /// <summary>
    /// Whether this chord is well formed but refused because it would take over typing or a shortcut other apps and Windows
    /// rely on, such as Shift+A, F5, Ctrl+C or Alt+F4. Lets a recorder explain why a pressed shortcut was not accepted.
    /// </summary>
    public bool IsReserved => Kind == TriggerKind.Chord && IsWellFormedChord
        && ((Modifiers & (TriggerModifiers.Control | TriggerModifiers.Alt | TriggerModifiers.Windows)) == 0
            ? !VirtualKeys.IsExtendedFunctionKey(Key)
            : ReservedChords.Contains((Modifiers, Key)));

    private bool IsWellFormedChord => !VirtualKeys.IsModifier(Key) && VirtualKeys.GetName(Key) is not null
        && (Modifiers & ~(TriggerModifiers.Alt | TriggerModifiers.Control | TriggerModifiers.Shift | TriggerModifiers.Windows)) == 0;

    /// <summary>Common editing, window and system shortcuts that a global trigger must not swallow.</summary>
    private static readonly HashSet<(TriggerModifiers Modifiers, int Key)> ReservedChords =
    [
        .. "ACFNOPSTVWXYZ".Select(static letter => (TriggerModifiers.Control, (int)letter)),
        (TriggerModifiers.Control, 0x09), // Ctrl+Tab
        (TriggerModifiers.Control | TriggerModifiers.Shift, 0x09), // Ctrl+Shift+Tab
        (TriggerModifiers.Control, VirtualKeys.Escape), // Ctrl+Esc: Start
        (TriggerModifiers.Control | TriggerModifiers.Shift, VirtualKeys.Escape), // Task Manager
        (TriggerModifiers.Control | TriggerModifiers.Alt, 0x2E), // Ctrl+Alt+Delete
        (TriggerModifiers.Alt, 0x09), // Alt+Tab
        (TriggerModifiers.Alt | TriggerModifiers.Shift, 0x09), // Alt+Shift+Tab
        (TriggerModifiers.Alt, VirtualKeys.Escape), // Alt+Esc
        (TriggerModifiers.Alt, VirtualKeys.F1 + 3), // Alt+F4
        (TriggerModifiers.Windows, 'L'), // Win+L: lock
    ];

    /// <summary>
    /// Whether the trigger needs a low-level keyboard hook rather than <c>RegisterHotKey</c>: double taps, and chords with
    /// Win, because Windows reserves most Win shortcuts (such as Win+P) for itself.
    /// </summary>
    public bool UsesKeyboardHook => Kind == TriggerKind.DoubleTap || Modifiers.HasFlag(TriggerModifiers.Windows);

    /// <summary>Readable form, also used for persistence: <c>Alt+Alt</c>, <c>Ctrl+Shift+K</c>.</summary>
    public override string ToString()
    {
        var key = VirtualKeys.GetName(Key) ?? $"0x{Key:X2}";
        if (Kind == TriggerKind.DoubleTap)
        {
            return $"{key}+{key}";
        }

        var parts = new List<string>(5);
        if (Modifiers.HasFlag(TriggerModifiers.Control))
        {
            parts.Add("Ctrl");
        }

        if (Modifiers.HasFlag(TriggerModifiers.Alt))
        {
            parts.Add("Alt");
        }

        if (Modifiers.HasFlag(TriggerModifiers.Shift))
        {
            parts.Add("Shift");
        }

        if (Modifiers.HasFlag(TriggerModifiers.Windows))
        {
            parts.Add("Win");
        }

        parts.Add(key);
        return string.Join('+', parts);
    }

    /// <summary>Parses the readable form. Case-insensitive; spaces around <c>+</c> are ignored.</summary>
    public static bool TryParse(string? text, [NotNullWhen(true)] out ActivationTrigger? trigger)
    {
        trigger = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var parts = text.Split('+', StringSplitOptions.TrimEntries);
        if (parts.Any(static part => part.Length == 0))
        {
            return false;
        }

        if (parts.Length == 2 && string.Equals(parts[0], parts[1], StringComparison.OrdinalIgnoreCase)
            && VirtualKeys.TryParse(parts[0], out var tapped) && VirtualKeys.IsTappableModifier(tapped))
        {
            trigger = DoubleTap(tapped);
            return true;
        }

        var modifiers = TriggerModifiers.None;
        foreach (var part in parts[..^1])
        {
            var modifier = ParseModifier(part);
            if (modifier == TriggerModifiers.None || modifiers.HasFlag(modifier))
            {
                return false;
            }

            modifiers |= modifier;
        }

        if (!VirtualKeys.TryParse(parts[^1], out var key))
        {
            return false;
        }

        var candidate = Chord(modifiers, key);
        if (!candidate.IsValid)
        {
            return false;
        }

        trigger = candidate;
        return true;
    }

    private static TriggerModifiers ParseModifier(string text) => text.ToUpperInvariant() switch
    {
        "CTRL" or "CONTROL" => TriggerModifiers.Control,
        "ALT" => TriggerModifiers.Alt,
        "SHIFT" => TriggerModifiers.Shift,
        "WIN" or "WINDOWS" => TriggerModifiers.Windows,
        _ => TriggerModifiers.None,
    };
}

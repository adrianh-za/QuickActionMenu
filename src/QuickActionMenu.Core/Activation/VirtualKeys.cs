using System.Globalization;

namespace QuickActionMenu.Core.Activation;

/// <summary>Windows virtual-key codes used by triggers, and their readable names.</summary>
public static class VirtualKeys
{
    public const int Shift = 0x10;
    public const int Control = 0x11;
    public const int Alt = 0x12;
    public const int LeftWindows = 0x5B;
    public const int RightWindows = 0x5C;
    public const int LeftShift = 0xA0;
    public const int RightShift = 0xA1;
    public const int LeftControl = 0xA2;
    public const int RightControl = 0xA3;
    public const int LeftAlt = 0xA4;
    public const int RightAlt = 0xA5;
    public const int Escape = 0x1B;
    public const int F1 = 0x70;
    public const int F13 = 0x7C;
    public const int F24 = 0x87;

    private static readonly Dictionary<int, string> Names = CreateNames();
    private static readonly Dictionary<string, int> Codes = Names.ToDictionary(static pair => pair.Value, static pair => pair.Key,
        StringComparer.OrdinalIgnoreCase);

    /// <summary>Maps left/right modifier variants to the generic Shift, Ctrl or Alt key, and right Win to left Win.</summary>
    public static int Normalise(int key) => key switch
    {
        LeftShift or RightShift => Shift,
        LeftControl or RightControl => Control,
        LeftAlt or RightAlt => Alt,
        RightWindows => LeftWindows,
        _ => key,
    };

    public static bool IsModifier(int key) => Normalise(key) is Shift or Control or Alt or LeftWindows;

    /// <summary>Modifiers that may be used for a double tap: the generic Shift, Ctrl and Alt keys, or left Win.</summary>
    public static bool IsTappableModifier(int key) => key is Shift or Control or Alt or LeftWindows;

    public static bool IsFunctionKey(int key) => key is >= F1 and <= F24;

    /// <summary>F13 to F24: function keys without a standard meaning, which keyboards and macro tools emit for custom keys.</summary>
    public static bool IsExtendedFunctionKey(int key) => key is >= F13 and <= F24;

    /// <summary>The modifier flag a key represents, or <see cref="TriggerModifiers.None"/>.</summary>
    public static TriggerModifiers ToModifier(int key) => Normalise(key) switch
    {
        Shift => TriggerModifiers.Shift,
        Control => TriggerModifiers.Control,
        Alt => TriggerModifiers.Alt,
        LeftWindows => TriggerModifiers.Windows,
        _ => TriggerModifiers.None,
    };

    public static string? GetName(int key) => Names.GetValueOrDefault(Normalise(key));

    public static bool TryParse(string text, out int key) => Codes.TryGetValue(text, out key)
        || (text.Length == 1 && Codes.TryGetValue(text.ToUpperInvariant(), out key));

    private static Dictionary<int, string> CreateNames()
    {
        var names = new Dictionary<int, string>
        {
            [Shift] = "Shift",
            [Control] = "Ctrl",
            [Alt] = "Alt",
            [LeftWindows] = "Win",
            [0x08] = "Backspace",
            [0x09] = "Tab",
            [0x0D] = "Enter",
            [0x13] = "Pause",
            [Escape] = "Esc",
            [0x20] = "Space",
            [0x21] = "PageUp",
            [0x22] = "PageDown",
            [0x23] = "End",
            [0x24] = "Home",
            [0x25] = "Left",
            [0x26] = "Up",
            [0x27] = "Right",
            [0x28] = "Down",
            [0x2C] = "PrintScreen",
            [0x2D] = "Insert",
            [0x2E] = "Delete",
            [0x6A] = "NumMultiply",
            [0x6B] = "NumAdd",
            [0x6D] = "NumSubtract",
            [0x6E] = "NumDecimal",
            [0x6F] = "NumDivide",
            [0xBA] = ";",
            [0xBB] = "=",
            [0xBC] = ",",
            [0xBD] = "-",
            [0xBE] = ".",
            [0xBF] = "/",
            [0xC0] = "`",
            [0xDB] = "[",
            [0xDC] = "\\",
            [0xDD] = "]",
            [0xDE] = "'",
        };

        for (var digit = 0; digit <= 9; digit++)
        {
            names[0x30 + digit] = digit.ToString(CultureInfo.InvariantCulture);
            names[0x60 + digit] = "Num" + digit.ToString(CultureInfo.InvariantCulture);
        }

        for (var letter = 'A'; letter <= 'Z'; letter++)
        {
            names[letter] = letter.ToString();
        }

        for (var function = 1; function <= 24; function++)
        {
            names[F1 + function - 1] = "F" + function.ToString(CultureInfo.InvariantCulture);
        }

        return names;
    }
}

using QuickActionMenu.Core.Activation;

namespace QuickActionMenu.Core.Tests.Activation;

public sealed class ActivationTriggerTests
{
    [Theory]
    [InlineData("Alt+Alt", "Alt+Alt")]
    [InlineData("ctrl + ctrl", "Ctrl+Ctrl")]
    [InlineData("Shift+Shift", "Shift+Shift")]
    [InlineData("win+win", "Win+Win")]
    [InlineData("Win+P", "Win+P")]
    [InlineData("Ctrl+Alt+A", "Ctrl+Alt+A")]
    [InlineData("shift+ctrl+k", "Ctrl+Shift+K")]
    [InlineData("Win+Alt+Space", "Alt+Win+Space")]
    [InlineData("Control+F5", "Ctrl+F5")]
    [InlineData("F13", "F13")]
    [InlineData("Shift+F24", "Shift+F24")]
    [InlineData("Ctrl+K", "Ctrl+K")]
    [InlineData("Ctrl+Alt+=", "Ctrl+Alt+=")]
    [InlineData("Ctrl+k", "Ctrl+K")]
    public void TryParse_ValidText_RoundTripsToCanonicalText(string text, string expected)
    {
        Assert.True(ActivationTrigger.TryParse(text, out var trigger));
        Assert.Equal(expected, trigger.ToString());
        Assert.True(ActivationTrigger.TryParse(trigger.ToString(), out var reparsed));
        Assert.Equal(trigger, reparsed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("A")]
    [InlineData("Ctrl")]
    [InlineData("Ctrl+Alt")]
    [InlineData("A+A")]
    [InlineData("Ctrl+Ctrl+A")]
    [InlineData("Ctrl++")]
    [InlineData("Ctrl+Banana")]
    [InlineData("Alt+Alt+Alt")]
    [InlineData("Shift+A")]
    [InlineData("F5")]
    [InlineData("Shift+F5")]
    [InlineData("Ctrl+C")]
    [InlineData("Ctrl+V")]
    [InlineData("Alt+F4")]
    [InlineData("Alt+Tab")]
    public void TryParse_InvalidText_ReturnsFalse(string? text)
    {
        Assert.False(ActivationTrigger.TryParse(text, out var trigger));
        Assert.Null(trigger);
    }

    [Fact]
    public void Default_IsAltDoubleTap()
    {
        Assert.Equal(TriggerKind.DoubleTap, ActivationTrigger.Default.Kind);
        Assert.Equal("Alt+Alt", ActivationTrigger.Default.ToString());
    }

    [Fact]
    public void IsValid_ChordWithoutModifierOnLetter_IsFalse() =>
        Assert.False(ActivationTrigger.Chord(TriggerModifiers.None, 'A').IsValid);

    [Theory]
    [InlineData(TriggerModifiers.Shift, 'A')]
    [InlineData(TriggerModifiers.None, 0x74)] // F5
    [InlineData(TriggerModifiers.Control, 'C')]
    [InlineData(TriggerModifiers.Alt, 0x73)] // Alt+F4
    [InlineData(TriggerModifiers.Control, 0x09)] // Ctrl+Tab
    public void IsReserved_TypingOrWellKnownShortcut_IsTrueAndInvalid(TriggerModifiers modifiers, int key)
    {
        var trigger = ActivationTrigger.Chord(modifiers, key);

        Assert.True(trigger.IsReserved);
        Assert.False(trigger.IsValid);
    }

    [Theory]
    [InlineData(TriggerModifiers.Control | TriggerModifiers.Shift, 'K')]
    [InlineData(TriggerModifiers.Alt, 0x20)] // Alt+Space
    [InlineData(TriggerModifiers.Windows, 'P')]
    [InlineData(TriggerModifiers.None, 0x7C)] // F13
    public void IsReserved_UncommonShortcut_IsFalseAndValid(TriggerModifiers modifiers, int key)
    {
        var trigger = ActivationTrigger.Chord(modifiers, key);

        Assert.False(trigger.IsReserved);
        Assert.True(trigger.IsValid);
    }

    [Fact]
    public void IsReserved_DoubleTap_IsFalse() => Assert.False(ActivationTrigger.Default.IsReserved);

    [Theory]
    [InlineData("Alt+Alt", true)]
    [InlineData("Win+Win", true)]
    [InlineData("Win+P", true)]
    [InlineData("Ctrl+Win+K", true)]
    [InlineData("Ctrl+Shift+K", false)]
    [InlineData("F13", false)]
    public void UsesKeyboardHook_TapsAndWinChords_NeedHook(string text, bool expected)
    {
        Assert.True(ActivationTrigger.TryParse(text, out var trigger));
        Assert.Equal(expected, trigger.UsesKeyboardHook);
    }
}

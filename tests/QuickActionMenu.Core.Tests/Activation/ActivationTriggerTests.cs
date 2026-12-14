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
    [InlineData("Ctrl+A", "Ctrl+A")]
    [InlineData("shift+ctrl+k", "Ctrl+Shift+K")]
    [InlineData("Win+Alt+Space", "Alt+Win+Space")]
    [InlineData("Control+F5", "Ctrl+F5")]
    [InlineData("F12", "F12")]
    [InlineData("Ctrl+Alt+=", "Ctrl+Alt+=")]
    [InlineData("Ctrl+a", "Ctrl+A")]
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
    [InlineData("Alt+Alt", true)]
    [InlineData("Win+Win", true)]
    [InlineData("Win+P", true)]
    [InlineData("Ctrl+Win+K", true)]
    [InlineData("Ctrl+Shift+K", false)]
    [InlineData("F12", false)]
    public void UsesKeyboardHook_TapsAndWinChords_NeedHook(string text, bool expected)
    {
        Assert.True(ActivationTrigger.TryParse(text, out var trigger));
        Assert.Equal(expected, trigger.UsesKeyboardHook);
    }
}

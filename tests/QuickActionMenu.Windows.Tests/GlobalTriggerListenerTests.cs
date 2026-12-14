using QuickActionMenu.Core.Activation;

namespace QuickActionMenu.Windows.Tests;

public sealed class GlobalTriggerListenerTests
{
    [Fact]
    public void Start_InvalidTrigger_Throws() =>
        Assert.Throws<ArgumentException>(() => GlobalTriggerListener.Start(ActivationTrigger.Chord(TriggerModifiers.None, 'A'), () => { }));

    [Fact]
    public void Start_DoubleTapThenDispose_InstallsAndRemovesHookWithoutInput()
    {
        // Installs a pass-through hook briefly; no input is generated or read by the test.
        var listener = GlobalTriggerListener.Start(ActivationTrigger.Default, () => { });
        listener.Dispose();
        listener.Dispose();
    }

    [Theory]
    [InlineData("Win+Win")]
    [InlineData("Win+P")]
    public void Start_WindowsKeyTriggerThenDispose_InstallsAndRemovesHookWithoutInput(string text)
    {
        // Win triggers use a hook rather than RegisterHotKey; no input is generated or read by the test.
        Assert.True(ActivationTrigger.TryParse(text, out var trigger));
        using var listener = GlobalTriggerListener.Start(trigger, () => { });
    }
}

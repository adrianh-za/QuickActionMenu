using QuickActionMenu.Core.Activation;

namespace QuickActionMenu.Core.Tests.Activation;

public sealed class ChordDetectorTests
{
    private static readonly ActivationTrigger WinP = ActivationTrigger.Chord(TriggerModifiers.Windows, 'P');

    [Fact]
    public void Process_WinHeldThenP_ActivatesAndSwallowsRepeatAndRelease()
    {
        var detector = new ChordDetector(WinP);

        Assert.Equal(KeyDisposition.Activate, detector.Process('P', true, TriggerModifiers.Windows));
        Assert.Equal(KeyDisposition.Suppress, detector.Process('P', true, TriggerModifiers.Windows));
        Assert.Equal(KeyDisposition.Suppress, detector.Process('P', false, TriggerModifiers.None));
        Assert.Equal(KeyDisposition.PassThrough, detector.Process('P', false, TriggerModifiers.None));
    }

    [Theory]
    [InlineData(TriggerModifiers.None)]
    [InlineData(TriggerModifiers.Windows | TriggerModifiers.Shift)]
    [InlineData(TriggerModifiers.Control)]
    public void Process_OtherModifiers_PassesThrough(TriggerModifiers held)
    {
        var detector = new ChordDetector(WinP);

        Assert.Equal(KeyDisposition.PassThrough, detector.Process('P', true, held));
        Assert.Equal(KeyDisposition.PassThrough, detector.Process('P', false, held));
    }

    [Fact]
    public void Process_OtherKeys_PassThrough()
    {
        var detector = new ChordDetector(WinP);

        Assert.Equal(KeyDisposition.PassThrough, detector.Process(VirtualKeys.LeftWindows, true, TriggerModifiers.None));
        Assert.Equal(KeyDisposition.PassThrough, detector.Process('E', true, TriggerModifiers.Windows));
    }

    [Fact]
    public void Constructor_DoubleTap_Throws() =>
        Assert.Throws<ArgumentException>(() => new ChordDetector(ActivationTrigger.Default));
}

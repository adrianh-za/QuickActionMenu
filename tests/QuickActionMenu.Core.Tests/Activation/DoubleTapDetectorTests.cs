using QuickActionMenu.Core.Activation;

namespace QuickActionMenu.Core.Tests.Activation;

public sealed class DoubleTapDetectorTests
{
    private readonly ManualTimeProvider _time = new();

    private DoubleTapDetector Create() => new(VirtualKeys.Alt, _time);

    private bool Tap(DoubleTapDetector detector, int key = VirtualKeys.LeftAlt, int holdMs = 50)
    {
        var activated = detector.Process(key, isDown: true);
        _time.Advance(holdMs);
        activated |= detector.Process(key, isDown: false);
        return activated;
    }

    [Fact]
    public void Process_TwoQuickTaps_ActivatesOnSecondPress()
    {
        var detector = Create();
        Assert.False(Tap(detector));
        _time.Advance(100);
        Assert.True(detector.Process(VirtualKeys.LeftAlt, isDown: true));
    }

    [Fact]
    public void Process_LeftThenRightAlt_Activates()
    {
        var detector = Create();
        Tap(detector, VirtualKeys.LeftAlt);
        _time.Advance(100);
        Assert.True(detector.Process(VirtualKeys.RightAlt, isDown: true));
    }

    [Fact]
    public void Process_GapLongerThanInterval_DoesNotActivate()
    {
        var detector = Create();
        Tap(detector);
        _time.Advance(301);
        Assert.False(detector.Process(VirtualKeys.LeftAlt, isDown: true));
    }

    [Fact]
    public void Process_GapAtInterval_Activates()
    {
        var detector = Create();
        Tap(detector);
        _time.Advance(300);
        Assert.True(detector.Process(VirtualKeys.LeftAlt, isDown: true));
    }

    [Fact]
    public void Process_FirstPressHeldTooLong_DoesNotCountAsTap()
    {
        var detector = Create();
        Tap(detector, holdMs: 400);
        _time.Advance(50);
        Assert.False(detector.Process(VirtualKeys.LeftAlt, isDown: true));
    }

    [Fact]
    public void Process_OtherKeyBetweenTaps_Resets()
    {
        var detector = Create();
        Tap(detector);
        detector.Process('A', isDown: true);
        detector.Process('A', isDown: false);
        Assert.False(detector.Process(VirtualKeys.LeftAlt, isDown: true));
    }

    [Fact]
    public void Process_AltTabChord_IsNotATap()
    {
        var detector = Create();
        detector.Process(VirtualKeys.LeftAlt, isDown: true);
        detector.Process(0x09, isDown: true);
        detector.Process(0x09, isDown: false);
        detector.Process(VirtualKeys.LeftAlt, isDown: false);
        _time.Advance(50);
        Assert.False(detector.Process(VirtualKeys.LeftAlt, isDown: true));
    }

    [Fact]
    public void Process_AutoRepeatAfterActivation_ActivatesOnlyOnce()
    {
        var detector = Create();
        Tap(detector);
        Assert.True(detector.Process(VirtualKeys.LeftAlt, isDown: true));
        Assert.False(detector.Process(VirtualKeys.LeftAlt, isDown: true));
        Assert.False(detector.Process(VirtualKeys.LeftAlt, isDown: false));
    }

    [Fact]
    public void Process_ThreeTaps_ActivatesOnceThenNeedsFreshPair()
    {
        var detector = Create();
        Tap(detector);
        Assert.True(Tap(detector));
        Assert.False(Tap(detector));
        Assert.True(detector.Process(VirtualKeys.LeftAlt, isDown: true));
    }

    [Fact]
    public void Process_OtherKeyRelease_DoesNotReset()
    {
        var detector = Create();
        Tap(detector);
        detector.Process('A', isDown: false);
        Assert.True(detector.Process(VirtualKeys.LeftAlt, isDown: true));
    }

    [Fact]
    public void IsAwaitingSecondTap_AfterQuickTap_IsTrueUntilSecondPress()
    {
        var detector = new DoubleTapDetector(VirtualKeys.LeftWindows, _time);
        Assert.False(Tap(detector, VirtualKeys.LeftWindows));
        Assert.True(detector.IsAwaitingSecondTap);
        Assert.True(detector.Process(VirtualKeys.RightWindows, isDown: true));
        Assert.False(detector.IsAwaitingSecondTap);
    }

    [Fact]
    public void IsAwaitingSecondTap_AfterLongPress_IsFalse()
    {
        var detector = new DoubleTapDetector(VirtualKeys.LeftWindows, _time);
        Tap(detector, VirtualKeys.LeftWindows, holdMs: 500);
        Assert.False(detector.IsAwaitingSecondTap);
    }
}

using QuickActionMenu.Core.Activation;

namespace QuickActionMenu.Core.Tests.Activation;

public sealed class TriggerRecorderTests
{
    private readonly ManualTimeProvider _time = new();

    [Fact]
    public void Process_DoubleAlt_RecordsDoubleTap()
    {
        var recorder = new TriggerRecorder(_time);
        Assert.Null(recorder.Process(VirtualKeys.Alt, true));
        Assert.Null(recorder.Process(VirtualKeys.Alt, false));
        _time.Advance(100);
        Assert.Equal("Alt+Alt", recorder.Process(VirtualKeys.Alt, true)?.ToString());
    }

    [Fact]
    public void Process_DoubleCtrl_RecordsDoubleTap()
    {
        var recorder = new TriggerRecorder(_time);
        recorder.Process(VirtualKeys.LeftControl, true);
        recorder.Process(VirtualKeys.LeftControl, false);
        Assert.Equal("Ctrl+Ctrl", recorder.Process(VirtualKeys.LeftControl, true)?.ToString());
    }

    [Fact]
    public void Process_CtrlA_RecordsChord()
    {
        var recorder = new TriggerRecorder(_time);
        Assert.Null(recorder.Process(VirtualKeys.Control, true));
        Assert.Equal("Ctrl+A", recorder.Process('A', true)?.ToString());
    }

    [Fact]
    public void Process_CtrlShiftK_RecordsChord()
    {
        var recorder = new TriggerRecorder(_time);
        recorder.Process(VirtualKeys.LeftControl, true);
        recorder.Process(VirtualKeys.LeftShift, true);
        Assert.Equal("Ctrl+Shift+K", recorder.Process('K', true)?.ToString());
    }

    [Fact]
    public void Process_PlainLetter_IsIgnored()
    {
        var recorder = new TriggerRecorder(_time);
        Assert.Null(recorder.Process('A', true));
    }

    [Fact]
    public void Process_PlainFunctionKey_RecordsChord() =>
        Assert.Equal("F12", new TriggerRecorder(_time).Process(0x7B, true)?.ToString());

    [Fact]
    public void Process_ReleasedModifierThenLetter_IsIgnored()
    {
        var recorder = new TriggerRecorder(_time);
        recorder.Process(VirtualKeys.Control, true);
        recorder.Process(VirtualKeys.Control, false);
        Assert.Null(recorder.Process('A', true));
    }

    [Fact]
    public void Process_CtrlAltThenAltTap_IsNotDoubleTap()
    {
        var recorder = new TriggerRecorder(_time);
        recorder.Process(VirtualKeys.Control, true);
        recorder.Process(VirtualKeys.Alt, true);
        recorder.Process(VirtualKeys.Alt, false);
        recorder.Process(VirtualKeys.Control, false);
        Assert.Null(recorder.Process(VirtualKeys.Alt, true));
    }

    [Fact]
    public void Process_SlowDoubleAlt_IsNotRecorded()
    {
        var recorder = new TriggerRecorder(_time);
        recorder.Process(VirtualKeys.Alt, true);
        recorder.Process(VirtualKeys.Alt, false);
        _time.Advance(500);
        Assert.Null(recorder.Process(VirtualKeys.Alt, true));
    }

    [Fact]
    public void Process_DoubleWin_RecordsDoubleTap()
    {
        var recorder = new TriggerRecorder(_time);
        recorder.Process(VirtualKeys.LeftWindows, true);
        recorder.Process(VirtualKeys.LeftWindows, false);
        _time.Advance(100);
        Assert.Equal("Win+Win", recorder.Process(VirtualKeys.RightWindows, true)?.ToString());
    }

    [Fact]
    public void Process_WinP_RecordsChord()
    {
        var recorder = new TriggerRecorder(_time);
        recorder.Process(VirtualKeys.LeftWindows, true);
        Assert.Equal("Win+P", recorder.Process('P', true)?.ToString());
    }
}

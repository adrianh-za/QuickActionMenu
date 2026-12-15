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
    public void Process_CtrlK_RecordsChord()
    {
        var recorder = new TriggerRecorder(_time);
        Assert.Null(recorder.Process(VirtualKeys.Control, true));
        Assert.Equal("Ctrl+K", recorder.Process('K', true)?.ToString());
    }

    [Fact]
    public void Process_CtrlC_IsRejectedAsReserved()
    {
        var recorder = new TriggerRecorder(_time);
        recorder.Process(VirtualKeys.Control, true);

        Assert.Null(recorder.Process('C', true));
        Assert.Equal("Ctrl+C", recorder.Rejected?.ToString());
    }

    [Fact]
    public void Process_ShiftLetter_IsRejectedAsReserved()
    {
        var recorder = new TriggerRecorder(_time);
        recorder.Process(VirtualKeys.LeftShift, true);

        Assert.Null(recorder.Process('A', true));
        Assert.Equal("Shift+A", recorder.Rejected?.ToString());
    }

    [Fact]
    public void Process_KeyAfterRejection_ClearsRejected()
    {
        var recorder = new TriggerRecorder(_time);
        recorder.Process(VirtualKeys.Control, true);
        recorder.Process('C', true);

        Assert.Equal("Ctrl+K", recorder.Process('K', true)?.ToString());
        Assert.Null(recorder.Rejected);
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
    public void Process_PlainExtendedFunctionKey_RecordsChord() =>
        Assert.Equal("F13", new TriggerRecorder(_time).Process(0x7C, true)?.ToString());

    [Fact]
    public void Process_PlainStandardFunctionKey_IsIgnored() =>
        Assert.Null(new TriggerRecorder(_time).Process(0x74, true));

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

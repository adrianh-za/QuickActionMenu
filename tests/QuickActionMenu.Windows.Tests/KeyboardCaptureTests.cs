namespace QuickActionMenu.Windows.Tests;

public sealed class KeyboardCaptureTests
{
    [Fact]
    public void Start_ThenDispose_InstallsAndRemovesHookWithoutInput()
    {
        // Installs the capture hook briefly; no input is generated, so nothing is swallowed.
        var capture = KeyboardCapture.Start((_, _) => { });
        capture.Dispose();
        capture.Dispose();
    }

    [Fact]
    public void Start_NullCallback_Throws() => Assert.Throws<ArgumentNullException>(() => KeyboardCapture.Start(null!));
}

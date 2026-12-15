using QuickActionMenu.Core.Placement;

namespace QuickActionMenu.Core.Tests.Placement;

public sealed class WindowPlacementTests
{
    // Main display 1920x1040 work area at the origin; a second display to its right at 150% scale.
    private static readonly DisplayInfo Main = new(@"\\.\DISPLAY1", new ScreenRect(0, 0, 1920, 1040), IsPrimary: true);
    private static readonly DisplayInfo Second = new(@"\\.\DISPLAY2", new ScreenRect(1920, 0, 2560, 1400), IsPrimary: false, Scale: 1.5);
    private static readonly DisplayInfo[] Both = [Second, Main];

    private static ScreenRect Calculate(IReadOnlyList<DisplayInfo> displays, SavedPlacement? saved,
        MonitorPreference monitor, PositionPreference position) =>
        WindowPlacement.Calculate(displays, saved, new PlacementOptions(monitor, position), 720, 360, 380, 260);

    [Fact]
    public void Calculate_FirstRun_CentresDefaultSizeOnMainDisplay()
    {
        var result = Calculate(Both, null, MonitorPreference.Last, PositionPreference.Last);

        Assert.Equal(new ScreenRect(600, 340, 720, 360), result);
    }

    [Fact]
    public void Calculate_MainAndCentre_CentresSavedSizeOnMainDisplay()
    {
        var saved = new SavedPlacement(Main.Id, 100, 100, 800, 400);

        var result = Calculate(Both, saved, MonitorPreference.Primary, PositionPreference.Center);

        Assert.Equal(new ScreenRect(560, 320, 800, 400), result);
    }

    [Fact]
    public void Calculate_SavedOnDisplayWithOtherScale_KeepsSizeInDeviceIndependentPixels()
    {
        // 800x400 pixels at 150% is 533x267 device-independent pixels, so 533x267 pixels on the 100% main display.
        var saved = new SavedPlacement(Second.Id, 100, 100, 800, 400);

        var result = Calculate(Both, saved, MonitorPreference.Primary, PositionPreference.Center);

        Assert.Equal(new ScreenRect(693, 386, 533, 267), result);
    }

    [Fact]
    public void Calculate_LastDisplayAndCentre_CentresOnLastDisplay()
    {
        var saved = new SavedPlacement(Second.Id, 100, 100, 800, 400);

        var result = Calculate(Both, saved, MonitorPreference.Last, PositionPreference.Center);

        Assert.Equal(new ScreenRect(1920 + 880, 500, 800, 400), result);
    }

    [Fact]
    public void Calculate_LastDisplayAndLastPosition_RestoresPosition()
    {
        var saved = new SavedPlacement(Second.Id, 100, 120, 800, 400);

        var result = Calculate(Both, saved, MonitorPreference.Last, PositionPreference.Last);

        Assert.Equal(new ScreenRect(2020, 120, 800, 400), result);
    }

    [Fact]
    public void Calculate_MainDisplayAndLastPositionOnOtherDisplay_CentresOnMainDisplay()
    {
        var saved = new SavedPlacement(Second.Id, 100, 120, 800, 400);

        var result = Calculate(Both, saved, MonitorPreference.Primary, PositionPreference.Last);

        Assert.Equal(new ScreenRect(693, 386, 533, 267), result);
    }

    [Fact]
    public void Calculate_MainDisplayAndLastPositionOnMainDisplay_UsesLastPosition()
    {
        var saved = new SavedPlacement(Main.Id, 100, 120, 800, 400);

        var result = Calculate(Both, saved, MonitorPreference.Primary, PositionPreference.Last);

        Assert.Equal(new ScreenRect(100, 120, 800, 400), result);
    }

    [Fact]
    public void Calculate_LastPositionOutOfBounds_CentresOnSameDisplay()
    {
        // Fitted on the large display, but the window would run off the main display's right edge.
        var saved = new SavedPlacement(Main.Id, 1500, 100, 800, 400);

        var result = Calculate(Both, saved, MonitorPreference.Last, PositionPreference.Last);

        Assert.Equal(new ScreenRect(560, 320, 800, 400), result);
    }

    [Fact]
    public void Calculate_LastDisplayDisconnected_CentresOnMainDisplay()
    {
        var saved = new SavedPlacement(@"\\.\DISPLAY9", 10, 10, 800, 400);

        var result = Calculate([Main], saved, MonitorPreference.Last, PositionPreference.Last);

        Assert.Equal(new ScreenRect(560, 320, 800, 400), result);
    }

    [Fact]
    public void Calculate_DisplayIdsCompareIgnoringCase()
    {
        var saved = new SavedPlacement(@"\\.\display2", 0, 0, 800, 400);

        var result = Calculate(Both, saved, MonitorPreference.Last, PositionPreference.Last);

        Assert.Equal(new ScreenRect(1920, 0, 800, 400), result);
    }

    [Fact]
    public void Calculate_SavedSizeBelowMinimum_RaisedToMinimumScaledForDisplay()
    {
        var saved = new SavedPlacement(Second.Id, 0, 0, 0, 0);

        var result = Calculate(Both, saved, MonitorPreference.Last, PositionPreference.Center);

        Assert.Equal(570, result.Width);
        Assert.Equal(390, result.Height);
    }

    [Fact]
    public void Calculate_SavedSizeLargerThanDisplay_ShrinksToWorkArea()
    {
        var saved = new SavedPlacement(Main.Id, 0, 0, 5000, 3000);

        var result = Calculate(Both, saved, MonitorPreference.Primary, PositionPreference.Last);

        Assert.Equal(new ScreenRect(0, 0, 1920, 1040), result);
    }

    [Fact]
    public void Calculate_NoPrimaryFlag_UsesFirstDisplay()
    {
        var display = Main with { IsPrimary = false };

        var result = Calculate([display], null, MonitorPreference.Primary, PositionPreference.Center);

        Assert.Equal(new ScreenRect(600, 340, 720, 360), result);
    }

    [Fact]
    public void Capture_WindowOnSecondDisplay_RecordsOffsetFromItsWorkArea()
    {
        var saved = WindowPlacement.Capture(Both, new ScreenRect(2000, 50, 800, 400));

        Assert.Equal(new SavedPlacement(Second.Id, 80, 50, 800, 400), saved);
    }

    [Fact]
    public void Capture_CentreOffEveryDisplay_UsesDisplayWithLargestOverlap()
    {
        var saved = WindowPlacement.Capture(Both, new ScreenRect(-700, 900, 800, 400));

        Assert.Equal(Main.Id, saved?.DisplayId);
    }

    [Fact]
    public void Capture_NoDisplays_ReturnsNull()
    {
        Assert.Null(WindowPlacement.Capture([], new ScreenRect(0, 0, 10, 10)));
    }

    [Fact]
    public void CaptureThenCalculate_LastDisplayAndPosition_RoundTrips()
    {
        var window = new ScreenRect(2100, 200, 900, 500);
        var saved = WindowPlacement.Capture(Both, window);

        Assert.Equal(window, Calculate(Both, saved, MonitorPreference.Last, PositionPreference.Last));
    }
}

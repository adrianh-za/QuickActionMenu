namespace QuickActionMenu.Windows.Tests;

public sealed class DisplayMonitorsTests
{
    [Fact]
    public void GetAll_ReturnsNamedDisplaysWithAtMostOnePrimary()
    {
        // Headless agents may report no displays, so only check what is returned.
        var displays = DisplayMonitors.GetAll();

        Assert.True(displays.Count(static display => display.IsPrimary) <= 1);
        Assert.All(displays, static display =>
        {
            Assert.False(string.IsNullOrEmpty(display.Id));
            Assert.True(display.WorkArea.Width > 0 && display.WorkArea.Height > 0);
            Assert.True(display.Scale > 0);
        });
    }
}

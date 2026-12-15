using QuickActionMenu.Core.Placement;

namespace QuickActionMenu.Infrastructure.Tests;

public sealed class WindowStateStoreTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("qam-window-");

    [Fact]
    public async Task LoadAsync_NoFile_ReturnsNull()
    {
        Assert.Null(await WindowStateStore.LoadAsync(_directory.FullName, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SaveThenLoad_RoundTrips()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var placement = new SavedPlacement(@"\\.\DISPLAY2", 40, -8, 900, 480);

        await WindowStateStore.SaveAsync(_directory.FullName, placement, cancellationToken);

        Assert.Equal(placement, await WindowStateStore.LoadAsync(_directory.FullName, cancellationToken));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"displayId": ""}""")]
    public async Task LoadAsync_UnusableFile_ReturnsNull(string json)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await File.WriteAllTextAsync(Path.Combine(_directory.FullName, WindowStateStore.FileName), json, cancellationToken);

        Assert.Null(await WindowStateStore.LoadAsync(_directory.FullName, cancellationToken));
    }

    public void Dispose() => _directory.Delete(recursive: true);
}

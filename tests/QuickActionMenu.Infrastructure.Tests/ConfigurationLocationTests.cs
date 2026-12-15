namespace QuickActionMenu.Infrastructure.Tests;

public sealed class ConfigurationLocationTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("qam-location-");

    private string Local => Path.Combine(_root.FullName, "local");

    private string Custom => Path.Combine(_root.FullName, "cloud", "QAM");

    [Fact]
    public void Resolve_NoBootstrap_ReturnsLocalFolder()
    {
        Assert.Equal(Local, ConfigurationLocation.Resolve(Local));
    }

    [Fact]
    public async Task ChangeAsync_CopyDocuments_CopiesAndPointsBootstrapAtNewFolder()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await ConfigurationDocuments.LoadAsync(Local, cancellationToken);
        var actions = await File.ReadAllTextAsync(Path.Combine(Local, "actions.json"), cancellationToken);

        await ConfigurationLocation.ChangeAsync(Local, Local, Custom, copyDocuments: true, cancellationToken);

        Assert.Equal(Custom, ConfigurationLocation.Resolve(Local));
        Assert.Equal(actions, await File.ReadAllTextAsync(Path.Combine(Custom, "actions.json"), cancellationToken));
        Assert.True(File.Exists(Path.Combine(Custom, "settings.json")));
        Assert.True(File.Exists(Path.Combine(Local, "actions.json")), "The original documents are left in place.");
    }

    [Fact]
    public async Task ChangeAsync_ReplacingExistingDocuments_BacksThemUp()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await ConfigurationDocuments.LoadAsync(Local, cancellationToken);
        Directory.CreateDirectory(Custom);
        await File.WriteAllTextAsync(Path.Combine(Custom, "settings.json"), "previous", cancellationToken);

        await ConfigurationLocation.ChangeAsync(Local, Local, Custom, copyDocuments: true, cancellationToken);

        var backup = Assert.Single(ConfigurationBackups.List(Custom, "settings.json"));
        Assert.Equal("previous", await File.ReadAllTextAsync(backup, cancellationToken));
    }

    [Fact]
    public async Task ChangeAsync_UseExistingDocuments_LeavesThemUnchanged()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await ConfigurationDocuments.LoadAsync(Local, cancellationToken);
        Directory.CreateDirectory(Custom);
        await File.WriteAllTextAsync(Path.Combine(Custom, "settings.json"), "existing", cancellationToken);

        Assert.True(ConfigurationLocation.HasConfiguration(Custom));
        await ConfigurationLocation.ChangeAsync(Local, Local, Custom, copyDocuments: false, cancellationToken);

        Assert.Equal("existing", await File.ReadAllTextAsync(Path.Combine(Custom, "settings.json"), cancellationToken));
        Assert.False(File.Exists(Path.Combine(Custom, "actions.json")));
    }

    [Fact]
    public async Task ChangeAsync_BackToLocalFolder_RemovesBootstrap()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await ConfigurationLocation.ChangeAsync(Local, Local, Custom, copyDocuments: false, cancellationToken);

        await ConfigurationLocation.ChangeAsync(Local, Custom, Local + Path.DirectorySeparatorChar, copyDocuments: false, cancellationToken);

        Assert.Equal(Local, ConfigurationLocation.Resolve(Local));
        Assert.False(File.Exists(Path.Combine(Local, ConfigurationLocation.BootstrapFile)));
    }

    [Fact]
    public async Task ChangeAsync_RelativePath_Throws()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => ConfigurationLocation.ChangeAsync(
            Local, Local, "relative", copyDocuments: false, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"configurationDirectory": "relative\\folder"}""")]
    [InlineData("""{"configurationDirectory": ""}""")]
    public async Task Resolve_UnusableBootstrap_FallsBackToLocalFolder(string json)
    {
        Directory.CreateDirectory(Local);
        await File.WriteAllTextAsync(Path.Combine(Local, ConfigurationLocation.BootstrapFile), json, TestContext.Current.CancellationToken);

        Assert.Equal(Local, ConfigurationLocation.Resolve(Local));
    }

    public void Dispose() => _root.Delete(recursive: true);
}

using System.IO.Compression;
using QuickActionMenu.Core.Actions;

namespace QuickActionMenu.Infrastructure.Tests;

public sealed class ConfigurationArchiveTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("qam-archive-");

    private string Source => Path.Combine(_root.FullName, "source");

    private string Target => Path.Combine(_root.FullName, "target");

    private string ArchivePath => Path.Combine(_root.FullName, "export.zip");

    [Fact]
    public async Task ExportThenImport_ReplacesTargetConfigurationAndBacksItUp()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        Directory.CreateDirectory(Source);
        await File.WriteAllTextAsync(Path.Combine(Source, "actions.json"), """{"schemaVersion": 2, "actions": []}""", cancellationToken);
        var source = await ConfigurationDocuments.LoadAsync(Source, cancellationToken);
        var action = new ActionDefinition { Id = Guid.NewGuid(), Type = ActionType.Website, OriginalName = "Example", Target = "https://example.com/" };
        await ConfigurationDocuments.SaveActionAsync(Source, source, action, cancellationToken);
        await ConfigurationDocuments.LoadAsync(Target, cancellationToken);

        await ConfigurationArchive.ExportAsync(Source, ArchivePath, cancellationToken);
        await ConfigurationArchive.ImportAsync(ArchivePath, Target, cancellationToken);

        var imported = await ConfigurationDocuments.LoadAsync(Target, cancellationToken);
        Assert.Null(imported.Error);
        Assert.Equal(action, Assert.Single(imported.Catalog.Actions));
        Assert.Single(ConfigurationBackups.List(Target, "actions.json"));
    }

    [Fact]
    public async Task ImportAsync_NotAZip_ThrowsAndLeavesConfiguration()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await ConfigurationDocuments.LoadAsync(Target, cancellationToken);
        var before = await File.ReadAllTextAsync(Path.Combine(Target, "actions.json"), cancellationToken);
        await File.WriteAllTextAsync(ArchivePath, "not a zip", cancellationToken);

        await Assert.ThrowsAsync<InvalidDataException>(() => ConfigurationArchive.ImportAsync(ArchivePath, Target, cancellationToken));

        Assert.Equal(before, await File.ReadAllTextAsync(Path.Combine(Target, "actions.json"), cancellationToken));
    }

    [Fact]
    public async Task ImportAsync_ZipWithoutActions_Throws()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using (var zip = await ZipFile.OpenAsync(ArchivePath, ZipArchiveMode.Create, cancellationToken))
        {
            zip.CreateEntry("other.txt");
        }

        await Assert.ThrowsAsync<InvalidDataException>(() => ConfigurationArchive.ImportAsync(ArchivePath, Target, cancellationToken));
        Assert.False(File.Exists(Path.Combine(Target, "actions.json")));
    }

    [Fact]
    public async Task ImportAsync_InvalidActions_ThrowsAndLeavesConfiguration()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await ConfigurationDocuments.LoadAsync(Target, cancellationToken);
        var before = await File.ReadAllTextAsync(Path.Combine(Target, "actions.json"), cancellationToken);
        await using (var zip = await ZipFile.OpenAsync(ArchivePath, ZipArchiveMode.Create, cancellationToken))
        {
            await using var writer = new StreamWriter(await zip.CreateEntry("actions.json").OpenAsync(cancellationToken));
            await writer.WriteAsync("""{"schemaVersion": 1, "actions": []}""");
        }

        await Assert.ThrowsAsync<InvalidDataException>(() => ConfigurationArchive.ImportAsync(ArchivePath, Target, cancellationToken));
        Assert.Equal(before, await File.ReadAllTextAsync(Path.Combine(Target, "actions.json"), cancellationToken));
    }

    [Fact]
    public async Task ImportAsync_ExportWithoutSettings_KeepsCurrentSettings()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var target = await ConfigurationDocuments.LoadAsync(Target, cancellationToken);
        await ConfigurationDocuments.SaveSettingsAsync(Target, target with { IconSizeDip = 32 }, cancellationToken);
        var settingsBefore = await File.ReadAllTextAsync(Path.Combine(Target, "settings.json"), cancellationToken);
        await WriteArchiveAsync(("actions.json", """{"schemaVersion": 2, "actions": []}"""));

        await ConfigurationArchive.ImportAsync(ArchivePath, Target, cancellationToken);

        Assert.Equal(settingsBefore, await File.ReadAllTextAsync(Path.Combine(Target, "settings.json"), cancellationToken));
        Assert.Equal(32, (await ConfigurationDocuments.LoadAsync(Target, cancellationToken)).IconSizeDip);
    }

    [Fact]
    public async Task ImportAsync_OversizedDocument_ThrowsAndLeavesConfiguration()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await ConfigurationDocuments.LoadAsync(Target, cancellationToken);
        var before = await File.ReadAllTextAsync(Path.Combine(Target, "actions.json"), cancellationToken);
        await WriteArchiveAsync(("actions.json", new string(' ', (int)ConfigurationArchive.MaximumDocumentBytes + 1)));

        var error = await Assert.ThrowsAsync<InvalidDataException>(() => ConfigurationArchive.ImportAsync(ArchivePath, Target, cancellationToken));

        Assert.Contains("too large", error.Message, StringComparison.Ordinal);
        Assert.Equal(before, await File.ReadAllTextAsync(Path.Combine(Target, "actions.json"), cancellationToken));
    }

    private async Task WriteArchiveAsync(params (string Name, string Content)[] entries)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var zip = await ZipFile.OpenAsync(ArchivePath, ZipArchiveMode.Create, cancellationToken);
        foreach (var (name, content) in entries)
        {
            await using var writer = new StreamWriter(await zip.CreateEntry(name).OpenAsync(cancellationToken));
            await writer.WriteAsync(content);
        }
    }

    public void Dispose() => _root.Delete(recursive: true);
}

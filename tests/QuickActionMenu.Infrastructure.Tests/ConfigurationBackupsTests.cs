namespace QuickActionMenu.Infrastructure.Tests;

public sealed class ConfigurationBackupsTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("qam-backups-");

    private string DocumentPath => Path.Combine(_directory.FullName, "settings.json");

    [Fact]
    public void CreateDaily_NoDocument_CreatesNothing()
    {
        ConfigurationBackups.CreateDaily(DocumentPath, new FixedTimeProvider(new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero)));

        Assert.False(Directory.Exists(ConfigurationBackups.GetFolder(_directory.FullName)));
    }

    [Fact]
    public void CreateDaily_SameDayTwice_KeepsFirstCopy()
    {
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero));
        File.WriteAllText(DocumentPath, "first");
        ConfigurationBackups.CreateDaily(DocumentPath, clock);
        File.WriteAllText(DocumentPath, "second");
        ConfigurationBackups.CreateDaily(DocumentPath, clock);

        var backup = Assert.Single(ConfigurationBackups.List(_directory.FullName, "settings.json"));
        Assert.EndsWith("settings.20261215.json", backup, StringComparison.Ordinal);
        Assert.Equal("first", File.ReadAllText(backup));
    }

    [Fact]
    public void CreateDaily_ManyDays_KeepsNewestBackups()
    {
        File.WriteAllText(DocumentPath, "{}");
        var start = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);
        for (var day = 0; day < ConfigurationBackups.RetainedPerDocument + 5; day++)
        {
            ConfigurationBackups.CreateDaily(DocumentPath, new FixedTimeProvider(start.AddDays(day)));
        }

        var backups = ConfigurationBackups.List(_directory.FullName, "settings.json");
        Assert.Equal(ConfigurationBackups.RetainedPerDocument, backups.Count);
        Assert.EndsWith("settings.20261119.json", backups[0], StringComparison.Ordinal);
        Assert.EndsWith("settings.20261106.json", backups[^1], StringComparison.Ordinal);
    }

    [Fact]
    public void List_OtherDocumentsBackups_AreNotIncluded()
    {
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero));
        File.WriteAllText(DocumentPath, "{}");
        File.WriteAllText(Path.Combine(_directory.FullName, "actions.json"), "{}");
        ConfigurationBackups.CreateDaily(DocumentPath, clock);
        ConfigurationBackups.CreateSnapshot(Path.Combine(_directory.FullName, "actions.json"), clock);

        Assert.Single(ConfigurationBackups.List(_directory.FullName, "settings.json"));
        Assert.EndsWith("actions.20261215-090000.json", Assert.Single(ConfigurationBackups.List(_directory.FullName, "actions.json")),
            StringComparison.Ordinal);
    }

    public void Dispose() => _directory.Delete(recursive: true);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}

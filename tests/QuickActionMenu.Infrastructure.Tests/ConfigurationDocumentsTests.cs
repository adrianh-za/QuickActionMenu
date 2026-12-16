using System.Text.Json;
using QuickActionMenu.Core.Actions;
using QuickActionMenu.Core.Activation;
using QuickActionMenu.Core.Placement;
using QuickActionMenu.Core.Projection;
using QuickActionMenu.Core.Sorting;

namespace QuickActionMenu.Infrastructure.Tests;

public sealed class ConfigurationDocumentsTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("qam-config-");

    [Fact]
    public async Task LoadAsync_ConcurrentFirstRuns_CreateAndReadSameStarterDocuments()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var results = await Task.WhenAll(
            ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken),
            ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken));

        foreach (var configuration in results)
        {
            Assert.True(configuration.Error is null, configuration.Error);
            Assert.Single(configuration.Catalog.Actions);
            Assert.Equal(PopupOptions.Default, configuration.Options);
        }

        Assert.Equal(results[0].Catalog.Actions[0].Id, results[1].Catalog.Actions[0].Id);
        Assert.Equal(2, _directory.GetFiles().Length);
    }

    [Fact]
    public async Task LoadAsync_FirstRun_AddsFileExplorerAction()
    {
        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, TestContext.Current.CancellationToken);

        Assert.Null(configuration.Error);
        var action = Assert.Single(configuration.Catalog.Actions);
        Assert.Equal(ActionType.Application, action.Type);
        Assert.Equal("File Explorer", action.OriginalName);
        Assert.Equal(@"%WINDIR%\explorer.exe", action.Target);
        Assert.NotEqual(Guid.Empty, action.Id);
    }

    [Fact]
    public async Task LoadAsync_EmptyActionsFile_StaysEmpty()
    {
        await WriteAsync("actions.json", """{"schemaVersion": 2, "actions": []}""");

        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, TestContext.Current.CancellationToken);

        Assert.Null(configuration.Error);
        Assert.Empty(configuration.Catalog.Actions);
    }

    [Fact]
    public async Task LoadAsync_HandEditedDocuments_ApplyCatalogAndSettings()
    {
        await WriteAsync("actions.json", """
            {
              "schemaVersion": 2,
              "actions": [{
                "id": "9faa2bee-48ea-4ccc-bf43-ecb4f5985dee",
                "type": "website",
                "originalName": "Example",
                "target": "https://example.com/"
              }]
            }
            """);
        await WriteAsync("settings.json", """
            {
              "schemaVersion": 1,
              "sorting": { "mode": "descending", "nameSource": "original" },
              "filter": { "visibility": "revealOnTyping", "fuzzyEnabled": false },
              "grid": { "iconSizeDip": 32 },
              "appearance": { "theme": "light" }
            }
            """);

        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, TestContext.Current.CancellationToken);

        Assert.Null(configuration.Error);
        var action = Assert.Single(configuration.Catalog.Actions);
        Assert.Equal(ActionType.Website, action.Type);
        Assert.Empty(action.Arguments);
        Assert.Equal(new SortOptions(SortMode.Descending, SortNameSource.Original), configuration.Options.Sort);
        Assert.Equal(FilterVisibility.RevealOnTyping, configuration.Options.FilterVisibility);
        Assert.False(configuration.Options.FuzzyEnabled);
        Assert.Equal(32, configuration.IconSizeDip);
        Assert.Equal(ThemePreference.Light, configuration.Theme);
    }

    [Fact]
    public async Task LoadAsync_DocumentsFromGroupedBuilds_IgnoreRetiredGroups()
    {
        await WriteAsync("actions.json", """
            {
              "schemaVersion": 2,
              "groups": [{ "id": "8b4d2758-cc21-4501-aabe-74b201db7731", "name": "Web", "order": 0 }],
              "actions": [{
                "id": "9faa2bee-48ea-4ccc-bf43-ecb4f5985dee",
                "groupId": "8b4d2758-cc21-4501-aabe-74b201db7731",
                "type": "website",
                "originalName": "Example",
                "target": "https://example.com/"
              }]
            }
            """);
        await WriteAsync("settings.json", """
            {
              "schemaVersion": 1,
              "filter": { "searchAllGroups": true },
              "groups": { "hideTabsWhenSingleGroup": false },
              "grid": { "columns": 3 },
              "popup": { "minimiseToTray": false }
            }
            """);
        var cancellationToken = TestContext.Current.CancellationToken;

        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);
        Assert.Null(configuration.Error);
        var action = Assert.Single(configuration.Catalog.Actions);

        await ConfigurationDocuments.SaveSettingsAsync(_directory.FullName, configuration, cancellationToken);
        await ConfigurationDocuments.SaveActionAsync(_directory.FullName, configuration, action with { DisplayName = "Site" }, cancellationToken);

        using var settings = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(_directory.FullName, "settings.json"), cancellationToken));
        Assert.False(settings.RootElement.TryGetProperty("groups", out _));
        Assert.False(settings.RootElement.GetProperty("filter").TryGetProperty("searchAllGroups", out _));
        Assert.False(settings.RootElement.GetProperty("grid").TryGetProperty("columns", out _));
        // The popup section held only retired settings, so it is dropped entirely.
        Assert.False(settings.RootElement.TryGetProperty("popup", out _));
        using var actions = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(_directory.FullName, "actions.json"), cancellationToken));
        Assert.False(actions.RootElement.TryGetProperty("groups", out _));
        var entry = Assert.Single(actions.RootElement.GetProperty("actions").EnumerateArray());
        Assert.False(entry.TryGetProperty("groupId", out _));
        Assert.Equal("Site", entry.GetProperty("displayName").GetString());
    }

    [Fact]
    public async Task LoadAsync_GroupedCatalogWithSameCellInTwoGroups_LoadsAndKeepsFirstCell()
    {
        // Valid in grouped builds: each group had its own grid, so both actions could sit at row 0, column 0.
        await WriteAsync("actions.json", """
            {
              "schemaVersion": 2,
              "groups": [
                { "id": "8b4d2758-cc21-4501-aabe-74b201db7731", "name": "Web", "order": 0 },
                { "id": "1f0b6c39-8c55-4b8e-9a51-8f1f4f8ad2a1", "name": "Tools", "order": 1 }
              ],
              "actions": [
                {
                  "id": "9faa2bee-48ea-4ccc-bf43-ecb4f5985dee",
                  "groupId": "8b4d2758-cc21-4501-aabe-74b201db7731",
                  "type": "website",
                  "originalName": "Example",
                  "target": "https://example.com/",
                  "cell": { "row": 0, "column": 0 }
                },
                {
                  "id": "4b0f3d1e-2a7c-4a55-9d3e-6a2b9c1e7f10",
                  "groupId": "1f0b6c39-8c55-4b8e-9a51-8f1f4f8ad2a1",
                  "type": "website",
                  "originalName": "Docs",
                  "target": "https://example.org/",
                  "cell": { "row": 0, "column": 0 }
                }
              ]
            }
            """);
        var cancellationToken = TestContext.Current.CancellationToken;

        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);

        Assert.Null(configuration.Error);
        Assert.Collection(configuration.Catalog.Actions,
            first => Assert.Equal(new GridCell(0, 0), first.Cell),
            second => Assert.Null(second.Cell));

        // The released action can still be edited and saved.
        var docs = configuration.Catalog.Actions[1];
        await ConfigurationDocuments.SaveActionAsync(_directory.FullName, configuration, docs with { DisplayName = "Docs site" }, cancellationToken);
        var reloaded = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);
        Assert.Null(reloaded.Error);
        Assert.Equal("Docs site", reloaded.Catalog.Actions[1].DisplayName);
    }

    [Fact]
    public async Task HasSameActionsAs_AfterThemeSave_IsTrueAndReorderResultMergesWithoutConflict()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var initial = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);
        var action = new ActionDefinition { Id = Guid.NewGuid(), Type = ActionType.Website, OriginalName = "A", Target = "https://example.com/" };
        var (catalog, actionsRevision) = await ConfigurationDocuments.SaveActionAsync(_directory.FullName, initial, action, cancellationToken);
        var beforeReorder = initial with { Catalog = catalog, ActionsRevision = actionsRevision };

        // A theme save finishes while the reorder is writing: the configuration object is replaced, actions are not.
        var settingsRevision = await ConfigurationDocuments.SaveSettingsAsync(
            _directory.FullName, beforeReorder with { Theme = ThemePreference.Dark }, cancellationToken);
        var afterTheme = beforeReorder with { Theme = ThemePreference.Dark, SettingsRevision = settingsRevision };
        var reordered = await ConfigurationDocuments.UpdateActionsAsync(
            _directory.FullName, beforeReorder, [action with { ManualOrder = 5 }], cancellationToken);

        Assert.True(afterTheme.HasSameActionsAs(beforeReorder));
        var merged = afterTheme with { Catalog = reordered.Catalog, ActionsRevision = reordered.Revision };
        Assert.False(merged.HasSameActionsAs(beforeReorder));

        // The merged configuration is current for both documents, so the next edits save without a conflict.
        await ConfigurationDocuments.SaveActionAsync(_directory.FullName, merged, action with { ManualOrder = 5, DisplayName = "B" }, cancellationToken);
        await ConfigurationDocuments.SaveSettingsAsync(_directory.FullName, merged with { Theme = ThemePreference.Light }, cancellationToken);
    }

    [Theory]
    [InlineData("{", "Check JSON")]
    [InlineData("""{"schemaVersion": 9, "actions": []}""", "Expected actions schema version 2")]
    [InlineData("""{"schemaVersion": 2, "actions": [null]}""", "valid ID")]
    [InlineData("""{"schemaVersion": 2, "actions": [{"id": "9faa2bee-48ea-4ccc-bf43-ecb4f5985dee", "type": "file", "originalName": " ", "target": "a.txt"}]}""", "MissingOriginalName")]
    public async Task LoadAsync_InvalidActions_ReportErrorAndPreserveDocument(string json, string expectedMessage)
    {
        await WriteAsync("actions.json", json);

        var cancellationToken = TestContext.Current.CancellationToken;
        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);

        Assert.StartsWith("actions.json:", configuration.Error);
        Assert.Contains(expectedMessage, configuration.Error, StringComparison.Ordinal);
        Assert.Empty(configuration.Catalog.Actions);
        Assert.Equal(json, await File.ReadAllTextAsync(Path.Combine(_directory.FullName, "actions.json"), cancellationToken));
    }

    [Fact]
    public async Task SaveSettingsAsync_EditingPopupSettings_PreservesOtherSettingsAndActions()
    {
        await WriteAsync("settings.json", """
            {
              "schemaVersion": 1,
              "appearance": { "theme": "dark" },
              "grid": { "widthDip": 640 },
              "popup": { "placement": "pointerMonitorCenter", "hideOnFocusLoss": true },
              "filter": { "resetOnOpen": true },
              "window": { "minimiseWhenInactive": true }
            }
            """);
        var cancellationToken = TestContext.Current.CancellationToken;
        var initial = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);
        Assert.Null(initial.Error);
        Assert.Equal(ThemePreference.Dark, initial.Theme);
        var actionsPath = Path.Combine(_directory.FullName, "actions.json");
        var actions = await File.ReadAllTextAsync(actionsPath, cancellationToken);
        var draft = initial with
        {
            IconSizeDip = 64,
            Theme = ThemePreference.Auto,
            Options = initial.Options with
            {
                FuzzyEnabled = false,
                FilterVisibility = FilterVisibility.RevealOnTyping,
                Sort = new SortOptions(SortMode.Ascending, SortNameSource.Original),
            },
        };

        var revision = await ConfigurationDocuments.SaveSettingsAsync(_directory.FullName, draft, cancellationToken);
        var saved = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);

        Assert.Null(saved.Error);
        Assert.Equal(revision, saved.SettingsRevision);
        Assert.Equal(draft.Options, saved.Options);
        Assert.Equal(draft.IconSizeDip, saved.IconSizeDip);
        Assert.Equal(ThemePreference.Auto, saved.Theme);
        Assert.Equal(actions, await File.ReadAllTextAsync(actionsPath, cancellationToken));
        using var settings = JsonDocument.Parse(await File.ReadAllTextAsync(
            Path.Combine(_directory.FullName, "settings.json"), cancellationToken));
        Assert.Equal("auto", settings.RootElement.GetProperty("appearance").GetProperty("theme").GetString());
        Assert.False(settings.RootElement.GetProperty("popup").TryGetProperty("hideOnFocusLoss", out _));
        Assert.False(settings.RootElement.GetProperty("window").TryGetProperty("minimiseWhenInactive", out _));
        Assert.Equal(640, settings.RootElement.GetProperty("grid").GetProperty("widthDip").GetInt32());
        Assert.Equal("pointerMonitorCenter", settings.RootElement.GetProperty("popup").GetProperty("placement").GetString());
        Assert.Equal(64, settings.RootElement.GetProperty("grid").GetProperty("iconSizeDip").GetInt32());
        Assert.True(settings.RootElement.GetProperty("filter").GetProperty("resetOnOpen").GetBoolean());
    }

    [Fact]
    public async Task SaveSettingsAsync_WhenSettingsChangedOnDisk_PreservesExternalEdit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var initial = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);
        const string external = """{"schemaVersion": 1, "grid": {"iconSizeDip": 32}}""";
        await WriteAsync("settings.json", external);

        var error = await Assert.ThrowsAsync<ConfigurationChangedException>(() => ConfigurationDocuments.SaveSettingsAsync(
            _directory.FullName, initial with { IconSizeDip = 64 }, cancellationToken));

        Assert.Contains("changed on disk", error.Message, StringComparison.Ordinal);
        Assert.Equal(external, await File.ReadAllTextAsync(Path.Combine(_directory.FullName, "settings.json"), cancellationToken));
    }

    [Fact]
    public async Task LoadAsync_IconSizeOutsideLimits_ClampsAndRejectsSave()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await WriteAsync("settings.json", """{"schemaVersion": 1, "grid": {"iconSizeDip": 500}}""");

        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);

        Assert.Null(configuration.Error);
        Assert.Equal(PopupConfiguration.MaximumIconSizeDip, configuration.IconSizeDip);
        await Assert.ThrowsAsync<InvalidDataException>(() => ConfigurationDocuments.SaveSettingsAsync(
            _directory.FullName, configuration with { IconSizeDip = 500 }, cancellationToken));
    }

    [Fact]
    public async Task SaveActionAsync_AddThenEdit_RoundTripsAndRejectsStaleCatalog()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var initial = await LoadEmptyAsync();
        var action = new ActionDefinition
        {
            Id = Guid.NewGuid(),
            Type = ActionType.Shortcut,
            OriginalName = "Example",
            Target = "Example.lnk",
        };

        var added = await ConfigurationDocuments.SaveActionAsync(_directory.FullName, initial, action, cancellationToken);
        var loaded = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);
        Assert.Equal(added.Revision, loaded.ActionsRevision);
        Assert.Equal(action, Assert.Single(loaded.Catalog.Actions));

        var edited = action with { DisplayName = "Work shortcut" };
        await ConfigurationDocuments.SaveActionAsync(_directory.FullName, loaded, edited, cancellationToken);
        await Assert.ThrowsAsync<ConfigurationChangedException>(() => ConfigurationDocuments.SaveActionAsync(
            _directory.FullName, loaded, action, cancellationToken));
        var reloaded = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);
        Assert.Equal(edited, Assert.Single(reloaded.Catalog.Actions));
    }

    [Fact]
    public async Task LoadAsync_StarterSettings_DefaultToAltAltAndAutoTheme()
    {
        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, TestContext.Current.CancellationToken);

        Assert.Equal(ActivationTrigger.Default, configuration.Trigger);
        Assert.Equal(ThemePreference.Auto, configuration.Theme);
        Assert.Contains("\"theme\": \"auto\"", await File.ReadAllTextAsync(
            Path.Combine(_directory.FullName, "settings.json"), TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"dark\"", ThemePreference.Dark)]
    [InlineData("\"LIGHT\"", ThemePreference.Light)]
    [InlineData("\"system\"", ThemePreference.Auto)]
    [InlineData("\"sepia\"", ThemePreference.Auto)]
    [InlineData("null", ThemePreference.Auto)]
    public async Task LoadAsync_ConfiguredTheme_ParsesOrFollowsWindows(string json, ThemePreference expected)
    {
        await WriteAsync("settings.json", $$"""{ "schemaVersion": 1, "appearance": { "theme": {{json}} } }""");

        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, TestContext.Current.CancellationToken);

        Assert.Null(configuration.Error);
        Assert.Equal(expected, configuration.Theme);
    }

    [Theory]
    [InlineData("\"\"", null)]
    [InlineData("null", null)]
    [InlineData("\"Not a key\"", null)]
    [InlineData("\"ctrl+shift+k\"", "Ctrl+Shift+K")]
    public async Task LoadAsync_ConfiguredTrigger_ParsesOrDisables(string json, string? expected)
    {
        await WriteAsync("settings.json", $$"""{ "schemaVersion": 1, "activation": { "trigger": {{json}} } }""");

        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, TestContext.Current.CancellationToken);

        Assert.Null(configuration.Error);
        Assert.Equal(expected, configuration.Trigger?.ToString());
    }

    [Fact]
    public async Task SaveSettingsAsync_Trigger_RoundTripsAndDisables()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var initial = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);
        var chord = ActivationTrigger.Chord(TriggerModifiers.Control, 'K');

        var revision = await ConfigurationDocuments.SaveSettingsAsync(_directory.FullName, initial with { Trigger = chord }, cancellationToken);
        var loaded = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);
        Assert.Equal(chord, loaded.Trigger);

        await ConfigurationDocuments.SaveSettingsAsync(_directory.FullName, loaded with { Trigger = null, SettingsRevision = revision },
            cancellationToken);
        Assert.Null((await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken)).Trigger);
    }

    [Theory]
    [InlineData(250, 250)]
    [InlineData(-50, 100)]
    [InlineData(0, 100)]
    [InlineData(99_999, 1000)]
    public async Task LoadAsync_DoubleTapInterval_ClampsToAllowedRange(int configured, int expected)
    {
        await WriteAsync("settings.json", $$"""{ "schemaVersion": 1, "activation": { "doubleTapIntervalMs": {{configured}} } }""");

        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, TestContext.Current.CancellationToken);

        Assert.Null(configuration.Error);
        Assert.Equal(TimeSpan.FromMilliseconds(expected), configuration.DoubleTapInterval);
    }

    [Fact]
    public async Task SaveSettingsAsync_DoubleTapInterval_RoundTrips()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var initial = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);

        await ConfigurationDocuments.SaveSettingsAsync(_directory.FullName,
            initial with { DoubleTapInterval = TimeSpan.FromMilliseconds(450) }, cancellationToken);

        Assert.Equal(TimeSpan.FromMilliseconds(450),
            (await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken)).DoubleTapInterval);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(99)]
    [InlineData(1001)]
    public async Task SaveSettingsAsync_DoubleTapIntervalOutOfRange_Throws(int milliseconds)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var initial = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);

        await Assert.ThrowsAsync<InvalidDataException>(() => ConfigurationDocuments.SaveSettingsAsync(_directory.FullName,
            initial with { DoubleTapInterval = TimeSpan.FromMilliseconds(milliseconds) }, cancellationToken));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("""{ "schemaVersion": 1 }""")]
    public async Task LoadAsync_StarterOrEmptySettings_MatchBuiltInDefaults(string? settings)
    {
        if (settings is not null)
        {
            await WriteAsync("settings.json", settings);
        }

        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, TestContext.Current.CancellationToken);
        var defaults = PopupConfiguration.Default;

        Assert.Null(configuration.Error);
        Assert.Equal(defaults.Options, configuration.Options);
        Assert.Equal(defaults.IconSizeDip, configuration.IconSizeDip);
        Assert.Equal(defaults.Theme, configuration.Theme);
        Assert.Equal(defaults.Trigger, configuration.Trigger);
        Assert.Equal(defaults.DoubleTapInterval, configuration.DoubleTapInterval);
        Assert.Equal(defaults.Placement, configuration.Placement);
        Assert.Equal(defaults.AlwaysOnTop, configuration.AlwaysOnTop);
        Assert.Equal(defaults.ShowFooter, configuration.ShowFooter);
        Assert.Equal(defaults.MinimiseAfterLaunch, configuration.MinimiseAfterLaunch);
        Assert.Equal(defaults.StartWithWindows, configuration.StartWithWindows);
    }

    [Fact]
    public async Task UpdateActionsAsync_Reorder_PersistsManualOrderOnly()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var configuration = await LoadEmptyAsync();
        foreach (var name in new[] { "A", "B", "C" })
        {
            var action = new ActionDefinition
            {
                Id = Guid.NewGuid(), Type = ActionType.File, OriginalName = name, Target = name + ".txt",
            };
            var saved = await ConfigurationDocuments.SaveActionAsync(_directory.FullName, configuration, action, cancellationToken);
            configuration = configuration with { Catalog = saved.Catalog, ActionsRevision = saved.Revision };
        }

        var actions = configuration.Catalog.Actions;
        var changed = QuickActionMenu.Core.Sorting.ManualArrangement.Move(configuration.Catalog, actions[2].Id, actions[0].Id, placeAfter: false);
        var updated = await ConfigurationDocuments.UpdateActionsAsync(_directory.FullName, configuration, changed, cancellationToken);
        var reloaded = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);

        Assert.Equal(updated.Revision, reloaded.ActionsRevision);
        Assert.Equal(["C", "A", "B"], reloaded.Catalog.Actions.OrderBy(static a => a.ManualOrder).Select(static a => a.OriginalName));
        await Assert.ThrowsAsync<ConfigurationChangedException>(() => ConfigurationDocuments.UpdateActionsAsync(
            _directory.FullName, configuration, changed, cancellationToken));
    }

    [Fact]
    public async Task LoadAsync_StarterSettings_DefaultWindowAndStartupOptions()
    {
        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, TestContext.Current.CancellationToken);

        Assert.Equal(PlacementOptions.Default, configuration.Placement);
        Assert.Equal(MonitorPreference.Primary, configuration.Placement.Monitor);
        Assert.Equal(PositionPreference.Center, configuration.Placement.Position);
        Assert.True(configuration.AlwaysOnTop);
        Assert.True(configuration.ShowFooter);
        Assert.True(configuration.MinimiseAfterLaunch);
        Assert.True(configuration.StartWithWindows);
    }

    [Fact]
    public async Task LoadAsync_SettingsWithoutWindowSection_UseDefaults()
    {
        await WriteAsync("settings.json", """{"schemaVersion": 1}""");

        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, TestContext.Current.CancellationToken);

        Assert.Null(configuration.Error);
        Assert.Equal(PlacementOptions.Default, configuration.Placement);
        Assert.True(configuration.AlwaysOnTop);
        Assert.True(configuration.StartWithWindows);
    }

    [Fact]
    public async Task SaveSettingsAsync_WindowAndStartupOptions_RoundTrip()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var initial = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);
        var draft = initial with
        {
            Placement = new PlacementOptions(MonitorPreference.Last, PositionPreference.Last),
            AlwaysOnTop = false,
            ShowFooter = false,
            MinimiseAfterLaunch = false,
            StartWithWindows = false,
        };

        await ConfigurationDocuments.SaveSettingsAsync(_directory.FullName, draft, cancellationToken);
        var loaded = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);

        Assert.Equal(draft.Placement, loaded.Placement);
        Assert.False(loaded.AlwaysOnTop);
        Assert.False(loaded.ShowFooter);
        Assert.False(loaded.MinimiseAfterLaunch);
        Assert.False(loaded.StartWithWindows);
        using var settings = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(_directory.FullName, "settings.json"), cancellationToken));
        Assert.Equal("last", settings.RootElement.GetProperty("window").GetProperty("monitor").GetString());
        Assert.Equal("last", settings.RootElement.GetProperty("window").GetProperty("position").GetString());
    }

    [Fact]
    public async Task SaveActionAsync_Aliases_RoundTrip()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var initial = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);
        var action = Assert.Single(initial.Catalog.Actions);
        Assert.Empty(action.Aliases);

        await ConfigurationDocuments.SaveActionAsync(_directory.FullName, initial, action with { Aliases = ["files", "explorer"] }, cancellationToken);
        var loaded = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);

        Assert.Equal(["files", "explorer"], Assert.Single(loaded.Catalog.Actions).Aliases);
    }

    [Fact]
    public async Task LoadAsync_NullAlias_ReportsError()
    {
        await WriteAsync("actions.json", """
            {
              "schemaVersion": 2,
              "actions": [{
                "id": "9faa2bee-48ea-4ccc-bf43-ecb4f5985dee",
                "type": "website",
                "originalName": "Example",
                "target": "https://example.com/",
                "aliases": ["site", null]
              }]
            }
            """);

        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, TestContext.Current.CancellationToken);

        Assert.NotNull(configuration.Error);
    }

    [Fact]
    public async Task LoadAsync_NullAliases_ReportsError()
    {
        await WriteAsync("actions.json", """
            {
              "schemaVersion": 2,
              "actions": [{
                "id": "9faa2bee-48ea-4ccc-bf43-ecb4f5985dee",
                "type": "website",
                "originalName": "Example",
                "target": "https://example.com/",
                "aliases": null
              }]
            }
            """);

        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, TestContext.Current.CancellationToken);

        Assert.NotNull(configuration.Error);
    }

    [Fact]
    public async Task SaveSettingsAsync_ExistingSettings_CreatesOneBackupPerDay()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);
        var original = await File.ReadAllTextAsync(Path.Combine(_directory.FullName, "settings.json"), cancellationToken);

        var revision = await ConfigurationDocuments.SaveSettingsAsync(_directory.FullName, configuration with { IconSizeDip = 32 }, cancellationToken);
        await ConfigurationDocuments.SaveSettingsAsync(_directory.FullName,
            configuration with { IconSizeDip = 64, SettingsRevision = revision }, cancellationToken);

        var backup = Assert.Single(ConfigurationBackups.List(_directory.FullName, "settings.json"));
        Assert.Equal(original, await File.ReadAllTextAsync(backup, cancellationToken));
    }

    [Fact]
    public async Task DeleteActionAsync_ExistingAction_RemovesOnlyThatEntry()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var configuration = await LoadEmptyAsync();
        foreach (var name in new[] { "A", "B", "C" })
        {
            var action = new ActionDefinition { Id = Guid.NewGuid(), Type = ActionType.File, OriginalName = name, Target = name + ".txt" };
            var saved = await ConfigurationDocuments.SaveActionAsync(_directory.FullName, configuration, action, cancellationToken);
            configuration = configuration with { Catalog = saved.Catalog, ActionsRevision = saved.Revision };
        }

        var deleted = await ConfigurationDocuments.DeleteActionAsync(
            _directory.FullName, configuration, configuration.Catalog.Actions[1].Id, cancellationToken);
        var reloaded = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);

        Assert.Equal(deleted.Revision, reloaded.ActionsRevision);
        Assert.Equal(["A", "C"], reloaded.Catalog.Actions.Select(static action => action.OriginalName));
        await Assert.ThrowsAsync<ConfigurationChangedException>(() => ConfigurationDocuments.DeleteActionAsync(
            _directory.FullName, configuration, configuration.Catalog.Actions[0].Id, cancellationToken));
    }

    [Fact]
    public async Task DeleteActionAsync_UnknownAction_Throws()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);

        await Assert.ThrowsAsync<InvalidDataException>(() => ConfigurationDocuments.DeleteActionAsync(
            _directory.FullName, configuration, Guid.NewGuid(), cancellationToken));
    }

    [Fact]
    public async Task SaveActionAsync_DocumentWithRetiredEnabledFlag_ShowsActionAndDropsFlag()
    {
        await WriteAsync("actions.json", """
            {
              "schemaVersion": 2,
              "actions": [{
                "id": "9faa2bee-48ea-4ccc-bf43-ecb4f5985dee",
                "type": "website",
                "originalName": "Example",
                "target": "https://example.com/",
                "enabled": false
              }]
            }
            """);
        var cancellationToken = TestContext.Current.CancellationToken;
        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);
        var action = Assert.Single(configuration.Catalog.Actions);

        await ConfigurationDocuments.SaveActionAsync(_directory.FullName, configuration, action with { DisplayName = "Renamed" }, cancellationToken);

        var json = await File.ReadAllTextAsync(Path.Combine(_directory.FullName, "actions.json"), cancellationToken);
        Assert.DoesNotContain("enabled", json, StringComparison.Ordinal);
        Assert.Contains("Renamed", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LoadAsync_SameMemberInDifferentCase_ReportsError()
    {
        await WriteAsync("actions.json", """{"schemaVersion": 2, "actions": [], "Actions": []}""");

        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, TestContext.Current.CancellationToken);

        Assert.StartsWith("actions.json:", configuration.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaveSettingsAsync_UnknownMemberRepeatedInDifferentCase_ThrowsInvalidData()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await WriteAsync("settings.json", """{"schemaVersion": 1, "window": {"note": 1, "NOTE": 2}}""");
        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);
        Assert.Null(configuration.Error);

        await Assert.ThrowsAsync<InvalidDataException>(() => ConfigurationDocuments.SaveSettingsAsync(
            _directory.FullName, configuration with { IconSizeDip = 32 }, cancellationToken));
    }

    [Fact]
    public async Task HasChangedOnDiskAsync_UntilExternalEdit_IsFalseThenTrue()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);

        Assert.False(await ConfigurationDocuments.HasChangedOnDiskAsync(_directory.FullName, configuration, cancellationToken));
        await WriteAsync("settings.json", """{"schemaVersion": 1}""");
        Assert.True(await ConfigurationDocuments.HasChangedOnDiskAsync(_directory.FullName, configuration, cancellationToken));
    }

    [Fact]
    public async Task LoadAsync_MissingCustomFolder_ReportsErrorWithoutCreatingIt()
    {
        var custom = Path.Combine(_directory.FullName, "synced");
        var local = Path.Combine(_directory.FullName, "local");

        var configuration = await ConfigurationDocuments.LoadAsync(custom, local, TestContext.Current.CancellationToken);

        Assert.NotNull(configuration.Error);
        Assert.False(Directory.Exists(custom));
    }

    [Fact]
    public async Task LoadAsync_MissingLocalFolder_CreatesStarterDocuments()
    {
        var local = Path.Combine(_directory.FullName, "local");

        var configuration = await ConfigurationDocuments.LoadAsync(local, local, TestContext.Current.CancellationToken);

        Assert.Null(configuration.Error);
        Assert.True(File.Exists(Path.Combine(local, "actions.json")));
    }

    public void Dispose() => _directory.Delete(recursive: true);

    /// <summary>Loads a configuration with no actions, instead of the starter action created on first run.</summary>
    private async Task<PopupConfiguration> LoadEmptyAsync()
    {
        await WriteAsync("actions.json", """{"schemaVersion": 2, "actions": []}""");
        return await ConfigurationDocuments.LoadAsync(_directory.FullName, TestContext.Current.CancellationToken);
    }

    private Task WriteAsync(string name, string json) =>
        File.WriteAllTextAsync(Path.Combine(_directory.FullName, name), json, TestContext.Current.CancellationToken);
}

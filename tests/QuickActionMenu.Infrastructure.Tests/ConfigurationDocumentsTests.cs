using System.Text.Json;
using QuickActionMenu.Core.Actions;
using QuickActionMenu.Core.Activation;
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
            Assert.Null(configuration.Error);
            Assert.Empty(configuration.Catalog.Actions);
            Assert.Equal(PopupOptions.Default, configuration.Options);
        }

        Assert.Equal(2, _directory.GetFiles().Length);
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
        Assert.True(action.Enabled);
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
              "filter": { "resetOnOpen": true }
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

        var error = await Assert.ThrowsAsync<InvalidDataException>(() => ConfigurationDocuments.SaveSettingsAsync(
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
        var initial = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);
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

        var edited = action with { DisplayName = "Work shortcut", Enabled = false };
        await ConfigurationDocuments.SaveActionAsync(_directory.FullName, loaded, edited, cancellationToken);
        await Assert.ThrowsAsync<InvalidDataException>(() => ConfigurationDocuments.SaveActionAsync(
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
        var chord = ActivationTrigger.Chord(TriggerModifiers.Control, 'A');

        var revision = await ConfigurationDocuments.SaveSettingsAsync(_directory.FullName, initial with { Trigger = chord }, cancellationToken);
        var loaded = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);
        Assert.Equal(chord, loaded.Trigger);

        await ConfigurationDocuments.SaveSettingsAsync(_directory.FullName, loaded with { Trigger = null, SettingsRevision = revision },
            cancellationToken);
        Assert.Null((await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken)).Trigger);
    }

    [Fact]
    public async Task UpdateActionsAsync_Reorder_PersistsManualOrderOnly()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var configuration = await ConfigurationDocuments.LoadAsync(_directory.FullName, cancellationToken);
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
        await Assert.ThrowsAsync<InvalidDataException>(() => ConfigurationDocuments.UpdateActionsAsync(
            _directory.FullName, configuration, changed, cancellationToken));
    }

    public void Dispose() => _directory.Delete(recursive: true);

    private Task WriteAsync(string name, string json) =>
        File.WriteAllTextAsync(Path.Combine(_directory.FullName, name), json, TestContext.Current.CancellationToken);
}

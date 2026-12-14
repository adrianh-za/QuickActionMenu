using QuickActionMenu.Core.Actions;
using QuickActionMenu.Core.Groups;

namespace QuickActionMenu.Core.Tests;

/// <summary>
/// Concise builders for Core test data.
/// </summary>
internal static class TestData
{
    public static ActionGroup Group(string name, int order) => new(Guid.NewGuid(), name, order);

    public static ActionDefinition Action(
        string originalName,
        Guid groupId,
        int manualOrder = 0,
        string? displayName = null,
        bool enabled = true,
        Guid? id = null) =>
        new()
        {
            Id = id ?? Guid.NewGuid(),
            GroupId = groupId,
            Type = ActionType.Application,
            OriginalName = originalName,
            DisplayName = displayName,
            Target = $@"C:\Apps\{originalName}.exe",
            Enabled = enabled,
            ManualOrder = manualOrder,
        };

    /// <summary>Deterministic GUID whose ordering follows <paramref name="n"/>.</summary>
    public static Guid OrderedId(int n) => new($"00000000-0000-0000-0000-{n:D12}");

    public static IEnumerable<string> Names(IEnumerable<ActionDefinition> actions) => actions.Select(static a => a.EffectiveName);
}

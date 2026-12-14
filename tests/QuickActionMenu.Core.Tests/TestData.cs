using QuickActionMenu.Core.Actions;

namespace QuickActionMenu.Core.Tests;

/// <summary>
/// Concise builders for Core test data.
/// </summary>
internal static class TestData
{
    public static ActionDefinition Action(
        string originalName,
        int manualOrder = 0,
        string? displayName = null,
        bool enabled = true,
        Guid? id = null) =>
        new()
        {
            Id = id ?? Guid.NewGuid(),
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

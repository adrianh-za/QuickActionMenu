namespace QuickActionMenu.Core.Groups;

/// <summary>
/// A user-defined group of actions, presented as a tab in the popup (spec QAM-017, §4.3).
/// </summary>
/// <param name="Id">Stable identifier.</param>
/// <param name="Name">Display name shown on the tab.</param>
/// <param name="Order">Tab order. Group ordering is independent of action ordering.</param>
public sealed record ActionGroup(Guid Id, string Name, int Order);

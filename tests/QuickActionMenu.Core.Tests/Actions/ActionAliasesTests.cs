using QuickActionMenu.Core.Actions;

namespace QuickActionMenu.Core.Tests.Actions;

public sealed class ActionAliasesTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ,  , ")]
    public void Parse_Blank_ReturnsEmpty(string? text)
    {
        Assert.Empty(ActionAliases.Parse(text));
    }

    [Fact]
    public void Parse_CommaSeparated_TrimsAndDropsRepeats()
    {
        var aliases = ActionAliases.Parse(" CMD, command ,, cmd,Prompt ");

        Assert.Equal(["CMD", "command", "Prompt"], aliases);
    }

    [Fact]
    public void Format_Aliases_JoinsWithCommaAndSpace()
    {
        Assert.Equal("CMD, command", ActionAliases.Format(["CMD", "command"]));
    }

    [Fact]
    public void Format_DefaultOrEmpty_ReturnsEmptyText()
    {
        Assert.Equal(string.Empty, ActionAliases.Format(default));
        Assert.Equal(string.Empty, ActionAliases.Format([]));
    }

    [Fact]
    public void Format_ThenParse_RoundTrips()
    {
        string[] aliases = ["cmd", "command line"];

        Assert.Equal(aliases, ActionAliases.Parse(ActionAliases.Format([.. aliases])));
    }
}

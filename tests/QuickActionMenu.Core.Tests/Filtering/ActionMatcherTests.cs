using QuickActionMenu.Core.Filtering;
using static QuickActionMenu.Core.Tests.TestData;

namespace QuickActionMenu.Core.Tests.Filtering;

public sealed class ActionMatcherTests
{
    [Theory]
    [InlineData("Terminal", "terminal", MatchKind.Exact)]
    [InlineData("Terminal", "  TERM ", MatchKind.Prefix)]
    [InlineData("Windows Terminal", "term", MatchKind.Substring)]
    [InlineData("JetBrains Rider", "jbr", MatchKind.Fuzzy)]
    [InlineData("Rider", "rdr", MatchKind.Fuzzy)]
    public void Match_Name_ReturnsExpectedKind(string name, string query, MatchKind expected)
    {
        var result = ActionMatcher.Match(name, query);

        Assert.NotNull(result);
        Assert.Equal(expected, result.Value.Kind);
    }

    [Theory]
    [InlineData("Terminal", "xyz")]
    [InlineData("Terminal", "lt")]
    [InlineData("Docker", "ok")]
    [InlineData("Terminal", "")]
    [InlineData("Terminal", "   ")]
    public void Match_Unrelated_ReturnsNull(string name, string query)
    {
        Assert.Null(ActionMatcher.Match(name, query));
    }

    [Fact]
    public void Match_FuzzyDisabled_RejectsSubsequence()
    {
        Assert.Null(ActionMatcher.Match("JetBrains Rider", "jbr", fuzzyEnabled: false));
    }

    [Fact]
    public void Match_BoundaryFuzzy_ScoresHigherThanScattered()
    {
        var boundary = ActionMatcher.Match("Visual Studio Code", "vsc");
        var scattered = ActionMatcher.Match("Visualscope", "vsc");

        Assert.NotNull(boundary);
        Assert.NotNull(scattered);
        Assert.True(boundary.Value < scattered.Value, "Boundary match should rank before scattered match.");
    }

    [Fact]
    public void Match_Kinds_RankExactPrefixSubstringFuzzy()
    {
        var exact = new MatchResult(MatchKind.Exact, 0);
        var prefix = new MatchResult(MatchKind.Prefix, 0);
        var substring = new MatchResult(MatchKind.Substring, 0);
        var fuzzy = new MatchResult(MatchKind.Fuzzy, 100);

        Assert.True(exact < prefix);
        Assert.True(prefix < substring);
        Assert.True(substring < fuzzy);
    }

    [Fact]
    public void Match_Action_MatchesOriginalName()
    {
        var action = Action("JetBrains Rider", displayName: "01 - IDE");

        var result = ActionMatcher.Match(action, "jetbrains");

        Assert.Equal(MatchKind.Prefix, result?.Kind);
    }

    [Fact]
    public void Match_Action_ReturnsBetterOfOriginalAndDisplayName()
    {
        var action = Action("Windows Terminal", displayName: "Term");

        var result = ActionMatcher.Match(action, "term");

        Assert.Equal(MatchKind.Exact, result?.Kind);
    }

    [Fact]
    public void Match_Action_MatchesAlias()
    {
        var action = Action("Windows Terminal") with { Aliases = ["CMD", "command"] };

        Assert.Equal(MatchKind.Exact, ActionMatcher.Match(action, "cmd")?.Kind);
        Assert.Equal(MatchKind.Prefix, ActionMatcher.Match(action, "comm")?.Kind);
    }

    [Fact]
    public void Match_Action_ReturnsBestOfNamesAndAliases()
    {
        var action = Action("Windows Terminal") with { Aliases = ["Term"] };

        var result = ActionMatcher.Match(action, "term");

        Assert.Equal(MatchKind.Exact, result?.Kind);
    }

    [Fact]
    public void Match_Action_DefaultAliases_MatchesNames()
    {
        var action = Action("Terminal") with { Aliases = default };

        Assert.Equal(MatchKind.Exact, ActionMatcher.Match(action, "terminal")?.Kind);
        Assert.Null(ActionMatcher.Match(action, "xyz"));
    }
}

namespace QuickActionMenu.App.Tests;

public sealed class AppInfoTests
{
    [Theory]
    [InlineData("0.1.0+1e4ddd1abc", "0.1.0")]
    [InlineData("0.2.0-beta.1+abc", "0.2.0-beta.1")]
    [InlineData("0.1.0", "0.1.0")]
    public void FormatVersion_InformationalVersion_DropsSourceRevision(string informational, string expected)
    {
        Assert.Equal(expected, AppInfo.FormatVersion(informational, new Version(9, 9, 9, 9)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void FormatVersion_NoInformationalVersion_UsesThreePartAssemblyVersion(string? informational)
    {
        Assert.Equal("0.1.0", AppInfo.FormatVersion(informational, new Version(0, 1, 0, 0)));
    }

    [Fact]
    public void Version_ThisBuild_IsProjectVersion()
    {
        Assert.StartsWith(typeof(AppInfo).Assembly.GetName().Version!.ToString(3), AppInfo.Version, StringComparison.Ordinal);
    }

    [Fact]
    public void ReleasesUrl_PointsAtGitHubReleases()
    {
        Assert.Equal("https://github.com/adrianh-za/QuickActionMenu/releases", AppInfo.ReleasesUrl);
    }
}

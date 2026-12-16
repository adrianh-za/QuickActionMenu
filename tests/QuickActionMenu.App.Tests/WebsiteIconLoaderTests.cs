using QuickActionMenu.App.Views;

namespace QuickActionMenu.App.Tests;

public sealed class WebsiteIconLoaderTests
{
    [Fact]
    public void FindDeclaredIcons_RelativeAndAbsoluteIcons_UsesPageAddressAndDecodesEntities()
    {
        var page = new Uri("https://example.com/docs/page");
        const string html = """
            <LINK HREF='images/favicon.svg?v=1&amp;size=32' REL="shortcut ICON">
            <link rel=apple-touch-icon href=//cdn.example.com/app.png>
            """;

        Assert.Equal(
            [new Uri("https://example.com/docs/images/favicon.svg?v=1&size=32"), new Uri("https://cdn.example.com/app.png")],
            WebsiteIconLoader.FindDeclaredIcons(page, html));
    }

    [Fact]
    public void FindDeclaredIcons_StylesheetOrUnsupportedIconUrl_SkipsLink()
    {
        const string html = """
            <link rel=stylesheet href=site.css>
            <link rel=icon href="file:///C:/icon.png">
            <link rel=icon href="">
            """;

        Assert.Empty(WebsiteIconLoader.FindDeclaredIcons(new Uri("https://example.com"), html));
    }
}

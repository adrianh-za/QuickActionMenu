using System.Text;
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
            WebsiteIconLoader.FindDeclaredIcons(page, Encoding.UTF8.GetBytes(html)));
    }

    [Fact]
    public void FindDeclaredIcons_DocumentBaseAfterIcon_UsesFirstBaseWithHref()
    {
        var page = new Uri("https://example.com/tools/docs/item");
        const string html = """
            <base target="_blank">
            <link rel="icon" href="assets/favicon.png">
            <BASE HREF="../">
            <base href="https://example.net/">
            """;

        Assert.Equal(
            [new Uri("https://example.com/tools/assets/favicon.png")],
            WebsiteIconLoader.FindDeclaredIcons(page, Encoding.UTF8.GetBytes(html)));
    }

    [Fact]
    public void FindDeclaredIcons_UnsupportedDocumentBase_UsesPageAddress()
    {
        var page = new Uri("https://example.com/docs/page");
        const string html = """
            <base href="file:///C:/">
            <link rel="icon" href="favicon.png">
            """;

        Assert.Equal(
            [new Uri("https://example.com/docs/favicon.png")],
            WebsiteIconLoader.FindDeclaredIcons(page, Encoding.UTF8.GetBytes(html)));
    }

    [Fact]
    public void FindDeclaredIcons_TagsInCommentsScriptsAndTemplates_IgnoresInactiveTags()
    {
        var page = new Uri("https://example.com/docs/page");
        const string html = """
            <!-- <base href="https://old.example/"><link rel="icon" href="old.png"> -->
            <script>const icon = '<link rel="icon" href="script.png">';</script>
            <template><base href="/template/"><link rel="icon" href="template.png"></template>
            <base href="/assets/">
            <link rel="icon" href="favicon.png">
            """;

        Assert.Equal(
            [new Uri("https://example.com/assets/favicon.png")],
            WebsiteIconLoader.FindDeclaredIcons(page, Encoding.UTF8.GetBytes(html)));
    }

    [Theory]
    [InlineData("\"Windows-1252\"", "")]
    [InlineData(null, """<meta charset="windows-1252">""")]
    public void FindDeclaredIcons_NonUtf8Charset_PreservesCharactersInIconUrl(string? charset, string metadata)
    {
        var page = new Uri("https://example.com/docs/page");
        var html = Encoding.Latin1.GetBytes(metadata + """<link rel="icon" href="café.png">""");

        Assert.Equal(
            [new Uri("https://example.com/docs/café.png")],
            WebsiteIconLoader.FindDeclaredIcons(page, html, charset));
    }

    [Fact]
    public void FindDeclaredIcons_AppleTouchIconTokens_RecognizesBothVariants()
    {
        var page = new Uri("https://example.com/docs/page");
        const string html = """
            <link rel="alternate APPLE-TOUCH-ICON" href="/touch.png">
            <link rel=" apple-touch-icon-precomposed " href="/precomposed.png">
            """;

        Assert.Equal(
            [new Uri("https://example.com/touch.png"), new Uri("https://example.com/precomposed.png")],
            WebsiteIconLoader.FindDeclaredIcons(page, Encoding.UTF8.GetBytes(html)));
    }

    [Fact]
    public void FindDeclaredIcons_StylesheetOrUnsupportedIconUrl_SkipsLink()
    {
        const string html = """
            <link rel=stylesheet href=site.css>
            <link rel=icon href="file:///C:/icon.png">
            <link rel=icon href="">
            """;

        Assert.Empty(WebsiteIconLoader.FindDeclaredIcons(new Uri("https://example.com"), Encoding.UTF8.GetBytes(html)));
    }
}

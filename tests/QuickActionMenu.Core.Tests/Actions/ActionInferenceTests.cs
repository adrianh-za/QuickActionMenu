using QuickActionMenu.Core.Actions;

namespace QuickActionMenu.Core.Tests.Actions;

public sealed class ActionInferenceTests
{
    [Theory]
    [InlineData(@"C:\Apps\Tool.exe", ActionType.Application, "Tool")]
    [InlineData(@"C:\Users\me\Desktop\Icedrive.lnk", ActionType.Shortcut, "Icedrive")]
    [InlineData(@"C:\Docs\report.final.PDF", ActionType.File, "report.final.PDF")]
    [InlineData(@"C:\Docs\README", ActionType.File, "README")]
    public void FromPath_File_InfersTypeAndName(string path, ActionType type, string name) =>
        Assert.Equal(new ActionDraft(type, path, name), ActionInference.FromPath(path, isFolder: false));

    [Fact]
    public void FromPath_Folder_UsesFolderName() =>
        Assert.Equal(new ActionDraft(ActionType.Folder, @"D:\Projects\", "Projects"), ActionInference.FromPath(@"D:\Projects\", isFolder: true));

    [Fact]
    public void FromPath_DriveRoot_UsesTarget() =>
        Assert.Equal(@"D:\", ActionInference.FromPath(@"D:\", isFolder: true).OriginalName);

    [Fact]
    public void FromUri_Website_UsesHost() =>
        Assert.Equal(new ActionDraft(ActionType.Website, "https://example.com/a?b", "example.com"),
            ActionInference.FromUri(" https://example.com/a?b "));

    [Fact]
    public void FromUri_OtherScheme_IsUri() =>
        Assert.Equal(ActionType.Uri, ActionInference.FromUri("ms-settings:display")?.Type);

    [Theory]
    [InlineData("not a uri")]
    [InlineData("file:///C:/x.txt")]
    [InlineData("relative/path")]
    public void FromUri_NotAWebOrProtocolUri_ReturnsNull(string text) => Assert.Null(ActionInference.FromUri(text));

    [Theory]
    [InlineData("\"C:\\Program Files\\Rider\\rider64.exe\"", @"C:\Program Files\Rider\rider64.exe")]
    [InlineData("  \"C:\\Apps\\Tool.exe\"  ", @"C:\Apps\Tool.exe")]
    [InlineData("\" C:\\Apps\\Tool.exe \"", @"C:\Apps\Tool.exe")]
    [InlineData(" C:\\Apps\\Tool.exe ", @"C:\Apps\Tool.exe")]
    [InlineData("https://example.com", "https://example.com")]
    public void NormalizeTarget_QuotedOrPadded_ReturnsBarePath(string text, string expected) =>
        Assert.Equal(expected, ActionInference.NormalizeTarget(text));

    [Theory]
    [InlineData("\"")]
    [InlineData("\"C:\\Apps\\Tool.exe")]
    [InlineData("C:\\Apps\\Tool.exe\"")]
    [InlineData("\"C:\\a b\" \"c\"")]
    public void NormalizeTarget_UnbalancedOrInnerQuotes_KeepsText(string text) =>
        Assert.Equal(text, ActionInference.NormalizeTarget(text));
}

using QuickActionMenu.Core.Actions;

namespace QuickActionMenu.Windows.Tests;

public sealed class ActionLauncherTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("qam-launch-");

    [Fact]
    public void CreateStartInfo_ApplicationWithRelativePaths_PreservesStructuredArguments()
    {
        var executable = Path.Combine(_directory.FullName, "Example App.exe");
        File.WriteAllText(executable, string.Empty);
        var action = MakeAction(ActionType.Application, "Example App.exe") with
        {
            Arguments = ["two words", "literal\"quote", "&"],
            WorkingDirectory = ".",
        };

        var startInfo = ActionLauncher.CreateStartInfo(action, _directory.FullName);

        Assert.False(startInfo.UseShellExecute);
        Assert.Equal(executable, startInfo.FileName);
        Assert.Equal(_directory.FullName, startInfo.WorkingDirectory);
        Assert.Equal(action.Arguments, startInfo.ArgumentList);
    }

    [Theory]
    [InlineData(ActionType.Website, "https://example.com/a%20b?q=x&y=z")]
    [InlineData(ActionType.Uri, "mailto:example@example.com")]
    public void CreateStartInfo_AssociatedUri_PassesOriginalTargetToShell(ActionType type, string target)
    {
        var info = ActionLauncher.CreateStartInfo(MakeAction(type, target), _directory.FullName);

        Assert.True(info.UseShellExecute);
        Assert.Equal(target, info.FileName);
    }

    [Fact]
    public void CreateStartInfo_WindowsShortcut_PassesLinkToShell()
    {
        var path = Path.Combine(_directory.FullName, "Example.lnk");
        File.WriteAllText(path, string.Empty);

        var info = ActionLauncher.CreateStartInfo(MakeAction(ActionType.Shortcut, "Example.lnk"), _directory.FullName);

        Assert.True(info.UseShellExecute);
        Assert.Equal(path, info.FileName);
    }

    [Theory]
    [InlineData(ActionType.Application, "missing.exe")]
    [InlineData(ActionType.Shortcut, "missing.lnk")]
    [InlineData(ActionType.File, "missing.txt")]
    [InlineData(ActionType.Folder, "missing")]
    public void IsTargetMissing_DeletedLocalTarget_ReturnsTrue(ActionType type, string target)
    {
        Assert.True(ActionLauncher.IsTargetMissing(MakeAction(type, target), _directory.FullName));
    }

    [Theory]
    [InlineData(ActionType.Application, "present.exe")]
    [InlineData(ActionType.Shortcut, "present.lnk")]
    [InlineData(ActionType.File, "present.exe")]
    [InlineData(ActionType.Folder, ".")]
    [InlineData(ActionType.Website, "https://example.com")]
    [InlineData(ActionType.Uri, "mailto:example@example.com")]
    public void IsTargetMissing_AvailableOrNonFileTarget_ReturnsFalse(ActionType type, string target)
    {
        File.WriteAllText(Path.Combine(_directory.FullName, "present.exe"), string.Empty);
        File.WriteAllText(Path.Combine(_directory.FullName, "present.lnk"), string.Empty);

        Assert.False(ActionLauncher.IsTargetMissing(MakeAction(type, target), _directory.FullName));
    }

    [Theory]
    [InlineData(ActionType.Website, "file:///C:/example")]
    [InlineData(ActionType.Uri, "C:\\example")]
    [InlineData(ActionType.Application, "missing.exe")]
    [InlineData(ActionType.File, "missing.txt")]
    [InlineData(ActionType.Folder, "missing")]
    [InlineData(ActionType.BatchScript, "example.cmd")]
    [InlineData(ActionType.PackagedApplication, " ")]
    [InlineData(ActionType.PackagedApplication, "invalid\nid")]
    public void Launch_InvalidOrUnsupportedTarget_ReturnsErrorWithoutStartingProcess(ActionType type, string target)
    {
        Assert.NotNull(ActionLauncher.Launch(MakeAction(type, target), _directory.FullName));
    }

    [Fact]
    public void Launch_WindowsAppWithArguments_ReturnsErrorWithoutStartingProcess()
    {
        var action = MakeAction(ActionType.PackagedApplication, "Example.App_123!App") with { Arguments = ["argument"] };

        Assert.NotNull(ActionLauncher.Launch(action, _directory.FullName));
    }

    public void Dispose() => _directory.Delete(recursive: true);

    private static ActionDefinition MakeAction(ActionType type, string target) => new()
    {
        Id = Guid.NewGuid(),
        Type = type,
        Target = target,
        OriginalName = "Example",
    };
}

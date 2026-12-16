using Microsoft.Win32;

namespace QuickActionMenu.Windows.Tests;

/// <summary>Uses a throwaway key under HKCU\Software, never the real Run key.</summary>
public sealed class StartupRegistrationTests : IDisposable
{
    private readonly string _keyPath = $"Software\\QuickActionMenu.Tests.{Guid.NewGuid():N}";

    private StartupRegistration Registration => new(_keyPath, "QuickActionMenu");

    [Fact]
    public void IsEnabled_NoKey_IsFalse()
    {
        Assert.False(Registration.IsEnabled());
    }

    [Fact]
    public void Apply_Enabled_WritesQuotedPathWithBackgroundArgument()
    {
        Registration.Apply(enabled: true, @"C:\Program Files\QAM\QuickActionMenu.exe");

        Assert.True(Registration.IsEnabled());
        using var key = Registry.CurrentUser.OpenSubKey(_keyPath);
        Assert.Equal("\"C:\\Program Files\\QAM\\QuickActionMenu.exe\" --background", key?.GetValue("QuickActionMenu"));
    }

    [Fact]
    public void Apply_EnabledAfterMove_UpdatesStalePath()
    {
        Registration.Apply(enabled: true, @"C:\Old\QuickActionMenu.exe");
        Registration.Apply(enabled: true, @"D:\New\QuickActionMenu.exe");

        using var key = Registry.CurrentUser.OpenSubKey(_keyPath);
        Assert.Equal(StartupRegistration.CommandFor(@"D:\New\QuickActionMenu.exe"), key?.GetValue("QuickActionMenu"));
    }

    [Fact]
    public void Apply_PreservingOtherExecutableWithNoEntry_RegistersOnFirstLaunch()
    {
        Registration.Apply(enabled: true, @"C:\Debug\QuickActionMenu.exe", preserveOtherExecutable: true);

        Assert.True(Registration.IsEnabled());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Apply_PreservingOtherExecutable_KeepsExistingCommand(bool enabled)
    {
        const string installed = @"C:\Installed\QuickActionMenu.exe";
        Registration.Apply(enabled: true, installed);

        Registration.Apply(enabled, @"C:\Debug\QuickActionMenu.exe", preserveOtherExecutable: true);

        using var key = Registry.CurrentUser.OpenSubKey(_keyPath);
        Assert.Equal(StartupRegistration.CommandFor(installed), key?.GetValue("QuickActionMenu"));
    }

    [Fact]
    public void Apply_Disabled_RemovesOnlyOwnValue()
    {
        using (var key = Registry.CurrentUser.CreateSubKey(_keyPath))
        {
            key.SetValue("OtherApp", "other.exe");
        }

        Registration.Apply(enabled: true, @"C:\QAM\QuickActionMenu.exe");
        Registration.Apply(enabled: false, @"C:\QAM\QuickActionMenu.exe");
        Registration.Apply(enabled: false, @"C:\QAM\QuickActionMenu.exe");

        Assert.False(Registration.IsEnabled());
        using var reopened = Registry.CurrentUser.OpenSubKey(_keyPath);
        Assert.Equal("other.exe", reopened?.GetValue("OtherApp"));
    }

    [Theory]
    [InlineData(new[] { "--background" }, true)]
    [InlineData(new[] { "QuickActionMenu.exe", "--BACKGROUND" }, true)]
    [InlineData(new[] { "/background" }, true)]
    [InlineData(new[] { "QuickActionMenu.exe" }, false)]
    [InlineData(new string[0], false)]
    public void IsBackgroundStart_Arguments_Detected(string[] arguments, bool expected)
    {
        Assert.Equal(expected, StartupRegistration.IsBackgroundStart(arguments));
    }

    public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(_keyPath, throwOnMissingSubKey: false);
}

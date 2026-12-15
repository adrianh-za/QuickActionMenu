using System.Reflection;

namespace QuickActionMenu.App;

/// <summary>Product details shown in About.</summary>
internal static class AppInfo
{
    public const string ProductName = "Quick Action Menu";
    public const string RepositoryUrl = "https://github.com/adrianh-za/QuickActionMenu";
    public const string ReleasesUrl = RepositoryUrl + "/releases";
    public const string IssuesUrl = RepositoryUrl + "/issues";

    /// <summary>The version of this build, for example <c>0.1.0</c> or <c>0.2.0-beta.1</c>.</summary>
    public static string Version { get; } = FormatVersion(
        typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
        typeof(AppInfo).Assembly.GetName().Version);

    /// <summary>The copyright notice from the assembly.</summary>
    public static string Copyright { get; } =
        typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright ?? string.Empty;

    /// <summary>
    /// The informational version without the source revision that the SDK appends after <c>+</c>; the assembly version
    /// when there is none.
    /// </summary>
    internal static string FormatVersion(string? informationalVersion, Version? assemblyVersion)
    {
        if (!string.IsNullOrWhiteSpace(informationalVersion))
        {
            var plus = informationalVersion.IndexOf('+', StringComparison.Ordinal);
            return plus >= 0 ? informationalVersion[..plus] : informationalVersion;
        }

        return assemblyVersion?.ToString(3) ?? "0.0.0";
    }
}

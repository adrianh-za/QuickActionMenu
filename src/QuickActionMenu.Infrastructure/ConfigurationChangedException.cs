namespace QuickActionMenu.Infrastructure;

/// <summary>
/// A configuration document changed on disk since it was loaded, for example by a hand edit or a synchronised folder, so a
/// save was refused rather than overwriting that change. Load the configuration again, then repeat the change.
/// </summary>
public sealed class ConfigurationChangedException : IOException
{
    public ConfigurationChangedException()
        : this("A configuration document changed on disk since it was loaded.")
    {
    }

    public ConfigurationChangedException(string message)
        : base(message)
    {
    }

    public ConfigurationChangedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Creates the exception for a named document, such as <c>actions.json</c>.</summary>
    public static ConfigurationChangedException ForDocument(string document) =>
        new($"{document} changed on disk since it was loaded.");
}

namespace QuickActionMenu.Core.Actions;

/// <summary>
/// Kinds of action an <see cref="ActionDefinition"/> can perform (spec QAM-005).
/// </summary>
public enum ActionType
{
    /// <summary>Launch an executable with optional arguments and working directory.</summary>
    Application,

    /// <summary>Open a <c>.lnk</c> through the Windows Shell, retaining shortcut semantics.</summary>
    Shortcut,

    /// <summary>Activate an installed Store/MSIX app by AUMID.</summary>
    PackagedApplication,

    /// <summary>Open a file with its associated application.</summary>
    File,

    /// <summary>Open a local or UNC folder in Explorer.</summary>
    Folder,

    /// <summary>Open an HTTP/HTTPS URL in the default browser.</summary>
    Website,

    /// <summary>Open a registered URI protocol.</summary>
    Uri,

    /// <summary>Execute a PowerShell script via an explicitly selected host.</summary>
    PowerShellScript,

    /// <summary>Execute a <c>.bat</c>/<c>.cmd</c> script via cmd.exe.</summary>
    BatchScript,

    /// <summary>Run an explicitly configured executable/command with arguments.</summary>
    Command,
}

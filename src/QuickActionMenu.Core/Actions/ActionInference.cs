namespace QuickActionMenu.Core.Actions;

/// <summary>A proposed new shortcut, inferred from a browsed or dropped item (spec QAM-008) and corrected in the editor.</summary>
public sealed record ActionDraft(ActionType Type, string Target, string OriginalName);

/// <summary>Infers action type and original name from a target.</summary>
public static class ActionInference
{
    /// <summary>Infers a draft from a file-system path.</summary>
    /// <param name="path">The dropped path.</param>
    /// <param name="isFolder">Whether the path is a folder.</param>
    public static ActionDraft FromPath(string path, bool isFolder)
    {
        ArgumentNullException.ThrowIfNull(path);
        var type = isFolder ? ActionType.Folder : TypeFromExtension(path);
        return new ActionDraft(type, path, InferName(type, path));
    }

    /// <summary>Infers a draft from dropped text; returns <see langword="null"/> unless it is an absolute non-file URI.</summary>
    public static ActionDraft? FromUri(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        text = text.Trim();
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.IsFile || uri.IsUnc)
        {
            return null;
        }

        var type = uri.Scheme is "http" or "https" ? ActionType.Website : ActionType.Uri;
        return new ActionDraft(type, text, InferName(type, text));
    }

    /// <summary>
    /// Cleans a pasted path or address: trims white space and removes one pair of surrounding double quotes, as added by
    /// Explorer's "Copy as path" or a command line. A target is a single path, never a command line, so the quotes are
    /// not part of it; arguments have their own field. Text with further quotes inside, such as a pasted command line, is
    /// only trimmed.
    /// </summary>
    public static string NormalizeTarget(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var trimmed = text.Trim();
        return trimmed.Length >= 2 && trimmed[0] == '"' && trimmed.IndexOf('"', 1) == trimmed.Length - 1
            ? trimmed[1..^1].Trim()
            : trimmed;
    }

    /// <summary>The file-based type implied by an extension: .exe application, .lnk shortcut, otherwise file.</summary>
    public static ActionType TypeFromExtension(string path) => Extension(path).ToUpperInvariant() switch
    {
        ".EXE" => ActionType.Application,
        ".LNK" => ActionType.Shortcut,
        _ => ActionType.File,
    };

    /// <summary>
    /// The original name for a new action: the host for websites, the file name without extension for applications
    /// and shortcuts, the file or folder name otherwise, and the target itself when no name can be derived.
    /// </summary>
    public static string InferName(ActionType type, string target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (type == ActionType.Website && Uri.TryCreate(target, UriKind.Absolute, out var website))
        {
            return website.Host;
        }

        if (type == ActionType.Uri)
        {
            return target;
        }

        var trimmed = target.TrimEnd('\\', '/');
        var name = trimmed[(trimmed.LastIndexOfAny(Separators) + 1)..];
        if (type is ActionType.Application or ActionType.Shortcut && name.LastIndexOf('.') is > 0 and var dot)
        {
            name = name[..dot];
        }

        return string.IsNullOrWhiteSpace(name) || name.EndsWith(':') ? target : name;
    }

    private static readonly char[] Separators = ['\\', '/'];

    private static string Extension(string path)
    {
        var name = path[(path.LastIndexOfAny(Separators) + 1)..];
        var dot = name.LastIndexOf('.');
        return dot > 0 ? name[dot..] : string.Empty;
    }
}

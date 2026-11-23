namespace TreeUsage.Core.Deletion;

/// <summary>Paths that must never be moved to the trash.</summary>
/// <param name="Exact">These paths themselves are protected (their contents are not), e.g. "/home".</param>
/// <param name="Trees">These paths and everything below them are protected, e.g. "/usr".</param>
/// <param name="IgnoreCase">Path comparison mode (Windows: true).</param>
public sealed record ProtectedPaths(IReadOnlyCollection<string> Exact, IReadOnlyCollection<string> Trees, bool IgnoreCase)
{
    public static ProtectedPaths None { get; } = new([], [], false);
}

/// <summary>Checks whether a path may be moved to the trash.</summary>
public static class DeletionGuard
{
    /// <summary>Returns null if <paramref name="path"/> may be deleted, otherwise the reason.</summary>
    /// <param name="scanRoot">Root of the current scan; it cannot be deleted from within itself.</param>
    public static string? Check(string path, string? scanRoot, ProtectedPaths protectedPaths)
    {
        if (string.IsNullOrWhiteSpace(path) || !IsAbsolute(path))
        {
            return "Only absolute paths can be deleted.";
        }

        var normalized = Normalize(path);
        var comparison = protectedPaths.IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        if (IsRoot(normalized))
        {
            return "Drive and file system roots cannot be deleted.";
        }

        if (scanRoot is not null && string.Equals(normalized, Normalize(scanRoot), comparison))
        {
            return "The scanned folder itself cannot be deleted; delete its contents or scan its parent.";
        }

        if (protectedPaths.Exact.Any(p => string.Equals(normalized, Normalize(p), comparison)))
        {
            return "This is a protected system or user folder.";
        }

        foreach (var tree in protectedPaths.Trees)
        {
            var root = Normalize(tree);
            if (string.Equals(normalized, root, comparison) || IsBelow(normalized, root, comparison))
            {
                return $"Items in {root} are protected system files.";
            }
        }

        return null;
    }

    /// <summary>Unix ("/x"), drive ("C:\x") or UNC ("\\server\share") path, independent of the current OS.</summary>
    private static bool IsAbsolute(string path) =>
        path.StartsWith('/')
        || path.StartsWith(@"\\", StringComparison.Ordinal)
        || (path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] is '\\' or '/');

    private static bool IsBelow(string path, string root, StringComparison comparison) =>
        path.Length > root.Length
        && path.StartsWith(root, comparison)
        && (path[root.Length] is '/' or '\\' || root.EndsWith('/') || root.EndsWith('\\'));

    private static bool IsRoot(string normalized) =>
        normalized is "/" || (normalized.Length <= 3 && normalized.Length >= 2 && normalized[1] == ':')
        || (normalized.StartsWith(@"\\", StringComparison.Ordinal) && normalized.TrimEnd('\\').Count(c => c == '\\') <= 3);

    private static string Normalize(string path)
    {
        var trimmed = path.TrimEnd('/', '\\');
        if (trimmed.Length == 0)
        {
            return path.Length > 0 ? path[..1] : path;
        }

        // Keep "C:\" instead of "C:".
        return trimmed.Length == 2 && trimmed[1] == ':' ? trimmed + path[2] : trimmed;
    }
}

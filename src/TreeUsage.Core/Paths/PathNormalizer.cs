namespace TreeUsage.Core.Paths;

/// <summary>
/// Pure string normalization of Unix and Windows paths, independent of the current OS (testable on Linux).
/// No file system access: 8.3 short names and links are not resolved.
/// </summary>
public static class PathNormalizer
{
    private const string ExtendedPrefix = @"\\?\";
    private const string ExtendedUncPrefix = @"\\?\UNC\";
    private const string DevicePrefix = @"\\.\";

    /// <summary>True for drive ("C:", "C:\x"), UNC ("\\server\share") and extended ("\\?\C:\x") paths.</summary>
    /// <remarks>"//x" is not treated as UNC: on Linux it is the same as "/x".</remarks>
    public static bool IsWindowsStyle(string path) =>
        (path.Length >= 2 && char.IsAsciiLetter(path[0]) && path[1] == ':')
        || path.StartsWith(@"\\", StringComparison.Ordinal);

    /// <summary>
    /// Cleans up a path typed or pasted by the user: surrounding whitespace and quotes are removed
    /// (Explorer's "Copy as path" adds quotes). On Windows "/" becomes "\" and a bare drive "C:" becomes
    /// "C:\" (otherwise "C:" means the current directory of drive C).
    /// </summary>
    public static string NormalizeUserInput(string input, bool windows)
    {
        var path = input.Trim();
        if (path.Length >= 2 && path[0] == '"' && path[^1] == '"')
        {
            path = path[1..^1].Trim();
        }

        if (!windows)
        {
            return path;
        }

        path = path.Replace('/', '\\');
        return path.Length == 2 && char.IsAsciiLetter(path[0]) && path[1] == ':' ? path + "\\" : path;
    }

    /// <summary>
    /// Canonical form for comparing absolute paths: no trailing separator (except roots), "." and ".."
    /// resolved, duplicate separators removed. Windows-style paths additionally use "\" only, lose the
    /// "\\?\" prefix and the trailing dots and spaces of each segment (Windows ignores them, so
    /// "C:\Windows." is "C:\Windows"). Relative paths are returned trimmed but otherwise unchanged.
    /// </summary>
    public static string NormalizeForComparison(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return path;
        }

        return IsWindowsStyle(path) ? NormalizeWindows(path) : path.StartsWith('/') ? NormalizeUnix(path) : path.Trim();
    }

    private static string NormalizeUnix(string path)
    {
        var segments = Resolve(path.Split('/'), trimDotsAndSpaces: false);
        return "/" + string.Join('/', segments);
    }

    private static string NormalizeWindows(string path)
    {
        var p = path.Replace('/', '\\');
        if (p.StartsWith(ExtendedUncPrefix, StringComparison.OrdinalIgnoreCase))
        {
            p = @"\\" + p[ExtendedUncPrefix.Length..];
        }
        else if (p.StartsWith(ExtendedPrefix, StringComparison.Ordinal) || p.StartsWith(DevicePrefix, StringComparison.Ordinal))
        {
            p = p[ExtendedPrefix.Length..];
        }

        string root;
        string rest;
        if (p.StartsWith(@"\\", StringComparison.Ordinal))
        {
            // \\server\share is the root of a UNC path.
            var parts = p[2..].Split('\\', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                return @"\\" + string.Join('\\', parts);
            }

            root = $@"\\{parts[0]}\{parts[1]}";
            rest = string.Join('\\', parts.Skip(2));
            var segments = Resolve(rest.Split('\\'), trimDotsAndSpaces: true);
            return segments.Count == 0 ? root : root + "\\" + string.Join('\\', segments);
        }

        if (p.Length >= 2 && char.IsAsciiLetter(p[0]) && p[1] == ':')
        {
            root = char.ToUpperInvariant(p[0]) + @":\";
            rest = p[2..];
        }
        else
        {
            return p;
        }

        var resolved = Resolve(rest.Split('\\'), trimDotsAndSpaces: true);
        return root + string.Join('\\', resolved);
    }

    private static List<string> Resolve(string[] rawSegments, bool trimDotsAndSpaces)
    {
        var segments = new List<string>(rawSegments.Length);
        foreach (var raw in rawSegments)
        {
            var segment = raw;
            if (segment.Length == 0 || segment == ".")
            {
                continue;
            }

            if (segment == "..")
            {
                if (segments.Count > 0)
                {
                    segments.RemoveAt(segments.Count - 1);
                }

                continue;
            }

            if (trimDotsAndSpaces)
            {
                segment = segment.TrimEnd('.', ' ');
                if (segment.Length == 0)
                {
                    continue;
                }
            }

            segments.Add(segment);
        }

        return segments;
    }
}

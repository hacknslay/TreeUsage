namespace TreeUsage.Platform.Windows;

/// <summary>
/// Limits of the Windows shell recycle bin API (SHFileOperationW), kept apart from the P/Invoke code so
/// they can be tested on every OS. The shell neither understands the "\\?\" prefix nor paths of
/// MAX_PATH (260) characters or more, even when long paths are enabled.
/// </summary>
public static class ShellPathLimits
{
    /// <summary>Longest path the shell accepts (MAX_PATH minus the terminating null).</summary>
    public const int MaxPathLength = 259;

    /// <summary>Removes the "\\?\" or "\\?\UNC\" prefix that the shell does not accept.</summary>
    public static string ToShellPath(string fullPath)
    {
        if (fullPath.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
        {
            return @"\\" + fullPath[8..];
        }

        return fullPath.StartsWith(@"\\?\", StringComparison.Ordinal) ? fullPath[4..] : fullPath;
    }

    /// <summary>Null if the shell can move <paramref name="shellPath"/> to the recycle bin, otherwise the reason.</summary>
    public static string? Check(string shellPath) =>
        shellPath.Length > MaxPathLength
            ? $"The path is too long for the Windows recycle bin ({shellPath.Length} characters, at most {MaxPathLength}). " +
              "Move a parent folder to the recycle bin instead."
            : null;
}

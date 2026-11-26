using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using TreeUsage.Core.Deletion;

namespace TreeUsage.Platform.Windows;

/// <summary>Moves items to the Windows recycle bin via SHFileOperationW with FOF_ALLOWUNDO (restorable).</summary>
[SupportedOSPlatform("windows")]
public sealed partial class WindowsRecycleBin : ITrashService
{
    private const uint FoDelete = 0x0003;
    private const ushort FofSilent = 0x0004;
    private const ushort FofNoConfirmation = 0x0010;
    private const ushort FofAllowUndo = 0x0040;
    private const ushort FofNoErrorUi = 0x0400;
    private const ushort FofWantNukeWarning = 0x4000;

    public TrashResult MoveToTrash(string path)
    {
        var full = ShellPathLimits.ToShellPath(Path.GetFullPath(path));
        if (!File.Exists(full) && !Directory.Exists(full))
        {
            return TrashResult.Fail($"'{full}' does not exist.");
        }

        if (ShellPathLimits.Check(full) is { } tooLong)
        {
            return TrashResult.Fail(tooLong);
        }

        // pFrom must be double null terminated.
        var from = Marshal.StringToHGlobalUni(full + '\0');
        try
        {
            var op = new ShFileOpStruct
            {
                Func = FoDelete,
                From = from,
                // FOF_WANTNUKEWARNING: if the item cannot go to the recycle bin (e.g. too large, network drive),
                // the operation fails instead of deleting permanently because FOF_NOCONFIRMATION suppresses the prompt.
                Flags = FofAllowUndo | FofNoConfirmation | FofSilent | FofNoErrorUi | FofWantNukeWarning,
            };
            var result = SHFileOperationW(ref op);
            if (result != 0)
            {
                return TrashResult.Fail($"The item could not be moved to the recycle bin (error 0x{result:X}).");
            }

            if (op.AnyOperationsAborted != 0)
            {
                return TrashResult.Fail("Moving to the recycle bin was cancelled.");
            }

            return File.Exists(full) || Directory.Exists(full)
                ? TrashResult.Fail("The item could not be moved to the recycle bin.")
                : TrashResult.Ok();
        }
        finally
        {
            Marshal.FreeHGlobal(from);
        }
    }

    [LibraryImport("shell32.dll")]
    private static partial int SHFileOperationW(ref ShFileOpStruct fileOp);

    /// <summary>SHFILEOPSTRUCTW with natural alignment (64-bit layout; 32-bit Windows is not a target).</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct ShFileOpStruct
    {
        public IntPtr Hwnd;
        public uint Func;
        public IntPtr From;
        public IntPtr To;
        public ushort Flags;
        public int AnyOperationsAborted; // BOOL
        public IntPtr NameMappings;
        public IntPtr ProgressTitle;
    }
}

using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using TreeUsage.Core.Deletion;

namespace TreeUsage.Platform.Windows;

/// <summary>
/// Moves items to the Windows recycle bin via IFileOperation. Items that do not fit are refused beforehand
/// (<see cref="RecycleBinCapacity"/>). In addition the shell reports before deleting whether the item will be
/// recycled; if not, the operation is aborted. Success is only reported if the item arrived in the recycle bin.
/// No dialogs are shown: the older SHFileOperation could offer to delete such items permanently.
/// </summary>
/// <param name="limitOf">Recycle bin limit for a path; null reads the Windows settings.</param>
[SupportedOSPlatform("windows")]
public sealed class WindowsRecycleBin(Func<string, RecycleBinLimit?>? limitOf = null) : ITrashService
{
    private readonly Func<string, RecycleBinLimit?> _limitOf = limitOf ?? RecycleBinCapacity.Read;

    public TrashResult MoveToTrash(string path)
    {
        var full = ShellPathLimits.ToShellPath(Path.GetFullPath(path));
        if (!Exists(full))
        {
            return TrashResult.Fail($"'{full}' does not exist.");
        }

        if (ShellPathLimits.Check(full) is { } tooLong)
        {
            return TrashResult.Fail(tooLong);
        }

        try
        {
            if (RecycleBinCapacity.Check(RecycleBinCapacity.Measure(full), _limitOf(full)) is { } refused)
            {
                return TrashResult.Fail(refused);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return TrashResult.Fail($"The size of the item could not be checked: {ex.Message} Nothing was deleted.");
        }

        // The shell needs a single-threaded apartment; callers use thread pool threads.
        TrashResult? result = null;
        var thread = new Thread(() => result = Recycle(full)) { IsBackground = true, Name = "Recycle bin" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return result ?? TrashResult.Fail("The item could not be moved to the recycle bin.");
    }

    private static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    private static TrashResult Recycle(string path)
    {
        try
        {
            var operation = (IFileOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(ShellInterop.FileOperationClass, throwOnError: true)!)!;
            try
            {
                var sink = new RecycleOnlySink();
                operation.SetOperationFlags(ShellInterop.RecycleFlags);
                ShellInterop.SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItem).GUID, out var item);
                operation.DeleteItem(item, sink);
                var result = operation.PerformOperations();

                if (sink.Refused)
                {
                    return TrashResult.Fail(
                        "Windows cannot move this item to the recycle bin (for example because it is too large or on a network drive). Nothing was deleted.");
                }

                var error = result < 0 ? result : sink.DeleteResult;
                if (error < 0)
                {
                    return TrashResult.Fail($"The item could not be moved to the recycle bin (error 0x{error:X8}).");
                }

                operation.GetAnyOperationsAborted(out var aborted);
                if (aborted || Exists(path))
                {
                    return TrashResult.Fail("The item could not be moved to the recycle bin.");
                }

                return sink.RecycledPath is { } recycled && Exists(recycled)
                    ? TrashResult.Ok(recycled)
                    : TrashResult.Fail("Windows removed the item, but it did not arrive in the recycle bin. It was probably deleted permanently.");
            }
            finally
            {
                Marshal.FinalReleaseComObject(operation);
            }
        }
        catch (Exception ex) when (ex is COMException or IOException or UnauthorizedAccessException or InvalidCastException)
        {
            return TrashResult.Fail($"The item could not be moved to the recycle bin: {ex.Message}");
        }
    }

    /// <summary>Aborts the deletion of items that would not end up in the recycle bin.</summary>
    private sealed class RecycleOnlySink : IFileOperationProgressSink
    {
        public bool Refused { get; private set; }

        public int DeleteResult { get; private set; }

        public string? RecycledPath { get; private set; }

        public int PreDeleteItem(uint flags, IShellItem item)
        {
            if ((flags & ShellInterop.TsfDeleteRecycleIfPossible) != 0)
            {
                return ShellInterop.Ok;
            }

            Refused = true;
            return ShellInterop.Abort;
        }

        public int PostDeleteItem(uint flags, IShellItem item, int result, IShellItem? newlyCreated)
        {
            DeleteResult = result;
            if (newlyCreated is not null && newlyCreated.GetDisplayName(ShellInterop.SigdnFileSysPath, out var name) >= 0)
            {
                RecycledPath = Marshal.PtrToStringUni(name);
                Marshal.FreeCoTaskMem(name);
            }

            return ShellInterop.Ok;
        }

        public int StartOperations() => ShellInterop.Ok;

        public int FinishOperations(int result) => ShellInterop.Ok;

        public int PreRenameItem(uint flags, IShellItem item, string? newName) => ShellInterop.Ok;

        public int PostRenameItem(uint flags, IShellItem item, string? newName, int result, IShellItem? newlyCreated) => ShellInterop.Ok;

        public int PreMoveItem(uint flags, IShellItem item, IShellItem? destination, string? newName) => ShellInterop.Ok;

        public int PostMoveItem(uint flags, IShellItem item, IShellItem? destination, string? newName, int result, IShellItem? newlyCreated) => ShellInterop.Ok;

        public int PreCopyItem(uint flags, IShellItem item, IShellItem? destination, string? newName) => ShellInterop.Ok;

        public int PostCopyItem(uint flags, IShellItem item, IShellItem? destination, string? newName, int result, IShellItem? newlyCreated) => ShellInterop.Ok;

        public int PreNewItem(uint flags, IShellItem? destination, string? newName) => ShellInterop.Ok;

        public int PostNewItem(uint flags, IShellItem? destination, string? newName, string? templateName, uint attributes, int result, IShellItem? newItem) => ShellInterop.Ok;

        public int UpdateProgress(uint total, uint soFar) => ShellInterop.Ok;

        public int ResetTimer() => ShellInterop.Ok;

        public int PauseTimer() => ShellInterop.Ok;

        public int ResumeTimer() => ShellInterop.Ok;
    }
}

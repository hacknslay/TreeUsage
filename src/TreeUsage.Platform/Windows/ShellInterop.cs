using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace TreeUsage.Platform.Windows;

/// <summary>Constants and entry points of the Windows shell (shobjidl_core.h).</summary>
[SupportedOSPlatform("windows")]
internal static class ShellInterop
{
    public const int Ok = 0;
    public const int Abort = unchecked((int)0x80004004); // E_ABORT

    /// <summary>TSF_DELETE_RECYCLE_IF_POSSIBLE: not set for items that would be deleted permanently.</summary>
    public const uint TsfDeleteRecycleIfPossible = 0x80;

    public const uint SigdnFileSysPath = 0x80058000;

    private const uint FofSilent = 0x0004;
    private const uint FofNoConfirmation = 0x0010;
    private const uint FofAllowUndo = 0x0040;
    private const uint FofNoConfirmMkDir = 0x0200;
    private const uint FofNoErrorUi = 0x0400;
    private const uint FofxRecycleOnDelete = 0x00080000;
    private const uint FofxEarlyFailure = 0x00100000;

    public const uint RecycleFlags =
        FofSilent | FofNoConfirmation | FofAllowUndo | FofNoConfirmMkDir | FofNoErrorUi | FofxRecycleOnDelete | FofxEarlyFailure;

    public static readonly Guid FileOperationClass = new("3ad05575-8857-4850-9277-11b85bdb8e09");

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, PreserveSig = false)]
    public static extern void SHCreateItemFromParsingName(
        string path, IntPtr bindContext, in Guid interfaceId, [MarshalAs(UnmanagedType.Interface)] out IShellItem item);
}

[ComImport]
[Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IShellItem
{
    void BindToHandler(IntPtr bindContext, in Guid handler, in Guid interfaceId, out IntPtr result);

    void GetParent(out IShellItem parent);

    [PreserveSig]
    int GetDisplayName(uint form, out IntPtr name);
}

/// <summary>Method order is the vtable order; unused parameters are declared as pointers.</summary>
[ComImport]
[Guid("947aab5f-0a5c-4c13-b4d6-4bf7836fc9f8")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IFileOperation
{
    void Advise(IFileOperationProgressSink sink, out uint cookie);

    void Unadvise(uint cookie);

    void SetOperationFlags(uint flags);

    void SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)] string message);

    void SetProgressDialog(IntPtr dialog);

    void SetProperties(IntPtr properties);

    void SetOwnerWindow(IntPtr window);

    void ApplyPropertiesToItem(IShellItem item);

    void ApplyPropertiesToItems(IntPtr items);

    void RenameItem(IShellItem item, [MarshalAs(UnmanagedType.LPWStr)] string newName, IFileOperationProgressSink? sink);

    void RenameItems(IntPtr items, [MarshalAs(UnmanagedType.LPWStr)] string newName);

    void MoveItem(IShellItem item, IShellItem destination, [MarshalAs(UnmanagedType.LPWStr)] string? newName, IFileOperationProgressSink? sink);

    void MoveItems(IntPtr items, IShellItem destination);

    void CopyItem(IShellItem item, IShellItem destination, [MarshalAs(UnmanagedType.LPWStr)] string? newName, IFileOperationProgressSink? sink);

    void CopyItems(IntPtr items, IShellItem destination);

    void DeleteItem(IShellItem item, IFileOperationProgressSink? sink);

    void DeleteItems(IntPtr items);

    void NewItem(IShellItem destination, uint attributes, [MarshalAs(UnmanagedType.LPWStr)] string name, [MarshalAs(UnmanagedType.LPWStr)] string? templateName, IFileOperationProgressSink? sink);

    [PreserveSig]
    int PerformOperations();

    void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool aborted);
}

/// <summary>Method order is the vtable order.</summary>
[ComImport]
[Guid("04b0f1a7-9490-44bc-96e1-4296a31252e2")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IFileOperationProgressSink
{
    [PreserveSig]
    int StartOperations();

    [PreserveSig]
    int FinishOperations(int result);

    [PreserveSig]
    int PreRenameItem(uint flags, IShellItem item, [MarshalAs(UnmanagedType.LPWStr)] string? newName);

    [PreserveSig]
    int PostRenameItem(uint flags, IShellItem item, [MarshalAs(UnmanagedType.LPWStr)] string? newName, int result, IShellItem? newlyCreated);

    [PreserveSig]
    int PreMoveItem(uint flags, IShellItem item, IShellItem? destination, [MarshalAs(UnmanagedType.LPWStr)] string? newName);

    [PreserveSig]
    int PostMoveItem(uint flags, IShellItem item, IShellItem? destination, [MarshalAs(UnmanagedType.LPWStr)] string? newName, int result, IShellItem? newlyCreated);

    [PreserveSig]
    int PreCopyItem(uint flags, IShellItem item, IShellItem? destination, [MarshalAs(UnmanagedType.LPWStr)] string? newName);

    [PreserveSig]
    int PostCopyItem(uint flags, IShellItem item, IShellItem? destination, [MarshalAs(UnmanagedType.LPWStr)] string? newName, int result, IShellItem? newlyCreated);

    [PreserveSig]
    int PreDeleteItem(uint flags, IShellItem item);

    [PreserveSig]
    int PostDeleteItem(uint flags, IShellItem item, int result, IShellItem? newlyCreated);

    [PreserveSig]
    int PreNewItem(uint flags, IShellItem? destination, [MarshalAs(UnmanagedType.LPWStr)] string? newName);

    [PreserveSig]
    int PostNewItem(uint flags, IShellItem? destination, [MarshalAs(UnmanagedType.LPWStr)] string? newName, [MarshalAs(UnmanagedType.LPWStr)] string? templateName, uint attributes, int result, IShellItem? newItem);

    [PreserveSig]
    int UpdateProgress(uint total, uint soFar);

    [PreserveSig]
    int ResetTimer();

    [PreserveSig]
    int PauseTimer();

    [PreserveSig]
    int ResumeTimer();
}

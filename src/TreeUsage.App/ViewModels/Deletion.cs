using TreeUsage.Core.Deletion;
using TreeUsage.Core.Formatting;

namespace TreeUsage.App.ViewModels;

/// <summary>What the user is asked to confirm before an item is moved to the trash.</summary>
public sealed record DeleteRequest(string Path, string Name, bool IsDirectory, long Size, long FileCount, long FolderCount)
{
    public string Title => IsDirectory ? $"Move folder \"{Name}\" to the trash?" : $"Move file \"{Name}\" to the trash?";

    public string SizeText => ByteSizeFormatter.Format(Size);

    public string Details => IsDirectory
        ? $"{SizeText}  -  {FileCount:N0} files in {FolderCount:N0} subfolders"
        : SizeText;
}

/// <summary>Asks the user to confirm a deletion.</summary>
public interface IDeleteConfirmation
{
    Task<bool> ConfirmAsync(DeleteRequest request);
}

/// <summary>Everything needed to move items to the trash; null in the view model disables deleting.</summary>
public sealed record DeletionServices(ITrashService Trash, ProtectedPaths ProtectedPaths, IDeleteConfirmation Confirmation);

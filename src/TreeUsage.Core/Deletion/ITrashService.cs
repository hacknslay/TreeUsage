namespace TreeUsage.Core.Deletion;

/// <summary>Result of moving an item to the trash.</summary>
public sealed record TrashResult(bool Success, string? Error = null, string? TrashedAs = null)
{
    public static TrashResult Ok(string? trashedAs = null) => new(true, null, trashedAs);

    public static TrashResult Fail(string error) => new(false, error);
}

/// <summary>Moves files and folders to the trash / recycle bin (never deletes permanently). Implemented in TreeUsage.Platform.</summary>
public interface ITrashService
{
    TrashResult MoveToTrash(string path);
}

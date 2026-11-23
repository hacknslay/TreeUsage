namespace TreeUsage.Core.Drives;

/// <summary>Lists the drives / mount points available for scanning. Implemented in TreeUsage.Platform.</summary>
public interface IDriveProvider
{
    IReadOnlyList<DriveModel> GetDrives();
}

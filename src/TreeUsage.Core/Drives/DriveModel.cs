namespace TreeUsage.Core.Drives;

public enum DriveKind
{
    Unknown,
    Fixed,
    Removable,
    Network,
    Optical,
    Ram,
}

/// <summary>A mounted volume / drive that can be scanned.</summary>
public sealed record DriveModel(
    string Name,
    string RootPath,
    string Format,
    DriveKind Kind,
    long TotalSize,
    long FreeSpace)
{
    public long UsedSpace => Math.Max(0, TotalSize - FreeSpace);

    /// <summary>Used space as fraction 0..1.</summary>
    public double UsedFraction => TotalSize > 0 ? (double)UsedSpace / TotalSize : 0;
}

using TreeUsage.Core.Model;

namespace TreeUsage.App.ViewModels;

/// <summary>Which size value drives sorting, bars, percentages and charts.</summary>
public enum SizeMetric
{
    Allocated,
    Size,
}

public static class SizeMetricExtensions
{
    /// <summary>Value of <paramref name="node"/> for the metric; hard link duplicates count as 0.</summary>
    public static long ValueOf(this SizeMetric metric, FileSystemNode node) => (node, metric) switch
    {
        (FileNode f, SizeMetric.Allocated) => f.EffectiveAllocated,
        (FileNode f, _) => f.EffectiveSize,
        (_, SizeMetric.Allocated) => node.Allocated,
        _ => node.Size,
    };
}

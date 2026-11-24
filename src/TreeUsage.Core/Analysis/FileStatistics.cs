using TreeUsage.Core.Model;

namespace TreeUsage.Core.Analysis;

/// <summary>Totals of all files with one extension.</summary>
/// <param name="Extension">Lower-case extension including the dot, empty for files without extension.</param>
public sealed record ExtensionStat(string Extension, long FileCount, long Size, long Allocated);

/// <summary>An age range by last modification: files with <c>MinAge &lt;= age &lt; MaxAge</c>.</summary>
public sealed record AgeBucket(string Label, TimeSpan MinAge, TimeSpan? MaxAge);

public sealed record AgeBucketStat(AgeBucket Bucket, long FileCount, long Size, long Allocated);

/// <summary>Statistics over all files below a directory. Hard link duplicates count with 0 bytes.</summary>
public static class FileStatistics
{
    private const int CancellationCheckInterval = 4096;

    /// <summary>Default age ranges, youngest first.</summary>
    public static IReadOnlyList<AgeBucket> DefaultAgeBuckets { get; } =
    [
        new("Less than 1 week", TimeSpan.Zero, TimeSpan.FromDays(7)),
        new("1 week - 1 month", TimeSpan.FromDays(7), TimeSpan.FromDays(30)),
        new("1 - 3 months", TimeSpan.FromDays(30), TimeSpan.FromDays(91)),
        new("3 - 6 months", TimeSpan.FromDays(91), TimeSpan.FromDays(182)),
        new("6 - 12 months", TimeSpan.FromDays(182), TimeSpan.FromDays(365)),
        new("1 - 2 years", TimeSpan.FromDays(365), TimeSpan.FromDays(730)),
        new("2 - 3 years", TimeSpan.FromDays(730), TimeSpan.FromDays(1095)),
        new("3 - 5 years", TimeSpan.FromDays(1095), TimeSpan.FromDays(1826)),
        new("More than 5 years", TimeSpan.FromDays(1826), null),
    ];

    /// <summary>All files of <paramref name="directory"/> and its subdirectories.</summary>
    public static IEnumerable<FileNode> AllFiles(DirectoryNode directory) =>
        directory.DescendantsAndSelf().SelectMany(d => d.Files);

    /// <summary>Totals per extension, sorted by allocated size (descending), then extension.</summary>
    public static IReadOnlyList<ExtensionStat> ByExtension(DirectoryNode directory, CancellationToken cancellationToken = default)
    {
        var totals = new Dictionary<string, (long Count, long Size, long Allocated)>(StringComparer.Ordinal);
        var n = 0;
        foreach (var file in AllFiles(directory))
        {
            if (++n % CancellationCheckInterval == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var key = file.Extension.ToLowerInvariant();
            var t = totals.GetValueOrDefault(key);
            totals[key] = (t.Count + 1, t.Size + file.EffectiveSize, t.Allocated + file.EffectiveAllocated);
        }

        return totals
            .Select(t => new ExtensionStat(t.Key, t.Value.Count, t.Value.Size, t.Value.Allocated))
            .OrderByDescending(s => s.Allocated)
            .ThenByDescending(s => s.Size)
            .ThenBy(s => s.Extension, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Totals per age range of the last modification relative to <paramref name="nowUtc"/>.</summary>
    /// <remarks>Files modified in the future (clock skew) count as youngest.</remarks>
    public static IReadOnlyList<AgeBucketStat> ByAge(
        DirectoryNode directory,
        DateTime nowUtc,
        IReadOnlyList<AgeBucket>? buckets = null,
        CancellationToken cancellationToken = default)
    {
        buckets ??= DefaultAgeBuckets;
        var counts = new long[buckets.Count];
        var sizes = new long[buckets.Count];
        var allocated = new long[buckets.Count];
        var n = 0;
        foreach (var file in AllFiles(directory))
        {
            if (++n % CancellationCheckInterval == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var age = nowUtc - file.LastWriteTimeUtc;
            var index = FindBucket(buckets, age < TimeSpan.Zero ? TimeSpan.Zero : age);
            if (index < 0)
            {
                continue;
            }

            counts[index]++;
            sizes[index] += file.EffectiveSize;
            allocated[index] += file.EffectiveAllocated;
        }

        return buckets.Select((b, i) => new AgeBucketStat(b, counts[i], sizes[i], allocated[i])).ToList();
    }

    /// <summary>The <paramref name="count"/> largest files by <paramref name="value"/>, largest first.</summary>
    public static IReadOnlyList<FileNode> TopFiles(
        DirectoryNode directory,
        int count,
        Func<FileNode, long> value,
        CancellationToken cancellationToken = default)
    {
        if (count <= 0)
        {
            return [];
        }

        // Min-heap of the current top entries: O(n log count).
        var heap = new PriorityQueue<FileNode, long>(count + 1);
        var n = 0;
        foreach (var file in AllFiles(directory))
        {
            if (++n % CancellationCheckInterval == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var v = value(file);
            if (v <= 0)
            {
                continue;
            }

            if (heap.Count < count)
            {
                heap.Enqueue(file, v);
            }
            else if (heap.TryPeek(out _, out var smallest) && v > smallest)
            {
                heap.EnqueueDequeue(file, v);
            }
        }

        var result = new List<(FileNode File, long Value)>(heap.Count);
        while (heap.TryDequeue(out var file, out var v))
        {
            result.Add((file, v));
        }

        return result
            .OrderByDescending(r => r.Value)
            .ThenBy(r => r.File.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(r => r.File)
            .ToList();
    }

    /// <summary>Most recent modification of any file below <paramref name="directory"/>, or null if it contains no files.</summary>
    public static DateTime? NewestModification(DirectoryNode directory, CancellationToken cancellationToken = default)
    {
        DateTime? newest = null;
        var n = 0;
        foreach (var file in AllFiles(directory))
        {
            if (++n % CancellationCheckInterval == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (newest is null || file.LastWriteTimeUtc > newest)
            {
                newest = file.LastWriteTimeUtc;
            }
        }

        return newest;
    }

    private static int FindBucket(IReadOnlyList<AgeBucket> buckets, TimeSpan age)
    {
        for (var i = 0; i < buckets.Count; i++)
        {
            var b = buckets[i];
            if (age >= b.MinAge && (b.MaxAge is null || age < b.MaxAge))
            {
                return i;
            }
        }

        return -1;
    }
}

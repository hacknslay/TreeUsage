using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TreeUsage.Core.Formatting;
using TreeUsage.Core.Model;

namespace TreeUsage.App.ViewModels;

/// <summary>One visible row of the flattened directory tree.</summary>
public sealed partial class TreeRowViewModel : ViewModelBase
{
    public const double IndentPerLevel = 16;

    private readonly DirectoryTreeViewModel _owner;

    [ObservableProperty]
    private bool _isExpanded;

    internal TreeRowViewModel(DirectoryTreeViewModel owner, FileSystemNode node, int depth, long value, long parentValue)
    {
        _owner = owner;
        Node = node;
        Depth = depth;
        Value = value;
        Percent = parentValue > 0 ? Math.Clamp(100.0 * value / parentValue, 0, 100) : (depth == 0 ? 100 : 0);
    }

    public FileSystemNode Node { get; }

    /// <summary>Column widths shared with the header.</summary>
    public TreeColumns Columns => _owner.Columns;

    public int Depth { get; }

    public double Indent => Depth * IndentPerLevel;

    public string Name => Node.Name;

    public bool IsDirectory => Node is DirectoryNode;

    public bool HasChildren => Node is DirectoryNode d && (d.Directories.Count > 0 || d.Files.Count > 0);

    public long Value { get; }

    /// <summary>Share of the parent's value in percent (0..100).</summary>
    public double Percent { get; }

    public string SizeText => ByteSizeFormatter.Format(Value);

    public string PercentText => Percent.ToString("F1", CultureInfo.CurrentCulture) + " %";

    public string FileCountText => Node is DirectoryNode d ? d.FileCount.ToString("N0", CultureInfo.CurrentCulture) : string.Empty;

    public bool HasError => Node is DirectoryNode { HasErrorInSubtree: true };

    public bool IsHardlinkDuplicate => Node is FileNode { IsHardlinkDuplicate: true };

    public string ToolTip => Node switch
    {
        DirectoryNode { Error: { } error } => $"{Node.FullPath}\n{error}",
        DirectoryNode { HasErrorInSubtree: true } => $"{Node.FullPath}\nSome subfolders could not be read.",
        FileNode { IsHardlinkDuplicate: true } => $"{Node.FullPath}\nHard link; data already counted elsewhere.",
        _ => Node.FullPath,
    };

    [RelayCommand]
    private void Toggle() => _owner.Toggle(this);
}

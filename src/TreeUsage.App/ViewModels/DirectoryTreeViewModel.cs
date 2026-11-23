using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using TreeUsage.Core.Model;

namespace TreeUsage.App.ViewModels;

/// <summary>
/// Directory tree as a flat list of visible rows (for a virtualizing list control).
/// Children are created lazily when a row is expanded and sorted by the selected metric.
/// </summary>
public sealed partial class DirectoryTreeViewModel : ViewModelBase
{
    private DirectoryNode? _root;

    [ObservableProperty]
    private ObservableCollection<TreeRowViewModel> _rows = [];

    [ObservableProperty]
    private TreeRowViewModel? _selectedRow;

    [ObservableProperty]
    private SizeMetric _metric = SizeMetric.Allocated;

    public DirectoryNode? Root => _root;

    /// <summary>Shows a new scan tree; the root row is expanded.</summary>
    public void Load(DirectoryNode? root)
    {
        _root = root;
        Rebuild(root is null ? [] : new HashSet<DirectoryNode> { root }, root);
    }

    public void Toggle(TreeRowViewModel row)
    {
        if (row.IsExpanded)
        {
            Collapse(row);
        }
        else
        {
            Expand(row);
        }
    }

    public void Expand(TreeRowViewModel row)
    {
        if (row.IsExpanded || row.Node is not DirectoryNode directory || !row.HasChildren)
        {
            return;
        }

        var index = Rows.IndexOf(row);
        if (index < 0)
        {
            return;
        }

        row.IsExpanded = true;
        foreach (var child in CreateChildRows(directory, row.Depth + 1))
        {
            Rows.Insert(++index, child);
        }
    }

    public void Collapse(TreeRowViewModel row)
    {
        if (!row.IsExpanded)
        {
            return;
        }

        var index = Rows.IndexOf(row);
        row.IsExpanded = false;
        if (index < 0)
        {
            return;
        }

        var removeAt = index + 1;
        while (removeAt < Rows.Count && Rows[removeAt].Depth > row.Depth)
        {
            Rows.RemoveAt(removeAt);
        }
    }

    /// <summary>Keyboard navigation: right expands or moves to the first child.</summary>
    public void NavigateRight()
    {
        if (SelectedRow is not { } row)
        {
            return;
        }

        if (!row.IsExpanded)
        {
            Expand(row);
        }
        else
        {
            var index = Rows.IndexOf(row);
            if (index + 1 < Rows.Count && Rows[index + 1].Depth > row.Depth)
            {
                SelectedRow = Rows[index + 1];
            }
        }
    }

    /// <summary>Keyboard navigation: left collapses or moves to the parent.</summary>
    public void NavigateLeft()
    {
        if (SelectedRow is not { } row)
        {
            return;
        }

        if (row.IsExpanded)
        {
            Collapse(row);
            return;
        }

        for (var i = Rows.IndexOf(row) - 1; i >= 0; i--)
        {
            if (Rows[i].Depth < row.Depth)
            {
                SelectedRow = Rows[i];
                return;
            }
        }
    }

    partial void OnMetricChanged(SizeMetric value)
    {
        var expanded = Rows.Where(r => r.IsExpanded).Select(r => r.Node).OfType<DirectoryNode>().ToHashSet();
        Rebuild(expanded, SelectedRow?.Node);
    }

    internal long ValueOf(FileSystemNode node) => (node, Metric) switch
    {
        (FileNode f, SizeMetric.Allocated) => f.EffectiveAllocated,
        (FileNode f, _) => f.EffectiveSize,
        (_, SizeMetric.Allocated) => node.Allocated,
        _ => node.Size,
    };

    private void Rebuild(HashSet<DirectoryNode> expanded, FileSystemNode? select)
    {
        var rows = new List<TreeRowViewModel>();
        if (_root is not null)
        {
            var rootRow = new TreeRowViewModel(this, _root, 0, ValueOf(_root), ValueOf(_root));
            AppendExpanded(rootRow, expanded, rows);
        }

        Rows = new ObservableCollection<TreeRowViewModel>(rows);
        SelectedRow = rows.FirstOrDefault(r => ReferenceEquals(r.Node, select)) ?? rows.FirstOrDefault();
    }

    private void AppendExpanded(TreeRowViewModel rootRow, HashSet<DirectoryNode> expanded, List<TreeRowViewModel> rows)
    {
        var stack = new Stack<TreeRowViewModel>();
        stack.Push(rootRow);
        while (stack.Count > 0)
        {
            var row = stack.Pop();
            rows.Add(row);
            if (row.Node is DirectoryNode dir && row.HasChildren && expanded.Contains(dir))
            {
                row.IsExpanded = true;
                var children = CreateChildRows(dir, row.Depth + 1);
                for (var i = children.Count - 1; i >= 0; i--)
                {
                    stack.Push(children[i]);
                }
            }
        }
    }

    private List<TreeRowViewModel> CreateChildRows(DirectoryNode directory, int depth)
    {
        var parentValue = ValueOf(directory);
        return directory.Children
            .Select(child => (Node: child, Value: ValueOf(child)))
            .OrderByDescending(c => c.Value)
            .ThenBy(c => c.Node is FileNode) // folders before files of equal size
            .ThenBy(c => c.Node.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(c => new TreeRowViewModel(this, c.Node, depth, c.Value, parentValue))
            .ToList();
    }
}

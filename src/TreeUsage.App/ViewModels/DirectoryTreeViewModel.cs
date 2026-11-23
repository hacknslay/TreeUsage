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

    /// <summary>Widths of the fixed columns, shared by header and rows.</summary>
    public TreeColumns Columns { get; } = new();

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

    /// <summary>Rebuilds the visible rows after the tree changed (e.g. an item was deleted), keeping expanded folders.</summary>
    public void Refresh(FileSystemNode? select)
    {
        var expanded = Rows.Where(r => r.IsExpanded).Select(r => r.Node).OfType<DirectoryNode>().ToHashSet();
        Rebuild(expanded, select);
    }

    /// <summary>Expands all ancestors of <paramref name="node"/> and selects its row.</summary>
    /// <returns>False if the node is not part of the loaded tree.</returns>
    public bool SelectNode(FileSystemNode node)
    {
        var chain = new List<FileSystemNode>();
        for (FileSystemNode? current = node; current is not null; current = current.Parent)
        {
            chain.Add(current);
        }

        chain.Reverse();
        if (_root is null || !ReferenceEquals(chain[0], _root))
        {
            return false;
        }

        foreach (var ancestor in chain.Take(chain.Count - 1))
        {
            var row = FindRow(ancestor);
            if (row is null)
            {
                return false;
            }

            Expand(row);
        }

        var target = FindRow(node);
        if (target is null)
        {
            return false;
        }

        SelectedRow = target;
        return true;
    }

    private TreeRowViewModel? FindRow(FileSystemNode node) => Rows.FirstOrDefault(r => ReferenceEquals(r.Node, node));

    partial void OnMetricChanged(SizeMetric value)
    {
        var expanded = Rows.Where(r => r.IsExpanded).Select(r => r.Node).OfType<DirectoryNode>().ToHashSet();
        Rebuild(expanded, SelectedRow?.Node);
    }

    internal long ValueOf(FileSystemNode node) => Metric.ValueOf(node);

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

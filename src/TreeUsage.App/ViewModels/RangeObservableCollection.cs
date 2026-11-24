using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace TreeUsage.App.ViewModels;

/// <summary>
/// Observable collection that can insert or remove a contiguous range with a single change notification.
/// Expanding a folder with 100 000 entries would otherwise raise 100 000 events (and shift the
/// backing list each time), which freezes the UI.
/// </summary>
public sealed class RangeObservableCollection<T> : ObservableCollection<T>
{
    public RangeObservableCollection()
    {
    }

    public RangeObservableCollection(IEnumerable<T> items)
        : base(items)
    {
    }

    /// <summary>Inserts <paramref name="items"/> at <paramref name="index"/> (one Add notification).</summary>
    public void InsertRange(int index, IReadOnlyList<T> items)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index, Count);
        if (items.Count == 0)
        {
            return;
        }

        CheckReentrancy();
        if (Items is List<T> list)
        {
            list.InsertRange(index, items);
        }
        else
        {
            for (var i = 0; i < items.Count; i++)
            {
                Items.Insert(index + i, items[i]);
            }
        }

        RaiseChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, items.ToList(), index));
    }

    /// <summary>Removes <paramref name="count"/> items starting at <paramref name="index"/> (one Remove notification).</summary>
    public void RemoveRange(int index, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(index + count, Count);
        if (count == 0)
        {
            return;
        }

        CheckReentrancy();
        var removed = new List<T>(count);
        for (var i = 0; i < count; i++)
        {
            removed.Add(Items[index + i]);
        }

        if (Items is List<T> list)
        {
            list.RemoveRange(index, count);
        }
        else
        {
            for (var i = 0; i < count; i++)
            {
                Items.RemoveAt(index);
            }
        }

        RaiseChanged(new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Remove, removed, index));
    }

    private void RaiseChanged(NotifyCollectionChangedEventArgs args)
    {
        OnPropertyChanged(new PropertyChangedEventArgs(nameof(Count)));
        OnPropertyChanged(new PropertyChangedEventArgs("Item[]"));
        OnCollectionChanged(args);
    }
}

namespace TreeUsage.App.Navigation;

/// <summary>Browser-like back/forward history.</summary>
public sealed class NavigationHistory<T>
    where T : class
{
    private readonly List<T> _entries = [];
    private readonly int _capacity;
    private int _index = -1;

    public NavigationHistory(int capacity = 200) => _capacity = Math.Max(2, capacity);

    public T? Current => _index >= 0 ? _entries[_index] : null;

    public bool CanGoBack => _index > 0;

    public bool CanGoForward => _index >= 0 && _index < _entries.Count - 1;

    public int Count => _entries.Count;

    /// <summary>Records a newly visited entry. Visiting the current entry again does nothing; forward entries are dropped.</summary>
    public void Visit(T entry)
    {
        if (ReferenceEquals(Current, entry))
        {
            return;
        }

        _entries.RemoveRange(_index + 1, _entries.Count - _index - 1);
        _entries.Add(entry);
        if (_entries.Count > _capacity)
        {
            _entries.RemoveAt(0);
        }

        _index = _entries.Count - 1;
    }

    /// <summary>Moves back to the most recent entry accepted by <paramref name="isValid"/> (invalid entries are removed).</summary>
    public T? GoBack(Func<T, bool>? isValid = null) => Move(-1, isValid);

    /// <summary>Moves forward to the next entry accepted by <paramref name="isValid"/> (invalid entries are removed).</summary>
    public T? GoForward(Func<T, bool>? isValid = null) => Move(+1, isValid);

    public void Clear()
    {
        _entries.Clear();
        _index = -1;
    }

    private T? Move(int step, Func<T, bool>? isValid)
    {
        var target = _index + step;
        while (target >= 0 && target < _entries.Count)
        {
            if (isValid is null || isValid(_entries[target]))
            {
                _index = target;
                return _entries[target];
            }

            // Drop entries that no longer exist (e.g. deleted folders).
            _entries.RemoveAt(target);
            if (step < 0)
            {
                _index--;
                target--;
            }
        }

        return null;
    }
}

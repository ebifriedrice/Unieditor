using CommunityToolkit.Mvvm.ComponentModel;

namespace Unieditor.ViewModels.Menus;

/// <summary>
/// Reusable filter and selection state for a block insert menu. The full catalog stays in
/// <see cref="AllItems"/>, while <see cref="Items"/> contains the current filtered view in
/// stable catalog order and <see cref="SelectedItem"/> derives from <see cref="SelectedIndex"/>.
/// Filtering trims the query, splits it on whitespace, and requires every token to match the
/// title, description, group or a keyword case-insensitively. Opening or changing the query
/// resets the selection to the first result, or -1 when the filter is empty; closing clears the
/// query and restores the full catalog with the selection reset the same way.
/// </summary>
public sealed class BlockInsertMenuViewModel : ObservableObject
{
    private readonly IReadOnlyList<BlockMenuItem> _allItems;
    private IReadOnlyList<BlockMenuItem> _items;
    private string _query = string.Empty;
    private int _selectedIndex;

    public BlockInsertMenuViewModel()
        : this(BlockMenuCatalog.CreateDefault())
    {
    }

    public BlockInsertMenuViewModel(IReadOnlyList<BlockMenuItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        _allItems = items is { Count: 0 }
            ? Array.Empty<BlockMenuItem>()
            : Array.AsReadOnly(items.ToArray());
        _items = _allItems;
        _selectedIndex = _items.Count > 0 ? 0 : -1;
    }

    public IReadOnlyList<BlockMenuItem> AllItems => _allItems;

    public IReadOnlyList<BlockMenuItem> Items
    {
        get => _items;
        private set
        {
            if (SetProperty(ref _items, value))
            {
                OnPropertyChanged(nameof(HasItems));
                OnPropertyChanged(nameof(SelectedItem));
            }
        }
    }

    public string Query
    {
        get => _query;
        set => SetQuery(value);
    }

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            var normalized = _items.Count == 0
                ? -1
                : Math.Clamp(value, -1, _items.Count - 1);
            if (SetProperty(ref _selectedIndex, normalized))
            {
                OnPropertyChanged(nameof(SelectedItem));
            }
        }
    }

    public BlockMenuItem? SelectedItem
    {
        get
        {
            var index = _selectedIndex;
            return index >= 0 && index < _items.Count ? _items[index] : null;
        }
    }

    public bool HasItems => _items.Count > 0;

    /// <summary>
    /// Reopens the menu with an optional <paramref name="query"/>, refiltering the catalog and
    /// selecting the first result (or -1 when nothing matches).
    /// </summary>
    public void Open(string? query = null)
    {
        SetQuery(query ?? string.Empty);
        SelectedIndex = _items.Count > 0 ? 0 : -1;
    }

    /// <summary>
    /// Closes the menu by clearing the query, restoring the full catalog and resetting the
    /// selection to the first item when one exists.
    /// </summary>
    public void Close()
    {
        SetQuery(string.Empty);
        SelectedIndex = _items.Count > 0 ? 0 : -1;
    }

    /// <summary>
    /// Updates the filter query. A changed query refilters the catalog and resets selection to
    /// the first result when any exist, otherwise -1. Setting the same query is a no-op.
    /// </summary>
    public void SetQuery(string? query)
    {
        var normalized = query ?? string.Empty;
        if (string.Equals(_query, normalized, StringComparison.Ordinal))
        {
            return;
        }

        SetProperty(ref _query, normalized, nameof(Query));
        var filtered = Filter(normalized);
        Items = filtered;
        SelectedIndex = filtered.Count > 0 ? 0 : -1;
    }

    /// <summary>
    /// Moves the selection by <paramref name="delta"/> items, wrapping around the filtered
    /// list in both directions. An empty list keeps the selection at -1.
    /// </summary>
    public void MoveSelection(int delta)
    {
        var count = _items.Count;
        if (count == 0)
        {
            SelectedIndex = -1;
            return;
        }

        var current = _selectedIndex >= 0 && _selectedIndex < count ? _selectedIndex : 0;
        var candidate = current + (long)delta;
        var wrapped = (int)(((candidate % count) + count) % count);
        SelectedIndex = wrapped;
    }

    /// <summary>
    /// Returns the currently selected item without changing selection or menu state.
    /// </summary>
    public BlockMenuItem? SelectCurrent()
    {
        return SelectedItem;
    }

    private IReadOnlyList<BlockMenuItem> Filter(string query)
    {
        var trimmed = query.Trim();
        if (trimmed.Length == 0)
        {
            return _allItems;
        }

        var tokens = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
        {
            return _allItems;
        }

        var matches = new List<BlockMenuItem>();
        foreach (var item in _allItems)
        {
            if (MatchesAllTokens(item, tokens))
            {
                matches.Add(item);
            }
        }

        return matches.Count == 0
            ? Array.Empty<BlockMenuItem>()
            : Array.AsReadOnly(matches.ToArray());
    }

    private static bool MatchesAllTokens(BlockMenuItem item, string[] tokens)
    {
        foreach (var token in tokens)
        {
            if (!MatchesToken(item, token))
            {
                return false;
            }
        }

        return true;
    }

    private static bool MatchesToken(BlockMenuItem item, string token)
    {
        if (Contains(item.Title, token) ||
            Contains(item.Description, token) ||
            Contains(item.Group, token))
        {
            return true;
        }

        foreach (var keyword in item.Keywords)
        {
            if (Contains(keyword, token))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Contains(string value, string token)
    {
        return value.Contains(token, StringComparison.OrdinalIgnoreCase);
    }
}

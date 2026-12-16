namespace Unieditor.ViewModels.Menus;

/// <summary>
/// Immutable metadata for one entry in a block insert or conversion menu. The Kind drives the
/// document mutation, while Key, Title, Description, IconKey, Group, Keywords and ShortcutHint
/// are presentation metadata consumed by menus. Catalog instances are shared so filtered
/// menus and selection expose stable references.
/// </summary>
public sealed record BlockMenuItem
{
    public BlockMenuItem(
        string key,
        BlockInsertKind kind,
        string title,
        string description,
        string iconKey,
        string group,
        IReadOnlyList<string>? keywords = null,
        string? shortcutHint = null,
        bool isAvailable = true)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(description);
        ArgumentNullException.ThrowIfNull(iconKey);
        ArgumentNullException.ThrowIfNull(group);
        Key = key;
        Kind = kind;
        Title = title;
        Description = description;
        IconKey = iconKey;
        Group = group;
        Keywords = keywords is null || keywords.Count == 0
            ? Array.Empty<string>()
            : Array.AsReadOnly(keywords.ToArray());
        ShortcutHint = shortcutHint;
        IsAvailable = isAvailable;
    }

    public string Key { get; }

    public BlockInsertKind Kind { get; }

    public string Title { get; }

    public string Description { get; }

    public string IconKey { get; }

    public string Group { get; }

    public IReadOnlyList<string> Keywords { get; }

    public string? ShortcutHint { get; }

    public bool IsAvailable { get; }
}

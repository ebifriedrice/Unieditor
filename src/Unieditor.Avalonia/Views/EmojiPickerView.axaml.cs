using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// One selectable emoji with a human-readable name, category and search keywords. The name is
/// used for tooltips and automation properties; <see cref="Matches"/> filters across the emoji
/// itself plus name, category and keywords (all whitespace-separated terms must match).
/// </summary>
public sealed class EmojiOption
{
    public EmojiOption(string emoji, string name, string category, string keywords)
    {
        Emoji = emoji;
        Name = name;
        Category = category;
        Keywords = keywords;
        SearchText = $"{emoji} {name} {category} {keywords}";
    }

    public string Emoji { get; }

    public string Name { get; }

    public string Category { get; }

    public string Keywords { get; }

    public string SearchText { get; }

    public bool Matches(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return true;
        }

        var terms = query.Split(
            ' ',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var term in terms)
        {
            if (!SearchText.Contains(term, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }
}

public sealed class EmojiSelectedEventArgs : EventArgs
{
    public EmojiSelectedEventArgs(string? emoji)
    {
        Emoji = emoji;
    }

    /// <summary>The chosen emoji, or null when the icon should be removed.</summary>
    public string? Emoji { get; }
}

/// <summary>
/// Reusable emoji picker used by the page header icon and callout icon flyouts. A filterable
/// palette spans common faces, work, objects, nature and symbols; typing in the search box
/// narrows the grid by accessible name, category or keyword. Picking an option or activating
/// Remove raises <see cref="EmojiSelected"/> with the emoji or null respectively; the host
/// owns the flyout lifecycle and document mutation.
/// </summary>
public partial class EmojiPickerView : UserControl
{
    public static readonly IReadOnlyList<EmojiOption> AllOptions = CreateCatalog();

    public static readonly IReadOnlyList<string> AllEmojis =
        AllOptions.Select(option => option.Emoji).ToArray();

    private readonly List<OptionEntry> _entries = [];
    private bool _updatingSearch;

    public EmojiPickerView()
    {
        InitializeComponent();
        foreach (var option in AllOptions)
        {
            var button = new Button
            {
                Content = option.Emoji,
                Tag = option,
                Classes = { "emoji-option" },
            };
            AutomationProperties.SetName(button, $"{option.Name} emoji");
            AutomationProperties.SetHelpText(button, option.Category);
            ToolTip.SetTip(button, option.Name);
            button.Click += OnEmojiClick;
            EmojiPanel.Children.Add(button);
            _entries.Add(new OptionEntry(option, button));
        }

        ApplyFilter(null);
    }

    public IReadOnlyList<string> Emojis => AllEmojis;

    /// <summary>Options currently visible after applying the search filter.</summary>
    public IReadOnlyList<EmojiOption> FilteredOptions { get; private set; } = AllOptions;

    public event EventHandler<EmojiSelectedEventArgs>? EmojiSelected;

    /// <summary>
    /// Filters the visible emoji buttons to those matching every whitespace-separated term in
    /// <paramref name="query"/> across emoji, name, category and keywords. Pass null or empty
    /// to restore the full palette. Keeps the search box text in sync.
    /// </summary>
    public void ApplyFilter(string? query)
    {
        var text = query ?? string.Empty;
        if (SearchBox is not null &&
            !string.Equals(SearchBox.Text ?? string.Empty, text, StringComparison.Ordinal))
        {
            _updatingSearch = true;
            try
            {
                SearchBox.Text = text;
            }
            finally
            {
                _updatingSearch = false;
            }
        }

        var filtered = new List<EmojiOption>(_entries.Count);
        foreach (var entry in _entries)
        {
            var visible = entry.Option.Matches(text);
            entry.Button.IsVisible = visible;
            if (visible)
            {
                filtered.Add(entry.Option);
            }
        }

        FilteredOptions = filtered;
        if (NoResultsLabel is not null)
        {
            NoResultsLabel.IsVisible = filtered.Count == 0;
        }
    }

    /// <summary>Clears the search text and restores the full palette.</summary>
    public void ResetFilter()
    {
        ApplyFilter(string.Empty);
    }

    private void OnSearchTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_updatingSearch)
        {
            return;
        }

        ApplyFilter(SearchBox?.Text);
    }

    private void OnEmojiClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: EmojiOption option })
        {
            EmojiSelected?.Invoke(this, new EmojiSelectedEventArgs(option.Emoji));
        }
    }

    private void OnRemoveClick(object? sender, RoutedEventArgs e)
    {
        EmojiSelected?.Invoke(this, new EmojiSelectedEventArgs(null));
    }

    private static EmojiOption[] CreateCatalog()
    {
        return
        [
            // Faces.
            new("😀", "Grinning face", "faces", "smile happy"),
            new("😃", "Grinning face with big eyes", "faces", "smile happy"),
            new("😄", "Grinning face with smiling eyes", "faces", "smile happy"),
            new("😁", "Beaming face with smiling eyes", "faces", "grin happy"),
            new("😆", "Grinning squinting face", "faces", "laugh happy"),
            new("😅", "Grinning face with sweat", "faces", "laugh relief"),
            new("😂", "Face with tears of joy", "faces", "laugh cry"),
            new("🙂", "Slightly smiling face", "faces", "smile"),
            new("😉", "Winking face", "faces", "smile wink"),
            new("😊", "Smiling face with smiling eyes", "faces", "blush happy"),
            new("😍", "Smiling face with heart-eyes", "faces", "love heart"),
            new("😘", "Face blowing a kiss", "faces", "love kiss"),
            new("🤔", "Thinking face", "faces", "think question"),
            new("🤨", "Face with raised eyebrow", "faces", "skeptical"),
            new("😎", "Smiling face with sunglasses", "faces", "cool"),
            new("🤩", "Star-struck", "faces", "excited star"),
            new("🥳", "Partying face", "faces", "party celebrate"),
            new("😴", "Sleeping face", "faces", "sleep tired"),
            new("😢", "Crying face", "faces", "sad cry"),
            new("😭", "Loudly crying face", "faces", "sad cry"),
            new("😤", "Face with steam from nose", "faces", "angry frustrated"),
            new("😡", "Pouting face", "faces", "angry"),
            new("😱", "Face screaming in fear", "faces", "shock fear"),
            new("😇", "Smiling face with halo", "faces", "angel good"),
            new("🤯", "Exploding head", "faces", "mind blown shock"),

            // Work and office.
            new("📝", "Memo", "work", "write note edit"),
            new("📚", "Books", "work", "read study library"),
            new("📄", "Page facing up", "work", "document file"),
            new("📌", "Pushpin", "work", "pin mark"),
            new("📊", "Bar chart", "work", "stats data"),
            new("📈", "Chart increasing", "work", "growth data"),
            new("📉", "Chart decreasing", "work", "decline data"),
            new("📋", "Clipboard", "work", "list tasks"),
            new("📁", "File folder", "work", "folder files"),
            new("🗂️", "Card index dividers", "work", "organize files"),
            new("🗓️", "Spiral calendar", "work", "date schedule"),
            new("📅", "Calendar", "work", "date schedule"),
            new("⏰", "Alarm clock", "work", "time reminder"),
            new("⏳", "Hourglass not done", "work", "time wait"),
            new("📎", "Paperclip", "work", "attach"),
            new("📏", "Straight ruler", "work", "measure"),
            new("📐", "Triangular ruler", "work", "measure design"),
            new("✏️", "Pencil", "work", "write edit"),
            new("🖊️", "Pen", "work", "write edit"),
            new("🖥️", "Desktop computer", "work", "computer"),
            new("💻", "Laptop", "work", "computer"),
            new("⌨️", "Keyboard", "work", "typing"),
            new("🧾", "Receipt", "work", "invoice money"),
            new("💼", "Briefcase", "work", "job"),
            new("🗃️", "Card file box", "work", "archive files"),

            // Objects.
            new("💡", "Light bulb", "objects", "idea tip"),
            new("🔥", "Fire", "objects", "hot flame"),
            new("⭐", "Star", "objects", "favorite"),
            new("✅", "Check mark button", "objects", "done complete"),
            new("🎯", "Bullseye", "objects", "target goal"),
            new("🚀", "Rocket", "objects", "launch space"),
            new("🎉", "Party popper", "objects", "celebrate"),
            new("🔔", "Bell", "objects", "notify alert"),
            new("🔒", "Locked", "objects", "lock secure"),
            new("🔑", "Key", "objects", "unlock"),
            new("⚙️", "Gear", "objects", "settings"),
            new("🛠️", "Hammer and wrench", "objects", "tools build"),
            new("🧩", "Puzzle piece", "objects", "solve"),
            new("🔍", "Magnifying glass tilted left", "objects", "search find"),
            new("🎨", "Artist palette", "objects", "design art"),
            new("🎵", "Musical note", "objects", "music"),
            new("🎧", "Headphone", "objects", "music listen"),
            new("📷", "Camera", "objects", "photo"),
            new("🏷️", "Label", "objects", "tag price"),
            new("🎁", "Wrapped gift", "objects", "present"),

            // Nature.
            new("🌱", "Seedling", "nature", "plant grow"),
            new("🌿", "Herb", "nature", "plant leaf"),
            new("🌳", "Deciduous tree", "nature", "tree"),
            new("🌸", "Cherry blossom", "nature", "flower spring"),
            new("🌻", "Sunflower", "nature", "flower summer"),
            new("🌈", "Rainbow", "nature", "color sky"),
            new("☀️", "Sun", "nature", "weather day"),
            new("🌙", "Crescent moon", "nature", "night"),
            new("🌟", "Glowing star", "nature", "night shine"),
            new("⚡", "High voltage", "nature", "lightning energy"),
            new("🌊", "Water wave", "nature", "ocean sea"),
            new("🌍", "Globe showing Europe-Africa", "nature", "world earth"),
            new("🐛", "Bug", "nature", "insect"),
            new("🦋", "Butterfly", "nature", "insect"),
            new("🐝", "Honeybee", "nature", "insect"),
            new("🐶", "Dog face", "nature", "pet"),
            new("🐱", "Cat face", "nature", "pet"),
            new("❄️", "Snowflake", "nature", "winter cold"),

            // Symbols.
            new("❤️", "Red heart", "symbols", "love"),
            new("🧡", "Orange heart", "symbols", "love"),
            new("💛", "Yellow heart", "symbols", "love"),
            new("💚", "Green heart", "symbols", "love"),
            new("💙", "Blue heart", "symbols", "love"),
            new("💜", "Purple heart", "symbols", "love"),
            new("💯", "Hundred points", "symbols", "score perfect"),
            new("✨", "Sparkles", "symbols", "magic"),
            new("⚠️", "Warning", "symbols", "caution"),
            new("❓", "Question mark", "symbols", "help"),
            new("❗", "Exclamation mark", "symbols", "important"),
            new("✔️", "Check mark", "symbols", "done"),
            new("➕", "Plus", "symbols", "add"),
            new("➖", "Minus", "symbols", "remove"),
            new("♻️", "Recycling symbol", "symbols", "recycle"),
            new("🔁", "Repeat button", "symbols", "repeat"),
            new("⏩", "Fast-forward button", "symbols", "next"),
            new("🚩", "Triangular flag", "symbols", "flag"),
        ];
    }

    private sealed record OptionEntry(EmojiOption Option, Button Button);
}

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Unieditor.Avalonia.Views;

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
/// Reusable emoji grid used by the page header icon picker. Picking an option or activating
/// Remove raises <see cref="EmojiSelected"/> with the emoji or null respectively; the host
/// owns the flyout lifecycle and document mutation.
/// </summary>
public partial class EmojiPickerView : UserControl
{
    public static readonly IReadOnlyList<string> DefaultEmojis =
    [
        "📝", "📚", "📄", "💡", "🔥", "⭐", "✅", "🎯",
        "📌", "🗂️", "📊", "📈", "🧠", "💬", "🎨", "🚀",
        "🌱", "🌈", "☀️", "🌙", "⚡", "❤️", "🎉", "🔖",
    ];

    public EmojiPickerView()
    {
        InitializeComponent();
        foreach (var emoji in DefaultEmojis)
        {
            var option = new Button
            {
                Content = emoji,
                Classes = { "emoji-option" },
            };
            option.Click += OnEmojiClick;
            EmojiPanel.Children.Add(option);
        }
    }

    public IReadOnlyList<string> Emojis => DefaultEmojis;

    public event EventHandler<EmojiSelectedEventArgs>? EmojiSelected;

    private void OnEmojiClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Content: string emoji })
        {
            EmojiSelected?.Invoke(this, new EmojiSelectedEventArgs(emoji));
        }
    }

    private void OnRemoveClick(object? sender, RoutedEventArgs e)
    {
        EmojiSelected?.Invoke(this, new EmojiSelectedEventArgs(null));
    }
}

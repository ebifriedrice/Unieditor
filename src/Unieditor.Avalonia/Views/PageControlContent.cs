using Avalonia.Controls;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Visual content for a page header control button: an inline icon plus its text label. The
/// label is also returned by <see cref="ToString"/> so hosts and tests that inspect button
/// content read the same human label as the visible text.
/// </summary>
public sealed class PageControlContent : StackPanel
{
    public string Label { get; set; } = string.Empty;

    public override string ToString()
    {
        return Label;
    }
}

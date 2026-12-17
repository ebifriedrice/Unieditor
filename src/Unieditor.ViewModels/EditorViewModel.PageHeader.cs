using CommunityToolkit.Mvvm.ComponentModel;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;

namespace Unieditor.ViewModels;

public partial class EditorViewModel
{
    [ObservableProperty]
    private string _pageTitle = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPageIcon))]
    private string _pageIcon = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPageCover))]
    private string _pageCover = string.Empty;

    [ObservableProperty]
    private bool _isFullWidth;

    /// <summary>
    /// Whether the page root carries a non-empty icon attribute.
    /// </summary>
    public bool HasPageIcon => !string.IsNullOrEmpty(PageIcon);

    /// <summary>
    /// Whether the page root carries a non-empty cover attribute.
    /// </summary>
    public bool HasPageCover => !string.IsNullOrEmpty(PageCover);

    /// <summary>
    /// Sets or clears the page root's <c>title</c> attribute. Null or empty removes the key.
    /// Edits are recorded as typing history so consecutive title changes coalesce into one
    /// undo step. Returns false when the editor is read-only or the title is unchanged.
    /// </summary>
    public bool SetPageTitle(string? title)
    {
        return SetPageHeaderAttribute(AttributeKeys.PageTitle, title, HistoryKind.Typing);
    }

    /// <summary>
    /// Sets or clears the page root's <c>icon</c> attribute. Null or empty removes the key.
    /// Each change is a structural history step. Returns false when the editor is read-only or
    /// the icon is unchanged.
    /// </summary>
    public bool SetPageIcon(string? icon)
    {
        return SetPageHeaderAttribute(AttributeKeys.PageIcon, icon, HistoryKind.Structural);
    }

    /// <summary>
    /// Sets or clears the page root's <c>cover</c> attribute (for example <c>violet</c> or
    /// <c>blue</c>). Null or empty removes the key. Each change is a structural history step.
    /// Returns false when the editor is read-only or the cover is unchanged.
    /// </summary>
    public bool SetPageCover(string? cover)
    {
        return SetPageHeaderAttribute(AttributeKeys.PageCover, cover, HistoryKind.Structural);
    }

    /// <summary>
    /// Enables or disables full-width page presentation through the page root's
    /// <c>full_width</c> attribute. Enabling stores <c>true</c>; disabling removes the key.
    /// Each change is one structural history step that preserves selection, caret and block
    /// identity. Returns false when the editor or page is non-editable, or when the effective
    /// state is unchanged.
    /// </summary>
    public bool SetFullWidth(bool fullWidth)
    {
        if (!IsEditable || !IsPageContentEditable)
        {
            return false;
        }

        if (IsFullWidth == fullWidth)
        {
            return false;
        }

        var root = State.Document.Root;
        var updatedAttributes = fullWidth
            ? root.Attributes.Set(AttributeKeys.FullWidth, AttributeValue.From(true))
            : root.Attributes.Remove(AttributeKeys.FullWidth);
        if (updatedAttributes.Equals(root.Attributes))
        {
            return false;
        }

        var transaction = State.CreateTransaction();
        transaction.SetNode(NodePath.Root, root.WithAttributes(updatedAttributes));
        transaction.HistoryKind = HistoryKind.Structural;
        return State.Apply(transaction);
    }

    /// <summary>
    /// Flips the page root's full-width presentation attribute as one structural undo step.
    /// Returns false when the editor or page is non-editable or the change was rejected.
    /// </summary>
    public bool ToggleFullWidth()
    {
        return SetFullWidth(!IsFullWidth);
    }

    private bool SetPageHeaderAttribute(string key, string? value, HistoryKind historyKind)
    {
        if (!IsEditable || !IsPageContentEditable)
        {
            return false;
        }

        var root = State.Document.Root;
        var updatedAttributes = string.IsNullOrEmpty(value)
            ? root.Attributes.Remove(key)
            : root.Attributes.Set(key, value);
        if (updatedAttributes.Equals(root.Attributes))
        {
            return false;
        }

        var transaction = State.CreateTransaction();
        transaction.SetNode(NodePath.Root, root.WithAttributes(updatedAttributes));
        transaction.HistoryKind = historyKind;
        return State.Apply(transaction);
    }

    private void RefreshPageHeader()
    {
        var attributes = State.Document.Root.Attributes;
        PageTitle = attributes.GetString(AttributeKeys.PageTitle, string.Empty) ?? string.Empty;
        PageIcon = attributes.GetString(AttributeKeys.PageIcon, string.Empty) ?? string.Empty;
        PageCover = attributes.GetString(AttributeKeys.PageCover, string.Empty) ?? string.Empty;
        IsFullWidth = attributes.GetBool(AttributeKeys.FullWidth, false);
    }
}

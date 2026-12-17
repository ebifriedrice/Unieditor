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
    }
}

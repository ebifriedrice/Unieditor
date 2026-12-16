using CommunityToolkit.Mvvm.ComponentModel;
using Unieditor.Core.Documents;
using Unieditor.Core.Text;
using Unieditor.ViewModels.Presentation;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// Base view model for blocks that own editable text. Selection and composition fields use
/// block-local UTF-16 offsets matching <see cref="TextDelta"/>. A collapsed selection sets
/// <see cref="SelectionStart"/> and <see cref="SelectionEnd"/> to the caret offset and
/// <see cref="HasCaret"/> to true. A non-collapsed selection intersecting the block sets the
/// local range with <see cref="HasCaret"/> false and <see cref="CaretOffset"/> -1. Blocks not
/// touched by the current selection keep -1 offsets, CaretOffset -1 and HasCaret false.
/// </summary>
public abstract partial class TextBlockViewModel : BlockViewModel
{
    private TextDelta? _sourceDelta;

    [ObservableProperty]
    private RichTextContent _content = RichTextContent.Empty;

    [ObservableProperty]
    private int _selectionStart = -1;

    [ObservableProperty]
    private int _selectionEnd = -1;

    [ObservableProperty]
    private bool _hasCaret;

    [ObservableProperty]
    private int _caretOffset = -1;

    [ObservableProperty]
    private int _compositionStart = -1;

    [ObservableProperty]
    private int _compositionLength;

    protected TextBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
        : base(editor, node, path, depth)
    {
        UpdateContent(node);
    }

    protected override void OnNodeUpdated(Node node)
    {
        UpdateContent(node);
    }

    internal void ApplySelectionOverlay(int start, int end, bool hasCaret, int caretOffset)
    {
        SelectionStart = start;
        SelectionEnd = end;
        HasCaret = hasCaret;
        CaretOffset = caretOffset;
    }

    internal void ClearSelectionOverlay()
    {
        SelectionStart = -1;
        SelectionEnd = -1;
        HasCaret = false;
        CaretOffset = -1;
    }

    internal void ApplyCompositionOverlay(int start, int length)
    {
        CompositionStart = start;
        CompositionLength = length;
    }

    internal void ClearCompositionOverlay()
    {
        CompositionStart = -1;
        CompositionLength = 0;
    }

    private void UpdateContent(Node node)
    {
        var delta = node.Delta ?? TextDelta.Empty;
        if (_sourceDelta is not null && _sourceDelta.Equals(delta))
        {
            return;
        }

        _sourceDelta = delta;
        Content = RichTextContent.FromDelta(delta);
    }
}

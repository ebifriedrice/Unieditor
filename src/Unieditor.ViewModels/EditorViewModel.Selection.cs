using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;

namespace Unieditor.ViewModels;

public partial class EditorViewModel
{
    public void SetSelection(DocumentSelection? selection)
    {
        State.SetSelection(selection);
    }

    public void SetCaret(DocumentPosition position)
    {
        State.SetCaret(position);
    }

    public void BeginSelection(DocumentPosition anchor)
    {
        State.SetCaret(anchor);
    }

    public void ExtendSelectionTo(DocumentPosition focus)
    {
        State.ExtendSelection(focus);
    }

    public void SelectWordAt(DocumentPosition position)
    {
        if (!DocumentText.TryGetTextBlock(State.Document, position.Path, out var block))
        {
            return;
        }

        var text = block.Node.Delta!.PlainText;
        var offset = Math.Clamp(position.Offset, 0, text.Length);
        var (start, length) = TextBoundary.WordAt(text, offset);
        State.SetSelection(new DocumentSelection(position.Path, start, start + length));
    }

    public void SelectBlockAt(DocumentPosition position)
    {
        if (!DocumentText.TryGetTextBlock(State.Document, position.Path, out var block))
        {
            return;
        }

        State.SetSelection(new DocumentSelection(position.Path, 0, block.Node.Delta!.Length));
    }
}

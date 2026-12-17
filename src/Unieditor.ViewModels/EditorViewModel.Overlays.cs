using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.ViewModels;

public partial class EditorViewModel
{
    private void UpdateOverlays()
    {
        var textBlocks = new Dictionary<NodePath, TextBlockViewModel>();
        foreach (var block in EnumerateBlocks())
        {
            if (block is not TextBlockViewModel textBlock)
            {
                continue;
            }

            textBlock.ClearSelectionOverlay();
            textBlock.ClearCompositionOverlay();
            textBlocks[textBlock.Path] = textBlock;
        }

        foreach (var slice in DocumentText.GetSelectionSlices(State))
        {
            if (!textBlocks.TryGetValue(slice.Path, out var textBlock))
            {
                continue;
            }

            var editable = ContentEditablePolicy.IsContentEditable(
                State.Document,
                slice.Path,
                editorEditable: true);
            textBlock.ApplySelectionOverlay(
                slice.Start,
                slice.End,
                hasCaret: slice.IsCollapsed && editable,
                caretOffset: slice.IsCollapsed ? slice.Start : -1);
        }

        if (State.Composition is { } composition &&
            textBlocks.TryGetValue(composition.Path, out var composedBlock))
        {
            composedBlock.ApplyCompositionOverlay(composition.Start, composition.Length);
        }
    }
}

using Avalonia.Controls;
using Unieditor.Avalonia.Input;
using Unieditor.ViewModels;

namespace Unieditor.Avalonia.Controls;

public partial class EditorSurface
{
    private AvaloniaEditorClipboard? _ownedClipboard;

    partial void OnEditorChangedClipboardPartial(EditorViewModel? oldEditor, EditorViewModel? newEditor)
    {
        UnwireClipboard(oldEditor);
        WireClipboard(newEditor);
    }

    partial void OnAttachedClipboardPartial()
    {
        WireClipboard(Editor);
    }

    partial void OnDetachedClipboardPartial()
    {
        UnwireClipboard(Editor);
    }

    private void WireClipboard(EditorViewModel? editor)
    {
        if (editor is null || editor.Clipboard is not null)
        {
            return;
        }

        _ownedClipboard ??= new AvaloniaEditorClipboard(() => TopLevel.GetTopLevel(this)?.Clipboard);
        editor.Clipboard = _ownedClipboard;
    }

    private void UnwireClipboard(EditorViewModel? editor)
    {
        if (editor is null || _ownedClipboard is null)
        {
            return;
        }

        if (ReferenceEquals(editor.Clipboard, _ownedClipboard))
        {
            editor.Clipboard = null;
        }
    }
}

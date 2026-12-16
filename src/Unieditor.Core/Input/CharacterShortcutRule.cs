using Unieditor.Core.Documents;
using Unieditor.Core.Editing;

namespace Unieditor.Core.Input;

/// <summary>
/// A rule that can consume typed characters and turn them into a structural editor action,
/// such as markdown-style inline marks, block prefixes or horizontal rules. Rules are tried
/// in order by <see cref="CharacterShortcutPipeline"/> until one reports that it handled the
/// input.
/// </summary>
public interface ICharacterShortcutRule
{
    string Id { get; }

    bool TryHandle(CharacterShortcutContext context);
}

/// <summary>
/// Context passed to a shortcut rule for one candidate input string. Rules receive the
/// current editor state and the typed input that has not been inserted into the document
/// yet; helper access resolves the collapsed caret and its text block without exposing
/// mutation helpers beyond the state itself.
/// </summary>
public sealed class CharacterShortcutContext
{
    public CharacterShortcutContext(EditorState state, string input)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(input);
        State = state;
        Input = input;
    }

    public EditorState State { get; }

    public string Input { get; }

    public Document Document => State.Document;

    public DocumentSelection? Selection => State.Selection;

    /// <summary>
    /// Returns true when the selection is collapsed inside a text block and exposes the
    /// clamped caret and block node. Returns false for missing or range selections and for
    /// carets addressing the page root or a non-text node.
    /// </summary>
    public bool TryGetCollapsedBlock(out DocumentPosition caret, out DocumentNode block)
    {
        caret = default;
        block = null!;
        var selection = State.Selection;
        if (selection is null || !selection.IsCollapsed)
        {
            return false;
        }

        if (!DocumentText.TryGetTextBlock(State.Document, selection.Start.Path, out var textBlock))
        {
            return false;
        }

        var length = textBlock.Node.Delta!.Length;
        var offset = Math.Clamp(selection.Start.Offset, 0, length);
        caret = new DocumentPosition(selection.Start.Path, offset);
        block = textBlock;
        return true;
    }
}

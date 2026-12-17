using System.Text.Json.Nodes;
using Unieditor.Core.Blocks;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Input;
using Unieditor.Core.Text;

namespace Unieditor.Core.Commands;

/// <summary>
/// Text editing commands operating on <see cref="EditorState"/> through a single
/// <see cref="Transaction"/> per command. Commands resolve insertion attributes from the
/// surrounding inline formatting and pending marks, preserve block structure unless the
/// command explicitly splits, merges or converts blocks, and leave page root nodes untouched.
/// </summary>
public static class TextEditingCommands
{
    private static readonly string[] InheritableInlineKeys =
    [
        InlineKeys.Bold,
        InlineKeys.Italic,
        InlineKeys.Underline,
        InlineKeys.Strikethrough,
        InlineKeys.FontColor,
        InlineKeys.BgColor,
        InlineKeys.Code,
    ];

    /// <summary>
    /// Resolves inline attributes for text inserted at a collapsed caret position. The
    /// formatting of the character immediately before the caret is inherited for the
    /// inherit-safe inline keys; at offset zero the character at the caret is used instead so
    /// typing at the start of formatted text continues that formatting. Pending marks override
    /// inherited values, with true setting a mark and false or null suppressing it. Only
    /// inherit-safe keys without null or false values are returned; links and unknown keys are
    /// never inherited.
    /// </summary>
    public static Attributes ResolveInsertAttributes(EditorState state, DocumentPosition position)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!DocumentText.TryGetTextBlock(state.Document, position.Path, out var block))
        {
            return Attributes.Empty;
        }

        var delta = block.Node.Delta!;
        var offset = Math.Clamp(position.Offset, 0, delta.Length);
        Attributes inherited;
        if (offset > 0)
        {
            inherited = GetRunAttributes(delta, offset - 1);
        }
        else if (delta.Length > 0)
        {
            inherited = GetRunAttributes(delta, 0);
        }
        else
        {
            inherited = Attributes.Empty;
        }

        var resolved = ExtractInheritableAttributes(inherited);
        return ApplyPendingMarks(resolved, state.PendingMarks);
    }

    private static Attributes ResolveRangeInsertAttributes(EditorState state, DocumentPosition selectionStart)
    {
        if (!DocumentText.TryGetTextBlock(state.Document, selectionStart.Path, out var block))
        {
            return Attributes.Empty;
        }

        var delta = block.Node.Delta!;
        var offset = Math.Clamp(selectionStart.Offset, 0, delta.Length);
        Attributes inherited;
        if (delta.Length == 0)
        {
            inherited = Attributes.Empty;
        }
        else if (offset < delta.Length)
        {
            inherited = GetRunAttributes(delta, offset);
        }
        else
        {
            inherited = GetRunAttributes(delta, offset - 1);
        }

        var resolved = ExtractInheritableAttributes(inherited);
        return ApplyPendingMarks(resolved, state.PendingMarks);
    }

    private static Attributes GetRunAttributes(TextDelta delta, int index)
    {
        var position = 0;
        foreach (var run in delta.Runs)
        {
            var next = position + run.Text.Length;
            if (index >= position && index < next)
            {
                return run.Attributes;
            }

            position = next;
        }

        return Attributes.Empty;
    }

    private static Attributes ExtractInheritableAttributes(Attributes source)
    {
        if (source.IsEmpty)
        {
            return Attributes.Empty;
        }

        var result = Attributes.Empty;
        foreach (var key in InheritableInlineKeys)
        {
            if (source.TryGetValue(key, out var value) && !IsSuppressedValue(value))
            {
                result = result.Set(key, value);
            }
        }

        return result;
    }

    private static Attributes ApplyPendingMarks(Attributes inherited, Attributes pending)
    {
        if (pending.IsEmpty)
        {
            return inherited;
        }

        var result = inherited;
        foreach (var pair in pending)
        {
            if (!IsInheritableInlineKey(pair.Key))
            {
                continue;
            }

            result = IsSuppressedValue(pair.Value)
                ? result.Remove(pair.Key)
                : result.Set(pair.Key, pair.Value);
        }

        return result;
    }

    private static bool IsInheritableInlineKey(string key)
    {
        foreach (var candidate in InheritableInlineKeys)
        {
            if (string.Equals(candidate, key, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsSuppressedValue(JsonNode? value)
    {
        if (value is null)
        {
            return true;
        }

        return value is JsonValue jsonValue &&
            jsonValue.TryGetValue<bool>(out var flag) &&
            !flag;
    }

    /// <summary>
    /// Inserts text at the current selection. A collapsed caret types with resolved inline
    /// attributes and records a typing history step; a non-collapsed selection is replaced
    /// using the formatting at the selection start and records a structural step. Single
    /// characters are offered to the character shortcut pipeline first and consumed when a
    /// rule transforms them into a structural edit. Empty input is a no-op, and text
    /// containing line breaks is routed to <see cref="InsertMultilineText"/>.
    /// </summary>
    public static bool InsertText(
        EditorState state,
        string text,
        CharacterShortcutPipeline? shortcuts = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length == 0)
        {
            return false;
        }

        if (!ContentEditablePolicy.IsSelectionContentEditable(state.Document, state.Selection))
        {
            return false;
        }

        if (text.Length == 1 &&
            (shortcuts ?? CharacterShortcutPipeline.Default).TryHandle(state, text))
        {
            return true;
        }

        return text.IndexOf('\n') >= 0 || text.IndexOf('\r') >= 0
            ? InsertMultilineText(state, text)
            : InsertSingleLineText(state, text);
    }

    /// <summary>
    /// Inserts text that may contain line breaks. CRLF and CR endings are normalized to LF.
    /// The first line is inserted into the current block at the caret; every subsequent line
    /// becomes a fresh paragraph block inserted as a sibling after it, with the original
    /// suffix appended to the final block. A trailing line break therefore creates an empty
    /// trailing paragraph when there is no suffix. For a range selection the selected content
    /// is deleted first and the caret ends at the end of the last inserted line.
    /// </summary>
    public static bool InsertMultilineText(EditorState state, string text)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length == 0)
        {
            return false;
        }

        if (!ContentEditablePolicy.IsSelectionContentEditable(state.Document, state.Selection))
        {
            return false;
        }

        var normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
        if (normalized.IndexOf('\n') < 0)
        {
            return InsertSingleLineText(state, normalized);
        }

        var selection = state.Selection;
        if (selection is null ||
            !ContentEditablePolicy.IsSelectionStructureContentEditable(state.Document, selection) ||
            !ContentEditablePolicy.IsParentContentEditable(state.Document, selection.Start.Path))
        {
            return false;
        }

        var transaction = state.CreateTransaction();
        DocumentPosition target;
        Attributes attributes;
        if (!selection.IsCollapsed)
        {
            attributes = ResolveRangeInsertAttributes(state, selection.Start);
            if (!DeleteRange(transaction, selection.Start, selection.End, out target))
            {
                return false;
            }
        }
        else
        {
            if (!TryClampToTextBlock(state.Document, selection.Start, out target))
            {
                return false;
            }

            attributes = ResolveInsertAttributes(state, target);
        }

        if (!InsertMultilineContent(transaction, target, normalized, attributes, out var caret))
        {
            return false;
        }

        transaction.SetSelection(DocumentSelection.Collapsed(caret));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Handles Enter according to the current block's registered <see cref="EnterMode"/>.
    /// Selected content is deleted first. For a collapsed selection the character shortcut
    /// pipeline is offered the newline first, allowing rules such as horizontal rule
    /// conversion to consume it. Soft-line-break blocks embed a newline in the same block
    /// with typing history. Split blocks split at the caret into the left block and a fresh
    /// continuation block, except that an empty list-like item outdents when nested or
    /// converts to its fallback type at the page root. Blocks with InsertParagraphAfter mode
    /// insert an empty paragraph as their next sibling and select its start. All structural
    /// paths record structural history.
    /// </summary>
    public static bool InsertNewline(EditorState state, CharacterShortcutPipeline? shortcuts = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!ContentEditablePolicy.IsSelectionContentEditable(state.Document, state.Selection))
        {
            return false;
        }

        var selection = state.Selection;
        if (selection is null)
        {
            return false;
        }

        if (selection.IsCollapsed)
        {
            if ((shortcuts ?? CharacterShortcutPipeline.Default).TryHandle(state, "\n"))
            {
                return true;
            }
        }

        if (!selection.IsCollapsed &&
            (!ContentEditablePolicy.IsSelectionStructureContentEditable(state.Document, selection) ||
             !ContentEditablePolicy.IsParentContentEditable(state.Document, selection.Start.Path)))
        {
            return false;
        }

        var transaction = state.CreateTransaction();
        Attributes? rangeAttributes = null;
        DocumentPosition caret;
        if (!selection.IsCollapsed)
        {
            rangeAttributes = ResolveRangeInsertAttributes(state, selection.Start);
            if (!DeleteRange(transaction, selection.Start, selection.End, out caret))
            {
                return false;
            }
        }
        else if (!TryClampToTextBlock(state.Document, selection.Start, out caret))
        {
            if (selection.Start.Path.IsRoot ||
                !state.Document.TryGetNode(selection.Start.Path, out var candidate) ||
                candidate is null)
            {
                return false;
            }

            caret = new DocumentPosition(selection.Start.Path, 0);
        }

        if (caret.Path.IsRoot ||
            !transaction.Document.TryGetNode(caret.Path, out var currentNode) ||
            currentNode is null)
        {
            return false;
        }

        var definition = state.BlockRegistry.Get(currentNode.Type);
        if (currentNode.Delta is null)
        {
            if (definition.EnterMode != EnterMode.InsertParagraphAfter ||
                !ContentEditablePolicy.IsParentContentEditable(state.Document, caret.Path) ||
                !InsertParagraphAfter(transaction, caret.Path, out var paragraphPosition))
            {
                return false;
            }

            transaction.SetSelection(DocumentSelection.Collapsed(paragraphPosition));
            transaction.HistoryKind = HistoryKind.Structural;
            return state.Apply(transaction);
        }

        var offset = Math.Clamp(caret.Offset, 0, currentNode.Delta.Length);
        var blockPosition = new DocumentPosition(caret.Path, offset);
        switch (definition.EnterMode)
        {
            case EnterMode.SoftLineBreak:
            {
                var attributes = rangeAttributes ?? ResolveInsertAttributes(state, blockPosition);
                var updated = currentNode.Delta.Insert(offset, "\n", attributes);
                transaction.SetDelta(blockPosition.Path, NormalizeDelta(updated));
                var after = new DocumentPosition(blockPosition.Path, offset + 1);
                transaction.SetSelection(DocumentSelection.Collapsed(after));
                transaction.HistoryKind = HistoryKind.Typing;
                return state.Apply(transaction);
            }

            case EnterMode.SplitTextBlock:
            {
                if (currentNode.Delta.Length == 0 && definition.IsListLike)
                {
                    return ApplyEmptyListLikeEnter(state, transaction, blockPosition, currentNode, definition);
                }

                if (currentNode.Delta.Length == 0 && definition.EmptyEnterFallbackType is not null)
                {
                    var fallbackType = definition.EmptyEnterFallbackType;
                    var fallbackAttributes = RemoveBlockTypeAttributes(currentNode.Attributes);
                    if (!string.Equals(fallbackType, currentNode.Type, StringComparison.Ordinal) ||
                        !fallbackAttributes.Equals(currentNode.Attributes))
                    {
                        var converted = currentNode
                            .WithType(fallbackType)
                            .WithAttributes(fallbackAttributes);
                        transaction.SetNode(blockPosition.Path, converted);
                        transaction.SetSelection(DocumentSelection.Collapsed(
                            new DocumentPosition(blockPosition.Path, 0)));
                        transaction.HistoryKind = HistoryKind.Structural;
                        return state.Apply(transaction);
                    }
                }

                return SplitTextBlock(state, transaction, blockPosition, currentNode, definition);
            }

            case EnterMode.InsertParagraphAfter:
            default:
            {
                if (!ContentEditablePolicy.IsParentContentEditable(state.Document, blockPosition.Path) ||
                    !InsertParagraphAfter(transaction, blockPosition.Path, out var paragraphPosition))
                {
                    return false;
                }

                transaction.SetSelection(DocumentSelection.Collapsed(paragraphPosition));
                transaction.HistoryKind = HistoryKind.Structural;
                return state.Apply(transaction);
            }
        }
    }

    /// <summary>
    /// Inserts a soft line break character at the caret, replacing any selected range first.
    /// The newline stays inside the current block, inherits resolved inline attributes, and
    /// records typing history.
    /// </summary>
    public static bool InsertSoftLineBreak(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var selection = state.Selection;
        if (selection is null || !ContentEditablePolicy.IsSelectionContentEditable(state.Document, selection))
        {
            return false;
        }

        if (!selection.IsCollapsed &&
            selection.Start.Path != selection.End.Path &&
            !ContentEditablePolicy.IsSelectionStructureContentEditable(state.Document, selection))
        {
            return false;
        }

        var transaction = state.CreateTransaction();
        DocumentPosition target;
        Attributes attributes;
        if (!selection.IsCollapsed)
        {
            attributes = ResolveRangeInsertAttributes(state, selection.Start);
            if (!DeleteRange(transaction, selection.Start, selection.End, out target))
            {
                return false;
            }
        }
        else
        {
            if (!TryClampToTextBlock(state.Document, selection.Start, out target))
            {
                return false;
            }

            attributes = ResolveInsertAttributes(state, target);
        }

        if (!TryClampToTextBlock(transaction.Document, target, out var insertTarget))
        {
            return false;
        }

        var caret = InsertInlineText(transaction, insertTarget, "\n", attributes);
        transaction.SetSelection(DocumentSelection.Collapsed(caret));
        transaction.HistoryKind = HistoryKind.Typing;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Replaces the range between arbitrary document positions with text that may contain
    /// newlines. Both positions are clamped into text blocks, the selected range is deleted
    /// through the shared cross-block deletion logic, and the replacement is inserted at the
    /// resulting join. Explicit attributes are used verbatim when supplied; otherwise
    /// insertion attributes are resolved from the collapsed caret or the range start. The
    /// caret collapses at the end of the inserted text and the transaction uses the supplied
    /// history kind.
    /// </summary>
    public static bool ReplaceRange(
        EditorState state,
        DocumentPosition start,
        DocumentPosition end,
        string text,
        HistoryKind kind = HistoryKind.Structural,
        Attributes? explicitAttributes = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(text);
        if (!DocumentText.TryClampPosition(state.Document, start, out var startClamped) ||
            !DocumentText.TryClampPosition(state.Document, end, out var endClamped))
        {
            return false;
        }

        var selection = new DocumentSelection(startClamped, endClamped);
        startClamped = selection.Start;
        endClamped = selection.End;
        if (!ContentEditablePolicy.IsSelectionContentEditable(state.Document, selection))
        {
            return false;
        }

        var hasRange = startClamped != endClamped;
        if (!hasRange && text.Length == 0)
        {
            return false;
        }

        if (hasRange &&
            startClamped.Path != endClamped.Path &&
            !ContentEditablePolicy.IsSelectionStructureContentEditable(state.Document, selection))
        {
            return false;
        }

        if ((text.IndexOf('\n') >= 0 || text.IndexOf('\r') >= 0) &&
            !ContentEditablePolicy.IsParentContentEditable(state.Document, startClamped.Path))
        {
            return false;
        }

        var insertAttributes = explicitAttributes is not null
            ? explicitAttributes.WithoutNulls()
            : hasRange
                ? ResolveRangeInsertAttributes(state, startClamped)
                : ResolveInsertAttributes(state, startClamped);

        var transaction = state.CreateTransaction();
        var target = startClamped;
        if (hasRange && !DeleteRange(transaction, startClamped, endClamped, out target))
        {
            return false;
        }

        var caret = target;
        if (text.Length > 0)
        {
            if (!TryClampToTextBlock(transaction.Document, target, out var insertTarget))
            {
                return false;
            }

            var normalized = text.Replace("\r\n", "\n").Replace('\r', '\n');
            if (normalized.IndexOf('\n') >= 0)
            {
                if (!InsertMultilineContent(transaction, insertTarget, normalized, insertAttributes, out caret))
                {
                    return false;
                }
            }
            else if (normalized.Length > 0)
            {
                caret = InsertInlineText(transaction, insertTarget, normalized, insertAttributes);
            }
            else
            {
                caret = insertTarget;
            }
        }

        transaction.SetSelection(DocumentSelection.Collapsed(caret));
        transaction.HistoryKind = kind;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Deletes backward from the current selection. A non-collapsed selection is deleted as a
    /// range. A collapsed caret removes the previous grapheme within its block with typing
    /// history; at offset zero an empty list-like item outdents or converts to its fallback
    /// type, otherwise the current block merges into its previous sibling text block within
    /// the same parent, or the previous non-text sibling is removed. There is no merging or
    /// deletion across containers when the block is the first child of its parent.
    /// </summary>
    public static bool DeleteBackward(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var selection = state.Selection;
        if (selection is null)
        {
            return false;
        }

        if (!ContentEditablePolicy.IsSelectionContentEditable(state.Document, selection))
        {
            return false;
        }

        if (!selection.IsCollapsed)
        {
            return DeleteSelection(state);
        }

        if (!TryClampToTextBlock(state.Document, selection.Start, out var caret) ||
            !DocumentText.TryGetTextBlock(state.Document, caret.Path, out var block))
        {
            return false;
        }

        var text = block.Node.Delta!.PlainText;
        if (caret.Offset > 0)
        {
            var previous = TextBoundary.PreviousGrapheme(text, caret.Offset);
            if (previous >= caret.Offset)
            {
                return false;
            }

            return DeleteTextRange(state, caret.Path, previous, caret.Offset, previous);
        }

        return DeleteBackwardAtBlockStart(state, caret, block.Node);
    }

    /// <summary>
    /// Deletes forward from the current selection. A non-collapsed selection is deleted as a
    /// range. A collapsed caret removes the next grapheme within its block with typing
    /// history; at the end of a block it merges the next sibling text block within the same
    /// parent into the current block, leaving the caret at the join. Non-text siblings and
    /// blocks without a next sibling are left untouched.
    /// </summary>
    public static bool DeleteForward(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var selection = state.Selection;
        if (selection is null)
        {
            return false;
        }

        if (!ContentEditablePolicy.IsSelectionContentEditable(state.Document, selection))
        {
            return false;
        }

        if (!selection.IsCollapsed)
        {
            return DeleteSelection(state);
        }

        if (!TryClampToTextBlock(state.Document, selection.Start, out var caret) ||
            !DocumentText.TryGetTextBlock(state.Document, caret.Path, out var block))
        {
            return false;
        }

        var text = block.Node.Delta!.PlainText;
        if (caret.Offset < text.Length)
        {
            var next = TextBoundary.NextGrapheme(text, caret.Offset);
            if (next <= caret.Offset)
            {
                return false;
            }

            return DeleteTextRange(state, caret.Path, caret.Offset, next, caret.Offset);
        }

        return DeleteForwardAtBlockEnd(state, caret, block.Node);
    }

    /// <summary>
    /// Deletes the word before a collapsed caret using <see cref="TextBoundary.PreviousWordStart"/>,
    /// or deletes the selected range when the selection is not collapsed. At the start of a
    /// block it follows the same merge, outdent and previous-sibling behavior as
    /// <see cref="DeleteBackward"/>.
    /// </summary>
    public static bool DeleteBackwardWord(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var selection = state.Selection;
        if (selection is null)
        {
            return false;
        }

        if (!ContentEditablePolicy.IsSelectionContentEditable(state.Document, selection))
        {
            return false;
        }

        if (!selection.IsCollapsed)
        {
            return DeleteSelection(state);
        }

        if (!TryClampToTextBlock(state.Document, selection.Start, out var caret) ||
            !DocumentText.TryGetTextBlock(state.Document, caret.Path, out var block))
        {
            return false;
        }

        var text = block.Node.Delta!.PlainText;
        if (caret.Offset > 0)
        {
            var target = TextBoundary.PreviousWordStart(text, caret.Offset);
            if (target == caret.Offset)
            {
                target = TextBoundary.PreviousGrapheme(text, caret.Offset);
            }

            if (target >= caret.Offset)
            {
                return false;
            }

            return DeleteTextRange(state, caret.Path, target, caret.Offset, target);
        }

        return DeleteBackwardAtBlockStart(state, caret, block.Node);
    }

    /// <summary>
    /// Deletes the next word at or after a collapsed caret using
    /// <see cref="TextBoundary.NextWordEnd"/>, or deletes the selected range when the
    /// selection is not collapsed. At the end of a block it follows the same next-sibling
    /// merge behavior as <see cref="DeleteForward"/>.
    /// </summary>
    public static bool DeleteForwardWord(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var selection = state.Selection;
        if (selection is null)
        {
            return false;
        }

        if (!ContentEditablePolicy.IsSelectionContentEditable(state.Document, selection))
        {
            return false;
        }

        if (!selection.IsCollapsed)
        {
            return DeleteSelection(state);
        }

        if (!TryClampToTextBlock(state.Document, selection.Start, out var caret) ||
            !DocumentText.TryGetTextBlock(state.Document, caret.Path, out var block))
        {
            return false;
        }

        var text = block.Node.Delta!.PlainText;
        if (caret.Offset < text.Length)
        {
            var target = TextBoundary.NextWordEnd(text, caret.Offset);
            if (target <= caret.Offset)
            {
                target = TextBoundary.NextGrapheme(text, caret.Offset);
            }

            if (target <= caret.Offset)
            {
                return false;
            }

            target = Math.Min(target, text.Length);
            return DeleteTextRange(state, caret.Path, caret.Offset, target, caret.Offset);
        }

        return DeleteForwardAtBlockEnd(state, caret, block.Node);
    }

    private static bool DeleteTextRange(
        EditorState state,
        NodePath path,
        int start,
        int end,
        int caretOffset)
    {
        var node = state.Document.GetNode(path);
        var updated = node.Delta!.Delete(start, end - start);
        var transaction = state.CreateTransaction();
        transaction.SetDelta(path, NormalizeDelta(updated));
        transaction.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(path, caretOffset)));
        transaction.HistoryKind = HistoryKind.Typing;
        return state.Apply(transaction);
    }

    private static bool DeleteBackwardAtBlockStart(EditorState state, DocumentPosition caret, Node block)
    {
        var path = caret.Path;
        var blockDelta = block.Delta!;
        var definition = state.BlockRegistry.Get(block.Type);
        if (blockDelta.Length == 0 && definition.IsListLike)
        {
            var transaction = state.CreateTransaction();
            return ApplyEmptyListLikeEnter(state, transaction, new DocumentPosition(path, 0), block, definition);
        }

        if (path.IsRoot)
        {
            return false;
        }

        var parentPath = path.Parent!.Value;
        var index = path.Segments[^1];
        if (index == 0)
        {
            return false;
        }

        var parent = state.Document.GetNode(parentPath);
        var previousPath = parentPath.Append(index - 1);
        if (!ContentEditablePolicy.IsParentContentEditable(state.Document, path) ||
            !ContentEditablePolicy.IsSubtreeContentEditable(state.Document, path) ||
            !ContentEditablePolicy.IsSubtreeContentEditable(state.Document, previousPath))
        {
            return false;
        }

        var previous = parent.Children[index - 1];
        if (state.BlockRegistry.Get(previous.Type).IsContainer)
        {
            return false;
        }

        var previousDelta = previous.Delta;
        if (previousDelta is not null)
        {
            var merged = ConcatInsertOnly(previousDelta, blockDelta);
            var transaction = state.CreateTransaction();
            transaction.SetDelta(parentPath.Append(index - 1), NormalizeDelta(merged));
            if (block.Children.Count == 0)
            {
                transaction.RemoveChildren(parentPath, index, 1);
            }
            else
            {
                transaction.ReplaceChildren(parentPath, index, 1, block.Children);
            }

            transaction.SetSelection(DocumentSelection.Collapsed(
                new DocumentPosition(parentPath.Append(index - 1), previousDelta.Length)));
            transaction.HistoryKind = HistoryKind.Structural;
            return state.Apply(transaction);
        }

        var nonTextTransaction = state.CreateTransaction();
        var previousChildren = previous.Children;
        if (previousChildren.Count == 0)
        {
            nonTextTransaction.RemoveChildren(parentPath, index - 1, 1);
        }
        else
        {
            nonTextTransaction.ReplaceChildren(parentPath, index - 1, 1, previousChildren);
        }

        var currentIndex = index - 1 + previousChildren.Count;
        nonTextTransaction.SetSelection(DocumentSelection.Collapsed(
            new DocumentPosition(parentPath.Append(currentIndex), 0)));
        nonTextTransaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(nonTextTransaction);
    }

    private static bool DeleteForwardAtBlockEnd(EditorState state, DocumentPosition caret, Node block)
    {
        var path = caret.Path;
        if (path.IsRoot)
        {
            return false;
        }

        var parentPath = path.Parent!.Value;
        var index = path.Segments[^1];
        var parent = state.Document.GetNode(parentPath);
        if (index + 1 >= parent.Children.Count)
        {
            return false;
        }

        var nextPath = parentPath.Append(index + 1);
        if (!ContentEditablePolicy.IsParentContentEditable(state.Document, path) ||
            !ContentEditablePolicy.IsSubtreeContentEditable(state.Document, nextPath))
        {
            return false;
        }

        var next = parent.Children[index + 1];
        var nextDelta = next.Delta;
        if (nextDelta is null)
        {
            return false;
        }

        var merged = ConcatInsertOnly(block.Delta!, nextDelta);
        var transaction = state.CreateTransaction();
        transaction.SetDelta(path, NormalizeDelta(merged));
        if (next.Children.Count == 0)
        {
            transaction.RemoveChildren(parentPath, index + 1, 1);
        }
        else
        {
            transaction.ReplaceChildren(parentPath, index + 1, 1, next.Children);
        }

        transaction.SetSelection(DocumentSelection.Collapsed(
            new DocumentPosition(path, block.Delta!.Length)));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    private static bool ApplyEmptyListLikeEnter(
        EditorState state,
        Transaction transaction,
        DocumentPosition caret,
        Node block,
        BlockDefinition definition)
    {
        if (!ContentEditablePolicy.IsSubtreeContentEditable(state.Document, caret.Path) ||
            !ContentEditablePolicy.IsParentContentEditable(state.Document, caret.Path))
        {
            return false;
        }

        if (caret.Path.Count > 1)
        {
            var parentPath = caret.Path.Parent!.Value;
            var grandparentPath = parentPath.Parent!.Value;
            if (!ContentEditablePolicy.IsContentEditable(state.Document, grandparentPath))
            {
                return false;
            }

            var index = caret.Path.Segments[^1];
            var removed = transaction.RemoveChildren(parentPath, index, 1);
            var moved = removed[0];
            var parentIndex = parentPath.Segments[^1];
            transaction.InsertChildren(grandparentPath, parentIndex + 1, moved);
            var newPath = grandparentPath.Append(parentIndex + 1);
            transaction.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(newPath, 0)));
            transaction.HistoryKind = HistoryKind.Structural;
            return state.Apply(transaction);
        }

        var fallbackType = definition.EmptyEnterFallbackType ?? BlockTypes.Paragraph;
        var fallbackAttributes = RemoveBlockTypeAttributes(block.Attributes);
        var converted = block.WithType(fallbackType).WithAttributes(fallbackAttributes);
        if (!string.Equals(block.Type, fallbackType, StringComparison.Ordinal) ||
            !block.Attributes.Equals(fallbackAttributes))
        {
            transaction.SetNode(caret.Path, converted);
        }

        transaction.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(caret.Path, 0)));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    private static bool SplitTextBlock(
        EditorState state,
        Transaction transaction,
        DocumentPosition caret,
        Node block,
        BlockDefinition definition)
    {
        if (!ContentEditablePolicy.IsParentContentEditable(state.Document, caret.Path))
        {
            return false;
        }

        var offset = caret.Offset;
        var continuationType = definition.ContinuationType ?? block.Type;
        var continuationDefinition = state.BlockRegistry.Get(continuationType);
        var rightAttributes = ComputeSplitRightAttributes(
            block,
            definition,
            continuationType,
            continuationDefinition);
        var prefix = block.Delta!.Slice(0, offset);
        var suffix = block.Delta.Slice(offset, block.Delta.Length - offset);

        var normalizedPrefix = NormalizeDelta(prefix);
        if (!normalizedPrefix.Equals(block.Delta))
        {
            transaction.SetNode(caret.Path, block.WithDelta(normalizedPrefix));
        }

        var rightNode = new Node(continuationType, rightAttributes, NormalizeDelta(suffix));
        var parentPath = caret.Path.Parent!.Value;
        var index = caret.Path.Segments[^1];
        transaction.InsertChildren(parentPath, index + 1, rightNode);
        var rightPath = parentPath.Append(index + 1);
        transaction.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(rightPath, 0)));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    private static Attributes ComputeSplitRightAttributes(
        Node block,
        BlockDefinition definition,
        string rightType,
        BlockDefinition rightDefinition)
    {
        var attributes = block.Attributes;
        if (!string.Equals(rightType, block.Type, StringComparison.Ordinal))
        {
            attributes = RemoveBlockTypeAttributes(attributes);
        }

        if (definition.IsChecklist || rightDefinition.IsChecklist)
        {
            attributes = attributes.Set(AttributeKeys.Checked, false);
        }

        return attributes;
    }

    private static Attributes RemoveBlockTypeAttributes(Attributes attributes)
    {
        return attributes
            .Remove(AttributeKeys.Level)
            .Remove(AttributeKeys.Checked)
            .Remove(AttributeKeys.Language)
            .Remove(AttributeKeys.Icon)
            .Remove(AttributeKeys.BackgroundColor);
    }

    private static bool InsertParagraphAfter(Transaction transaction, NodePath blockPath, out DocumentPosition caret)
    {
        caret = default;
        if (blockPath.IsRoot)
        {
            return false;
        }

        var parentPath = blockPath.Parent!.Value;
        var index = blockPath.Segments[^1];
        var paragraph = new Node(BlockTypes.Paragraph, delta: TextDelta.Empty);
        transaction.InsertChildren(parentPath, index + 1, paragraph);
        caret = new DocumentPosition(parentPath.Append(index + 1), 0);
        return true;
    }

    private static bool InsertSingleLineText(EditorState state, string text)
    {
        var selection = state.Selection;
        if (selection is null)
        {
            return false;
        }

        if (!selection.IsCollapsed &&
            selection.Start.Path != selection.End.Path &&
            !ContentEditablePolicy.IsSelectionStructureContentEditable(state.Document, selection))
        {
            return false;
        }

        var collapsed = selection.IsCollapsed;
        var transaction = state.CreateTransaction();
        DocumentPosition target;
        Attributes attributes;
        if (!collapsed)
        {
            attributes = ResolveRangeInsertAttributes(state, selection.Start);
            if (!DeleteRange(transaction, selection.Start, selection.End, out target))
            {
                return false;
            }
        }
        else
        {
            if (!TryClampToTextBlock(state.Document, selection.Start, out target))
            {
                return false;
            }

            attributes = ResolveInsertAttributes(state, target);
        }

        if (!TryClampToTextBlock(transaction.Document, target, out var insertTarget))
        {
            return false;
        }

        var caret = InsertInlineText(transaction, insertTarget, text, attributes);
        transaction.SetSelection(DocumentSelection.Collapsed(caret));
        transaction.HistoryKind = collapsed ? HistoryKind.Typing : HistoryKind.Structural;
        return state.Apply(transaction);
    }

    private static bool InsertMultilineContent(
        Transaction transaction,
        DocumentPosition position,
        string normalizedText,
        Attributes? attributes,
        out DocumentPosition caret)
    {
        caret = default;
        if (!TryClampToTextBlock(transaction.Document, position, out var target))
        {
            return false;
        }

        var lines = normalizedText.Split('\n');
        var node = transaction.Document.GetNode(target.Path);
        var delta = node.Delta!;
        if (lines.Length == 1)
        {
            if (lines[0].Length == 0)
            {
                caret = target;
                return false;
            }

            caret = InsertInlineText(transaction, target, lines[0], attributes);
            return true;
        }

        var prefix = delta.Slice(0, target.Offset);
        var suffix = delta.Slice(target.Offset, delta.Length - target.Offset);
        var firstDelta = ConcatInsertOnly(prefix, CreateLineDelta(lines[0], attributes));
        transaction.SetDelta(target.Path, NormalizeDelta(firstDelta));

        var parentPath = target.Path.Parent!.Value;
        var index = target.Path.Segments[^1];
        var newBlocks = new List<Node>(lines.Length - 1);
        for (var i = 1; i < lines.Length; i++)
        {
            var lineDelta = CreateLineDelta(lines[i], attributes);
            if (i == lines.Length - 1)
            {
                lineDelta = ConcatInsertOnly(lineDelta, suffix);
            }

            newBlocks.Add(new Node(BlockTypes.Paragraph, delta: NormalizeDelta(lineDelta)));
        }

        transaction.InsertChildren(parentPath, index + 1, newBlocks);
        var lastLine = lines[^1];
        caret = new DocumentPosition(parentPath.Append(index + lines.Length - 1), lastLine.Length);
        return true;
    }

    private static TextDelta CreateLineDelta(string text, Attributes? attributes)
    {
        return text.Length == 0
            ? TextDelta.Empty
            : NormalizeDelta(new TextDelta(new TextInsert(text, attributes)));
    }

    private static DocumentPosition InsertInlineText(
        Transaction transaction,
        DocumentPosition position,
        string text,
        Attributes? attributes)
    {
        var node = transaction.Document.GetNode(position.Path);
        var offset = Math.Clamp(position.Offset, 0, node.Delta!.Length);
        var updated = node.Delta.Insert(offset, text, attributes);
        transaction.SetDelta(position.Path, NormalizeDelta(updated));
        return new DocumentPosition(position.Path, offset + text.Length);
    }

    private static bool TryClampToTextBlock(Document document, DocumentPosition position, out DocumentPosition clamped)
    {
        if (DocumentText.TryGetTextBlock(document, position.Path, out var block))
        {
            clamped = new DocumentPosition(
                position.Path,
                Math.Clamp(position.Offset, 0, block.Node.Delta!.Length));
            return true;
        }

        clamped = default;
        return false;
    }

    /// <summary>
    /// Deletes a non-collapsed selection, keeping the start block with the surviving prefix
    /// and merging the end block suffix into it unless the selection ends at offset zero of a
    /// later block. Fully covered intermediate nodes, including non-text blocks, are removed;
    /// when the selection starts and ends at block starts the start block itself is removed
    /// and the end block is kept intact. The page root is never removed.
    /// </summary>
    public static bool DeleteSelection(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var selection = state.Selection;
        if (selection is null || selection.IsCollapsed)
        {
            return false;
        }

        if (!ContentEditablePolicy.IsSelectionContentEditable(state.Document, selection))
        {
            return false;
        }

        if (selection.Start.Path != selection.End.Path &&
            !ContentEditablePolicy.IsSelectionStructureContentEditable(state.Document, selection))
        {
            return false;
        }

        var transaction = state.CreateTransaction();
        if (!DeleteRange(transaction, selection.Start, selection.End, out var caret))
        {
            return false;
        }

        transaction.SetSelection(DocumentSelection.Collapsed(caret));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    internal static bool DeleteRange(
        Transaction transaction,
        DocumentPosition start,
        DocumentPosition end,
        out DocumentPosition caret)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        caret = default;

        var document = transaction.Document;
        if (!DocumentText.TryGetTextBlock(document, start.Path, out var startBlock) ||
            !DocumentText.TryGetTextBlock(document, end.Path, out var endBlock))
        {
            return false;
        }

        var startPosition = new DocumentPosition(
            start.Path,
            Math.Clamp(start.Offset, 0, startBlock.Node.Delta!.Length));
        var endPosition = new DocumentPosition(
            end.Path,
            Math.Clamp(end.Offset, 0, endBlock.Node.Delta!.Length));
        if (endPosition < startPosition)
        {
            (startPosition, endPosition) = (endPosition, startPosition);
        }

        var startInTableCell = TableLayout.TryGetTablePosition(document, startPosition.Path, out var startCell);
        var endInTableCell = TableLayout.TryGetTablePosition(document, endPosition.Path, out var endCell);
        if (startInTableCell || endInTableCell)
        {
            if (!startInTableCell ||
                !endInTableCell ||
                startCell.TablePath != endCell.TablePath ||
                startCell.Row != endCell.Row ||
                startCell.Column != endCell.Column)
            {
                return false;
            }
        }

        if (startPosition.Path == endPosition.Path)
        {
            if (startPosition.Offset == endPosition.Offset)
            {
                caret = startPosition;
                return false;
            }

            var node = document.GetNode(startPosition.Path);
            var deleted = node.Delta!.Delete(startPosition.Offset, endPosition.Offset - startPosition.Offset);
            transaction.SetDelta(startPosition.Path, NormalizeDelta(deleted));
            caret = startPosition;
            return true;
        }

        var endNode = document.GetNode(endPosition.Path);
        var context = new DeleteRangeContext(startPosition, endPosition, endNode.Delta!);
        var newRoot = RewriteRootForDeletion(document.Root, context);
        if (ReferenceEquals(newRoot, document.Root))
        {
            return false;
        }

        DocumentPosition resultCaret;
        if (endPosition.Offset == 0)
        {
            if (startPosition.Offset == 0 && !startPosition.Path.IsAncestorOf(endPosition.Path))
            {
                if (!TryFindPathById(newRoot, endNode.Id, out var endPath))
                {
                    return false;
                }

                resultCaret = new DocumentPosition(endPath, 0);
            }
            else
            {
                resultCaret = startPosition;
            }
        }
        else
        {
            resultCaret = startPosition;
        }

        transaction.SetNode(NodePath.Root, newRoot);
        caret = resultCaret;
        return true;
    }

    private static TextDelta NormalizeDelta(TextDelta delta)
    {
        return delta.IsEmpty ? TextDelta.Empty : delta;
    }

    private static TextDelta ConcatInsertOnly(TextDelta left, TextDelta right)
    {
        if (left.IsEmpty)
        {
            return NormalizeDelta(right);
        }

        if (right.IsEmpty)
        {
            return NormalizeDelta(left);
        }

        var operations = new List<TextOperation>(left.Operations.Count + right.Operations.Count);
        operations.AddRange(left.Operations);
        operations.AddRange(right.Operations);
        return NormalizeDelta(TextDelta.FromOperations(operations));
    }

    private static Node RewriteRootForDeletion(Node root, DeleteRangeContext context)
    {
        var children = RewriteChildrenForDeletion(root.Children, NodePath.Root, context);
        return ReferenceEquals(children, root.Children) ? root : root.WithChildren(children);
    }

    private static IReadOnlyList<Node> RewriteChildrenForDeletion(
        IReadOnlyList<Node> children,
        NodePath parentPath,
        DeleteRangeContext context)
    {
        if (children.Count == 0)
        {
            return children;
        }

        List<Node>? rewritten = null;
        for (var i = 0; i < children.Count; i++)
        {
            var child = children[i];
            var childPath = parentPath.Append(i);
            var replacements = RewriteNodeForDeletion(child, childPath, context);
            var unchanged = replacements.Count == 1 && ReferenceEquals(replacements[0], child);
            if (unchanged && rewritten is null)
            {
                continue;
            }

            if (rewritten is null)
            {
                rewritten = new List<Node>(children.Count);
                for (var j = 0; j < i; j++)
                {
                    rewritten.Add(children[j]);
                }
            }

            if (unchanged)
            {
                rewritten.Add(child);
            }
            else
            {
                rewritten.AddRange(replacements);
            }
        }

        return rewritten is null ? children : rewritten;
    }

    private static IReadOnlyList<Node> RewriteNodeForDeletion(
        Node node,
        NodePath path,
        DeleteRangeContext context)
    {
        if (path == context.Start.Path)
        {
            return RewriteStartNodeForDeletion(node, path, context);
        }

        if (path == context.End.Path)
        {
            if (context.End.Offset == 0)
            {
                return [node];
            }

            return node.Children;
        }

        var isAncestorOfStart = path.IsAncestorOf(context.Start.Path);
        var isAncestorOfEnd = path.IsAncestorOf(context.End.Path);
        if (isAncestorOfStart || isAncestorOfEnd)
        {
            var clearDelta = node.Delta is not null &&
                path > context.Start.Path &&
                path < context.End.Path;
            var children = RewriteChildrenForDeletion(node.Children, path, context);
            var updated = node;
            if (clearDelta)
            {
                updated = updated.WithDelta(TextDelta.Empty);
            }

            if (!ReferenceEquals(children, node.Children))
            {
                updated = updated.WithChildren(children);
            }

            return ReferenceEquals(updated, node) ? [node] : [updated];
        }

        if (path > context.Start.Path && path < context.End.Path)
        {
            return Array.Empty<Node>();
        }

        return [node];
    }

    private static IReadOnlyList<Node> RewriteStartNodeForDeletion(
        Node node,
        NodePath path,
        DeleteRangeContext context)
    {
        var startOffset = context.Start.Offset;
        var endOffset = context.End.Offset;
        if (endOffset == 0)
        {
            if (startOffset == 0 && !path.IsAncestorOf(context.End.Path))
            {
                return Array.Empty<Node>();
            }

            var prefix = node.Delta!.Slice(0, startOffset);
            var children = RewriteChildrenForDeletion(node.Children, path, context);
            if (NormalizedEquals(prefix, node.Delta) && ReferenceEquals(children, node.Children))
            {
                return [node];
            }

            var updated = node.WithDelta(NormalizeDelta(prefix));
            if (!ReferenceEquals(children, node.Children))
            {
                updated = updated.WithChildren(children);
            }

            return [updated];
        }

        var prefixDelta = node.Delta!.Slice(0, startOffset);
        var merged = ConcatInsertOnly(prefixDelta, context.Suffix);
        var mergedChildren = RewriteChildrenForDeletion(node.Children, path, context);
        if (merged.Equals(node.Delta) && ReferenceEquals(mergedChildren, node.Children))
        {
            return [node];
        }

        var mergedNode = node.WithDelta(NormalizeDelta(merged));
        if (!ReferenceEquals(mergedChildren, node.Children))
        {
            mergedNode = mergedNode.WithChildren(mergedChildren);
        }

        return [mergedNode];
    }

    private static bool NormalizedEquals(TextDelta delta, TextDelta other)
    {
        return NormalizeDelta(delta).Equals(other);
    }

    private static bool TryFindPathById(Node root, string id, out NodePath path)
    {
        if (string.Equals(root.Id, id, StringComparison.Ordinal))
        {
            path = NodePath.Root;
            return true;
        }

        return TryFindPathByIdRecursive(root, NodePath.Root, id, out path);
    }

    private static bool TryFindPathByIdRecursive(Node node, NodePath path, string id, out NodePath result)
    {
        var children = node.Children;
        for (var i = 0; i < children.Count; i++)
        {
            var child = children[i];
            var childPath = path.Append(i);
            if (string.Equals(child.Id, id, StringComparison.Ordinal))
            {
                result = childPath;
                return true;
            }

            if (TryFindPathByIdRecursive(child, childPath, id, out result))
            {
                return true;
            }
        }

        result = default;
        return false;
    }

    private sealed class DeleteRangeContext
    {
        public DeleteRangeContext(DocumentPosition start, DocumentPosition end, TextDelta endDelta)
        {
            Start = start;
            End = end;
            Suffix = end.Offset > 0
                ? endDelta.Slice(end.Offset, endDelta.Length - end.Offset)
                : TextDelta.Empty;
        }

        public DocumentPosition Start { get; }

        public DocumentPosition End { get; }

        public TextDelta Suffix { get; }
    }
}

using System.Text.Json;
using System.Text.Json.Nodes;
using Unieditor.Core.Blocks;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Input;
using Unieditor.Core.Text;

namespace Unieditor.Core.Commands;

/// <summary>
/// Copy, cut and paste commands operating on <see cref="EditorState"/>. Rich clipboard data is
/// a serialized page document trimmed to the selected range using the state's block registry,
/// while plain text is always derived from the same selected text slices so external
/// applications receive a lossless fallback. Paste prefers valid rich data and falls back to
/// plain text when rich JSON is absent or malformed.
/// </summary>
public static class ClipboardCommands
{
    private static readonly IReadOnlyList<Node> EmptyNodes = Array.Empty<Node>();

    private static readonly CharacterShortcutPipeline NoShortcuts = new();

    /// <summary>
    /// Builds a clipboard payload for the current selection, or returns null when the
    /// selection is absent or collapsed so there is nothing selectable to copy.
    /// </summary>
    public static ClipboardPayload? Copy(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return ExtractSelection(state);
    }

    /// <summary>
    /// Copies the current selection and then removes it with a single structural history step.
    /// Returns null without changing the document when there is nothing to cut.
    /// </summary>
    public static ClipboardPayload? Cut(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Selection is not { } selection ||
            !ContentEditablePolicy.IsSelectionStructureContentEditable(state.Document, selection))
        {
            return null;
        }

        var payload = ExtractSelection(state);
        if (payload is null)
        {
            return null;
        }

        return TextEditingCommands.DeleteSelection(state) ? payload : null;
    }

    /// <summary>
    /// Inserts a clipboard payload at the current selection. Valid rich JSON is preferred: a
    /// single childless text block is pasted inline with its run attributes preserved, while
    /// any other block payload replaces the selection and inserts cloned blocks between the
    /// surviving prefix and suffix of the current text block. When rich data is missing or
    /// malformed, normalized plain text is inserted through the text editing commands.
    /// Returns false when the payload is empty or nothing changed.
    /// </summary>
    public static bool Paste(EditorState state, ClipboardPayload? payload)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (payload is null ||
            !ContentEditablePolicy.IsSelectionContentEditable(state.Document, state.Selection))
        {
            return false;
        }

        var plainText = payload.PlainText ?? string.Empty;
        var richJson = payload.RichJson;
        if (string.IsNullOrEmpty(plainText) && string.IsNullOrWhiteSpace(richJson))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(richJson))
        {
            var outcome = TryPasteRich(state, richJson!);
            if (outcome == RichPasteOutcome.Applied)
            {
                return true;
            }

            if (outcome == RichPasteOutcome.NoChange)
            {
                return !string.IsNullOrEmpty(plainText) && PastePlainText(state, plainText);
            }
        }

        return PastePlainText(state, plainText);
    }

    /// <summary>
    /// Extracts selected blocks into a clipboard payload. Text blocks in document order are
    /// trimmed to the selection range and joined with line feeds for the plain-text form;
    /// fully covered non-text blocks are preserved in the rich page document with their
    /// children, while partially intersected non-text blocks only contribute selected
    /// descendant text blocks. Boundary text blocks whose selected slice is empty due to a
    /// zero-width boundary are omitted unless the whole block is covered.
    /// </summary>
    public static ClipboardPayload? ExtractSelection(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var selection = state.Selection;
        if (selection is null || selection.IsCollapsed)
        {
            return null;
        }

        var texts = new List<string>();
        var blocks = CollectChildren(state.Document.Root, NodePath.Root, selection, texts);
        if (blocks.Count == 0)
        {
            return null;
        }

        var plainText = string.Join('\n', texts);
        var page = new Node(BlockTypes.Page, children: blocks);
        var richJson = DocumentJson.Serialize(new Document(page), state.BlockRegistry);
        return new ClipboardPayload(plainText, richJson);
    }

    private enum RichPasteOutcome
    {
        Applied,
        NoChange,
        Invalid,
    }

    private static RichPasteOutcome TryPasteRich(EditorState state, string richJson)
    {
        Document parsed;
        try
        {
            parsed = DocumentJson.Deserialize(richJson, state.BlockRegistry);
        }
        catch (Exception ex) when (ex is FormatException or JsonException or ArgumentException or InvalidOperationException)
        {
            return RichPasteOutcome.Invalid;
        }

        var root = parsed.Root;
        IReadOnlyList<Node> rawBlocks;
        if (string.Equals(root.Type, BlockTypes.Page, StringComparison.Ordinal))
        {
            rawBlocks = root.Children;
        }
        else
        {
            rawBlocks = [root];
        }

        if (rawBlocks.Count == 0)
        {
            return RichPasteOutcome.Invalid;
        }

        var blocks = new List<Node>(rawBlocks.Count);
        foreach (var rawBlock in rawBlocks)
        {
            blocks.Add(NormalizePastedNode(rawBlock, state.BlockRegistry));
        }

        var single = blocks.Count == 1 ? blocks[0] : null;
        if (single is not null &&
            state.BlockRegistry.Get(single.Type).IsTextBlock &&
            single.Delta is not null &&
            single.Children.Count == 0 &&
            CanPasteInlineAtSelection(state))
        {
            return PasteInline(state, single.Delta);
        }

        return PasteBlocks(state, blocks);
    }

    private static bool CanPasteInlineAtSelection(EditorState state)
    {
        var selection = state.Selection;
        if (selection is null)
        {
            return false;
        }

        if (!selection.IsCollapsed)
        {
            return true;
        }

        return DocumentText.TryGetTextBlock(state.Document, selection.Start.Path, out _);
    }

    private static RichPasteOutcome PasteInline(EditorState state, TextDelta sourceDelta)
    {
        var selection = state.Selection;
        if (selection is null)
        {
            return RichPasteOutcome.NoChange;
        }

        if (!selection.IsCollapsed &&
            selection.Start.Path != selection.End.Path &&
            !ContentEditablePolicy.IsSelectionStructureContentEditable(state.Document, selection))
        {
            return RichPasteOutcome.NoChange;
        }

        var transaction = state.CreateTransaction();
        DocumentPosition target;
        if (!selection.IsCollapsed)
        {
            if (!TextEditingCommands.DeleteRange(transaction, selection.Start, selection.End, out target))
            {
                return RichPasteOutcome.NoChange;
            }
        }
        else
        {
            if (!DocumentText.TryGetTextBlock(transaction.Document, selection.Start.Path, out var caretBlock))
            {
                return RichPasteOutcome.NoChange;
            }

            target = new DocumentPosition(
                selection.Start.Path,
                Math.Clamp(selection.Start.Offset, 0, caretBlock.Node.Delta!.Length));
        }

        if (!DocumentText.TryGetTextBlock(transaction.Document, target.Path, out var block))
        {
            return RichPasteOutcome.NoChange;
        }

        var pastedDelta = ToInsertOnly(sourceDelta);
        var baseDelta = block.Node.Delta!;
        var offset = Math.Clamp(target.Offset, 0, baseDelta.Length);
        var merged = baseDelta.Compose(BuildInsertChange(offset, pastedDelta));
        transaction.SetDelta(target.Path, NormalizeDelta(merged));
        var caret = new DocumentPosition(target.Path, offset + pastedDelta.Length);
        transaction.SetSelection(DocumentSelection.Collapsed(caret));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction) ? RichPasteOutcome.Applied : RichPasteOutcome.NoChange;
    }

    private static RichPasteOutcome PasteBlocks(EditorState state, IReadOnlyList<Node> blocks)
    {
        var cloned = CloneBlocks(blocks);
        if (cloned.Count == 0)
        {
            return RichPasteOutcome.NoChange;
        }

        var selection = state.Selection;
        if (selection is null)
        {
            if (!ContentEditablePolicy.IsPageContentEditable(state.Document))
            {
                return RichPasteOutcome.NoChange;
            }
        }
        else if (!ContentEditablePolicy.IsSelectionStructureContentEditable(state.Document, selection) ||
            !ContentEditablePolicy.IsParentContentEditable(state.Document, selection.Start.Path))
        {
            return RichPasteOutcome.NoChange;
        }

        var transaction = state.CreateTransaction();
        DocumentPosition? target = null;
        if (selection is not null)
        {
            if (!selection.IsCollapsed)
            {
                if (!TextEditingCommands.DeleteRange(transaction, selection.Start, selection.End, out var caret))
                {
                    return RichPasteOutcome.NoChange;
                }

                target = caret;
            }
            else
            {
                target = selection.Start;
            }
        }

        NodePath insertionParent;
        var insertionBaseIndex = 0;
        var hasSuffix = false;
        NodePath? suffixPath = null;

        if (target.HasValue &&
            DocumentText.TryGetTextBlock(transaction.Document, target.Value.Path, out var block))
        {
            var node = block.Node;
            var delta = node.Delta!;
            var offset = Math.Clamp(target.Value.Offset, 0, delta.Length);
            var parentPath = target.Value.Path.Parent!.Value;
            var index = target.Value.Path.Segments[^1];
            insertionParent = parentPath;
            if (offset == 0)
            {
                if (delta.Length == 0 && node.Children.Count == 0)
                {
                    transaction.ReplaceChildren(parentPath, index, 1, cloned);
                    insertionBaseIndex = index;
                }
                else
                {
                    transaction.InsertChildren(parentPath, index, cloned);
                    insertionBaseIndex = index;
                }
            }
            else if (offset == delta.Length)
            {
                transaction.InsertChildren(parentPath, index + 1, cloned);
                insertionBaseIndex = index + 1;
            }
            else
            {
                var prefix = NormalizeDelta(delta.Slice(0, offset));
                var suffixDelta = delta.Slice(offset, delta.Length - offset);
                if (!prefix.Equals(delta))
                {
                    transaction.SetNode(target.Value.Path, node.WithDelta(prefix));
                }

                var suffixNode = CreateSuffixNode(state.BlockRegistry, node, suffixDelta);
                var replacement = new List<Node>(cloned.Count + 1);
                replacement.AddRange(cloned);
                replacement.Add(suffixNode);
                transaction.InsertChildren(parentPath, index + 1, replacement);
                insertionBaseIndex = index + 1;
                hasSuffix = true;
                suffixPath = parentPath.Append(index + 1 + cloned.Count);
            }
        }
        else if (target.HasValue &&
            !target.Value.Path.IsRoot &&
            transaction.Document.TryGetNode(target.Value.Path, out _))
        {
            var path = target.Value.Path;
            var parentPath = path.Parent!.Value;
            var index = path.Segments[^1];
            transaction.InsertChildren(parentPath, index + 1, cloned);
            insertionParent = parentPath;
            insertionBaseIndex = index + 1;
        }
        else
        {
            var root = transaction.Document.Root;
            transaction.InsertChildren(NodePath.Root, root.Children.Count, cloned);
            insertionParent = NodePath.Root;
            insertionBaseIndex = root.Children.Count;
        }

        if (TryFindPasteCaret(
                transaction.Document,
                cloned,
                insertionParent,
                insertionBaseIndex,
                hasSuffix,
                suffixPath,
                out var pasteCaret))
        {
            transaction.SetSelection(DocumentSelection.Collapsed(pasteCaret));
        }
        else
        {
            transaction.SetSelection(null);
        }

        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction) ? RichPasteOutcome.Applied : RichPasteOutcome.NoChange;
    }

    private static bool PastePlainText(EditorState state, string plainText)
    {
        var normalized = plainText.Replace("\r\n", "\n").Replace('\r', '\n');
        if (normalized.Length == 0)
        {
            return false;
        }

        return normalized.IndexOf('\n') >= 0
            ? TextEditingCommands.InsertMultilineText(state, normalized)
            : TextEditingCommands.InsertText(state, normalized, NoShortcuts);
    }

    private static Node NormalizePastedNode(Node node, BlockRegistry registry)
    {
        var definition = registry.Get(node.Type);
        var delta = definition.IsTextBlock ? node.Delta ?? TextDelta.Empty : node.Delta;
        var children = node.Children;
        List<Node>? normalizedChildren = null;
        for (var i = 0; i < children.Count; i++)
        {
            var normalized = NormalizePastedNode(children[i], registry);
            if (ReferenceEquals(normalized, children[i]) && normalizedChildren is null)
            {
                continue;
            }

            if (normalizedChildren is null)
            {
                normalizedChildren = new List<Node>(children.Count);
                for (var j = 0; j < i; j++)
                {
                    normalizedChildren.Add(children[j]);
                }
            }

            normalizedChildren.Add(normalized);
        }

        if (ReferenceEquals(delta, node.Delta) && normalizedChildren is null)
        {
            return node;
        }

        var result = node;
        if (!ReferenceEquals(delta, node.Delta))
        {
            result = result.WithDelta(delta);
        }

        if (normalizedChildren is not null)
        {
            result = result.WithChildren(normalizedChildren);
        }

        return result;
    }

    private static List<Node> CloneBlocks(IReadOnlyList<Node> blocks)
    {
        var result = new List<Node>(blocks.Count);
        foreach (var block in blocks)
        {
            result.Add(block.CloneWithNewIds());
        }

        return result;
    }

    private static Node CreateSuffixNode(BlockRegistry registry, Node source, TextDelta suffix)
    {
        var definition = registry.Get(source.Type);
        var continuationType = definition.ContinuationType ?? source.Type;
        var continuationDefinition = registry.Get(continuationType);
        var attributes = source.Attributes;
        if (!string.Equals(continuationType, source.Type, StringComparison.Ordinal))
        {
            attributes = attributes.Remove(AttributeKeys.Level).Remove(AttributeKeys.Checked);
        }

        if (definition.IsChecklist || continuationDefinition.IsChecklist)
        {
            attributes = attributes.Set(AttributeKeys.Checked, JsonValue.Create(false));
        }

        return new Node(continuationType, attributes, NormalizeDelta(suffix));
    }

    private static TextDelta ToInsertOnly(TextDelta delta)
    {
        if (delta.IsInsertOnly)
        {
            return delta;
        }

        var operations = new List<TextOperation>();
        foreach (var run in delta.Runs)
        {
            operations.Add(new TextInsert(run.Text, run.Attributes));
        }

        return TextDelta.FromOperations(operations);
    }

    private static TextDelta BuildInsertChange(int offset, TextDelta insertDelta)
    {
        var operations = new List<TextOperation>(insertDelta.Operations.Count + 1);
        if (offset > 0)
        {
            operations.Add(new TextRetain(offset));
        }

        foreach (var operation in insertDelta.Operations)
        {
            if (operation is TextInsert)
            {
                operations.Add(operation);
            }
        }

        if (operations.Count == 0 || (operations.Count == 1 && operations[0] is TextRetain))
        {
            return TextDelta.Empty;
        }

        return TextDelta.FromOperations(operations);
    }

    private static TextDelta NormalizeDelta(TextDelta delta)
    {
        return delta.IsEmpty ? TextDelta.Empty : delta;
    }

    private static bool TryFindPasteCaret(
        Document document,
        IReadOnlyList<Node> insertedBlocks,
        NodePath parentPath,
        int baseIndex,
        bool hasSuffix,
        NodePath? suffixPath,
        out DocumentPosition caret)
    {
        for (var blockIndex = insertedBlocks.Count - 1; blockIndex >= 0; blockIndex--)
        {
            var relative = new List<int>();
            if (!TryFindLastTextNode(insertedBlocks[blockIndex], relative, out _))
            {
                continue;
            }

            var path = parentPath.Append(baseIndex + blockIndex);
            foreach (var segment in relative)
            {
                path = path.Append(segment);
            }

            if (document.TryGetNode(path, out var textNode) && textNode is not null && textNode.Delta is not null)
            {
                caret = new DocumentPosition(path, textNode.Delta.Length);
                return true;
            }
        }

        if (hasSuffix && suffixPath.HasValue)
        {
            caret = new DocumentPosition(suffixPath.Value, 0);
            return true;
        }

        var lastInsertedPath = parentPath.Append(baseIndex + insertedBlocks.Count - 1);
        DocumentNode? next = null;
        DocumentNode? previous = null;
        foreach (var entry in document.Enumerate())
        {
            if (entry.Path.IsRoot || entry.Node.Delta is null)
            {
                continue;
            }

            if (entry.Path > lastInsertedPath)
            {
                next = entry;
                break;
            }

            previous = entry;
        }

        if (next is not null)
        {
            caret = new DocumentPosition(next.Path, 0);
            return true;
        }

        if (previous is not null)
        {
            caret = new DocumentPosition(previous.Path, previous.Node.Delta!.Length);
            return true;
        }

        caret = default;
        return false;
    }

    private static bool TryFindLastTextNode(Node node, List<int> relativePath, out Node? result)
    {
        var children = node.Children;
        for (var i = children.Count - 1; i >= 0; i--)
        {
            var nested = new List<int>();
            if (TryFindLastTextNode(children[i], nested, out result))
            {
                relativePath.Add(i);
                relativePath.AddRange(nested);
                return true;
            }
        }

        if (node.Delta is not null)
        {
            result = node;
            return true;
        }

        result = null;
        return false;
    }

    private static IReadOnlyList<Node> CollectChildren(
        Node container,
        NodePath containerPath,
        DocumentSelection selection,
        List<string> texts)
    {
        List<Node>? result = null;
        var children = container.Children;
        for (var i = 0; i < children.Count; i++)
        {
            var childPath = containerPath.Append(i);
            if (!SubtreeIntersects(childPath, selection))
            {
                continue;
            }

            var selected = CollectNode(children[i], childPath, selection, texts);
            if (selected.Count == 0)
            {
                continue;
            }

            result ??= new List<Node>();
            result.AddRange(selected);
        }

        return result is null ? EmptyNodes : result;
    }

    private static IReadOnlyList<Node> CollectNode(
        Node node,
        NodePath path,
        DocumentSelection selection,
        List<string> texts)
    {
        if (!SubtreeIntersects(path, selection))
        {
            return EmptyNodes;
        }

        if (node.Delta is not null)
        {
            if (!TryGetSelectedTextDelta(node, path, selection, out var trimmedDelta, out var plainText))
            {
                return CollectChildren(node, path, selection, texts);
            }

            texts.Add(plainText);
            var selectedChildren = CollectChildren(node, path, selection, texts);
            var updated = node.WithDelta(trimmedDelta).WithChildren(selectedChildren);
            return [updated];
        }

        if (IsNonTextFullyCovered(path, selection))
        {
            CollectAllTexts(node, texts);
            return [node];
        }

        return CollectChildren(node, path, selection, texts);
    }

    private static bool SubtreeIntersects(NodePath path, DocumentSelection selection)
    {
        if (path > selection.End.Path)
        {
            return false;
        }

        if (path >= selection.Start.Path)
        {
            return true;
        }

        return path.IsAncestorOf(selection.Start.Path) || path.IsAncestorOf(selection.End.Path);
    }

    private static bool TryGetSelectedTextDelta(
        Node node,
        NodePath path,
        DocumentSelection selection,
        out TextDelta trimmedDelta,
        out string plainText)
    {
        trimmedDelta = TextDelta.Empty;
        plainText = string.Empty;
        if (path < selection.Start.Path || path > selection.End.Path)
        {
            return false;
        }

        var delta = node.Delta!;
        var startOffset = path == selection.Start.Path
            ? Math.Clamp(selection.Start.Offset, 0, delta.Length)
            : 0;
        var endOffset = path == selection.End.Path
            ? Math.Clamp(selection.End.Offset, 0, delta.Length)
            : delta.Length;
        if (endOffset < startOffset)
        {
            endOffset = startOffset;
        }

        var length = endOffset - startOffset;
        var fullyCovered = startOffset == 0 && endOffset == delta.Length;
        if (length == 0 && !fullyCovered)
        {
            return false;
        }

        trimmedDelta = length == 0 ? TextDelta.Empty : delta.Slice(startOffset, length);
        plainText = InlineMathFormat.ToPlainText(trimmedDelta);
        return true;
    }

    private static bool IsNonTextFullyCovered(NodePath path, DocumentSelection selection)
    {
        if (path <= selection.Start.Path || path >= selection.End.Path)
        {
            return false;
        }

        return !path.IsAncestorOf(selection.End.Path);
    }

    private static void CollectAllTexts(Node node, List<string> texts)
    {
        if (node.Delta is not null)
        {
            texts.Add(InlineMathFormat.ToPlainText(node.Delta));
        }

        foreach (var child in node.Children)
        {
            CollectAllTexts(child, texts);
        }
    }
}

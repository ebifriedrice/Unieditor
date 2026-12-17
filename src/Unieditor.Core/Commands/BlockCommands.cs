using Unieditor.Core.Blocks;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;

namespace Unieditor.Core.Commands;

/// <summary>
/// Block-level commands for converting text blocks, toggling checklist state and moving
/// sibling blocks in or out one level. Conversions and toggles leave the document structure
/// and selection untouched, while indentation and outdentation move whole subtrees and remap
/// selection endpoints to the blocks' new paths so offsets survive the move. Every successful
/// command records one structural undo step.
/// </summary>
public static class BlockCommands
{
    private const int MinHeadingLevel = 1;
    private const int MaxHeadingLevel = 6;

    /// <summary>
    /// Converts every text block intersected by the selection (or the caret block) to
    /// <paramref name="type"/>. The target must be a registered text block. Node ids, deltas,
    /// children and unknown attributes are preserved; heading conversions set the level (1 by
    /// default, validated to 1..6), leaving heading removes the level, checklist targets keep
    /// or initialize <c>checked</c>, and other conversions remove <c>checked</c>. If the target
    /// definition disallows children while any selected block has children the whole command
    /// is rejected as a no-op. Selection is unchanged.
    /// </summary>
    public static bool SetBlockType(EditorState state, string type, int? headingLevel = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(type);
        if (!TryResolveConversionTarget(state, type, headingLevel, out var targetDefinition, out var level))
        {
            return false;
        }

        var isHeading = level.HasValue;
        var selection = state.Selection;
        if (selection is null ||
            !ContentEditablePolicy.IsSelectionContentEditable(state.Document, selection))
        {
            return false;
        }

        var slices = DocumentText.GetSelectionSlices(state.Document, selection);
        if (slices.Count == 0)
        {
            return false;
        }

        if (!targetDefinition.AllowsChildren)
        {
            foreach (var slice in slices)
            {
                if (slice.Node.Children.Count > 0)
                {
                    return false;
                }
            }
        }

        var transaction = state.CreateTransaction();
        var changed = false;
        foreach (var slice in slices)
        {
            var node = transaction.Document.GetNode(slice.Path);
            var attributes = ConvertBlockAttributes(node.Attributes, targetDefinition, isHeading, level);
            if (string.Equals(node.Type, type, StringComparison.Ordinal) &&
                attributes.Equals(node.Attributes))
            {
                continue;
            }

            var converted = node.WithType(type).WithAttributes(attributes);
            transaction.SetNode(slice.Path, converted);
            changed = true;
        }

        if (!changed)
        {
            return false;
        }

        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Converts the text block at <paramref name="path"/> to <paramref name="type"/> using the
    /// same target validation and attribute rules as <see cref="SetBlockType"/>. The node id,
    /// delta, children and unrelated attributes are preserved; heading targets set or validate
    /// the level (1..6, default 1), checklist targets keep or initialize <c>checked</c>, and
    /// other conversions remove level and checked. Non-text source or target blocks, missing
    /// paths and targets that disallow children when the block has children are rejected
    /// without recording history. Selection is left unchanged (clamped by the state).
    /// </summary>
    public static bool SetBlockTypeAt(EditorState state, NodePath path, string type, int? headingLevel = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(type);
        if (!TryResolveConversionTarget(state, type, headingLevel, out var targetDefinition, out var level))
        {
            return false;
        }

        if (path.IsRoot ||
            !state.Document.TryGetNode(path, out var node) ||
            node is null ||
            node.Delta is null ||
            !ContentEditablePolicy.IsContentEditable(state.Document, path))
        {
            return false;
        }

        if (!targetDefinition.AllowsChildren && node.Children.Count > 0)
        {
            return false;
        }

        var isHeading = level.HasValue;
        var attributes = ConvertBlockAttributes(node.Attributes, targetDefinition, isHeading, level);
        if (string.Equals(node.Type, type, StringComparison.Ordinal) &&
            attributes.Equals(node.Attributes))
        {
            return false;
        }

        var transaction = state.CreateTransaction();
        transaction.SetNode(path, node.WithType(type).WithAttributes(attributes));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Sets or clears the page root's explicit <c>contenteditable</c> attribute. Setting it
    /// false makes the whole page non-editable unless a descendant explicitly opts back in;
    /// setting it true removes the root attribute so the default editable state applies. The
    /// root id, children and unrelated attributes are preserved, selection and pending marks
    /// are kept, and the change records one structural undo step. Returns false when the page
    /// is already effectively in the requested state.
    /// </summary>
    public static bool SetPageContentEditable(EditorState state, bool contentEditable)
    {
        ArgumentNullException.ThrowIfNull(state);
        var root = state.Document.Root;
        var current = ContentEditablePolicy.IsPageContentEditable(state.Document, editorEditable: true);
        if (current == contentEditable)
        {
            return false;
        }

        var attributes = contentEditable
            ? root.Attributes.Remove(AttributeKeys.ContentEditable)
            : root.Attributes.Set(AttributeKeys.ContentEditable, AttributeValue.From(false));
        var transaction = state.CreateTransaction();
        transaction.SetNode(NodePath.Root, root.WithAttributes(attributes));
        transaction.SetPendingMarks(state.PendingMarks);
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Sets the block at <paramref name="path"/> to editable or non-editable using the
    /// nearest-explicit-attribute model. Making a block non-editable writes an explicit
    /// <c>contenteditable=false</c>. Making it editable removes its explicit false marker when
    /// the parent is editable, or writes an explicit <c>contenteditable=true</c> override when
    /// the parent is non-editable. Node ids, delta, children, unrelated attributes, selection
    /// and pending marks are preserved and the change records one structural undo step.
    /// Returns false for the root, missing paths or when the effective state is already the
    /// requested one.
    /// </summary>
    public static bool SetBlockContentEditable(EditorState state, NodePath path, bool contentEditable)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (path.IsRoot ||
            !state.Document.TryGetNode(path, out var node) ||
            node is null)
        {
            return false;
        }

        var current = ContentEditablePolicy.IsContentEditable(state.Document, path, editorEditable: true);
        if (current == contentEditable)
        {
            return false;
        }

        Attributes attributes;
        if (!contentEditable)
        {
            attributes = node.Attributes.Set(AttributeKeys.ContentEditable, AttributeValue.From(false));
        }
        else if (ContentEditablePolicy.IsParentContentEditable(state.Document, path, editorEditable: true))
        {
            attributes = node.Attributes.Remove(AttributeKeys.ContentEditable);
        }
        else
        {
            attributes = node.Attributes.Set(AttributeKeys.ContentEditable, AttributeValue.From(true));
        }

        var transaction = state.CreateTransaction();
        transaction.SetNode(path, node.WithAttributes(attributes));
        transaction.SetPendingMarks(state.PendingMarks);
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Flips the effective editability of the block at <paramref name="path"/> through
    /// <see cref="SetBlockContentEditable"/>. Returns false for the root or a missing path.
    /// </summary>
    public static bool ToggleBlockContentEditable(EditorState state, NodePath path)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (path.IsRoot ||
            !state.Document.TryGetNode(path, out _))
        {
            return false;
        }

        var current = ContentEditablePolicy.IsContentEditable(state.Document, path, editorEditable: true);
        return SetBlockContentEditable(state, path, !current);
    }

    /// <summary>
    /// Returns whether <paramref name="path"/> addresses a text block whose registered
    /// definition is a checklist.
    /// </summary>
    public static bool CanToggleTodo(EditorState state, NodePath path)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (path.IsRoot ||
            !state.Document.TryGetNode(path, out var node) ||
            node is null ||
            node.Delta is null)
        {
            return false;
        }

        return state.BlockRegistry.TryGet(node.Type, out var definition) && definition.IsChecklist;
    }

    /// <summary>
    /// Flips the <c>checked</c> attribute of a checklist text block. A missing attribute is
    /// treated as unchecked before flipping, and the delta, children, unknown attributes and
    /// selection are preserved. Records a structural undo step.
    /// </summary>
    public static bool ToggleTodo(EditorState state, NodePath path)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!CanToggleTodo(state, path) ||
            !ContentEditablePolicy.IsContentEditable(state.Document, path))
        {
            return false;
        }

        var node = state.Document.GetNode(path);
        var current = node.Attributes.GetBool(AttributeKeys.Checked, false);
        var updated = node.WithAttributes(
            node.Attributes.Set(AttributeKeys.Checked, AttributeValue.From(!current)));
        var transaction = state.CreateTransaction();
        transaction.SetNode(path, updated);
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Returns whether the current selection can be indented: its leading contiguous run of
    /// selected text blocks sharing the first block's parent must all be indentable, the first
    /// block must have a previous sibling, and that sibling must be a registered text block.
    /// </summary>
    public static bool CanIndent(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return TryGetIndentableRun(state, out var run) && CanIndentRun(state, run);
    }

    /// <summary>
    /// Indents the selected sibling run under its previous sibling. The selected blocks keep
    /// their order, ids, deltas and children, and are appended after any children the previous
    /// sibling already has. Selection endpoints are remapped to the moved blocks (or their
    /// descendants) and to any old-parent siblings shifted by the removal, preserving offsets.
    /// </summary>
    public static bool Indent(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!TryGetIndentableRun(state, out var run) || !CanIndentRun(state, run))
        {
            return false;
        }

        var selection = state.Selection!;
        var parent = state.Document.GetNode(run.ParentPath);
        var previousIndex = run.FirstIndex - 1;
        var previous = parent.Children[previousIndex];
        var previousPath = run.ParentPath.Append(previousIndex);
        var previousChildCount = previous.Children.Count;
        var count = run.Slices.Count;

        var transaction = state.CreateTransaction();
        var removed = transaction.RemoveChildren(run.ParentPath, run.FirstIndex, count);
        transaction.InsertChildren(previousPath, previousChildCount, removed);

        var newStartPath = MapIndentPath(
            selection.Start.Path,
            run.ParentPath,
            run.FirstIndex,
            count,
            previousPath,
            previousChildCount);
        var newEndPath = MapIndentPath(
            selection.End.Path,
            run.ParentPath,
            run.FirstIndex,
            count,
            previousPath,
            previousChildCount);
        transaction.SetSelection(new DocumentSelection(
            new DocumentPosition(newStartPath, selection.Start.Offset),
            new DocumentPosition(newEndPath, selection.End.Offset)));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Returns whether the current selection can be outdented: its leading contiguous run of
    /// selected text blocks sharing the first block's parent must all be indentable, and that
    /// parent must not be the page root.
    /// </summary>
    public static bool CanOutdent(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return TryGetIndentableRun(state, out var run) && CanOutdentRun(state, run);
    }

    /// <summary>
    /// Outdents the selected sibling run from its parent to the parent's parent, inserting the
    /// blocks immediately after the parent in original order. Subtrees move with their blocks,
    /// remaining siblings keep their relative order, and selection endpoints are remapped to
    /// moved blocks, shifted old-parent siblings or shifted grandparent siblings while keeping
    /// offsets intact.
    /// </summary>
    public static bool Outdent(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!TryGetIndentableRun(state, out var run) || !CanOutdentRun(state, run))
        {
            return false;
        }

        var selection = state.Selection!;
        var parentPath = run.ParentPath;
        var grandparentPath = parentPath.Parent!.Value;
        var parentIndex = parentPath.Segments[^1];
        var count = run.Slices.Count;

        var transaction = state.CreateTransaction();
        var removed = transaction.RemoveChildren(parentPath, run.FirstIndex, count);
        transaction.InsertChildren(grandparentPath, parentIndex + 1, removed);

        var newStartPath = MapOutdentPath(
            selection.Start.Path,
            parentPath,
            run.FirstIndex,
            count,
            grandparentPath,
            parentIndex);
        var newEndPath = MapOutdentPath(
            selection.End.Path,
            parentPath,
            run.FirstIndex,
            count,
            grandparentPath,
            parentIndex);
        transaction.SetSelection(new DocumentSelection(
            new DocumentPosition(newStartPath, selection.Start.Offset),
            new DocumentPosition(newEndPath, selection.End.Offset)));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Inserts a new block of <paramref name="type"/> immediately before the block at
    /// <paramref name="anchorPath"/> in the same parent and returns the new block's path, or
    /// null when the anchor is the root or does not exist. Text blocks receive
    /// <paramref name="delta"/> (or an empty delta when omitted) and non-text blocks ignore
    /// it. Selection moves to the start of the first text block at or after the new block;
    /// when no text block follows, an empty paragraph is appended after the new block and
    /// selected so the caret always has a home. Records one structural undo step.
    /// </summary>
    public static NodePath? InsertBlockBefore(
        EditorState state,
        NodePath anchorPath,
        string type,
        Attributes? attributes = null,
        TextDelta? delta = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        if (string.Equals(type, BlockTypes.Table, StringComparison.Ordinal))
        {
            return TableCommands.InsertTable(state, anchorPath: anchorPath, before: true);
        }

        if (anchorPath.IsRoot ||
            !state.Document.TryGetNode(anchorPath, out var anchor) ||
            anchor is null ||
            !ContentEditablePolicy.IsContentEditable(state.Document, anchorPath) ||
            !ContentEditablePolicy.IsParentContentEditable(state.Document, anchorPath))
        {
            return null;
        }

        var definition = state.BlockRegistry.Get(type);
        var transaction = state.CreateTransaction();
        var parentPath = anchorPath.Parent!.Value;
        var index = anchorPath.Segments[^1];
        var node = CreateBlock(definition, attributes, delta);
        transaction.InsertChildren(parentPath, index, node);
        var newPath = parentPath.Append(index);
        var caret = EnsureSelectionPosition(transaction, newPath);
        transaction.SetSelection(DocumentSelection.Collapsed(caret));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction) ? newPath : null;
    }

    /// <summary>
    /// Inserts a new block of <paramref name="type"/> immediately after the block at
    /// <paramref name="anchorPath"/> and returns the new block's path, or null when the anchor
    /// is the root or does not exist. Text blocks receive <paramref name="delta"/> (or an empty
    /// delta when omitted) and non-text blocks ignore it. Selection moves to the start of the
    /// first text block at or after the new block; when no text block follows, an empty
    /// paragraph is appended after the new block and selected so the caret always has a home.
    /// </summary>
    public static NodePath? InsertBlockAfter(
        EditorState state,
        NodePath anchorPath,
        string type,
        Attributes? attributes = null,
        TextDelta? delta = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        if (string.Equals(type, BlockTypes.Table, StringComparison.Ordinal))
        {
            return TableCommands.InsertTable(state, anchorPath: anchorPath);
        }

        if (anchorPath.IsRoot ||
            !state.Document.TryGetNode(anchorPath, out var anchor) ||
            anchor is null ||
            !ContentEditablePolicy.IsContentEditable(state.Document, anchorPath) ||
            !ContentEditablePolicy.IsParentContentEditable(state.Document, anchorPath))
        {
            return null;
        }

        var definition = state.BlockRegistry.Get(type);
        var transaction = state.CreateTransaction();
        var parentPath = anchorPath.Parent!.Value;
        var index = anchorPath.Segments[^1];
        var node = CreateBlock(definition, attributes, delta);
        transaction.InsertChildren(parentPath, index + 1, node);
        var newPath = parentPath.Append(index + 1);
        var caret = EnsureSelectionPosition(transaction, newPath);
        transaction.SetSelection(DocumentSelection.Collapsed(caret));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction) ? newPath : null;
    }

    /// <summary>
    /// Inserts a block of <paramref name="type"/> at an explicit document anchor. When
    /// <paramref name="replaceEmptyParagraph"/> is true, <paramref name="before"/> is false and
    /// the anchor addresses an empty plain paragraph, that paragraph is replaced in place so
    /// dropping a file onto a blank line does not leave an extra blank behind; otherwise the
    /// block is inserted immediately before or after the anchor. Text targets select the start
    /// of the new block, while non-text targets ensure a following empty paragraph and place
    /// the caret in it so typing continues outside the media block. Returns the inserted
    /// block's path, or null when the anchor is the root or does not exist. Records one
    /// structural undo step.
    /// </summary>
    public static NodePath? InsertBlockAtAnchor(
        EditorState state,
        NodePath anchorPath,
        string type,
        Attributes? attributes = null,
        bool before = false,
        bool replaceEmptyParagraph = true)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        if (anchorPath.IsRoot ||
            !state.Document.TryGetNode(anchorPath, out var anchor) ||
            anchor is null ||
            !ContentEditablePolicy.IsContentEditable(state.Document, anchorPath) ||
            !ContentEditablePolicy.IsParentContentEditable(state.Document, anchorPath))
        {
            return null;
        }

        var definition = state.BlockRegistry.Get(type);
        var transaction = state.CreateTransaction();
        NodePath blockPath;
        if (!before &&
            replaceEmptyParagraph &&
            IsEmptyPlainParagraph(anchor) &&
            !string.Equals(type, BlockTypes.Paragraph, StringComparison.Ordinal))
        {
            transaction.SetNode(
                anchorPath,
                CreateBlock(definition, attributes, delta: null).WithId(anchor.Id));
            blockPath = anchorPath;
        }
        else
        {
            var parentPath = anchorPath.Parent!.Value;
            var index = anchorPath.Segments[^1];
            var insertIndex = before ? index : index + 1;
            transaction.InsertChildren(parentPath, insertIndex, CreateBlock(definition, attributes, delta: null));
            blockPath = parentPath.Append(insertIndex);
        }

        DocumentPosition caret;
        if (definition.IsTextBlock)
        {
            caret = new DocumentPosition(blockPath, 0);
        }
        else
        {
            caret = new DocumentPosition(EnsureFollowingParagraph(transaction, blockPath), 0);
        }

        transaction.SetSelection(DocumentSelection.Collapsed(caret));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction) ? blockPath : null;
    }

    /// <summary>
    /// Inserts a block at the current caret block, replacing an empty plain paragraph in place
    /// when the target is not itself a paragraph and inserting after the caret block otherwise.
    /// Text targets select the start of the new block; non-text targets ensure a following empty
    /// paragraph and place the caret in it so typing continues outside the container. Returns the
    /// inserted block's path, or null when there is no usable caret block.
    /// </summary>
    public static NodePath? InsertBlockAtSelection(
        EditorState state,
        string type,
        Attributes? attributes = null,
        TextDelta? delta = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        if (string.Equals(type, BlockTypes.Table, StringComparison.Ordinal))
        {
            return TableCommands.InsertTable(state);
        }

        var selection = state.Selection;
        if (selection is null ||
            !ContentEditablePolicy.IsSelectionContentEditable(state.Document, selection))
        {
            return null;
        }

        var caretPath = selection.Start.Path;
        if (caretPath.IsRoot ||
            !state.Document.TryGetNode(caretPath, out var current) ||
            current is null ||
            !ContentEditablePolicy.IsParentContentEditable(state.Document, caretPath))
        {
            return null;
        }

        var definition = state.BlockRegistry.Get(type);
        var transaction = state.CreateTransaction();
        NodePath blockPath;
        if (IsEmptyPlainParagraph(current) &&
            !string.Equals(type, BlockTypes.Paragraph, StringComparison.Ordinal))
        {
            transaction.SetNode(caretPath, CreateBlock(definition, attributes, delta));
            blockPath = caretPath;
        }
        else
        {
            var parentPath = caretPath.Parent!.Value;
            var index = caretPath.Segments[^1];
            transaction.InsertChildren(parentPath, index + 1, CreateBlock(definition, attributes, delta));
            blockPath = parentPath.Append(index + 1);
        }

        DocumentPosition caret;
        if (definition.IsTextBlock)
        {
            caret = new DocumentPosition(blockPath, 0);
        }
        else
        {
            caret = new DocumentPosition(EnsureFollowingParagraph(transaction, blockPath), 0);
        }

        transaction.SetSelection(DocumentSelection.Collapsed(caret));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction) ? blockPath : null;
    }

    /// <summary>
    /// Inserts an equal-width <c>column_list</c> containing <paramref name="columnCount"/>
    /// <c>column</c> containers, each holding one empty paragraph. When <paramref name="anchorPath"/>
    /// is supplied the column list is inserted immediately after that block; otherwise it is
    /// placed at the current caret block, replacing an empty plain paragraph in place or
    /// inserting after the caret block. Selection moves to the first cell paragraph. Column
    /// counts outside 2..5 are rejected with <see cref="ArgumentOutOfRangeException"/>. Returns
    /// the column list path, or null when the anchor or caret block is unusable.
    /// </summary>
    public static NodePath? InsertColumns(
        EditorState state,
        int columnCount = 2,
        NodePath? anchorPath = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (columnCount < 2 || columnCount > 5)
        {
            throw new ArgumentOutOfRangeException(
                nameof(columnCount),
                columnCount,
                "Column count must be between 2 and 5.");
        }

        var columnList = CreateColumnList(columnCount);
        var transaction = state.CreateTransaction();
        NodePath listPath;
        if (anchorPath.HasValue)
        {
            var anchorPathValue = anchorPath.Value;
            if (anchorPathValue.IsRoot ||
                !state.Document.TryGetNode(anchorPathValue, out var anchor) ||
                anchor is null ||
                !ContentEditablePolicy.IsContentEditable(state.Document, anchorPathValue) ||
                !ContentEditablePolicy.IsParentContentEditable(state.Document, anchorPathValue))
            {
                return null;
            }

            var parentPath = anchorPathValue.Parent!.Value;
            var anchorIndex = anchorPathValue.Segments[^1];
            transaction.InsertChildren(parentPath, anchorIndex + 1, columnList);
            listPath = parentPath.Append(anchorIndex + 1);
        }
        else
        {
            var selection = state.Selection;
            if (selection is null ||
                !ContentEditablePolicy.IsSelectionContentEditable(state.Document, selection))
            {
                return null;
            }

            var caretPath = selection.Start.Path;
            if (caretPath.IsRoot ||
                !state.Document.TryGetNode(caretPath, out var current) ||
                current is null ||
                !ContentEditablePolicy.IsParentContentEditable(state.Document, caretPath))
            {
                return null;
            }

            if (IsEmptyPlainParagraph(current))
            {
                transaction.SetNode(caretPath, columnList);
                listPath = caretPath;
            }
            else
            {
                var parentPath = caretPath.Parent!.Value;
                var index = caretPath.Segments[^1];
                transaction.InsertChildren(parentPath, index + 1, columnList);
                listPath = parentPath.Append(index + 1);
            }
        }

        var firstCellPath = listPath.Append(0).Append(0);
        transaction.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(firstCellPath, 0)));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction) ? listPath : null;
    }

    /// <summary>
    /// Moves the subtree rooted at <paramref name="sourcePath"/> immediately before or after
    /// the block at <paramref name="targetPath"/>; the parents may differ. The moved subtree is
    /// inserted with its existing node identities and children, preserving sibling order.
    /// Root, missing and identical paths, targets inside the source subtree and moves that
    /// leave the block in its current position are rejected without recording history. When
    /// the old parent is a <c>column</c> or the page root and becomes empty, an empty paragraph
    /// is inserted there. Selection collapses at the start of the first text block inside the
    /// moved subtree, otherwise the first text block at or after the new position, otherwise
    /// any text block, and is cleared when the document has no text. Records one structural
    /// undo step with the resulting selection.
    /// </summary>
    public static bool MoveBlock(EditorState state, NodePath sourcePath, NodePath targetPath, bool before)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (sourcePath.IsRoot ||
            targetPath.IsRoot ||
            sourcePath == targetPath ||
            sourcePath.IsAncestorOf(targetPath))
        {
            return false;
        }

        if (!state.Document.TryGetNode(sourcePath, out var source) ||
            source is null ||
            !state.Document.TryGetNode(targetPath, out var target) ||
            target is null ||
            !ContentEditablePolicy.IsSubtreeContentEditable(state.Document, sourcePath) ||
            !ContentEditablePolicy.IsParentContentEditable(state.Document, sourcePath) ||
            !ContentEditablePolicy.IsContentEditable(state.Document, targetPath) ||
            !ContentEditablePolicy.IsParentContentEditable(state.Document, targetPath))
        {
            return false;
        }

        var sourceParentPath = sourcePath.Parent!.Value;
        var targetParentPath = targetPath.Parent!.Value;
        var sourceIndex = sourcePath.Segments[^1];
        var targetIndex = targetPath.Segments[^1];

        if (sourceParentPath == targetParentPath)
        {
            if ((before && sourceIndex + 1 == targetIndex) ||
                (!before && sourceIndex == targetIndex + 1))
            {
                return false;
            }

            var destinationIndex = before
                ? (targetIndex > sourceIndex ? targetIndex - 1 : targetIndex)
                : (targetIndex > sourceIndex ? targetIndex : targetIndex + 1);

            var transaction = state.CreateTransaction();
            var removed = transaction.RemoveChildren(sourceParentPath, sourceIndex, 1);
            transaction.InsertChildren(sourceParentPath, destinationIndex, removed);
            var movedPath = sourceParentPath.Append(destinationIndex);
            SetSelectionToTextHome(transaction, movedPath);
            transaction.HistoryKind = HistoryKind.Structural;
            return state.Apply(transaction);
        }

        var mappedTargetPath = MapPathAfterRemoval(targetPath, sourceParentPath, sourceIndex);
        var mappedTargetParentPath = mappedTargetPath.Parent!.Value;
        var mappedTargetIndex = mappedTargetPath.Segments[^1];
        var insertIndex = before ? mappedTargetIndex : mappedTargetIndex + 1;

        var moveTransaction = state.CreateTransaction();
        var movedNodes = moveTransaction.RemoveChildren(sourceParentPath, sourceIndex, 1);
        RepairAfterMove(moveTransaction, sourceParentPath);
        moveTransaction.InsertChildren(mappedTargetParentPath, insertIndex, movedNodes);
        var newPath = mappedTargetParentPath.Append(insertIndex);
        SetSelectionToTextHome(moveTransaction, newPath);
        moveTransaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(moveTransaction);
    }

    /// <summary>
    /// Moves the subtree rooted at <paramref name="sourcePath"/> into the block at
    /// <paramref name="targetParentPath"/> as a child. <paramref name="index"/> is the final
    /// insertion index in the destination parent's child list after the source subtree has
    /// been removed (zero-based); null appends the moved subtree as the last child. The
    /// target parent must be a registered block definition that allows children and is not
    /// void. Root source or target parent paths, missing paths, self/descendant cycles, a
    /// non-editable source subtree, source parent or target parent, out-of-range indexes and
    /// moves that leave the block at the same parent and index are rejected without recording
    /// history. The moved subtree keeps its node identities, attributes and children. When
    /// the source's old parent is a <c>column</c> or the page root and becomes empty, an
    /// empty paragraph is inserted there. Selection collapses at the start of the first text
    /// block inside the moved subtree, falling back like <see cref="MoveBlock"/>. Records one
    /// structural undo step with the resulting selection.
    /// </summary>
    public static bool MoveBlockToParent(
        EditorState state,
        NodePath sourcePath,
        NodePath targetParentPath,
        int? index = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (sourcePath.IsRoot ||
            targetParentPath.IsRoot ||
            sourcePath == targetParentPath ||
            sourcePath.IsAncestorOf(targetParentPath))
        {
            return false;
        }

        if (!state.Document.TryGetNode(sourcePath, out var source) ||
            source is null ||
            !state.Document.TryGetNode(targetParentPath, out var targetParent) ||
            targetParent is null ||
            !ContentEditablePolicy.IsSubtreeContentEditable(state.Document, sourcePath) ||
            !ContentEditablePolicy.IsParentContentEditable(state.Document, sourcePath) ||
            !ContentEditablePolicy.IsContentEditable(state.Document, targetParentPath) ||
            !ContentEditablePolicy.IsParentContentEditable(state.Document, targetParentPath))
        {
            return false;
        }

        var targetDefinition = state.BlockRegistry.Get(targetParent.Type);
        if (!targetDefinition.AllowsChildren || targetDefinition.IsVoid)
        {
            return false;
        }

        var sourceParentPath = sourcePath.Parent!.Value;
        var sourceIndex = sourcePath.Segments[^1];
        var sameParent = sourceParentPath == targetParentPath;
        var remainingCount = sameParent
            ? targetParent.Children.Count - 1
            : targetParent.Children.Count;
        var destinationIndex = index ?? remainingCount;
        if (destinationIndex < 0 || destinationIndex > remainingCount)
        {
            return false;
        }

        if (sameParent && destinationIndex == sourceIndex)
        {
            return false;
        }

        var mappedParentPath = MapPathAfterRemoval(
            targetParentPath,
            sourceParentPath,
            sourceIndex);
        var transaction = state.CreateTransaction();
        var movedNodes = transaction.RemoveChildren(sourceParentPath, sourceIndex, 1);
        if (!sameParent)
        {
            RepairAfterMove(transaction, sourceParentPath);
        }

        transaction.InsertChildren(mappedParentPath, destinationIndex, movedNodes);
        var newPath = mappedParentPath.Append(destinationIndex);
        SetSelectionToTextHome(transaction, newPath);
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Moves the subtree rooted at <paramref name="sourcePath"/> into the block at
    /// <paramref name="targetParentPath"/> as its last child. Equivalent to
    /// <see cref="MoveBlockToParent"/> with a null index.
    /// </summary>
    public static bool MoveBlockInto(EditorState state, NodePath sourcePath, NodePath targetParentPath)
    {
        return MoveBlockToParent(state, sourcePath, targetParentPath, index: null);
    }

    /// <summary>
    /// Inserts a deep copy of the subtree at <paramref name="path"/> immediately after the
    /// source block. Every node in the clone receives a fresh runtime id while attributes,
    /// deltas, children and unknown fields are preserved. Missing paths and the page root are
    /// rejected. Selection collapses at the start of the first text block in the clone, then
    /// the first following text block, then any text block, or clears when none exists.
    /// Records one structural undo step.
    /// </summary>
    public static bool DuplicateBlock(EditorState state, NodePath path)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (path.IsRoot ||
            !state.Document.TryGetNode(path, out var source) ||
            source is null ||
            !ContentEditablePolicy.IsContentEditable(state.Document, path) ||
            !ContentEditablePolicy.IsParentContentEditable(state.Document, path))
        {
            return false;
        }

        var parentPath = path.Parent!.Value;
        var index = path.Segments[^1];
        var clone = source.CloneWithNewIds();
        var transaction = state.CreateTransaction();
        transaction.InsertChildren(parentPath, index + 1, clone);
        var clonePath = parentPath.Append(index + 1);
        SetSelectionToTextHome(transaction, clonePath);
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Deletes the subtree at <paramref name="path"/> without ever removing the page root.
    /// Deleting the last child of a <c>column</c> inserts an empty paragraph in that column;
    /// an emptied <c>column_list</c> is removed in favour of its surroundings and an emptied
    /// page root receives an empty paragraph. Selection collapses at the nearest following
    /// text block start, otherwise the previous text block end, otherwise a new empty
    /// paragraph's start (inserted when the document would otherwise have no text home).
    /// Records one structural undo step.
    /// </summary>
    public static bool DeleteBlock(EditorState state, NodePath path)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (path.IsRoot ||
            !state.Document.TryGetNode(path, out var node) ||
            node is null ||
            !ContentEditablePolicy.IsSubtreeContentEditable(state.Document, path) ||
            !ContentEditablePolicy.IsParentContentEditable(state.Document, path))
        {
            return false;
        }

        string? followingId = null;
        string? previousId = null;
        foreach (var entry in DocumentText.EnumerateTextBlocks(state.Document))
        {
            if (IsInSubtree(entry.Path, path))
            {
                continue;
            }

            if (entry.Path < path)
            {
                previousId = entry.Node.Id;
            }
            else
            {
                followingId = entry.Node.Id;
                break;
            }
        }

        var parentPath = path.Parent!.Value;
        var index = path.Segments[^1];
        var transaction = state.CreateTransaction();
        transaction.RemoveChildren(parentPath, index, 1);
        var fallbackLocation = RepairAfterDelete(transaction, parentPath, index);

        DocumentPosition? caret = null;
        if (followingId is not null &&
            TryFindTextBlockById(transaction.Document, followingId, out var followingPath, out _))
        {
            caret = new DocumentPosition(followingPath, 0);
        }
        else if (previousId is not null &&
            TryFindTextBlockById(transaction.Document, previousId, out var previousPath, out var previousNode))
        {
            caret = new DocumentPosition(previousPath, previousNode.Delta?.Length ?? 0);
        }

        if (!caret.HasValue)
        {
            var first = DocumentText.GetDocumentStartPosition(transaction.Document);
            if (first.HasValue)
            {
                caret = first;
            }
            else
            {
                var paragraphPath = InsertFallbackParagraph(
                    transaction,
                    fallbackLocation.ParentPath,
                    fallbackLocation.Index);
                caret = new DocumentPosition(paragraphPath, 0);
            }
        }

        transaction.SetSelection(DocumentSelection.Collapsed(caret.Value));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Updates block-level attributes at <paramref name="path"/> while preserving the node's
    /// id, delta and children. By default <paramref name="attributes"/> is merged as a patch:
    /// existing keys survive, patch keys override, and null patch values remove keys. With
    /// <paramref name="replace"/> true the supplied map replaces all existing attributes. Returns
    /// false without recording history when the path is invalid or the attributes are unchanged.
    /// </summary>
    public static bool SetBlockAttributes(
        EditorState state,
        NodePath path,
        Attributes attributes,
        bool replace = false)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(attributes);
        if (path.IsRoot ||
            !state.Document.TryGetNode(path, out var node) ||
            node is null ||
            !ContentEditablePolicy.IsContentEditable(state.Document, path))
        {
            return false;
        }

        var updated = replace
            ? attributes.WithoutNulls()
            : node.Attributes.Merge(attributes).WithoutNulls();
        if (updated.Equals(node.Attributes))
        {
            return false;
        }

        var transaction = state.CreateTransaction();
        transaction.SetNode(path, node.WithAttributes(updated));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Stores normalized width shares on every <c>column</c> child of the <c>column_list</c>
    /// at <paramref name="columnListPath"/>. The path must address a column list with at least
    /// two column children, and <paramref name="widths"/> must contain one finite positive value
    /// per column; values are normalized to sum to one. The command is a no-op without history
    /// when the normalized shares match the layout already in effect, including equal widths
    /// requested for columns without stored width attributes. Updating widths preserves node
    /// ids, children, unrelated attributes and selection, and records one structural undo step.
    /// </summary>
    public static bool ResizeColumns(
        EditorState state,
        NodePath columnListPath,
        IReadOnlyList<double> widths)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(widths);
        if (!TryGetColumnList(state, columnListPath, out var columnList) ||
            columnList.Children.Count != widths.Count ||
            !ColumnLayout.TryNormalizeWidths(widths, out var normalized) ||
            !ContentEditablePolicy.IsSubtreeContentEditable(state.Document, columnListPath))
        {
            return false;
        }

        var current = ColumnLayout.ResolveWidths(columnList);
        if (ColumnLayout.WidthsAreEquivalent(current, normalized))
        {
            return false;
        }

        var transaction = state.CreateTransaction();
        for (var i = 0; i < columnList.Children.Count; i++)
        {
            var child = columnList.Children[i];
            var attributes = child.Attributes.Set(
                AttributeKeys.ColumnWidth,
                AttributeValue.From(normalized[i]));
            if (attributes.Equals(child.Attributes))
            {
                continue;
            }

            transaction.SetNode(columnListPath.Append(i), child.WithAttributes(attributes));
        }

        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    /// <summary>
    /// Removes the stored <c>width</c> attribute from every <c>column</c> child of the
    /// <c>column_list</c> at <paramref name="columnListPath"/> so the columns return to equal
    /// shares. Missing paths, non-column-list nodes, lists with fewer than two columns and
    /// column lists where no child carries a width return false without recording history.
    /// Node ids, children, unrelated attributes and selection are preserved, and a reset is a
    /// single structural undo step.
    /// </summary>
    public static bool ResetColumnWidths(EditorState state, NodePath columnListPath)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!TryGetColumnList(state, columnListPath, out var columnList) ||
            !ContentEditablePolicy.IsSubtreeContentEditable(state.Document, columnListPath))
        {
            return false;
        }

        var transaction = state.CreateTransaction();
        var changed = false;
        for (var i = 0; i < columnList.Children.Count; i++)
        {
            var child = columnList.Children[i];
            if (!child.Attributes.ContainsKey(AttributeKeys.ColumnWidth))
            {
                continue;
            }

            transaction.SetNode(
                columnListPath.Append(i),
                child.WithAttributes(child.Attributes.Remove(AttributeKeys.ColumnWidth)));
            changed = true;
        }

        if (!changed)
        {
            return false;
        }

        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    private static bool TryGetColumnList(
        EditorState state,
        NodePath path,
        out Node columnList)
    {
        columnList = null!;
        if (path.IsRoot ||
            !state.Document.TryGetNode(path, out var node) ||
            node is null ||
            !string.Equals(node.Type, BlockTypes.ColumnList, StringComparison.Ordinal) ||
            node.Children.Count < 2)
        {
            return false;
        }

        foreach (var child in node.Children)
        {
            if (!string.Equals(child.Type, BlockTypes.Column, StringComparison.Ordinal))
            {
                return false;
            }
        }

        columnList = node;
        return true;
    }

    private static Node CreateColumnList(int columnCount)
    {
        var columns = new Node[columnCount];
        for (var i = 0; i < columns.Length; i++)
        {
            columns[i] = new Node(
                BlockTypes.Column,
                children: [new Node(BlockTypes.Paragraph, delta: TextDelta.Empty)]);
        }

        return new Node(BlockTypes.ColumnList, children: columns);
    }

    private static bool TryResolveConversionTarget(
        EditorState state,
        string type,
        int? headingLevel,
        out BlockDefinition definition,
        out int? level)
    {
        definition = null!;
        level = null;
        if (!state.BlockRegistry.TryGet(type, out var targetDefinition) ||
            !targetDefinition.IsTextBlock)
        {
            return false;
        }

        definition = targetDefinition;
        if (string.Equals(type, BlockTypes.Heading, StringComparison.Ordinal))
        {
            var resolved = headingLevel ?? MinHeadingLevel;
            if (resolved < MinHeadingLevel || resolved > MaxHeadingLevel)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(headingLevel),
                    headingLevel,
                    $"Heading level must be between {MinHeadingLevel} and {MaxHeadingLevel}.");
            }

            level = resolved;
        }

        return true;
    }

    private static void RepairAfterMove(Transaction transaction, NodePath oldParentPath)
    {
        if (!transaction.Document.TryGetNode(oldParentPath, out var parent) || parent is null)
        {
            return;
        }

        if (parent.Children.Count > 0)
        {
            return;
        }

        if (oldParentPath.IsRoot ||
            string.Equals(parent.Type, BlockTypes.Column, StringComparison.Ordinal))
        {
            transaction.InsertChildren(
                oldParentPath,
                0,
                new Node(BlockTypes.Paragraph, delta: TextDelta.Empty));
        }
    }

    private static (NodePath ParentPath, int Index) RepairAfterDelete(
        Transaction transaction,
        NodePath parentPath,
        int index)
    {
        var currentParentPath = parentPath;
        var currentIndex = index;
        while (transaction.Document.TryGetNode(currentParentPath, out var parent) && parent is not null)
        {
            if (parent.Children.Count > 0)
            {
                return (currentParentPath, Math.Min(currentIndex, parent.Children.Count));
            }

            if (string.Equals(parent.Type, BlockTypes.Column, StringComparison.Ordinal))
            {
                transaction.InsertChildren(
                    currentParentPath,
                    0,
                    new Node(BlockTypes.Paragraph, delta: TextDelta.Empty));
                return (currentParentPath, 0);
            }

            if (string.Equals(parent.Type, BlockTypes.ColumnList, StringComparison.Ordinal) &&
                !currentParentPath.IsRoot)
            {
                var grandparentPath = currentParentPath.Parent!.Value;
                var columnListIndex = currentParentPath.Segments[^1];
                transaction.RemoveChildren(grandparentPath, columnListIndex, 1);
                currentParentPath = grandparentPath;
                currentIndex = columnListIndex;
                continue;
            }

            if (currentParentPath.IsRoot)
            {
                transaction.InsertChildren(
                    currentParentPath,
                    0,
                    new Node(BlockTypes.Paragraph, delta: TextDelta.Empty));
                return (currentParentPath, 0);
            }

            return (currentParentPath, 0);
        }

        return (NodePath.Root, 0);
    }

    private static NodePath InsertFallbackParagraph(
        Transaction transaction,
        NodePath parentPath,
        int index)
    {
        var paragraph = new Node(BlockTypes.Paragraph, delta: TextDelta.Empty);
        if (transaction.Document.TryGetNode(parentPath, out var parent) && parent is not null)
        {
            if (string.Equals(parent.Type, BlockTypes.ColumnList, StringComparison.Ordinal))
            {
                for (var i = 0; i < parent.Children.Count; i++)
                {
                    if (string.Equals(parent.Children[i].Type, BlockTypes.Column, StringComparison.Ordinal))
                    {
                        var columnPath = parentPath.Append(i);
                        transaction.InsertChildren(columnPath, 0, paragraph);
                        return columnPath.Append(0);
                    }
                }
            }
            else
            {
                var insertIndex = Math.Clamp(index, 0, parent.Children.Count);
                transaction.InsertChildren(parentPath, insertIndex, paragraph);
                return parentPath.Append(insertIndex);
            }
        }

        var root = transaction.Document.Root;
        var rootIndex = root.Children.Count;
        transaction.InsertChildren(NodePath.Root, rootIndex, paragraph);
        return NodePath.Root.Append(rootIndex);
    }

    private static NodePath MapPathAfterRemoval(NodePath path, NodePath removedParentPath, int removedIndex)
    {
        if (!removedParentPath.IsAncestorOf(path))
        {
            return path;
        }

        var segments = path.Segments;
        var childIndex = segments[removedParentPath.Count];
        return childIndex > removedIndex
            ? ReplaceSegment(path, removedParentPath.Count, childIndex - 1)
            : path;
    }

    private static bool IsInSubtree(NodePath candidate, NodePath root)
    {
        return candidate == root || root.IsAncestorOf(candidate);
    }

    private static void SetSelectionToTextHome(Transaction transaction, NodePath blockPath)
    {
        var position = FindTextHome(transaction.Document, blockPath);
        transaction.SetSelection(position.HasValue ? DocumentSelection.Collapsed(position.Value) : null);
    }

    private static DocumentPosition? FindTextHome(Document document, NodePath blockPath)
    {
        if (document.TryGetNode(blockPath, out var node) && node is not null)
        {
            var inside = FindFirstTextPositionInSubtree(node, blockPath);
            if (inside.HasValue)
            {
                return inside;
            }
        }

        foreach (var entry in DocumentText.EnumerateTextBlocks(document))
        {
            if (entry.Path >= blockPath)
            {
                return new DocumentPosition(entry.Path, 0);
            }
        }

        return DocumentText.GetDocumentStartPosition(document);
    }

    private static DocumentPosition? FindFirstTextPositionInSubtree(Node node, NodePath path)
    {
        if (!path.IsRoot && node.Delta is not null)
        {
            return new DocumentPosition(path, 0);
        }

        for (var i = 0; i < node.Children.Count; i++)
        {
            var childPath = path.Append(i);
            var found = FindFirstTextPositionInSubtree(node.Children[i], childPath);
            if (found.HasValue)
            {
                return found;
            }
        }

        return null;
    }

    private static bool TryFindTextBlockById(
        Document document,
        string id,
        out NodePath path,
        out Node node)
    {
        foreach (var entry in DocumentText.EnumerateTextBlocks(document))
        {
            if (string.Equals(entry.Node.Id, id, StringComparison.Ordinal))
            {
                path = entry.Path;
                node = entry.Node;
                return true;
            }
        }

        path = default;
        node = null!;
        return false;
    }

    private static NodePath EnsureFollowingParagraph(Transaction transaction, NodePath blockPath)
    {
        var parentPath = blockPath.Parent!.Value;
        var index = blockPath.Segments[^1];
        var parent = transaction.Document.GetNode(parentPath);
        if (index + 1 < parent.Children.Count && IsEmptyParagraph(parent.Children[index + 1]))
        {
            return parentPath.Append(index + 1);
        }

        var paragraph = new Node(BlockTypes.Paragraph, delta: TextDelta.Empty);
        transaction.InsertChildren(parentPath, index + 1, paragraph);
        return parentPath.Append(index + 1);
    }

    private static bool IsEmptyPlainParagraph(Node node)
    {
        return IsEmptyParagraph(node) && node.Attributes.IsEmpty;
    }

    private static bool IsEmptyParagraph(Node node)
    {
        return string.Equals(node.Type, BlockTypes.Paragraph, StringComparison.Ordinal) &&
            node.Delta is not null &&
            node.Delta.Length == 0 &&
            node.Children.Count == 0;
    }

    private static Node CreateBlock(BlockDefinition definition, Attributes? attributes, TextDelta? delta)
    {
        if (definition.IsTextBlock)
        {
            var textDelta = delta is null || delta.IsEmpty ? TextDelta.Empty : delta;
            return new Node(definition.Type, attributes, textDelta);
        }

        return new Node(definition.Type, attributes, delta: null);
    }

    private static DocumentPosition EnsureSelectionPosition(Transaction transaction, NodePath newPath)
    {
        foreach (var block in DocumentText.EnumerateTextBlocks(transaction.Document))
        {
            if (block.Path >= newPath)
            {
                return new DocumentPosition(block.Path, 0);
            }
        }

        var parentPath = newPath.Parent!.Value;
        var index = newPath.Segments[^1];
        var paragraph = new Node(BlockTypes.Paragraph, delta: TextDelta.Empty);
        transaction.InsertChildren(parentPath, index + 1, paragraph);
        return new DocumentPosition(parentPath.Append(index + 1), 0);
    }

    private static Attributes ConvertBlockAttributes(
        Attributes attributes,
        BlockDefinition targetDefinition,
        bool isHeading,
        int? level)
    {
        var result = isHeading
            ? attributes.Set(AttributeKeys.Level, AttributeValue.From(level!.Value))
            : attributes.Remove(AttributeKeys.Level);
        result = result
            .Remove(AttributeKeys.Language)
            .Remove(AttributeKeys.Icon)
            .Remove(AttributeKeys.BackgroundColor);
        if (targetDefinition.IsChecklist)
        {
            if (!result.ContainsKey(AttributeKeys.Checked))
            {
                result = result.Set(AttributeKeys.Checked, AttributeValue.From(false));
            }
        }
        else
        {
            result = result.Remove(AttributeKeys.Checked);
        }

        return result;
    }

    private static bool TryGetIndentableRun(EditorState state, out BlockRun run)
    {
        run = null!;
        var selection = state.Selection;
        if (selection is null)
        {
            return false;
        }

        var slices = DocumentText.GetSelectionSlices(state.Document, selection);
        if (slices.Count == 0)
        {
            return false;
        }

        var firstPath = slices[0].Path;
        var parent = firstPath.Parent;
        if (firstPath.IsRoot || parent is null)
        {
            return false;
        }

        var parentPath = parent.Value;
        var firstIndex = firstPath.Segments[^1];
        var runSlices = new List<TextBlockSlice>();
        foreach (var slice in slices)
        {
            var sliceParent = slice.Path.Parent;
            if (sliceParent is null || sliceParent.Value != parentPath)
            {
                continue;
            }

            if (slice.Path.Segments[^1] != firstIndex + runSlices.Count)
            {
                return false;
            }

            if (!state.BlockRegistry.Get(slice.Node.Type).IsIndentable)
            {
                return false;
            }

            runSlices.Add(slice);
        }

        if (runSlices.Count == 0)
        {
            return false;
        }

        run = new BlockRun(parentPath, firstIndex, runSlices);
        return true;
    }

    private static bool CanIndentRun(EditorState state, BlockRun run)
    {
        if (run.FirstIndex <= 0)
        {
            return false;
        }

        if (!state.Document.TryGetNode(run.ParentPath, out var parent) || parent is null)
        {
            return false;
        }

        if (run.FirstIndex >= parent.Children.Count ||
            run.FirstIndex + run.Slices.Count > parent.Children.Count)
        {
            return false;
        }

        var previousPath = run.ParentPath.Append(run.FirstIndex - 1);
        if (!ContentEditablePolicy.IsContentEditable(state.Document, run.ParentPath) ||
            !ContentEditablePolicy.IsContentEditable(state.Document, previousPath))
        {
            return false;
        }

        foreach (var slice in run.Slices)
        {
            if (!ContentEditablePolicy.IsSubtreeContentEditable(state.Document, slice.Path))
            {
                return false;
            }
        }

        var previous = parent.Children[run.FirstIndex - 1];
        return state.BlockRegistry.Get(previous.Type).IsTextBlock;
    }

    private static bool CanOutdentRun(EditorState state, BlockRun run)
    {
        if (run.ParentPath.IsRoot)
        {
            return false;
        }

        var grandparent = run.ParentPath.Parent;
        if (grandparent is null)
        {
            return false;
        }

        if (!state.Document.TryGetNode(run.ParentPath, out var parent) || parent is null)
        {
            return false;
        }

        if (run.FirstIndex + run.Slices.Count > parent.Children.Count)
        {
            return false;
        }

        if (!ContentEditablePolicy.IsContentEditable(state.Document, run.ParentPath) ||
            !ContentEditablePolicy.IsContentEditable(state.Document, grandparent.Value))
        {
            return false;
        }

        foreach (var slice in run.Slices)
        {
            if (!ContentEditablePolicy.IsSubtreeContentEditable(state.Document, slice.Path))
            {
                return false;
            }
        }

        if (string.Equals(parent.Type, BlockTypes.Column, StringComparison.Ordinal))
        {
            return false;
        }

        if (!state.Document.TryGetNode(grandparent.Value, out var grandparentNode) ||
            grandparentNode is null)
        {
            return false;
        }

        var parentIndex = run.ParentPath.Segments[^1];
        return parentIndex >= 0 && parentIndex < grandparentNode.Children.Count;
    }

    private static NodePath MapIndentPath(
        NodePath path,
        NodePath parentPath,
        int firstIndex,
        int count,
        NodePath previousPath,
        int previousChildCount)
    {
        for (var offset = 0; offset < count; offset++)
        {
            var oldBlockPath = parentPath.Append(firstIndex + offset);
            if (path == oldBlockPath || oldBlockPath.IsAncestorOf(path))
            {
                var newBlockPath = previousPath.Append(previousChildCount + offset);
                return AppendRemainder(newBlockPath, path, oldBlockPath.Count);
            }
        }

        if (parentPath.IsAncestorOf(path))
        {
            var segments = path.Segments;
            var childIndex = segments[parentPath.Count];
            if (childIndex >= firstIndex + count)
            {
                return ReplaceSegment(path, parentPath.Count, childIndex - count);
            }
        }

        return path;
    }

    private static NodePath MapOutdentPath(
        NodePath path,
        NodePath parentPath,
        int firstIndex,
        int count,
        NodePath grandparentPath,
        int parentIndex)
    {
        for (var offset = 0; offset < count; offset++)
        {
            var oldBlockPath = parentPath.Append(firstIndex + offset);
            if (path == oldBlockPath || oldBlockPath.IsAncestorOf(path))
            {
                var newBlockPath = grandparentPath.Append(parentIndex + 1 + offset);
                return AppendRemainder(newBlockPath, path, oldBlockPath.Count);
            }
        }

        if (parentPath.IsAncestorOf(path))
        {
            var segments = path.Segments;
            var childIndex = segments[parentPath.Count];
            if (childIndex >= firstIndex + count)
            {
                return ReplaceSegment(path, parentPath.Count, childIndex - count);
            }

            return path;
        }

        if (grandparentPath.IsAncestorOf(path))
        {
            var segments = path.Segments;
            var siblingIndex = segments[grandparentPath.Count];
            if (siblingIndex > parentIndex)
            {
                return ReplaceSegment(path, grandparentPath.Count, siblingIndex + count);
            }
        }

        return path;
    }

    private static NodePath AppendRemainder(NodePath basePath, NodePath source, int consumedSegments)
    {
        var result = basePath;
        var segments = source.Segments;
        for (var i = consumedSegments; i < segments.Count; i++)
        {
            result = result.Append(segments[i]);
        }

        return result;
    }

    private static NodePath ReplaceSegment(NodePath path, int segmentIndex, int value)
    {
        var segments = path.Segments;
        var updated = new int[segments.Count];
        for (var i = 0; i < segments.Count; i++)
        {
            updated[i] = i == segmentIndex ? value : segments[i];
        }

        return new NodePath(updated);
    }

    private sealed record BlockRun(NodePath ParentPath, int FirstIndex, IReadOnlyList<TextBlockSlice> Slices);
}

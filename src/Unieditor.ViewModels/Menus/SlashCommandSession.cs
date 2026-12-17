using System.Text.Json.Nodes;
using CommunityToolkit.Mvvm.ComponentModel;
using Unieditor.Core.Blocks;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;

namespace Unieditor.ViewModels.Menus;

/// <summary>
/// Tracks an in-block slash command session owned by an <see cref="EditorViewModel"/>. The
/// slash and query remain ordinary document text while the session is open: typing updates
/// the document, every state change resynchronizes the query from the block text, and moving
/// the caret away, changing the selection or removing the slash closes the session. Dismissing
/// leaves the typed text in place; executing removes the slash query and applies the selected
/// block kind with one structural transaction so undo restores the pre-execution text and
/// selection in a single step.
/// </summary>
public sealed class SlashCommandSession : ObservableObject
{
    private readonly EditorViewModel _editor;
    private bool _isOpen;
    private bool _executing;
    private NodePath _blockPath;
    private string _blockId = string.Empty;
    private string _blockType = string.Empty;
    private int _startOffset;
    private string _query = string.Empty;

    public SlashCommandSession(EditorViewModel editor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        _editor = editor;
        Menu = new BlockInsertMenuViewModel();
    }

    public BlockInsertMenuViewModel Menu { get; }

    public bool IsOpen
    {
        get => _isOpen;
        private set
        {
            if (SetProperty(ref _isOpen, value))
            {
                OnPropertyChanged(nameof(BlockPath));
                OnPropertyChanged(nameof(StartOffset));
                OnPropertyChanged(nameof(StartPosition));
            }
        }
    }

    /// <summary>
    /// The block containing the active slash command, or the root path when closed.
    /// </summary>
    public NodePath BlockPath => _blockPath;

    /// <summary>
    /// Offset of the slash character inside <see cref="BlockPath"/>, or zero when closed.
    /// </summary>
    public int StartOffset => _startOffset;

    /// <summary>
    /// Document position of the slash character that opened the session.
    /// </summary>
    public DocumentPosition StartPosition => new(_blockPath, _startOffset);

    public string Query
    {
        get => _query;
        private set => SetProperty(ref _query, value);
    }

    /// <summary>
    /// Tries to open a session for an existing slash at <paramref name="slashOffset"/> in the
    /// collapsed caret's text block. The caret must sit after the slash (at its end or inside
    /// the following query) and the editor must be editable.
    /// </summary>
    public bool TryOpenAt(NodePath blockPath, int slashOffset)
    {
        if (!_editor.IsEditable ||
            blockPath.IsRoot ||
            !_editor.IsContentEditable(blockPath) ||
            !DocumentText.TryGetTextBlock(_editor.State.Document, blockPath, out var block))
        {
            return false;
        }

        var selection = _editor.State.Selection;
        if (selection is null ||
            !selection.IsCollapsed ||
            selection.Start.Path != blockPath)
        {
            return false;
        }

        var delta = block.Node.Delta!;
        var text = delta.PlainText;
        if (slashOffset < 0 || slashOffset >= text.Length || text[slashOffset] != '/')
        {
            return false;
        }

        var caretOffset = Math.Clamp(selection.Start.Offset, 0, text.Length);
        if (caretOffset < slashOffset + 1)
        {
            return false;
        }

        OpenSession(
            blockPath,
            block.Node,
            slashOffset,
            text.Substring(slashOffset + 1, caretOffset - slashOffset - 1));
        return true;
    }

    /// <summary>
    /// Moves the highlighted menu item while the session is open.
    /// </summary>
    public void MoveSelection(int delta)
    {
        if (!IsOpen)
        {
            return;
        }

        Menu.MoveSelection(delta);
    }

    /// <summary>
    /// Executes the highlighted item, or returns false when the session is closed or the
    /// filtered list has no selection.
    /// </summary>
    public bool ExecuteSelected()
    {
        if (!IsOpen)
        {
            return false;
        }

        var item = Menu.SelectCurrent();
        return item is not null && Execute(item);
    }

    /// <summary>
    /// Executes <paramref name="item"/> for the active session: removes the slash query from
    /// the current block and converts it or inserts a non-text block in one structural
    /// transaction. The session closes after a successful apply. Returns false without
    /// mutating the document when the session is closed, the editor is read-only, the item is
    /// unavailable, or the stored session no longer matches the document.
    /// </summary>
    public bool Execute(BlockMenuItem item)
    {
        if (item is null ||
            !IsOpen ||
            !_editor.IsEditable ||
            !_editor.IsContentEditable(_blockPath) ||
            !item.IsAvailable)
        {
            return false;
        }

        var state = _editor.State;
        var selection = state.Selection;
        if (!_editor.IsContentEditable(_blockPath) ||
            selection is null ||
            !selection.IsCollapsed ||
            selection.Start.Path != _blockPath ||
            !DocumentText.TryGetTextBlock(state.Document, _blockPath, out var block))
        {
            Close();
            return false;
        }

        var node = block.Node;
        if (!string.Equals(node.Id, _blockId, StringComparison.Ordinal) ||
            !string.Equals(node.Type, _blockType, StringComparison.Ordinal))
        {
            Close();
            return false;
        }

        var delta = node.Delta!;
        if (!delta.IsInsertOnly)
        {
            Close();
            return false;
        }

        var text = delta.PlainText;
        var caretOffset = Math.Clamp(selection.Start.Offset, 0, text.Length);
        if (_startOffset < 0 ||
            _startOffset >= text.Length ||
            text[_startOffset] != '/' ||
            caretOffset <= _startOffset)
        {
            Close();
            return false;
        }

        var remainingDelta = delta.Delete(_startOffset, caretOffset - _startOffset);
        if (remainingDelta.IsEmpty)
        {
            remainingDelta = TextDelta.Empty;
        }

        bool applied;
        _executing = true;
        try
        {
            applied = IsTextKind(item.Kind)
                ? ExecuteTextKind(state, node, remainingDelta, item.Kind)
                : ExecuteNonTextKind(state, node, remainingDelta, item.Kind);
        }
        finally
        {
            _executing = false;
        }

        if (!applied)
        {
            return false;
        }

        Close();
        return true;
    }

    /// <summary>
    /// Closes the session and clears its query without editing the document, leaving any
    /// typed slash and query text in the block.
    /// </summary>
    public void Dismiss()
    {
        Close();
    }

    internal void SyncFromDocument()
    {
        if (!IsOpen || _executing)
        {
            return;
        }

        if (!_editor.IsContentEditable(_blockPath))
        {
            Close();
            return;
        }

        var state = _editor.State;
        var selection = state.Selection;
        if (selection is null ||
            !selection.IsCollapsed ||
            selection.Start.Path != _blockPath ||
            selection.Start.Offset <= _startOffset ||
            !DocumentText.TryGetTextBlock(state.Document, _blockPath, out var block))
        {
            Close();
            return;
        }

        var node = block.Node;
        if (!string.Equals(node.Id, _blockId, StringComparison.Ordinal) ||
            !string.Equals(node.Type, _blockType, StringComparison.Ordinal))
        {
            Close();
            return;
        }

        var text = node.Delta!.PlainText;
        if (_startOffset < 0 ||
            _startOffset >= text.Length ||
            text[_startOffset] != '/')
        {
            Close();
            return;
        }

        var caretOffset = Math.Min(selection.Start.Offset, text.Length);
        if (caretOffset <= _startOffset)
        {
            Close();
            return;
        }

        var query = text.Substring(_startOffset + 1, caretOffset - _startOffset - 1);
        Query = query;
        Menu.SetQuery(query);
    }

    private void OpenSession(NodePath blockPath, Node node, int slashOffset, string query)
    {
        var wasOpen = IsOpen;
        _blockPath = blockPath;
        _blockId = node.Id;
        _blockType = node.Type;
        _startOffset = slashOffset;
        Query = query;
        Menu.Open(query);
        IsOpen = true;
        if (wasOpen)
        {
            OnPropertyChanged(nameof(BlockPath));
            OnPropertyChanged(nameof(StartOffset));
            OnPropertyChanged(nameof(StartPosition));
        }
    }

    private void Close()
    {
        if (!_isOpen)
        {
            if (_query.Length > 0)
            {
                Query = string.Empty;
            }

            Menu.Close();
            return;
        }

        _blockPath = NodePath.Root;
        _startOffset = 0;
        _blockId = string.Empty;
        _blockType = string.Empty;
        Query = string.Empty;
        Menu.Close();
        IsOpen = false;
    }

    private bool ExecuteTextKind(
        EditorState state,
        Node node,
        TextDelta remainingDelta,
        BlockInsertKind kind)
    {
        if (!TryMapTextKind(kind, out var type, out var headingLevel) ||
            !state.BlockRegistry.TryGet(type, out var definition) ||
            !definition.IsTextBlock)
        {
            return false;
        }

        var attributes = ConvertAttributes(node.Attributes, definition, headingLevel);
        var updated = node
            .WithDelta(remainingDelta)
            .WithType(type)
            .WithAttributes(attributes);
        var caretOffset = Math.Clamp(_startOffset, 0, remainingDelta.Length);
        var transaction = state.CreateTransaction();
        transaction.SetNode(_blockPath, updated);
        transaction.SetSelection(
            DocumentSelection.Collapsed(new DocumentPosition(_blockPath, caretOffset)));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    private bool ExecuteNonTextKind(
        EditorState state,
        Node node,
        TextDelta remainingDelta,
        BlockInsertKind kind)
    {
        if (!_editor.IsParentContentEditable(_blockPath))
        {
            return false;
        }

        Node replacement;
        int? columnCount = null;
        switch (kind)
        {
            case BlockInsertKind.Divider:
                replacement = new Node(BlockTypes.Divider);
                break;
            case BlockInsertKind.MathBlock:
                replacement = new Node(BlockTypes.Math);
                break;
            case BlockInsertKind.Image:
                replacement = new Node(BlockTypes.Image);
                break;
            case BlockInsertKind.File:
                replacement = new Node(BlockTypes.File);
                break;
            case BlockInsertKind.Columns2:
                columnCount = 2;
                replacement = CreateColumnList(2);
                break;
            case BlockInsertKind.Columns3:
                columnCount = 3;
                replacement = CreateColumnList(3);
                break;
            case BlockInsertKind.Table:
                replacement = TableCommands.CreateTableNode();
                break;
            default:
                return false;
        }

        var transaction = state.CreateTransaction();
        NodePath newBlockPath;
        if (IsEmptyPlainParagraph(node, remainingDelta))
        {
            transaction.SetNode(_blockPath, replacement);
            newBlockPath = _blockPath;
        }
        else
        {
            transaction.SetNode(_blockPath, node.WithDelta(remainingDelta));
            var parentPath = _blockPath.Parent!.Value;
            var index = _blockPath.Segments[^1];
            transaction.InsertChildren(parentPath, index + 1, replacement);
            newBlockPath = parentPath.Append(index + 1);
        }

        NodePath homePath;
        if (columnCount.HasValue || kind == BlockInsertKind.Table)
        {
            homePath = newBlockPath.Append(0).Append(0);
        }
        else
        {
            homePath = EnsureFollowingParagraph(transaction, newBlockPath);
        }

        transaction.SetSelection(
            DocumentSelection.Collapsed(new DocumentPosition(homePath, 0)));
        transaction.HistoryKind = HistoryKind.Structural;
        return state.Apply(transaction);
    }

    private static bool IsTextKind(BlockInsertKind kind)
    {
        return kind is BlockInsertKind.Paragraph
            or BlockInsertKind.Heading1
            or BlockInsertKind.Heading2
            or BlockInsertKind.Heading3
            or BlockInsertKind.BulletedList
            or BlockInsertKind.NumberedList
            or BlockInsertKind.TodoList
            or BlockInsertKind.Quote
            or BlockInsertKind.Callout
            or BlockInsertKind.CodeBlock;
    }

    private static bool TryMapTextKind(
        BlockInsertKind kind,
        out string type,
        out int? headingLevel)
    {
        type = string.Empty;
        headingLevel = null;
        switch (kind)
        {
            case BlockInsertKind.Paragraph:
                type = BlockTypes.Paragraph;
                return true;
            case BlockInsertKind.Heading1:
                type = BlockTypes.Heading;
                headingLevel = 1;
                return true;
            case BlockInsertKind.Heading2:
                type = BlockTypes.Heading;
                headingLevel = 2;
                return true;
            case BlockInsertKind.Heading3:
                type = BlockTypes.Heading;
                headingLevel = 3;
                return true;
            case BlockInsertKind.BulletedList:
                type = BlockTypes.BulletedList;
                return true;
            case BlockInsertKind.NumberedList:
                type = BlockTypes.NumberedList;
                return true;
            case BlockInsertKind.TodoList:
                type = BlockTypes.TodoList;
                return true;
            case BlockInsertKind.Quote:
                type = BlockTypes.Quote;
                return true;
            case BlockInsertKind.Callout:
                type = BlockTypes.Callout;
                return true;
            case BlockInsertKind.CodeBlock:
                type = BlockTypes.Code;
                return true;
            default:
                return false;
        }
    }

    private static Attributes ConvertAttributes(
        Attributes attributes,
        BlockDefinition definition,
        int? headingLevel)
    {
        var result = headingLevel.HasValue
            ? attributes.Set(AttributeKeys.Level, JsonValue.Create(headingLevel.Value))
            : attributes.Remove(AttributeKeys.Level);
        result = result
            .Remove(AttributeKeys.Language)
            .Remove(AttributeKeys.Icon)
            .Remove(AttributeKeys.BackgroundColor);
        if (definition.IsChecklist)
        {
            if (!result.ContainsKey(AttributeKeys.Checked))
            {
                result = result.Set(AttributeKeys.Checked, JsonValue.Create(false));
            }
        }
        else
        {
            result = result.Remove(AttributeKeys.Checked);
        }

        return result;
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

    private static bool IsEmptyPlainParagraph(Node node, TextDelta remainingDelta)
    {
        return string.Equals(node.Type, BlockTypes.Paragraph, StringComparison.Ordinal) &&
            remainingDelta.Length == 0 &&
            node.Children.Count == 0 &&
            node.Attributes.IsEmpty;
    }

    private static NodePath EnsureFollowingParagraph(Transaction transaction, NodePath blockPath)
    {
        var parentPath = blockPath.Parent!.Value;
        var index = blockPath.Segments[^1];
        var parent = transaction.Document.GetNode(parentPath);
        if (index + 1 < parent.Children.Count &&
            IsEmptyParagraph(parent.Children[index + 1]))
        {
            return parentPath.Append(index + 1);
        }

        transaction.InsertChildren(
            parentPath,
            index + 1,
            new Node(BlockTypes.Paragraph, delta: TextDelta.Empty));
        return parentPath.Append(index + 1);
    }

    private static bool IsEmptyParagraph(Node node)
    {
        return string.Equals(node.Type, BlockTypes.Paragraph, StringComparison.Ordinal) &&
            node.Delta is not null &&
            node.Delta.Length == 0 &&
            node.Children.Count == 0;
    }
}

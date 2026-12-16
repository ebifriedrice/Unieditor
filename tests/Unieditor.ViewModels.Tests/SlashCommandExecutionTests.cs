using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Unieditor.ViewModels.Menus;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class SlashCommandExecutionTests
{
    [Fact]
    public void ExecuteSelectedConvertsEmptyBlockToHeadingWithSingleUndoAndRedo()
    {
        var editor = SlashTestHelpers.EditorAt();
        var path = new NodePath(0);
        editor.InsertText("/");
        editor.InsertText("head");
        var slash = editor.Slash;
        Assert.True(slash.IsOpen);
        Assert.Equal(BlockInsertKind.Heading1, slash.Menu.SelectedItem?.Kind);
        var undoBefore = editor.State.History.UndoCount;

        Assert.True(slash.ExecuteSelected());

        Assert.False(slash.IsOpen);
        Assert.Equal(string.Empty, slash.Query);
        Assert.Equal(string.Empty, slash.Menu.Query);
        Assert.Equal(slash.Menu.AllItems, slash.Menu.Items);
        Assert.Equal(0, slash.Menu.SelectedIndex);
        Assert.Equal(undoBefore + 1, editor.State.History.UndoCount);
        Assert.Equal(HistoryKind.Structural, editor.State.History.UndoEntries[^1].Kind);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(path, 0)),
            editor.State.Selection);

        var block = Assert.IsType<HeadingBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Equal(BlockTypes.Heading, block.Type);
        Assert.Equal(1, block.Level);
        Assert.Equal(string.Empty, block.Content.Text);
        Assert.Equal(0, block.CaretOffset);
        Assert.True(block.HasCaret);
        Assert.Equal(0, editor.State.Document.Root.Children[0].Delta!.Length);
        Assert.False(slash.ExecuteSelected());

        editor.UndoCommand.Execute(null);

        Assert.False(slash.IsOpen);
        Assert.Equal(undoBefore, editor.State.History.UndoCount);
        var restored = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Equal("/head", restored.Content.Text);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(path, 5)),
            editor.State.Selection);
        Assert.Equal(5, restored.CaretOffset);
        Assert.True(restored.HasCaret);

        editor.RedoCommand.Execute(null);

        Assert.False(slash.IsOpen);
        var redone = Assert.IsType<HeadingBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Equal(1, redone.Level);
        Assert.Equal(string.Empty, redone.Content.Text);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(path, 0)),
            editor.State.Selection);
        Assert.True(redone.HasCaret);
        Assert.Equal(0, redone.CaretOffset);
    }

    [Fact]
    public void ExecuteConvertsEmptySlashBlockToEveryTextKindWithPlaceholderCaret()
    {
        (BlockInsertKind Kind, string Type, int? Level, bool? Checked)[] cases =
        [
            (BlockInsertKind.Paragraph, BlockTypes.Paragraph, null, null),
            (BlockInsertKind.Heading1, BlockTypes.Heading, 1, null),
            (BlockInsertKind.Heading2, BlockTypes.Heading, 2, null),
            (BlockInsertKind.Heading3, BlockTypes.Heading, 3, null),
            (BlockInsertKind.BulletedList, BlockTypes.BulletedList, null, null),
            (BlockInsertKind.NumberedList, BlockTypes.NumberedList, null, null),
            (BlockInsertKind.TodoList, BlockTypes.TodoList, null, false),
            (BlockInsertKind.Quote, BlockTypes.Quote, null, null),
            (BlockInsertKind.Callout, BlockTypes.Callout, null, null),
            (BlockInsertKind.CodeBlock, BlockTypes.Code, null, null),
        ];

        foreach (var (kind, expectedType, level, checkedState) in cases)
        {
            var editor = SlashTestHelpers.EditorAt();
            var path = new NodePath(0);
            editor.InsertText("/");
            var slash = editor.Slash;
            Assert.True(slash.IsOpen);
            var undoBefore = editor.State.History.UndoCount;

            Assert.True(slash.Execute(SlashTestHelpers.CatalogItem(kind)));

            Assert.False(slash.IsOpen);
            Assert.Equal(undoBefore + 1, editor.State.History.UndoCount);
            Assert.Equal(HistoryKind.Structural, editor.State.History.UndoEntries[^1].Kind);
            var node = Assert.Single(editor.State.Document.Root.Children);
            Assert.Equal(expectedType, node.Type);
            Assert.Equal(string.Empty, node.Delta!.PlainText);
            if (level.HasValue)
            {
                Assert.Equal(level.Value, node.Attributes.GetInt(AttributeKeys.Level));
            }
            else
            {
                Assert.False(node.Attributes.ContainsKey(AttributeKeys.Level));
            }

            if (checkedState.HasValue)
            {
                Assert.True(node.Attributes.ContainsKey(AttributeKeys.Checked));
                Assert.Equal(checkedState.Value, node.Attributes.GetBool(AttributeKeys.Checked));
            }
            else
            {
                Assert.False(node.Attributes.ContainsKey(AttributeKeys.Checked));
            }

            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(path, 0)),
                editor.State.Selection);
            Assert.True(editor.TryFindBlock(path, out var block));
            var textBlock = Assert.IsAssignableFrom<TextBlockViewModel>(block);
            Assert.True(textBlock.HasCaret);
            Assert.Equal(0, textBlock.CaretOffset);
            Assert.True(textBlock.Content.IsEmpty);
        }
    }

    [Fact]
    public void ExecuteOnNonEmptyBlockPreservesRemainingTextChildrenAndUnrelatedAttributes()
    {
        var path = new NodePath(0);
        var child = TestHelpers.TextBlock(BlockTypes.Paragraph, "child", id: "child-id");
        var attributes = TestHelpers.Attrs(
            (AttributeKeys.Align, "center"),
            (AttributeKeys.TextDirection, "rtl"),
            ("custom", "keep"),
            (AttributeKeys.Language, "csharp"),
            (AttributeKeys.Icon, "🔥"),
            (AttributeKeys.BackgroundColor, "#fff"));
        var block = TestHelpers.TextBlock(
            BlockTypes.Paragraph,
            "Prefix /head rest",
            attributes,
            [child],
            "block-id");
        var editor = SlashTestHelpers.EditorAt(path, 12, block);
        Assert.True(editor.TryOpenAt(path, 7));
        Assert.Equal("head", editor.Slash.Query);
        var undoBefore = editor.State.History.UndoCount;

        Assert.True(editor.Slash.Execute(SlashTestHelpers.CatalogItem(BlockInsertKind.Heading2)));

        Assert.False(editor.Slash.IsOpen);
        Assert.Equal(undoBefore + 1, editor.State.History.UndoCount);
        var converted = Assert.Single(editor.State.Document.Root.Children);
        Assert.Equal(BlockTypes.Heading, converted.Type);
        Assert.Equal("block-id", converted.Id);
        Assert.Equal("Prefix  rest", converted.Delta!.PlainText);
        Assert.Same(child, Assert.Single(converted.Children));
        Assert.Equal(2, converted.Attributes.GetInt(AttributeKeys.Level));
        Assert.Equal("center", converted.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("rtl", converted.Attributes.GetString(AttributeKeys.TextDirection));
        Assert.Equal("keep", converted.Attributes.GetString("custom"));
        Assert.False(converted.Attributes.ContainsKey(AttributeKeys.Language));
        Assert.False(converted.Attributes.ContainsKey(AttributeKeys.Icon));
        Assert.False(converted.Attributes.ContainsKey(AttributeKeys.BackgroundColor));
        Assert.False(converted.Attributes.ContainsKey(AttributeKeys.Checked));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(path, 7)),
            editor.State.Selection);

        editor.UndoCommand.Execute(null);

        Assert.False(editor.Slash.IsOpen);
        var restored = Assert.Single(editor.State.Document.Root.Children);
        Assert.Equal(BlockTypes.Paragraph, restored.Type);
        Assert.Equal("block-id", restored.Id);
        Assert.Equal("Prefix /head rest", restored.Delta!.PlainText);
        Assert.Same(child, Assert.Single(restored.Children));
        Assert.Equal("center", restored.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("csharp", restored.Attributes.GetString(AttributeKeys.Language));
        Assert.Equal("🔥", restored.Attributes.GetString(AttributeKeys.Icon));
        Assert.Equal("#fff", restored.Attributes.GetString(AttributeKeys.BackgroundColor));
        Assert.False(restored.Attributes.ContainsKey(AttributeKeys.Level));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(path, 12)),
            editor.State.Selection);

        editor.RedoCommand.Execute(null);

        var redone = Assert.Single(editor.State.Document.Root.Children);
        Assert.Equal(BlockTypes.Heading, redone.Type);
        Assert.Equal("Prefix  rest", redone.Delta!.PlainText);
        Assert.Same(child, Assert.Single(redone.Children));
    }

    [Fact]
    public void ExecuteCodeAndCalloutAllowBlocksWithChildren()
    {
        (BlockInsertKind Kind, string Type)[] cases =
        [
            (BlockInsertKind.CodeBlock, BlockTypes.Code),
            (BlockInsertKind.Callout, BlockTypes.Callout),
        ];

        foreach (var (kind, expectedType) in cases)
        {
            var path = new NodePath(0);
            var child = TestHelpers.TextBlock(BlockTypes.Paragraph, "child", id: "child-id");
            var block = TestHelpers.TextBlock(
                BlockTypes.Paragraph,
                "/query",
                children: [child],
                id: "block-id");
            var editor = SlashTestHelpers.EditorAt(path, 6, block);
            Assert.True(editor.TryOpenAt(path, 0));
            Assert.Equal("query", editor.Slash.Query);

            Assert.True(editor.Slash.Execute(SlashTestHelpers.CatalogItem(kind)));

            Assert.False(editor.Slash.IsOpen);
            var converted = Assert.Single(editor.State.Document.Root.Children);
            Assert.Equal(expectedType, converted.Type);
            Assert.Equal("block-id", converted.Id);
            Assert.Equal(string.Empty, converted.Delta!.PlainText);
            Assert.Same(child, Assert.Single(converted.Children));
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(path, 0)),
                editor.State.Selection);
        }
    }

    [Fact]
    public void ExecuteTodoAndHeadingsFollowSetBlockTypeAttributeRules()
    {
        var path = new NodePath(0);
        var todoEditor = SlashTestHelpers.EditorAt("/todo", 5);
        Assert.True(todoEditor.TryOpenAt(path, 0));

        Assert.True(todoEditor.Slash.Execute(SlashTestHelpers.CatalogItem(BlockInsertKind.TodoList)));

        var todo = Assert.Single(todoEditor.State.Document.Root.Children);
        Assert.Equal(BlockTypes.TodoList, todo.Type);
        Assert.True(todo.Attributes.ContainsKey(AttributeKeys.Checked));
        Assert.False(todo.Attributes.GetBool(AttributeKeys.Checked, true));

        var checkedTodo = TestHelpers.TextBlock(
            BlockTypes.TodoList,
            "/head",
            TestHelpers.Attrs(
                (AttributeKeys.Checked, true),
                (AttributeKeys.Level, 2),
                (AttributeKeys.Align, "center"),
                ("custom", "keep")),
            id: "todo-id");
        var checkedEditor = SlashTestHelpers.EditorAt(path, 5, checkedTodo);
        Assert.True(checkedEditor.TryOpenAt(path, 0));

        Assert.True(checkedEditor.Slash.Execute(SlashTestHelpers.CatalogItem(BlockInsertKind.Heading1)));

        var heading = Assert.Single(checkedEditor.State.Document.Root.Children);
        Assert.Equal(BlockTypes.Heading, heading.Type);
        Assert.Equal("todo-id", heading.Id);
        Assert.Equal(1, heading.Attributes.GetInt(AttributeKeys.Level));
        Assert.False(heading.Attributes.ContainsKey(AttributeKeys.Checked));
        Assert.Equal("center", heading.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal("keep", heading.Attributes.GetString("custom"));

        var alreadyCheckedTodo = TestHelpers.TextBlock(
            BlockTypes.TodoList,
            "/todo",
            TestHelpers.Attrs((AttributeKeys.Checked, true), (AttributeKeys.Align, "left")),
            id: "checked-id");
        var alreadyCheckedEditor = SlashTestHelpers.EditorAt(path, 5, alreadyCheckedTodo);
        Assert.True(alreadyCheckedEditor.TryOpenAt(path, 0));

        Assert.True(alreadyCheckedEditor.Slash.Execute(SlashTestHelpers.CatalogItem(BlockInsertKind.TodoList)));

        var sameTypeTodo = Assert.Single(alreadyCheckedEditor.State.Document.Root.Children);
        Assert.Equal(BlockTypes.TodoList, sameTypeTodo.Type);
        Assert.True(sameTypeTodo.Attributes.GetBool(AttributeKeys.Checked));
        Assert.Equal("left", sameTypeTodo.Attributes.GetString(AttributeKeys.Align));

        var headingToParagraph = TestHelpers.TextBlock(
            BlockTypes.Heading,
            "/text",
            TestHelpers.Attrs(
                (AttributeKeys.Level, 3),
                (AttributeKeys.Checked, true),
                (AttributeKeys.Align, "right")),
            id: "heading-id");
        var paragraphEditor = SlashTestHelpers.EditorAt(path, 5, headingToParagraph);
        Assert.True(paragraphEditor.TryOpenAt(path, 0));

        Assert.True(paragraphEditor.Slash.Execute(SlashTestHelpers.CatalogItem(BlockInsertKind.Paragraph)));

        var paragraph = Assert.Single(paragraphEditor.State.Document.Root.Children);
        Assert.Equal(BlockTypes.Paragraph, paragraph.Type);
        Assert.Equal("heading-id", paragraph.Id);
        Assert.False(paragraph.Attributes.ContainsKey(AttributeKeys.Level));
        Assert.False(paragraph.Attributes.ContainsKey(AttributeKeys.Checked));
        Assert.Equal("right", paragraph.Attributes.GetString(AttributeKeys.Align));
    }

    [Fact]
    public void ExecuteDividerAndMathOnEmptyBlockReplaceInPlaceAndEnsureFollowingParagraph()
    {
        (BlockInsertKind Kind, string Query, string Type)[] cases =
        [
            (BlockInsertKind.Divider, "divider", BlockTypes.Divider),
            (BlockInsertKind.MathBlock, "equation", BlockTypes.Math),
        ];

        foreach (var (kind, query, expectedType) in cases)
        {
            var path = new NodePath(0);
            var followingPath = new NodePath(1);
            var editor = SlashTestHelpers.EditorAt();
            editor.InsertText("/");
            editor.InsertText(query);
            Assert.True(editor.Slash.IsOpen);
            Assert.Equal(kind, editor.Slash.Menu.SelectedItem?.Kind);
            var undoBefore = editor.State.History.UndoCount;

            Assert.True(editor.Slash.ExecuteSelected());

            Assert.False(editor.Slash.IsOpen);
            Assert.Equal(undoBefore + 1, editor.State.History.UndoCount);
            Assert.Equal(HistoryKind.Structural, editor.State.History.UndoEntries[^1].Kind);
            Assert.Equal(2, editor.State.Document.Root.Children.Count);
            var inserted = editor.State.Document.Root.Children[0];
            Assert.Equal(expectedType, inserted.Type);
            Assert.Null(inserted.Delta);
            var following = editor.State.Document.Root.Children[1];
            Assert.Equal(BlockTypes.Paragraph, following.Type);
            Assert.Equal(string.Empty, following.Delta!.PlainText);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(followingPath, 0)),
                editor.State.Selection);
            if (kind == BlockInsertKind.Divider)
            {
                Assert.IsType<DividerBlockViewModel>(editor.Blocks[0]);
            }
            else
            {
                Assert.IsType<MathBlockViewModel>(editor.Blocks[0]);
            }

            var home = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);
            Assert.True(home.HasCaret);
            Assert.Equal(0, home.CaretOffset);
            Assert.True(home.Content.IsEmpty);

            editor.UndoCommand.Execute(null);

            Assert.False(editor.Slash.IsOpen);
            Assert.Equal(undoBefore, editor.State.History.UndoCount);
            var restored = Assert.Single(editor.State.Document.Root.Children);
            Assert.Equal(BlockTypes.Paragraph, restored.Type);
            Assert.Equal("/" + query, restored.Delta!.PlainText);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(path, 1 + query.Length)),
                editor.State.Selection);

            editor.RedoCommand.Execute(null);

            Assert.False(editor.Slash.IsOpen);
            Assert.Equal(2, editor.State.Document.Root.Children.Count);
            Assert.Equal(expectedType, editor.State.Document.Root.Children[0].Type);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(followingPath, 0)),
                editor.State.Selection);
        }
    }

    [Fact]
    public void ExecuteDividerAndMathOnNonEmptyBlockPreserveTextInsertAfterAndSelectFollowingParagraph()
    {
        (BlockInsertKind Kind, string Query, string Type)[] cases =
        [
            (BlockInsertKind.Divider, "div", BlockTypes.Divider),
            (BlockInsertKind.MathBlock, "math", BlockTypes.Math),
        ];

        foreach (var (kind, query, expectedType) in cases)
        {
            var path = new NodePath(0);
            var caretAfterQuery = 6 + 1 + query.Length;
            // Place the caret immediately after "/query" (before the trailing " beta").
            var editor = SlashTestHelpers.EditorAt($"alpha /{query} beta", caretAfterQuery);
            Assert.True(editor.TryOpenAt(path, 6));
            Assert.Equal(query, editor.Slash.Query);
            Assert.Equal(kind, editor.Slash.Menu.SelectedItem?.Kind);
            var undoBefore = editor.State.History.UndoCount;
            var originalText = $"alpha /{query} beta";

            Assert.True(editor.Slash.ExecuteSelected());

            Assert.False(editor.Slash.IsOpen);
            Assert.Equal(undoBefore + 1, editor.State.History.UndoCount);
            Assert.Equal(3, editor.State.Document.Root.Children.Count);
            var current = editor.State.Document.Root.Children[0];
            Assert.Equal(BlockTypes.Paragraph, current.Type);
            Assert.Equal("alpha  beta", current.Delta!.PlainText);
            var inserted = editor.State.Document.Root.Children[1];
            Assert.Equal(expectedType, inserted.Type);
            Assert.Null(inserted.Delta);
            var home = editor.State.Document.Root.Children[2];
            Assert.Equal(BlockTypes.Paragraph, home.Type);
            Assert.Equal(string.Empty, home.Delta!.PlainText);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 0)),
                editor.State.Selection);

            editor.UndoCommand.Execute(null);

            Assert.False(editor.Slash.IsOpen);
            Assert.Equal(undoBefore, editor.State.History.UndoCount);
            var restored = Assert.Single(editor.State.Document.Root.Children);
            Assert.Equal(BlockTypes.Paragraph, restored.Type);
            Assert.Equal(originalText, restored.Delta!.PlainText);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(path, caretAfterQuery)),
                editor.State.Selection);

            editor.RedoCommand.Execute(null);

            Assert.Equal(3, editor.State.Document.Root.Children.Count);
            Assert.Equal(expectedType, editor.State.Document.Root.Children[1].Type);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 0)),
                editor.State.Selection);
        }
    }

    [Fact]
    public void ExecuteDividerBeforeExistingSiblingInsertsAndSelectsEmptyParagraphHome()
    {
        var path = new NodePath(0);
        var editor = SlashTestHelpers.EditorAt(
            path,
            9,
            TestHelpers.Paragraph("text /div"),
            TestHelpers.Paragraph("next"));
        Assert.True(editor.TryOpenAt(path, 5));
        Assert.Equal("div", editor.Slash.Query);

        Assert.True(editor.Slash.ExecuteSelected());

        Assert.False(editor.Slash.IsOpen);
        Assert.Equal(4, editor.State.Document.Root.Children.Count);
        Assert.Equal("text ", editor.State.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal(BlockTypes.Divider, editor.State.Document.Root.Children[1].Type);
        Assert.Equal(BlockTypes.Paragraph, editor.State.Document.Root.Children[2].Type);
        Assert.Equal(string.Empty, editor.State.Document.Root.Children[2].Delta!.PlainText);
        Assert.Equal("next", editor.State.Document.Root.Children[3].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 0)),
            editor.State.Selection);
        Assert.True(editor.TryFindBlock(new NodePath(2), out var home));
        var paragraph = Assert.IsType<ParagraphBlockViewModel>(home);
        Assert.True(paragraph.HasCaret);
        Assert.Equal(0, paragraph.CaretOffset);

        editor.UndoCommand.Execute(null);

        Assert.Equal(2, editor.State.Document.Root.Children.Count);
        Assert.Equal("text /div", editor.State.Document.Root.Children[0].Delta!.PlainText);
        Assert.Equal("next", editor.State.Document.Root.Children[1].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(path, 9)),
            editor.State.Selection);
    }

    [Fact]
    public void ExecuteDividerReusesExistingFollowingEmptyParagraph()
    {
        var path = new NodePath(0);
        var empty = TestHelpers.Paragraph();
        var editor = SlashTestHelpers.EditorAt(
            path,
            4,
            TestHelpers.Paragraph("/div"),
            empty);
        Assert.True(editor.TryOpenAt(path, 0));

        Assert.True(editor.Slash.Execute(SlashTestHelpers.CatalogItem(BlockInsertKind.Divider)));

        Assert.Equal(2, editor.State.Document.Root.Children.Count);
        Assert.Equal(BlockTypes.Divider, editor.State.Document.Root.Children[0].Type);
        Assert.Same(empty, editor.State.Document.Root.Children[1]);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            editor.State.Selection);
    }

    [Fact]
    public void ExecuteColumnsOnEmptyBlockReplaceInPlaceAndSelectFirstCellParagraph()
    {
        (BlockInsertKind Kind, int Columns)[] cases =
        [
            (BlockInsertKind.Columns2, 2),
            (BlockInsertKind.Columns3, 3),
        ];

        foreach (var (kind, columnCount) in cases)
        {
            var path = new NodePath(0);
            var firstCellPath = new NodePath(0, 0, 0);
            var editor = SlashTestHelpers.EditorAt();
            editor.InsertText("/");
            var undoBefore = editor.State.History.UndoCount;

            Assert.True(editor.Slash.Execute(SlashTestHelpers.CatalogItem(kind)));

            Assert.False(editor.Slash.IsOpen);
            Assert.Equal(undoBefore + 1, editor.State.History.UndoCount);
            var list = Assert.Single(editor.State.Document.Root.Children);
            Assert.Equal(BlockTypes.ColumnList, list.Type);
            Assert.Equal(columnCount, list.Children.Count);
            foreach (var column in list.Children)
            {
                Assert.Equal(BlockTypes.Column, column.Type);
                var cell = Assert.Single(column.Children);
                Assert.Equal(BlockTypes.Paragraph, cell.Type);
                Assert.Equal(string.Empty, cell.Delta!.PlainText);
            }

            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(firstCellPath, 0)),
                editor.State.Selection);
            var listViewModel = Assert.IsType<ColumnListBlockViewModel>(Assert.Single(editor.Blocks));
            Assert.Equal(columnCount, listViewModel.Children.Count);
            Assert.All(listViewModel.Children, column => Assert.IsType<ColumnBlockViewModel>(column));
            var firstCell = Assert.IsType<ParagraphBlockViewModel>(
                Assert.Single(listViewModel.Children[0].Children));
            Assert.True(firstCell.HasCaret);
            Assert.Equal(0, firstCell.CaretOffset);
            Assert.True(firstCell.Content.IsEmpty);

            editor.UndoCommand.Execute(null);

            Assert.Equal(undoBefore, editor.State.History.UndoCount);
            var restored = Assert.Single(editor.State.Document.Root.Children);
            Assert.Equal(BlockTypes.Paragraph, restored.Type);
            Assert.Equal("/", restored.Delta!.PlainText);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(path, 1)),
                editor.State.Selection);

            editor.RedoCommand.Execute(null);

            Assert.Equal(BlockTypes.ColumnList, Assert.Single(editor.State.Document.Root.Children).Type);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(firstCellPath, 0)),
                editor.State.Selection);
        }
    }

    [Fact]
    public void ExecuteColumnsOnNonEmptyBlockInsertAfterPreservingTextAndSelectFirstCell()
    {
        (BlockInsertKind Kind, int Columns)[] cases =
        [
            (BlockInsertKind.Columns2, 2),
            (BlockInsertKind.Columns3, 3),
        ];

        foreach (var (kind, columnCount) in cases)
        {
            var path = new NodePath(0);
            var editor = SlashTestHelpers.EditorAt("left /col right", 9);
            Assert.True(editor.TryOpenAt(path, 5));
            Assert.Equal("col", editor.Slash.Query);
            var undoBefore = editor.State.History.UndoCount;

            Assert.True(editor.Slash.Execute(SlashTestHelpers.CatalogItem(kind)));

            Assert.False(editor.Slash.IsOpen);
            Assert.Equal(undoBefore + 1, editor.State.History.UndoCount);
            Assert.Equal(2, editor.State.Document.Root.Children.Count);
            var current = editor.State.Document.Root.Children[0];
            Assert.Equal(BlockTypes.Paragraph, current.Type);
            Assert.Equal("left  right", current.Delta!.PlainText);
            var list = editor.State.Document.Root.Children[1];
            Assert.Equal(BlockTypes.ColumnList, list.Type);
            Assert.Equal(columnCount, list.Children.Count);
            Assert.All(list.Children, column =>
            {
                Assert.Equal(BlockTypes.Column, column.Type);
                var cell = Assert.Single(column.Children);
                Assert.Equal(BlockTypes.Paragraph, cell.Type);
                Assert.Equal(string.Empty, cell.Delta!.PlainText);
            });
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1, 0, 0), 0)),
                editor.State.Selection);

            editor.UndoCommand.Execute(null);

            Assert.Equal(undoBefore, editor.State.History.UndoCount);
            var restored = Assert.Single(editor.State.Document.Root.Children);
            Assert.Equal("left /col right", restored.Delta!.PlainText);
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(path, 9)),
                editor.State.Selection);
        }
    }

    [Fact]
    public void ExecuteDividerInsideColumnKeepsColumnNonEmptyAndSelectsFollowingParagraph()
    {
        var cellPath = new NodePath(0, 0, 0);
        var column = TestHelpers.NonTextBlock(
            BlockTypes.Column,
            children: [TestHelpers.Paragraph("/div")]);
        var list = TestHelpers.NonTextBlock(BlockTypes.ColumnList, children: [column]);
        var editor = SlashTestHelpers.EditorAt(cellPath, 4, list);
        Assert.True(editor.TryOpenAt(cellPath, 0));

        Assert.True(editor.Slash.Execute(SlashTestHelpers.CatalogItem(BlockInsertKind.Divider)));

        Assert.False(editor.Slash.IsOpen);
        var rootList = Assert.Single(editor.State.Document.Root.Children);
        Assert.Equal(BlockTypes.ColumnList, rootList.Type);
        var updatedColumn = Assert.Single(rootList.Children);
        Assert.Equal(BlockTypes.Column, updatedColumn.Type);
        Assert.Equal(2, updatedColumn.Children.Count);
        Assert.Equal(BlockTypes.Divider, updatedColumn.Children[0].Type);
        Assert.Equal(BlockTypes.Paragraph, updatedColumn.Children[1].Type);
        Assert.Equal(string.Empty, updatedColumn.Children[1].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 1), 0)),
            editor.State.Selection);
        Assert.True(editor.TryFindBlock(new NodePath(0, 0, 1), out var home));
        var paragraph = Assert.IsType<ParagraphBlockViewModel>(home);
        Assert.True(paragraph.HasCaret);
        Assert.Equal(0, paragraph.CaretOffset);

        editor.UndoCommand.Execute(null);

        Assert.Single(editor.State.Document.Root.Children);
        var restoredCell = editor.State.Document.GetNode(cellPath);
        Assert.Equal(BlockTypes.Paragraph, restoredCell.Type);
        Assert.Equal("/div", restoredCell.Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(cellPath, 4)),
            editor.State.Selection);
    }

    [Fact]
    public void ExecuteSelectedAndExecuteReturnFalseWhenClosedOrWithoutSelection()
    {
        var editor = SlashTestHelpers.EditorAt();
        var item = SlashTestHelpers.CatalogItem(BlockInsertKind.Heading1);
        var initialDocument = editor.State.Document;

        Assert.False(editor.Slash.ExecuteSelected());
        Assert.False(editor.Slash.Execute(item));
        Assert.Same(initialDocument, editor.State.Document);
        Assert.Equal(0, editor.State.History.UndoCount);

        editor.InsertText("/");
        editor.InsertText("zzzz");
        var noMatchDocument = editor.State.Document;
        var undoBefore = editor.State.History.UndoCount;

        Assert.True(editor.Slash.IsOpen);
        Assert.Null(editor.Slash.Menu.SelectedItem);
        Assert.False(editor.Slash.ExecuteSelected());
        Assert.True(editor.Slash.IsOpen);
        Assert.Same(noMatchDocument, editor.State.Document);
        Assert.Equal(undoBefore, editor.State.History.UndoCount);
        Assert.Equal("/zzzz", SlashTestHelpers.BlockText(editor.State.Document, new NodePath(0)));

        editor.Slash.Dismiss();

        Assert.False(editor.Slash.Execute(item));
        Assert.Same(noMatchDocument, editor.State.Document);
        Assert.Equal(undoBefore, editor.State.History.UndoCount);
    }

    [Fact]
    public void ReadOnlyEditorDoesNotOpenOrExecuteSlashSession()
    {
        var path = new NodePath(0);
        var readOnlyEditor = SlashTestHelpers.EditorAt("abc", 3);
        readOnlyEditor.IsEditable = false;
        var readOnlyDocument = readOnlyEditor.State.Document;

        readOnlyEditor.InsertText("/");

        Assert.Same(readOnlyDocument, readOnlyEditor.State.Document);
        Assert.Equal("abc", SlashTestHelpers.BlockText(readOnlyEditor.State.Document, path));
        Assert.False(readOnlyEditor.Slash.IsOpen);
        Assert.Equal(0, readOnlyEditor.State.History.UndoCount);

        var existingSlash = SlashTestHelpers.EditorAt("/head", 5);
        existingSlash.IsEditable = false;
        Assert.False(existingSlash.TryOpenAt(path, 0));
        Assert.False(existingSlash.Slash.IsOpen);
        Assert.False(existingSlash.Slash.Execute(SlashTestHelpers.CatalogItem(BlockInsertKind.Heading1)));

        var activeEditor = SlashTestHelpers.EditorAt();
        activeEditor.InsertText("/");
        activeEditor.InsertText("head");
        Assert.True(activeEditor.Slash.IsOpen);
        var activeDocument = activeEditor.State.Document;
        var activeSelection = activeEditor.State.Selection;
        var undoBefore = activeEditor.State.History.UndoCount;

        activeEditor.IsEditable = false;

        Assert.False(activeEditor.Slash.IsOpen);
        Assert.Same(activeDocument, activeEditor.State.Document);
        Assert.Equal(activeSelection, activeEditor.State.Selection);
        Assert.False(activeEditor.Slash.ExecuteSelected());
        Assert.False(activeEditor.Slash.Execute(SlashTestHelpers.CatalogItem(BlockInsertKind.Heading1)));
        Assert.Same(activeDocument, activeEditor.State.Document);
        Assert.Equal(undoBefore, activeEditor.State.History.UndoCount);
        Assert.Equal("/head", SlashTestHelpers.BlockText(activeEditor.State.Document, path));
    }

    [Fact]
    public void PlusMenuFlowUsesInsertBlockKindAfterPathWithoutOpeningSlashSession()
    {
        var path = new NodePath(0);
        var editor = SlashTestHelpers.EditorAt("existing", 3);
        var menu = new BlockInsertMenuViewModel();
        menu.Open();
        menu.SetQuery("heading 2");
        Assert.Equal(BlockInsertKind.Heading2, menu.SelectedItem?.Kind);
        var item = Assert.IsAssignableFrom<BlockMenuItem>(menu.SelectCurrent());

        Assert.True(editor.InsertBlockKind(item.Kind, path));

        Assert.False(editor.Slash.IsOpen);
        Assert.Equal(string.Empty, editor.Slash.Query);
        Assert.Equal(string.Empty, editor.Slash.Menu.Query);
        Assert.Equal(editor.Slash.Menu.AllItems, editor.Slash.Menu.Items);
        Assert.Equal(2, editor.State.Document.Root.Children.Count);
        Assert.Equal("existing", editor.State.Document.Root.Children[0].Delta!.PlainText);
        var heading = editor.State.Document.Root.Children[1];
        Assert.Equal(BlockTypes.Heading, heading.Type);
        Assert.Equal(2, heading.Attributes.GetInt(AttributeKeys.Level));
        Assert.Equal(string.Empty, heading.Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            editor.State.Selection);
        Assert.True(editor.TryFindBlock(new NodePath(1), out var block));
        var headingBlock = Assert.IsType<HeadingBlockViewModel>(block);
        Assert.Equal(2, headingBlock.Level);
        Assert.True(headingBlock.HasCaret);
        Assert.Equal(0, headingBlock.CaretOffset);
        Assert.Equal("heading 2", menu.Query);

        var dividerEditor = SlashTestHelpers.EditorAt("existing", 3);
        var dividerMenu = new BlockInsertMenuViewModel();
        dividerMenu.SetQuery("divider");
        var dividerItem = Assert.IsAssignableFrom<BlockMenuItem>(dividerMenu.SelectCurrent());
        Assert.Equal(BlockInsertKind.Divider, dividerItem.Kind);

        Assert.True(dividerEditor.InsertBlockKind(dividerItem.Kind, path));

        Assert.False(dividerEditor.Slash.IsOpen);
        Assert.Equal(3, dividerEditor.State.Document.Root.Children.Count);
        Assert.Equal(BlockTypes.Paragraph, dividerEditor.State.Document.Root.Children[0].Type);
        Assert.Equal(BlockTypes.Divider, dividerEditor.State.Document.Root.Children[1].Type);
        Assert.Equal(BlockTypes.Paragraph, dividerEditor.State.Document.Root.Children[2].Type);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 0)),
            dividerEditor.State.Selection);
    }

    [Fact]
    public void MoveSelectionAndDirectExecuteUseHighlightedAndExplicitItems()
    {
        var path = new NodePath(0);
        var editor = SlashTestHelpers.EditorAt();
        editor.InsertText("/");
        editor.InsertText("head");
        editor.Slash.MoveSelection(1);
        Assert.Equal(BlockInsertKind.Heading2, editor.Slash.Menu.SelectedItem?.Kind);

        Assert.True(editor.Slash.ExecuteSelected());

        Assert.False(editor.Slash.IsOpen);
        var selected = Assert.Single(editor.State.Document.Root.Children);
        Assert.Equal(BlockTypes.Heading, selected.Type);
        Assert.Equal(2, selected.Attributes.GetInt(AttributeKeys.Level));
        Assert.Equal(string.Empty, selected.Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(path, 0)),
            editor.State.Selection);

        var directEditor = SlashTestHelpers.EditorAt();
        directEditor.InsertText("/");
        Assert.True(directEditor.Slash.Execute(SlashTestHelpers.CatalogItem(BlockInsertKind.Heading3)));

        Assert.False(directEditor.Slash.IsOpen);
        var direct = Assert.Single(directEditor.State.Document.Root.Children);
        Assert.Equal(BlockTypes.Heading, direct.Type);
        Assert.Equal(3, direct.Attributes.GetInt(AttributeKeys.Level));
        Assert.Equal(string.Empty, direct.Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(path, 0)),
            directEditor.State.Selection);

        directEditor.Slash.MoveSelection(1);
        Assert.Equal(0, directEditor.Slash.Menu.SelectedIndex);
        Assert.Equal(string.Empty, directEditor.Slash.Menu.Query);
    }

    [Fact]
    public void ExecuteDividerOnEmptyParagraphWithAttributesInsertsAfterAndPreservesAttributes()
    {
        var path = new NodePath(0);
        var block = TestHelpers.TextBlock(
            BlockTypes.Paragraph,
            "/div",
            TestHelpers.Attrs((AttributeKeys.Align, "center")),
            id: "aligned-id");
        var editor = SlashTestHelpers.EditorAt(path, 4, block);
        Assert.True(editor.TryOpenAt(path, 0));

        Assert.True(editor.Slash.Execute(SlashTestHelpers.CatalogItem(BlockInsertKind.Divider)));

        Assert.True(editor.Slash.IsOpen is false);
        Assert.Equal(3, editor.State.Document.Root.Children.Count);
        var current = editor.State.Document.Root.Children[0];
        Assert.Equal(BlockTypes.Paragraph, current.Type);
        Assert.Equal("aligned-id", current.Id);
        Assert.Equal(string.Empty, current.Delta!.PlainText);
        Assert.Equal("center", current.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal(BlockTypes.Divider, editor.State.Document.Root.Children[1].Type);
        Assert.Equal(BlockTypes.Paragraph, editor.State.Document.Root.Children[2].Type);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 0)),
            editor.State.Selection);

        editor.UndoCommand.Execute(null);

        var restored = Assert.Single(editor.State.Document.Root.Children);
        Assert.Equal("aligned-id", restored.Id);
        Assert.Equal("/div", restored.Delta!.PlainText);
        Assert.Equal("center", restored.Attributes.GetString(AttributeKeys.Align));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(path, 4)),
            editor.State.Selection);
    }
}

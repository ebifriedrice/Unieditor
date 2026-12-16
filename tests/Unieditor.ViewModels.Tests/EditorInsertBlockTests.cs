using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class EditorInsertBlockTests
{
    private static EditorViewModel EditorWithSelection(string text = "existing", int offset = 3)
    {
        return new EditorViewModel(TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph(text)),
            new NodePath(0),
            offset));
    }

    private static NodePath ExpectedSelectionPath(
        BlockInsertKind kind,
        int insertedPathIndex,
        int followingTextPathIndex)
    {
        return kind switch
        {
            BlockInsertKind.Columns2 or BlockInsertKind.Columns3 => new NodePath(insertedPathIndex, 0, 0),
            BlockInsertKind.Divider or BlockInsertKind.MathBlock or BlockInsertKind.Image or BlockInsertKind.File => new NodePath(followingTextPathIndex),
            _ => new NodePath(insertedPathIndex),
        };
    }

    private static void AssertBlockMatchesKind(BlockViewModel block, BlockInsertKind kind)
    {
        switch (kind)
        {
            case BlockInsertKind.Paragraph:
                Assert.IsType<ParagraphBlockViewModel>(block);
                break;
            case BlockInsertKind.Heading1:
                Assert.Equal(1, Assert.IsType<HeadingBlockViewModel>(block).Level);
                break;
            case BlockInsertKind.Heading2:
                Assert.Equal(2, Assert.IsType<HeadingBlockViewModel>(block).Level);
                break;
            case BlockInsertKind.Heading3:
                Assert.Equal(3, Assert.IsType<HeadingBlockViewModel>(block).Level);
                break;
            case BlockInsertKind.BulletedList:
                Assert.IsType<BulletedListBlockViewModel>(block);
                break;
            case BlockInsertKind.NumberedList:
                Assert.IsType<NumberedListBlockViewModel>(block);
                break;
            case BlockInsertKind.TodoList:
                Assert.IsType<TodoBlockViewModel>(block);
                break;
            case BlockInsertKind.Quote:
                Assert.IsType<QuoteBlockViewModel>(block);
                break;
            case BlockInsertKind.Callout:
                Assert.IsType<CalloutBlockViewModel>(block);
                break;
            case BlockInsertKind.Divider:
                Assert.IsType<DividerBlockViewModel>(block);
                break;
            case BlockInsertKind.CodeBlock:
                Assert.IsType<CodeBlockViewModel>(block);
                break;
            case BlockInsertKind.MathBlock:
                Assert.IsType<MathBlockViewModel>(block);
                break;
            case BlockInsertKind.Image:
                var image = Assert.IsType<ImageBlockViewModel>(block);
                Assert.True(image.IsEmpty);
                Assert.NotEmpty(image.CanAcceptImagesOnly ? new[] { image } : Array.Empty<ImageBlockViewModel>());
                break;
            case BlockInsertKind.File:
                var file = Assert.IsType<FileBlockViewModel>(block);
                Assert.True(file.IsEmpty);
                Assert.False(file.CanAcceptImagesOnly);
                break;
            case BlockInsertKind.Columns2:
            case BlockInsertKind.Columns3:
                var list = Assert.IsType<ColumnListBlockViewModel>(block);
                Assert.Equal(
                    kind == BlockInsertKind.Columns2 ? 2 : 3,
                    list.Children.Count);
                Assert.All(list.Children, column =>
                {
                    Assert.IsType<ColumnBlockViewModel>(column);
                    Assert.IsType<ParagraphBlockViewModel>(Assert.Single(column.Children));
                });
                break;
            default:
                throw new InvalidOperationException("Unknown test kind.");
        }
    }

    public static TheoryData<BlockInsertKind, string> AllInsertKinds =>
    [
        (BlockInsertKind.Paragraph, BlockTypes.Paragraph),
        (BlockInsertKind.Heading1, BlockTypes.Heading),
        (BlockInsertKind.Heading2, BlockTypes.Heading),
        (BlockInsertKind.Heading3, BlockTypes.Heading),
        (BlockInsertKind.BulletedList, BlockTypes.BulletedList),
        (BlockInsertKind.NumberedList, BlockTypes.NumberedList),
        (BlockInsertKind.TodoList, BlockTypes.TodoList),
        (BlockInsertKind.Quote, BlockTypes.Quote),
        (BlockInsertKind.Callout, BlockTypes.Callout),
        (BlockInsertKind.Divider, BlockTypes.Divider),
        (BlockInsertKind.CodeBlock, BlockTypes.Code),
        (BlockInsertKind.MathBlock, BlockTypes.Math),
        (BlockInsertKind.Columns2, BlockTypes.ColumnList),
        (BlockInsertKind.Columns3, BlockTypes.ColumnList),
        (BlockInsertKind.Image, BlockTypes.Image),
        (BlockInsertKind.File, BlockTypes.File),
    ];

    [Theory]
    [MemberData(nameof(AllInsertKinds))]
    public void InsertBlockKindAtSelectionCreatesEveryKindAndSelectsCaretHome(
        BlockInsertKind kind,
        string expectedType)
    {
        var editor = EditorWithSelection();
        var state = editor.State;
        var existing = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);

        Assert.True(editor.InsertBlockKind(kind));

        var expectedTopLevelCount = kind is BlockInsertKind.Divider or BlockInsertKind.MathBlock or BlockInsertKind.Image or BlockInsertKind.File ? 3 : 2;
        Assert.Equal(expectedTopLevelCount, editor.Blocks.Count);
        Assert.Equal(expectedType, editor.Blocks[1].Type);
        AssertBlockMatchesKind(editor.Blocks[1], kind);
        Assert.Equal(new NodePath(0), existing.Path);
        Assert.Equal(new NodePath(1), editor.Blocks[1].Path);
        Assert.Equal(1, state.History.UndoCount);

        var expectedSelectionPath = ExpectedSelectionPath(kind, insertedPathIndex: 1, followingTextPathIndex: 2);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(expectedSelectionPath, 0)),
            state.Selection);
        Assert.True(editor.TryFindBlock(expectedSelectionPath, out var selectedBlock));
        if (selectedBlock is TextBlockViewModel selectedText)
        {
            Assert.True(selectedText.HasCaret);
            Assert.Equal(0, selectedText.CaretOffset);
            Assert.Equal(0, selectedText.SelectionStart);
            Assert.Equal(0, selectedText.SelectionEnd);
        }
        else
        {
            Assert.NotNull(selectedBlock);
        }

        Assert.NotSame(existing, editor.Blocks[1]);
        Assert.False(existing.HasCaret);
        Assert.Equal(-1, existing.CaretOffset);

        editor.UndoCommand.Execute(null);

        Assert.Single(editor.Blocks);
        Assert.True(existing.HasCaret);
        Assert.Equal(3, existing.CaretOffset);
        Assert.False(editor.CanUndo);

        editor.RedoCommand.Execute(null);

        Assert.Equal(expectedTopLevelCount, editor.Blocks.Count);
        Assert.Equal(expectedType, editor.Blocks[1].Type);
    }

    [Theory]
    [MemberData(nameof(AllInsertKinds))]
    public void InsertBlockKindAfterSpecificBlockCreatesEveryKindAndSelectsCaretHome(
        BlockInsertKind kind,
        string expectedType)
    {
        var editor = new EditorViewModel(TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("one"), TestHelpers.Paragraph("two")),
            new NodePath(0),
            2));
        var state = editor.State;
        var first = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
        var second = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);

        Assert.True(editor.InsertBlockKind(kind, new NodePath(0)));

        Assert.Equal(3, editor.Blocks.Count);
        Assert.Equal(expectedType, editor.Blocks[1].Type);
        AssertBlockMatchesKind(editor.Blocks[1], kind);
        Assert.Same(first, editor.Blocks[0]);
        Assert.Same(second, editor.Blocks[2]);
        Assert.Equal(new NodePath(0), first.Path);
        Assert.Equal(new NodePath(1), editor.Blocks[1].Path);
        Assert.Equal(new NodePath(2), second.Path);
        Assert.Equal(1, state.History.UndoCount);

        var expectedSelectionPath = ExpectedSelectionPath(kind, insertedPathIndex: 1, followingTextPathIndex: 2);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(expectedSelectionPath, 0)),
            state.Selection);
        if (expectedSelectionPath == new NodePath(2))
        {
            Assert.True(second.HasCaret);
            Assert.Equal(0, second.CaretOffset);
            Assert.False(first.HasCaret);
        }
        else if (kind is BlockInsertKind.Columns2 or BlockInsertKind.Columns3)
        {
            Assert.False(first.HasCaret);
            Assert.False(second.HasCaret);
            Assert.True(editor.TryFindBlock(new NodePath(1, 0, 0), out var cell));
            var cellText = Assert.IsType<ParagraphBlockViewModel>(cell);
            Assert.True(cellText.HasCaret);
            Assert.Equal(0, cellText.CaretOffset);
        }
        else if (editor.TryFindBlock(new NodePath(1), out var inserted) && inserted is TextBlockViewModel insertedText)
        {
            Assert.True(insertedText.HasCaret);
            Assert.Equal(0, insertedText.CaretOffset);
            Assert.False(second.HasCaret);
        }

        editor.UndoCommand.Execute(null);

        Assert.Equal(2, editor.Blocks.Count);
        Assert.True(first.HasCaret);
        Assert.Equal(2, first.CaretOffset);
        Assert.True(second.HasCaret == false);
    }

    [Fact]
    public void InsertTextKindReplacesEmptyParagraphInPlaceAndColumnsUseSuppliedLayout()
    {
        var editor = new EditorViewModel(TestHelpers.Collapsed(
            TestHelpers.Page(new Node(BlockTypes.Paragraph, delta: Unieditor.Core.Text.TextDelta.Empty)),
            new NodePath(0),
            0));

        Assert.True(editor.InsertBlockKind(BlockInsertKind.Heading2));

        var heading = Assert.IsType<HeadingBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Equal(2, heading.Level);
        Assert.Equal(new NodePath(0), heading.Path);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            editor.State.Selection);

        var columnsEditor = new EditorViewModel(TestHelpers.Collapsed(
            TestHelpers.Page(new Node(BlockTypes.Paragraph, delta: Unieditor.Core.Text.TextDelta.Empty)),
            new NodePath(0),
            0));

        Assert.True(columnsEditor.InsertBlockKind(BlockInsertKind.Columns3));

        var list = Assert.IsType<ColumnListBlockViewModel>(Assert.Single(columnsEditor.Blocks));
        Assert.Equal(3, list.Children.Count);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 0)),
            columnsEditor.State.Selection);
        Assert.True(Assert.IsType<ParagraphBlockViewModel>(Assert.Single(list.Children[0].Children)).HasCaret);
    }

    [Fact]
    public void InsertNonTextAfterLastBlockAppendsParagraphAndSelectsIt()
    {
        var editor = EditorWithSelection();

        Assert.True(editor.InsertBlockKind(BlockInsertKind.Divider, new NodePath(0)));

        Assert.Equal(3, editor.Blocks.Count);
        Assert.IsType<DividerBlockViewModel>(editor.Blocks[1]);
        var home = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
        Assert.Equal(new NodePath(2), home.Path);
        Assert.True(home.HasCaret);
        Assert.Equal(0, home.CaretOffset);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 0)),
            editor.State.Selection);
    }

    [Fact]
    public void RawInsertApisSupportHeadingLevelsColumnsLinksAndDeterministicGuards()
    {
        var editor = EditorWithSelection();

        Assert.True(editor.InsertBlockAfter(new NodePath(0), BlockTypes.Heading, 2));

        var heading = Assert.IsType<HeadingBlockViewModel>(editor.Blocks[1]);
        Assert.Equal(2, heading.Level);
        Assert.Equal(new NodePath(1), heading.Path);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            editor.State.Selection);

        Assert.True(editor.InsertBlockAfter(new NodePath(1), BlockTypes.Heading));

        Assert.Equal(1, Assert.IsType<HeadingBlockViewModel>(editor.Blocks[2]).Level);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => editor.InsertBlockAfter(new NodePath(0), BlockTypes.Heading, 7));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => editor.InsertBlockAtSelection(BlockTypes.Heading, 0));
        Assert.False(editor.InsertBlockAfter(new NodePath(0), " "));
        Assert.False(editor.InsertBlockAfter(NodePath.Root, BlockTypes.Paragraph));
        Assert.False(editor.InsertBlockAfter(new NodePath(99), BlockTypes.Paragraph));
        Assert.False(editor.InsertBlockAtSelection(" "));

        var columnsEditor = EditorWithSelection();
        Assert.True(columnsEditor.InsertBlockAtSelection(BlockTypes.ColumnList));

        var list = Assert.IsType<ColumnListBlockViewModel>(columnsEditor.Blocks[1]);
        Assert.Equal(2, list.Children.Count);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1, 0, 0), 0)),
            columnsEditor.State.Selection);

        var afterColumnsEditor = EditorWithSelection();
        Assert.True(afterColumnsEditor.InsertBlockAfter(new NodePath(0), BlockTypes.ColumnList));

        var afterList = Assert.IsType<ColumnListBlockViewModel>(afterColumnsEditor.Blocks[1]);
        Assert.Equal(2, afterList.Children.Count);
        Assert.Equal(new NodePath(1), afterList.Path);

        var mathEditor = EditorWithSelection();
        Assert.True(mathEditor.InsertBlockAfter(new NodePath(0), BlockTypes.Math));

        Assert.IsType<MathBlockViewModel>(mathEditor.Blocks[1]);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 0)),
            mathEditor.State.Selection);
        Assert.True(Assert.IsType<ParagraphBlockViewModel>(mathEditor.Blocks[2]).HasCaret);

        var codeEditor = EditorWithSelection();
        Assert.True(codeEditor.InsertBlockAfter(new NodePath(0), BlockTypes.Code));

        Assert.IsType<CodeBlockViewModel>(codeEditor.Blocks[1]);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            codeEditor.State.Selection);

        var calloutEditor = EditorWithSelection();
        Assert.True(calloutEditor.InsertBlockAtSelection(BlockTypes.Callout));

        Assert.IsType<CalloutBlockViewModel>(calloutEditor.Blocks[1]);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            calloutEditor.State.Selection);

        var dividerEditor = EditorWithSelection();
        Assert.True(dividerEditor.InsertBlockAtSelection(BlockTypes.Divider));

        Assert.IsType<DividerBlockViewModel>(dividerEditor.Blocks[1]);
        Assert.IsType<ParagraphBlockViewModel>(dividerEditor.Blocks[2]);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 0)),
            dividerEditor.State.Selection);

        var linkEditor = EditorWithSelection();
        Assert.True(linkEditor.InsertBlockAfter(new NodePath(0), BlockTypes.Bookmark));

        Assert.Equal(3, linkEditor.Blocks.Count);
        Assert.IsType<LinkCardBlockViewModel>(linkEditor.Blocks[1]);
        var linkHome = Assert.IsType<ParagraphBlockViewModel>(linkEditor.Blocks[2]);
        Assert.True(linkHome.HasCaret);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(2), 0)),
            linkEditor.State.Selection);
        Assert.Equal(1, linkEditor.State.History.UndoCount);
    }

    [Fact]
    public void InsertBlockBeforeInsertsSiblingAboveAnchorAndRespectsEditableGuard()
    {
        var editor = new EditorViewModel(TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("alpha"), TestHelpers.Paragraph("bravo")),
            new NodePath(1),
            2));
        var state = editor.State;
        var second = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[1]);

        Assert.True(editor.InsertBlockBefore(new NodePath(1), BlockTypes.Heading, 2));

        Assert.Equal(3, editor.Blocks.Count);
        Assert.Equal("alpha", editor.State.Document.Root.Children[0].Delta!.PlainText);
        var heading = Assert.IsType<HeadingBlockViewModel>(editor.Blocks[1]);
        Assert.Equal(2, heading.Level);
        Assert.Equal(new NodePath(1), heading.Path);
        Assert.Same(second, editor.Blocks[2]);
        Assert.Equal(new NodePath(2), second.Path);
        Assert.True(heading.HasCaret);
        Assert.Equal(0, heading.CaretOffset);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 0)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        editor.UndoCommand.Execute(null);
        Assert.Equal(2, editor.Blocks.Count);
        Assert.Same(second, editor.Blocks[1]);
        Assert.Equal(new NodePath(1), second.Path);

        Assert.False(editor.InsertBlockBefore(NodePath.Root, BlockTypes.Paragraph));
        Assert.False(editor.InsertBlockBefore(new NodePath(99), BlockTypes.Paragraph));
        Assert.False(editor.InsertBlockBefore(new NodePath(0), " "));
        Assert.False(editor.InsertBlockBefore(new NodePath(0), BlockTypes.ColumnList));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => editor.InsertBlockBefore(new NodePath(0), BlockTypes.Heading, 7));
        editor.IsEditable = false;
        Assert.False(editor.InsertBlockBefore(new NodePath(0), BlockTypes.Paragraph));
        Assert.Equal(2, editor.Blocks.Count);
        Assert.Equal(0, editor.State.History.UndoCount);
    }

    [Fact]
    public void InsertBlockBeforeParagraphPlacesNewEmptyBlockInSameColumnParent()
    {
        var document = TestHelpers.Page(
            new Node(
                BlockTypes.ColumnList,
                children:
                [
                    new Node(
                        BlockTypes.Column,
                        children: [TestHelpers.Paragraph("cell")]),
                ]));
        var editor = new EditorViewModel(TestHelpers.Collapsed(document, new NodePath(0, 0, 0), 2));
        var state = editor.State;

        Assert.True(editor.InsertBlockBefore(new NodePath(0, 0, 0), BlockTypes.Paragraph));

        var list = Assert.IsType<ColumnListBlockViewModel>(Assert.Single(editor.Blocks));
        var column = Assert.IsType<ColumnBlockViewModel>(Assert.Single(list.Children));
        Assert.Equal(2, column.Children.Count);
        var inserted = Assert.IsType<ParagraphBlockViewModel>(column.Children[0]);
        Assert.Equal(new NodePath(0, 0, 0), inserted.Path);
        Assert.Equal(string.Empty, inserted.Content.Text);
        Assert.True(inserted.HasCaret);
        Assert.Equal(0, inserted.CaretOffset);
        Assert.Equal("cell", editor.State.Document.Root.Children[0].Children[0].Children[1].Delta!.PlainText);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 0)),
            state.Selection);
        Assert.Equal(1, state.History.UndoCount);
    }

    [Fact]
    public void InsertBlockApisRespectIsEditableForEveryKind()
    {
        var document = TestHelpers.Page(TestHelpers.Paragraph("A"), TestHelpers.Paragraph("B"));
        var state = TestHelpers.Collapsed(document, new NodePath(0), 1);
        var editor = new EditorViewModel(state) { IsEditable = false };

        foreach (var kind in Enum.GetValues<BlockInsertKind>())
        {
            Assert.False(editor.InsertBlockKind(kind));
            Assert.False(editor.InsertBlockKind(kind, new NodePath(0)));
        }

        Assert.False(editor.InsertBlockAfter(new NodePath(0), BlockTypes.Paragraph));
        Assert.False(editor.InsertBlockAfter(new NodePath(0), BlockTypes.Heading, 2));
        Assert.False(editor.InsertBlockAtSelection(BlockTypes.Paragraph));
        Assert.False(editor.InsertBlockAtSelection(BlockTypes.ColumnList));
        Assert.False(editor.InsertBlockAfter(new NodePath(0), BlockTypes.ColumnList));
        Assert.Same(document, state.Document);
        Assert.Equal(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1)), state.Selection);
        Assert.Equal(0, state.History.UndoCount);
        Assert.Equal(2, editor.Blocks.Count);
    }
}

using Unieditor.Core.Blocks;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class ExtensionBlockViewModelTests
{
    private static EditorViewModel EditorAt(Document document, NodePath path, int offset)
    {
        return new EditorViewModel(
            new EditorState(
                document,
                DocumentSelection.Collapsed(new DocumentPosition(path, offset))));
    }

    private static EditorViewModel BlankEditor()
    {
        return EditorAt(Document.Blank(withInitialText: true), new NodePath(0), 0);
    }

    private static Node ColumnList(params Node[] columns)
    {
        return new Node(BlockTypes.ColumnList, children: columns);
    }

    private static Node Column(params Node[] children)
    {
        return new Node(BlockTypes.Column, children: children);
    }

    [Fact]
    public void CodeBlockViewModelMirrorsLanguageChangesAndDefaultsToEmpty()
    {
        var document = TestHelpers.Page(
            TestHelpers.TextBlock(
                BlockTypes.Code,
                "var x = 1;",
                TestHelpers.Attrs((AttributeKeys.Language, "csharp"))));
        var editor = EditorAt(document, new NodePath(0), 3);

        var block = Assert.IsType<CodeBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Equal("csharp", block.Language);
        Assert.True(block.HasLanguage);
        Assert.Equal("var x = 1;", block.Content.Text);
        Assert.True(block.HasCaret);
        Assert.Equal(3, block.CaretOffset);

        var changed = new List<string?>();
        block.PropertyChanged += (_, args) => changed.Add(args.PropertyName);
        Assert.True(BlockCommands.SetBlockAttributes(
            editor.State,
            new NodePath(0),
            TestHelpers.Attrs((AttributeKeys.Language, "fsharp"))));

        Assert.Same(block, editor.Blocks[0]);
        Assert.Equal("fsharp", block.Language);
        Assert.Contains(nameof(CodeBlockViewModel.Language), changed);

        Assert.True(BlockCommands.SetBlockAttributes(
            editor.State,
            new NodePath(0),
            TestHelpers.Attrs((AttributeKeys.Language, null))));
        Assert.Equal(string.Empty, block.Language);
        Assert.False(block.HasLanguage);

        var plainDocument = TestHelpers.Page(TestHelpers.TextBlock(BlockTypes.Code, "plain"));
        var plainEditor = new EditorViewModel(plainDocument);
        var plain = Assert.IsType<CodeBlockViewModel>(Assert.Single(plainEditor.Blocks));
        Assert.Equal(string.Empty, plain.Language);
        Assert.False(plain.HasLanguage);
    }

    [Fact]
    public void CalloutBlockViewModelDefaultsIconAndReadsAttributes()
    {
        var document = TestHelpers.Page(
            TestHelpers.TextBlock(BlockTypes.Callout, "Remember"),
            TestHelpers.TextBlock(
                BlockTypes.Callout,
                "Empty attrs",
                TestHelpers.Attrs((AttributeKeys.Icon, ""), (AttributeKeys.BackgroundColor, ""))),
            TestHelpers.TextBlock(
                BlockTypes.Callout,
                "Styled",
                TestHelpers.Attrs((AttributeKeys.Icon, "🔥"), (AttributeKeys.BackgroundColor, "#FDE68A"))));
        var editor = EditorAt(document, new NodePath(0), 0);

        var defaultCallout = Assert.IsType<CalloutBlockViewModel>(editor.Blocks[0]);
        Assert.Equal("💡", defaultCallout.Icon);
        Assert.Equal(CalloutBlockViewModel.DefaultIcon, defaultCallout.Icon);
        Assert.Null(defaultCallout.BackgroundColor);
        Assert.Equal("Remember", defaultCallout.Content.Text);

        var emptyAttrsCallout = Assert.IsType<CalloutBlockViewModel>(editor.Blocks[1]);
        Assert.Equal("💡", emptyAttrsCallout.Icon);
        Assert.Null(emptyAttrsCallout.BackgroundColor);

        var styledCallout = Assert.IsType<CalloutBlockViewModel>(editor.Blocks[2]);
        Assert.Equal("🔥", styledCallout.Icon);
        Assert.Equal("#FDE68A", styledCallout.BackgroundColor);

        Assert.True(BlockCommands.SetBlockAttributes(
            editor.State,
            new NodePath(2),
            TestHelpers.Attrs((AttributeKeys.Icon, "📌"), (AttributeKeys.BackgroundColor, null))));
        Assert.Same(styledCallout, editor.Blocks[2]);
        Assert.Equal("📌", styledCallout.Icon);
        Assert.Null(styledCallout.BackgroundColor);
    }

    [Fact]
    public void CalloutSetIconUpdatesAttributeAndPreservesNodeWithUndoRedo()
    {
        var document = TestHelpers.Page(
            TestHelpers.TextBlock(
                BlockTypes.Callout,
                "Remember",
                TestHelpers.Attrs(
                    (AttributeKeys.Icon, "🔥"),
                    (AttributeKeys.BackgroundColor, "#FDE68A")),
                children: [TestHelpers.Paragraph("child")],
                id: "callout-1"));
        var editor = EditorAt(document, new NodePath(0), 3);
        var callout = Assert.IsType<CalloutBlockViewModel>(Assert.Single(editor.Blocks));
        var selection = editor.Selection;
        Assert.Equal("🔥", callout.Icon);
        Assert.Equal("#FDE68A", callout.BackgroundColor);
        Assert.True(callout.HasCaret);
        Assert.Equal(3, callout.CaretOffset);

        Assert.True(callout.SetIcon("📌"));
        var node = editor.State.Document.Root.Children[0];
        Assert.Equal("📌", callout.Icon);
        Assert.Equal("📌", node.Attributes.GetString(AttributeKeys.Icon));
        Assert.Equal("#FDE68A", node.Attributes.GetString(AttributeKeys.BackgroundColor));
        Assert.Equal("Remember", node.Delta!.PlainText);
        Assert.Equal("callout-1", node.Id);
        Assert.Equal("child", Assert.Single(node.Children).Delta!.PlainText);
        Assert.Equal(selection, editor.Selection);
        Assert.True(callout.HasCaret);
        Assert.Equal(3, callout.CaretOffset);
        Assert.Equal(1, editor.State.History.UndoCount);
        Assert.False(callout.SetIcon("📌"));
        Assert.Equal(1, editor.State.History.UndoCount);

        editor.UndoCommand.Execute(null);
        Assert.Equal("🔥", callout.Icon);
        Assert.Equal("🔥", editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Icon));
        Assert.Equal(selection, editor.Selection);

        editor.RedoCommand.Execute(null);
        Assert.Equal("📌", callout.Icon);
        Assert.Equal("📌", editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Icon));
        Assert.Equal(selection, editor.Selection);

        Assert.True(callout.SetIcon(null));
        node = editor.State.Document.Root.Children[0];
        Assert.Equal(CalloutBlockViewModel.DefaultIcon, callout.Icon);
        Assert.False(node.Attributes.ContainsKey(AttributeKeys.Icon));
        Assert.Equal("#FDE68A", node.Attributes.GetString(AttributeKeys.BackgroundColor));
        Assert.Equal("Remember", node.Delta!.PlainText);
        Assert.Equal("child", Assert.Single(node.Children).Delta!.PlainText);
        Assert.Equal(selection, editor.Selection);
        Assert.True(callout.HasCaret);
        Assert.Equal(3, callout.CaretOffset);

        editor.UndoCommand.Execute(null);
        Assert.Equal("📌", callout.Icon);
        editor.RedoCommand.Execute(null);
        Assert.Equal(CalloutBlockViewModel.DefaultIcon, callout.Icon);
        Assert.False(editor.State.Document.Root.Children[0].Attributes.ContainsKey(AttributeKeys.Icon));
    }

    [Fact]
    public void CalloutSetIconRespectsIsEditable()
    {
        var document = TestHelpers.Page(
            TestHelpers.TextBlock(
                BlockTypes.Callout,
                "Note",
                TestHelpers.Attrs((AttributeKeys.Icon, "🔥"))));
        var editor = EditorAt(document, new NodePath(0), 2);
        var callout = Assert.IsType<CalloutBlockViewModel>(Assert.Single(editor.Blocks));
        var selection = editor.Selection;

        editor.IsEditable = false;

        Assert.False(callout.SetIcon("📌"));
        Assert.False(callout.SetIcon(null));
        Assert.Equal("🔥", callout.Icon);
        Assert.Equal("🔥", editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Icon));
        Assert.Equal(0, editor.State.History.UndoCount);
        Assert.Equal(selection, editor.Selection);

        editor.IsEditable = true;

        Assert.True(callout.SetIcon("📌"));
        Assert.Equal("📌", callout.Icon);
        Assert.Equal("📌", editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Icon));
        Assert.Equal(1, editor.State.History.UndoCount);
    }

    [Fact]
    public void CalloutIconPersistsOnImmutableNodeAndReloadsIntoAnotherEditor()
    {
        var document = TestHelpers.Page(
            TestHelpers.TextBlock(
                BlockTypes.Callout,
                "Tip",
                TestHelpers.Attrs(
                    (AttributeKeys.Icon, "🔥"),
                    (AttributeKeys.BackgroundColor, "#FDE68A"))));
        var editor = EditorAt(document, new NodePath(0), 1);
        var callout = Assert.IsType<CalloutBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.True(callout.SetIcon("🚀"));

        var calloutNode = editor.State.Document.Root.Children[0];
        Assert.Equal("🚀", calloutNode.Attributes.GetString(AttributeKeys.Icon));
        Assert.Equal("#FDE68A", calloutNode.Attributes.GetString(AttributeKeys.BackgroundColor));

        var loaded = new EditorViewModel(Document.Blank(withInitialText: false));
        loaded.ReplaceDocument(editor.State.Document);
        var loadedCallout = Assert.IsType<CalloutBlockViewModel>(Assert.Single(loaded.Blocks));
        Assert.Equal("🚀", loadedCallout.Icon);
        Assert.Equal("#FDE68A", loadedCallout.BackgroundColor);
        Assert.Equal("Tip", loadedCallout.Content.Text);

        Assert.True(loadedCallout.SetIcon(null));
        var clearedNode = loaded.State.Document.Root.Children[0];
        Assert.False(clearedNode.Attributes.ContainsKey(AttributeKeys.Icon));
        Assert.Equal("#FDE68A", clearedNode.Attributes.GetString(AttributeKeys.BackgroundColor));

        var reloaded = new EditorViewModel(Document.Blank(withInitialText: false));
        reloaded.ReplaceDocument(loaded.State.Document);
        var reloadedCallout = Assert.IsType<CalloutBlockViewModel>(Assert.Single(reloaded.Blocks));
        Assert.Equal(CalloutBlockViewModel.DefaultIcon, reloadedCallout.Icon);
        Assert.Equal("#FDE68A", reloadedCallout.BackgroundColor);
        Assert.Equal("Tip", reloadedCallout.Content.Text);
    }

    [Fact]
    public void ColumnContainersReconcileChildrenPathsAndNestedSelectionOverlay()
    {
        var document = TestHelpers.Page(
            ColumnList(
                Column(TestHelpers.Paragraph("left")),
                Column(TestHelpers.Paragraph("right"), TestHelpers.Paragraph("more"))));
        var editor = EditorAt(document, new NodePath(0, 1, 0), 2);

        var list = Assert.IsType<ColumnListBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Same(list.Children, list.Columns);
        Assert.True(list.HasChildren);
        Assert.Equal(2, list.Columns.Count);

        var first = Assert.IsType<ColumnBlockViewModel>(list.Columns[0]);
        var second = Assert.IsType<ColumnBlockViewModel>(list.Columns[1]);
        Assert.Same(first.Children, first.Blocks);
        Assert.Same(second.Children, second.Blocks);
        Assert.Equal(new NodePath(0, 0), first.Path);
        Assert.Equal(new NodePath(0, 1), second.Path);
        Assert.Equal(1, first.Depth);

        var left = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(first.Children));
        Assert.Equal(new NodePath(0, 0, 0), left.Path);
        Assert.Equal(2, left.Depth);
        Assert.False(left.HasCaret);
        Assert.Equal(-1, left.CaretOffset);
        Assert.Equal("left", left.Content.Text);

        var right = Assert.IsType<ParagraphBlockViewModel>(second.Children[0]);
        Assert.Equal(new NodePath(0, 1, 0), right.Path);
        Assert.True(right.HasCaret);
        Assert.Equal(2, right.CaretOffset);
        Assert.Equal(2, right.SelectionStart);
        Assert.Equal(2, right.SelectionEnd);
        Assert.Equal("right", right.Content.Text);

        var more = Assert.IsType<ParagraphBlockViewModel>(second.Children[1]);
        Assert.Equal(new NodePath(0, 1, 1), more.Path);
        Assert.False(more.HasCaret);
        Assert.True(editor.TryFindBlock(new NodePath(0, 1, 1), out var found));
        Assert.Same(more, found);
    }

    [Fact]
    public void InsertColumnsCreatesNestedViewModelsAndNestedEditingReconciles()
    {
        var editor = BlankEditor();
        Assert.True(editor.InsertColumns(2));

        var list = Assert.IsType<ColumnListBlockViewModel>(Assert.Single(editor.Blocks));
        var firstColumn = Assert.IsType<ColumnBlockViewModel>(list.Columns[0]);
        var secondColumn = Assert.IsType<ColumnBlockViewModel>(list.Columns[1]);
        var firstCell = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(firstColumn.Children));
        var secondCell = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(secondColumn.Children));
        Assert.Equal(new NodePath(0, 0, 0), firstCell.Path);
        Assert.Equal(new NodePath(0, 1, 0), secondCell.Path);
        Assert.True(firstCell.HasCaret);
        Assert.Equal(0, firstCell.CaretOffset);
        Assert.False(secondCell.HasCaret);
        Assert.Equal(
            new DocumentSelection(new NodePath(0, 0, 0), 0, 0),
            editor.Selection);

        editor.InsertText("left");
        Assert.Equal("left", firstCell.Content.Text);
        Assert.Equal(4, firstCell.CaretOffset);
        Assert.Same(list, editor.Blocks[0]);
        Assert.Same(firstColumn, list.Columns[0]);
        Assert.Same(secondColumn, list.Columns[1]);

        Assert.True(editor.InsertNewline());
        editor.InsertText("second line");
        Assert.Equal(2, firstColumn.Children.Count);
        var splitCell = Assert.IsType<ParagraphBlockViewModel>(firstColumn.Children[1]);
        Assert.Equal(new NodePath(0, 0, 1), splitCell.Path);
        Assert.Equal("second line", splitCell.Content.Text);
        Assert.True(splitCell.HasCaret);
        Assert.False(firstCell.HasCaret);

        editor.SetCaret(new DocumentPosition(new NodePath(0, 1, 0), 0));
        editor.InsertText("right");
        Assert.Equal("right", secondCell.Content.Text);
        Assert.True(secondCell.HasCaret);
        Assert.Equal(5, secondCell.CaretOffset);
        Assert.False(splitCell.HasCaret);
        Assert.Same(list, editor.Blocks[0]);
    }

    [Fact]
    public void InsertCodeCalloutAndColumnsRespectEditableAndSelection()
    {
        var blank = BlankEditor();
        Assert.True(blank.InsertCodeBlock());
        var code = Assert.IsType<CodeBlockViewModel>(Assert.Single(blank.Blocks));
        Assert.Equal(BlockTypes.Code, code.Type);
        Assert.True(code.HasCaret);
        Assert.Equal(0, code.CaretOffset);
        Assert.Equal(new NodePath(0), blank.Selection!.Start.Path);
        Assert.Equal(0, blank.Selection.Start.Offset);

        var calloutBlank = BlankEditor();
        Assert.True(calloutBlank.InsertCallout());
        var callout = Assert.IsType<CalloutBlockViewModel>(Assert.Single(calloutBlank.Blocks));
        Assert.Equal(BlockTypes.Callout, callout.Type);
        Assert.Equal("💡", callout.Icon);
        Assert.True(callout.HasCaret);

        var contentState = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("hello")),
            new NodePath(0),
            2);
        var contentEditor = new EditorViewModel(contentState);
        Assert.True(contentEditor.InsertCallout());
        Assert.Equal(2, contentEditor.Blocks.Count);
        Assert.IsType<ParagraphBlockViewModel>(contentEditor.Blocks[0]);
        var insertedCallout = Assert.IsType<CalloutBlockViewModel>(contentEditor.Blocks[1]);
        Assert.Equal(0, insertedCallout.CaretOffset);
        Assert.Equal(new NodePath(1), contentEditor.Selection!.Start.Path);

        var readOnly = BlankEditor();
        readOnly.IsEditable = false;
        var document = readOnly.State.Document;
        Assert.False(readOnly.InsertCodeBlock());
        Assert.False(readOnly.InsertCallout());
        Assert.False(readOnly.InsertColumns(2));
        Assert.Same(document, readOnly.State.Document);
        Assert.Equal(0, readOnly.State.History.UndoCount);
    }

    [Fact]
    public void ExtensionBlocksLoadThroughEditorViewModelAndReconcileFromAst()
    {
        var document = TestHelpers.Page(
            TestHelpers.TextBlock(
                BlockTypes.Code,
                "var x = 1;",
                TestHelpers.Attrs((AttributeKeys.Language, "csharp"))),
            TestHelpers.TextBlock(
                BlockTypes.Callout,
                "Note",
                TestHelpers.Attrs(
                    (AttributeKeys.BackgroundColor, "#E0F2FE"),
                    (AttributeKeys.Icon, "📌"))),
            ColumnList(
                Column(TestHelpers.Paragraph("Left")),
                Column(TestHelpers.Paragraph("Right"))));
        var editor = new EditorViewModel(Document.Blank(withInitialText: false));
        editor.ReplaceDocument(document);

        Assert.Equal(3, editor.Blocks.Count);
        var code = Assert.IsType<CodeBlockViewModel>(editor.Blocks[0]);
        Assert.Equal("csharp", code.Language);
        Assert.Equal("var x = 1;", code.Content.Text);
        var callout = Assert.IsType<CalloutBlockViewModel>(editor.Blocks[1]);
        Assert.Equal("📌", callout.Icon);
        Assert.Equal("#E0F2FE", callout.BackgroundColor);
        var list = Assert.IsType<ColumnListBlockViewModel>(editor.Blocks[2]);
        Assert.Equal(2, list.Columns.Count);
        Assert.Equal("Left", Assert.IsType<ParagraphBlockViewModel>(list.Columns[0].Children[0]).Content.Text);
        Assert.Equal("Right", Assert.IsType<ParagraphBlockViewModel>(list.Columns[1].Children[0]).Content.Text);

        var codeNode = editor.State.Document.Root.Children[0];
        Assert.Equal("csharp", codeNode.Attributes.GetString(AttributeKeys.Language));
        Assert.Equal("var x = 1;", codeNode.Delta!.PlainText);
        var calloutNode = editor.State.Document.Root.Children[1];
        Assert.Equal("#E0F2FE", calloutNode.Attributes.GetString(AttributeKeys.BackgroundColor));
        Assert.Equal("📌", calloutNode.Attributes.GetString(AttributeKeys.Icon));
        Assert.Equal("Note", calloutNode.Delta!.PlainText);
        Assert.Equal(BlockTypes.ColumnList, editor.State.Document.Root.Children[2].Type);
        Assert.Equal(BlockTypes.ColumnList, editor.State.Document.Root.Children[2].Type);
        Assert.Equal(2, editor.State.Document.Root.Children[2].Children.Count);
    }
}

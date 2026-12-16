using System.Text.Json.Nodes;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class ColumnListBlockViewModelResizeTests
{
    private static Node Paragraph(string text = "cell")
    {
        return new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText(text));
    }

    private static Node Column(params Node[] children)
    {
        return new Node(BlockTypes.Column, children: children.Length == 0 ? [Paragraph()] : children);
    }

    private static Document ColumnPage(params Node[] columns)
    {
        return new Document(new Node(BlockTypes.Page, children:
        [
            new Node(BlockTypes.ColumnList, children: columns),
        ]));
    }

    private static EditorViewModel EditorFor(Document document)
    {
        return new EditorViewModel(
            new EditorState(
                document,
                DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0, 0, 0), 0))));
    }

    [Fact]
    public void ColumnListBlockViewModelResolvesWidthsAndRefreshesOnResizeUndoAndRedo()
    {
        var editor = EditorFor(ColumnPage(Column(), Column()));
        var list = Assert.IsType<ColumnListBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Equal(new[] { 0.5d, 0.5d }, list.ColumnWidths);

        var changed = new List<string?>();
        list.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        Assert.True(BlockCommands.ResizeColumns(editor.State, new NodePath(0), [1d, 3d]));
        Assert.Same(list, editor.Blocks[0]);
        Assert.Equal(new[] { 0.25d, 0.75d }, list.ColumnWidths);
        Assert.Contains(nameof(ColumnListBlockViewModel.ColumnWidths), changed);

        changed.Clear();
        Assert.True(BlockCommands.ResetColumnWidths(editor.State, new NodePath(0)));
        Assert.Equal(new[] { 0.5d, 0.5d }, list.ColumnWidths);
        Assert.Contains(nameof(ColumnListBlockViewModel.ColumnWidths), changed);

        changed.Clear();
        Assert.True(editor.State.Undo());
        Assert.Equal(new[] { 0.25d, 0.75d }, list.ColumnWidths);
        Assert.Contains(nameof(ColumnListBlockViewModel.ColumnWidths), changed);

        changed.Clear();
        Assert.True(editor.State.Redo());
        Assert.Equal(new[] { 0.5d, 0.5d }, list.ColumnWidths);
        Assert.Contains(nameof(ColumnListBlockViewModel.ColumnWidths), changed);
    }

    [Fact]
    public void ColumnListBlockViewModelFallsBackForMalformedWidthsAndRefreshesOnDocumentReplacement()
    {
        var malformed = new Node(
            BlockTypes.ColumnList,
            children:
            [
                new Node(
                    BlockTypes.Column,
                    Attributes.Empty.Set(AttributeKeys.ColumnWidth, "wide"),
                    children: [Paragraph("left")]),
                new Node(
                    BlockTypes.Column,
                    Attributes.Empty.Set(AttributeKeys.ColumnWidth, JsonValue.Create(0)),
                    children: [Paragraph("right")]),
            ]);
        var editor = new EditorViewModel(new Document(new Node(BlockTypes.Page, children: [malformed])), BlockViewModelRegistry.CreateDefault());
        var list = Assert.IsType<ColumnListBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.Equal(new[] { 0.5d, 0.5d }, list.ColumnWidths);

        var changed = new List<string?>();
        list.PropertyChanged += (_, args) => changed.Add(args.PropertyName);
        Assert.True(BlockCommands.ResizeColumns(editor.State, new NodePath(0), [1d, 3d]));
        Assert.Equal(new[] { 0.25d, 0.75d }, list.ColumnWidths);
        Assert.Contains(nameof(ColumnListBlockViewModel.ColumnWidths), changed);

        var replacement = new Node(BlockTypes.ColumnList, children:
        [
            new Node(BlockTypes.Column, Attributes.Empty.Set(AttributeKeys.ColumnWidth, JsonValue.Create(3d)), children: [Paragraph("a")]),
            new Node(BlockTypes.Column, Attributes.Empty.Set(AttributeKeys.ColumnWidth, JsonValue.Create(1d)), children: [Paragraph("b")]),
            new Node(BlockTypes.Column, Attributes.Empty.Set(AttributeKeys.ColumnWidth, JsonValue.Create(0d)), children: [Paragraph("c")]),
        ]);
        editor.ReplaceDocument(new Document(new Node(BlockTypes.Page, children: [replacement])));
        var replaced = Assert.IsType<ColumnListBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.NotSame(list, replaced);
        Assert.Equal(new[] { 1d / 3d, 1d / 3d, 1d / 3d }, replaced.ColumnWidths);
    }

    [Fact]
    public void ColumnListBlockViewModelIgnoresChildUpdatesThatKeepWidthsUnchanged()
    {
        var editor = EditorFor(ColumnPage(Column(Paragraph("left")), Column(Paragraph("right"))));
        var list = Assert.IsType<ColumnListBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.True(BlockCommands.ResizeColumns(editor.State, new NodePath(0), [1d, 3d]));

        var changed = new List<string?>();
        list.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        Assert.True(BlockCommands.SetBlockAttributes(
            editor.State,
            new NodePath(0, 0, 0),
            TestHelpers.Attrs((AttributeKeys.Align, "center"))));

        Assert.DoesNotContain(nameof(ColumnListBlockViewModel.ColumnWidths), changed);
        Assert.Equal(new[] { 0.25d, 0.75d }, list.ColumnWidths);
    }
}

using Unieditor.Core.Blocks;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Input;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class ClipboardCopyTests
{
    [Fact]
    public void CopyPartialSingleBlockTrimsPlainTextAndPreservesInlineAttributes()
    {
        var bold = ClipboardTestHelpers.Attrs((InlineKeys.Bold, true));
        var document = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph(("Hello ", null), ("World", bold)));
        var state = ClipboardTestHelpers.State(
            document,
            new NodePath(0),
            2,
            new NodePath(0),
            8);

        var payload = ClipboardCommands.Copy(state);

        Assert.NotNull(payload);
        Assert.Equal("llo Wo", payload.PlainText);
        Assert.True(payload.HasRichContent);

        var rich = ClipboardTestHelpers.ParseRich(payload);
        Assert.Equal(BlockTypes.Page, rich.Root.Type);
        var copied = Assert.Single(rich.Root.Children);
        Assert.Equal(BlockTypes.Paragraph, copied.Type);
        Assert.Equal("llo Wo", copied.Delta!.PlainText);
        Assert.Equal(2, copied.Delta.Runs.Count);
        Assert.False(copied.Delta.Runs[0].Attributes.ContainsKey(InlineKeys.Bold));
        Assert.Equal("Wo", copied.Delta.Runs[1].Text);
        Assert.True(copied.Delta.Runs[1].Attributes.GetBool(InlineKeys.Bold));
        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"utf-8\"?><uneditor version=\"1\">", payload.RichXml);
        Assert.DoesNotContain(" id=", payload.RichXml);
    }

    [Fact]
    public void CopyMultiBlockTrimsBoundaryBlocksAndKeepsMiddleBlockWhole()
    {
        var document = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("Hello"),
            ClipboardTestHelpers.Paragraph("Middle"),
            ClipboardTestHelpers.Paragraph("World"));
        var state = ClipboardTestHelpers.State(
            document,
            new NodePath(0),
            2,
            new NodePath(2),
            3);

        var payload = ClipboardCommands.Copy(state);

        Assert.NotNull(payload);
        Assert.Equal("llo\nMiddle\nWor", payload.PlainText);
        var rich = ClipboardTestHelpers.ParseRich(payload);
        Assert.Equal(3, rich.Root.Children.Count);
        Assert.Equal("llo", rich.Root.Children[0].Delta!.PlainText);
        Assert.Equal("Middle", rich.Root.Children[1].Delta!.PlainText);
        Assert.Equal("Wor", rich.Root.Children[2].Delta!.PlainText);
    }

    [Fact]
    public void CopySelectionBoundariesAtBlockStartAndEndIncludeWholeBlocks()
    {
        var document = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("Hello"),
            ClipboardTestHelpers.Paragraph("World"));
        var wholeBlocks = ClipboardCommands.Copy(ClipboardTestHelpers.State(
            document,
            new NodePath(0),
            0,
            new NodePath(1),
            5));
        Assert.NotNull(wholeBlocks);
        Assert.Equal("Hello\nWorld", wholeBlocks.PlainText);
        Assert.Equal(2, ClipboardTestHelpers.ParseRich(wholeBlocks).Root.Children.Count);

        var endingAtStart = ClipboardCommands.Copy(ClipboardTestHelpers.State(
            document,
            new NodePath(0),
            2,
            new NodePath(1),
            0));
        Assert.NotNull(endingAtStart);
        Assert.Equal("llo", endingAtStart.PlainText);
        var endingRich = ClipboardTestHelpers.ParseRich(endingAtStart);
        var onlyFirst = Assert.Single(endingRich.Root.Children);
        Assert.Equal("llo", onlyFirst.Delta!.PlainText);

        var startingAtEnd = ClipboardCommands.Copy(ClipboardTestHelpers.State(
            document,
            new NodePath(0),
            5,
            new NodePath(1),
            2));
        Assert.NotNull(startingAtEnd);
        Assert.Equal("Wo", startingAtEnd.PlainText);
        var startingRich = ClipboardTestHelpers.ParseRich(startingAtEnd);
        var onlySecond = Assert.Single(startingRich.Root.Children);
        Assert.Equal("Wo", onlySecond.Delta!.PlainText);
    }

    [Fact]
    public void CopyIncludesFullyCoveredNonTextBlocksWithChildren()
    {
        var table = new Node(
            BlockTypes.Table,
            children:
            [
                new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("Cell A")),
                new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("Cell B")),
            ]);
        var document = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("Hello"),
            new Node(BlockTypes.Divider),
            table,
            ClipboardTestHelpers.Paragraph("World"));
        var state = ClipboardTestHelpers.State(
            document,
            new NodePath(0),
            2,
            new NodePath(3),
            1);

        var payload = ClipboardCommands.Copy(state);

        Assert.NotNull(payload);
        Assert.Equal("llo\nCell A\nCell B\nW", payload.PlainText);
        var rich = ClipboardTestHelpers.ParseRich(payload);
        Assert.Equal(4, rich.Root.Children.Count);
        Assert.Equal(BlockTypes.Paragraph, rich.Root.Children[0].Type);
        Assert.Equal(BlockTypes.Divider, rich.Root.Children[1].Type);
        Assert.Null(rich.Root.Children[1].Delta);

        var copiedTable = rich.Root.Children[2];
        Assert.Equal(BlockTypes.Table, copiedTable.Type);
        Assert.Equal(2, copiedTable.Children.Count);
        Assert.Equal("Cell A", copiedTable.Children[0].Delta!.PlainText);
        Assert.Equal("Cell B", copiedTable.Children[1].Delta!.PlainText);
    }

    [Fact]
    public void CopyPartialNonTextContainerIncludesOnlySelectedDescendantTextBlocks()
    {
        var table = new Node(
            BlockTypes.Table,
            children:
            [
                new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("Cell A")),
                new Node(BlockTypes.TableCell, delta: TextDelta.FromPlainText("Cell B")),
            ]);
        var document = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("Before"),
            table);
        var state = ClipboardTestHelpers.State(
            document,
            new NodePath(1, 0),
            2,
            new NodePath(1, 1),
            3);

        var payload = ClipboardCommands.Copy(state);

        Assert.NotNull(payload);
        Assert.Equal("ll A\nCel", payload.PlainText);
        var rich = ClipboardTestHelpers.ParseRich(payload);
        Assert.Equal(2, rich.Root.Children.Count);
        Assert.Equal(BlockTypes.TableCell, rich.Root.Children[0].Type);
        Assert.Equal("ll A", rich.Root.Children[0].Delta!.PlainText);
        Assert.Equal("Cel", rich.Root.Children[1].Delta!.PlainText);
    }

    [Fact]
    public void CopyPreservesEmptyMiddleBlocksAsBlankLines()
    {
        var document = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("A"),
            new Node(BlockTypes.Paragraph, delta: TextDelta.Empty),
            ClipboardTestHelpers.Paragraph("C"));
        var state = ClipboardTestHelpers.State(
            document,
            new NodePath(0),
            0,
            new NodePath(2),
            1);

        var payload = ClipboardCommands.Copy(state);

        Assert.NotNull(payload);
        Assert.Equal("A\n\nC", payload.PlainText);
        var rich = ClipboardTestHelpers.ParseRich(payload);
        Assert.Equal(3, rich.Root.Children.Count);
        Assert.Equal(TextDelta.Empty, rich.Root.Children[1].Delta);
    }

    [Fact]
    public void CopyReturnsNullForCollapsedMissingOrZeroWidthSelections()
    {
        var document = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("Hello"),
            ClipboardTestHelpers.Paragraph("World"));

        Assert.Null(ClipboardCommands.Copy(ClipboardTestHelpers.Caret(document, new NodePath(0), 2)));
        Assert.Null(ClipboardCommands.Copy(new EditorState(document)));
        Assert.Null(ClipboardCommands.Copy(ClipboardTestHelpers.State(
            document,
            new NodePath(0),
            5,
            new NodePath(1),
            0)));
    }

    [Fact]
    public void CopyUsesRegistryForCustomTextBlocks()
    {
        var registry = BlockRegistry.CreateDefault();
        registry.Register(new BlockDefinition
        {
            Type = "card",
            IsTextBlock = true,
            AllowsChildren = true,
            EnterMode = EnterMode.SplitTextBlock,
            ContinuationType = "card",
        });
        var document = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.TextNode(
                "card",
                ("Hello ", null),
                ("World", ClipboardTestHelpers.Attrs((InlineKeys.Italic, true)))));
        var state = ClipboardTestHelpers.State(
            document,
            new NodePath(0),
            2,
            new NodePath(0),
            8,
            registry);

        var payload = ClipboardCommands.Copy(state);

        Assert.NotNull(payload);
        Assert.Equal("llo Wo", payload.PlainText);
        var rich = ClipboardTestHelpers.ParseRich(payload, registry);
        var copied = Assert.Single(rich.Root.Children);
        Assert.Equal("card", copied.Type);
        Assert.Equal("llo Wo", copied.Delta!.PlainText);
        Assert.True(copied.Delta.Runs[1].Attributes.GetBool(InlineKeys.Italic));
        Assert.True(copied.IsTextBlock);
    }
}

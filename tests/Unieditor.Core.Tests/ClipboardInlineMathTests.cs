using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class ClipboardInlineMathTests
{
    private static Node MathParagraph(params (string Text, Attributes? Attributes)[] runs)
    {
        return ClipboardTestHelpers.Paragraph(runs);
    }

    private static Attributes MathAttrs(string latex)
    {
        return InlineMathFormat.CreateAttributes(latex);
    }

    [Fact]
    public void CopyRendersInlineMathAsDollarDelimitedPlainTextAndKeepsRichAtom()
    {
        var document = ClipboardTestHelpers.Page(
            MathParagraph(
                ("see ", null),
                (InlineMathFormat.Placeholder, MathAttrs("x^2")),
                (" here", null)));
        var state = ClipboardTestHelpers.State(
            document,
            new NodePath(0),
            0,
            new NodePath(0),
            10);

        var payload = ClipboardCommands.Copy(state);

        Assert.NotNull(payload);
        Assert.Equal("see $x^2$ here", payload.PlainText);

        var rich = ClipboardTestHelpers.ParseRich(payload);
        var copied = Assert.Single(rich.Root.Children);
        Assert.Equal("see \uFFFC here", copied.Delta!.PlainText);
        Assert.Equal(3, copied.Delta.Runs.Count);
        Assert.Equal(InlineMathFormat.Placeholder, copied.Delta.Runs[1].Text);
        Assert.Equal("x^2", copied.Delta.Runs[1].Attributes.GetString(InlineKeys.InlineMath));
    }

    [Fact]
    public void CopyPartialSelectionContainingInlineMathRendersDollarTextForSlice()
    {
        var document = ClipboardTestHelpers.Page(
            MathParagraph(
                ("see ", null),
                (InlineMathFormat.Placeholder, MathAttrs("x^2")),
                (" here", null)));
        var state = ClipboardTestHelpers.State(
            document,
            new NodePath(0),
            2,
            new NodePath(0),
            8);

        var payload = ClipboardCommands.Copy(state);

        Assert.NotNull(payload);
        Assert.Equal("e $x^2$ he", payload.PlainText);
        var rich = ClipboardTestHelpers.ParseRich(payload);
        var copied = Assert.Single(rich.Root.Children);
        Assert.Equal("e \uFFFC he", copied.Delta!.PlainText);
        Assert.Equal("x^2", copied.Delta.Runs[1].Attributes.GetString(InlineKeys.InlineMath));
    }

    [Fact]
    public void RichCopyAndPastePreserveInlineMathAttributeAcrossDocuments()
    {
        var sourceDocument = ClipboardTestHelpers.Page(
            MathParagraph(
                ("A ", null),
                (InlineMathFormat.Placeholder, MathAttrs("\\frac{1}{2}")),
                (" B", null)));
        var source = ClipboardTestHelpers.State(
            sourceDocument,
            new NodePath(0),
            0,
            new NodePath(0),
            5);
        var payload = ClipboardCommands.Copy(source);
        Assert.NotNull(payload);

        var targetDocument = ClipboardTestHelpers.Page(
            new Node(BlockTypes.Paragraph, delta: TextDelta.Empty));
        var target = ClipboardTestHelpers.Caret(targetDocument, new NodePath(0), 0);

        Assert.True(ClipboardCommands.Paste(target, payload));

        var pasted = Assert.Single(target.Document.Root.Children);
        Assert.Equal("A \uFFFC B", pasted.Delta!.PlainText);
        Assert.Equal(3, pasted.Delta.Runs.Count);
        Assert.Equal(InlineMathFormat.Placeholder, pasted.Delta.Runs[1].Text);
        Assert.Equal("\\frac{1}{2}", pasted.Delta.Runs[1].Attributes.GetString(InlineKeys.InlineMath));
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 5)),
            target.Selection);

        var recopied = ClipboardCommands.Copy(ClipboardTestHelpers.State(
            target.Document,
            new NodePath(0),
            0,
            new NodePath(0),
            5));
        Assert.NotNull(recopied);
        Assert.Equal("A $\\frac{1}{2}$ B", recopied.PlainText);
    }

    [Fact]
    public void CopyFullyCoveredContainerRendersMathInNestedTextBlocksAsDollarText()
    {
        var table = new Node(
            BlockTypes.Table,
            children:
            [
                new Node(
                    BlockTypes.TableCell,
                    delta: new TextDelta(
                        new TextInsert("cell "),
                        new TextInsert(
                            InlineMathFormat.Placeholder,
                            MathAttrs("a^2")))),
            ]);
        var document = ClipboardTestHelpers.Page(
            ClipboardTestHelpers.Paragraph("Before"),
            table,
            ClipboardTestHelpers.Paragraph("After"));
        var state = ClipboardTestHelpers.State(
            document,
            new NodePath(0),
            0,
            new NodePath(2),
            5);

        var payload = ClipboardCommands.Copy(state);

        Assert.NotNull(payload);
        Assert.Equal("Before\ncell $a^2$\nAfter", payload.PlainText);
        var rich = ClipboardTestHelpers.ParseRich(payload);
        var copiedCell = rich.Root.Children[1].Children[0];
        Assert.Equal("cell \uFFFC", copiedCell.Delta!.PlainText);
        Assert.Equal("a^2", copiedCell.Delta.Runs[1].Attributes.GetString(InlineKeys.InlineMath));
    }
}

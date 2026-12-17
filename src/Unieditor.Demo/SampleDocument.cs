using Unieditor.Core.Documents;
using Unieditor.Core.Text;

namespace Unieditor.Demo;

internal static class SampleDocument
{
    public static Document Create()
    {
        var nodes = new Node[]
        {
            new Node(
                BlockTypes.Paragraph,
                delta: TextDelta.FromPlainText(
                    "Unieditor is a quiet, block-based editor. Everything on this page is editable, so click into any line and start typing.")),
            new Node(
                BlockTypes.Callout,
                attributes: Attrs((AttributeKeys.Icon, "💡")),
                delta: TextDelta.FromPlainText(
                    "Type '/' to insert blocks. Select text for formatting.")),
            Heading(2, "Text and formatting"),
            new Node(
                BlockTypes.Paragraph,
                delta: new TextDelta(
                    new TextInsert("Build documents with "),
                    new TextInsert("bold", Attrs((InlineKeys.Bold, true))),
                    new TextInsert(", "),
                    new TextInsert("italic", Attrs((InlineKeys.Italic, true))),
                    new TextInsert(", "),
                    new TextInsert("underline", Attrs((InlineKeys.Underline, true))),
                    new TextInsert(", "),
                    new TextInsert("strikethrough", Attrs((InlineKeys.Strikethrough, true))),
                    new TextInsert(", "),
                    new TextInsert("inline code", Attrs((InlineKeys.Code, true))),
                    new TextInsert(", "),
                    new TextInsert("a link", Attrs((InlineKeys.Href, "https://example.com/docs"))),
                    new TextInsert(", "),
                    new TextInsert("colored text", Attrs((InlineKeys.FontColor, "#0F766E"))),
                    new TextInsert(", "),
                    new TextInsert("highlighted text", Attrs((InlineKeys.BgColor, "#FDE68A"))),
                    new TextInsert("."))),
            Heading(2, "Lists and structure"),
            new Node(
                BlockTypes.BulletedList,
                delta: TextDelta.FromPlainText("Plan the editor surface"),
                children:
                [
                    new Node(
                        BlockTypes.BulletedList,
                        delta: TextDelta.FromPlainText("Nested items stay under their parent")),
                ]),
            new Node(BlockTypes.NumberedList, delta: TextDelta.FromPlainText("Type to edit blocks")),
            new Node(BlockTypes.NumberedList, delta: TextDelta.FromPlainText("Select text to open the toolbar")),
            new Node(
                BlockTypes.TodoList,
                attributes: Attrs((AttributeKeys.Checked, true)),
                delta: TextDelta.FromPlainText("Wire the demo shell")),
            new Node(
                BlockTypes.TodoList,
                attributes: Attrs((AttributeKeys.Checked, false)),
                delta: TextDelta.FromPlainText("Publish the Android build")),
            new Node(
                BlockTypes.Quote,
                delta: new TextDelta(
                    new TextInsert("Good tools get "),
                    new TextInsert("out of the way", Attrs((InlineKeys.Italic, true))),
                    new TextInsert(" of the writing."))),
            new Node(
                BlockTypes.Code,
                attributes: Attrs((AttributeKeys.Language, "csharp")),
                delta: new TextDelta(
                    new TextInsert("var blocks = new[] { \"code\", \"callout\", \"columns\" };\n"),
                    new TextInsert("Console.WriteLine(string.Join(\", \", blocks));"))),
            Heading(2, "Columns"),
            new Node(
                BlockTypes.ColumnList,
                children:
                [
                    new Node(
                        BlockTypes.Column,
                        children:
                        [
                            new Node(
                                BlockTypes.Paragraph,
                                delta: TextDelta.FromPlainText("Columns hold normal blocks.")),
                            new Node(
                                BlockTypes.BulletedList,
                                delta: TextDelta.FromPlainText("Write in the left cell")),
                        ]),
                    new Node(
                        BlockTypes.Column,
                        children:
                        [
                            new Node(
                                BlockTypes.Paragraph,
                                delta: TextDelta.FromPlainText("Each column is its own stack.")),
                            new Node(
                                BlockTypes.BulletedList,
                                delta: TextDelta.FromPlainText("Continue in the right cell")),
                        ]),
                ]),
            Heading(2, "Math"),
            new Node(
                BlockTypes.Paragraph,
                delta: TextDelta.FromPlainText(
                    "Display math renders LaTeX equations as block cards. Select the equation below to edit it.")),
            new Node(
                BlockTypes.Math,
                attributes: Attrs((AttributeKeys.Latex, "\\int_{-\\infty}^{\\infty} e^{-x^2}\\,dx = \\sqrt{\\pi}"))),
            new Node(
                BlockTypes.Paragraph,
                delta: new TextDelta(
                    new TextInsert("Inline math like "),
                    new TextInsert(
                        InlineMathFormat.Placeholder,
                        InlineMathFormat.CreateAttributes("E = mc^2")),
                    new TextInsert(" renders in a sentence, and this paragraph is editable."))),
            new Node(BlockTypes.Divider),
            Heading(2, "Link cards"),
            new Node(
                BlockTypes.Paragraph,
                delta: TextDelta.FromPlainText(
                    "Link cards preview bookmarks, videos and PDF files without leaving the document.")),
            new Node(
                BlockTypes.Bookmark,
                attributes: Attrs(
                    (AttributeKeys.Url, "https://avaloniaui.net"),
                    (AttributeKeys.Title, "Avalonia UI"),
                    (AttributeKeys.Description, "Cross-platform .NET UI framework for desktop, mobile, web and embedded."),
                    (AttributeKeys.SiteName, "Avalonia"))),
            new Node(
                BlockTypes.Video,
                attributes: Attrs(
                    (AttributeKeys.Url, "https://www.youtube.com/watch?v=6Z9pQ4y1k2M"),
                    (AttributeKeys.Title, "Getting Started with Avalonia"),
                    (AttributeKeys.Description, "A short tour of the editor surface."),
                    (AttributeKeys.Provider, "YouTube"),
                    (AttributeKeys.ThumbnailUrl, "https://i.ytimg.com/vi/6Z9pQ4y1k2M/hqdefault.jpg"))),
            new Node(
                BlockTypes.Pdf,
                attributes: Attrs(
                    (AttributeKeys.Url, "https://example.com/files/unieditor-guide.pdf"),
                    (AttributeKeys.FileName, "unieditor-guide.pdf"))),
            Heading(2, "Tables"),
            new Node(
                BlockTypes.Table,
                Attrs(
                    (AttributeKeys.ColsLen, 3),
                    (AttributeKeys.RowsLen, 3),
                    (AttributeKeys.HeaderRow, true),
                    (AttributeKeys.ColDefaultWidth, 220d),
                    (AttributeKeys.RowDefaultHeight, 40d),
                    (AttributeKeys.ColMinimumWidth, 120d)),
                children:
                [
                    TableCell(0, 0, "Feature"),
                    TableCell(0, 1, "Status"),
                    TableCell(0, 2, "Notes"),
                    TableCell(
                        1,
                        0,
                        new TextDelta(
                            new TextInsert("Editable "),
                            new TextInsert("cells", Attrs((InlineKeys.Bold, true))),
                            new TextInsert(" hold rich text, links and lists."))),
                    TableCell(1, 1, "Ready"),
                    TableCell(1, 2, "Click any cell and type."),
                    TableCell(2, 0, "Keyboard"),
                    TableCell(2, 1, "Tab moves"),
                    TableCell(2, 2, "Tab advances to the next cell and adds a row at the end."),
                ]),
            new Node(
                BlockTypes.Paragraph,
                delta: TextDelta.Empty),
        };

        var pageAttributes = Attrs(
            (AttributeKeys.PageTitle, "Welcome to Unieditor"),
            (AttributeKeys.PageIcon, "📔"),
            (AttributeKeys.PageCover, "violet"));
        return new Document(new Node(BlockTypes.Page, attributes: pageAttributes, children: nodes));
    }

    private static Node Heading(int level, string text)
    {
        return new Node(
            BlockTypes.Heading,
            attributes: Attrs((AttributeKeys.Level, level)),
            delta: TextDelta.FromPlainText(text));
    }

    private static Node TableCell(int row, int column, string text)
    {
        return TableCell(row, column, TextDelta.FromPlainText(text));
    }

    private static Node TableCell(int row, int column, TextDelta delta)
    {
        return new Node(
            BlockTypes.TableCell,
            Attrs(
                (AttributeKeys.RowPosition, row),
                (AttributeKeys.ColPosition, column)),
            children: [new Node(BlockTypes.Paragraph, delta: delta)]);
    }

    private static Attributes Attrs(params (string Key, object Value)[] pairs)
    {
        var entries = new KeyValuePair<string, AttributeValue?>[pairs.Length];
        for (var i = 0; i < pairs.Length; i++)
        {
            var (key, value) = pairs[i];
            AttributeValue? node = value switch
            {
                bool boolean => AttributeValue.Boolean(boolean),
                int number => AttributeValue.Integer(number),
                double number => AttributeValue.Number(number),
                string text => AttributeValue.Text(text),
                _ => throw new ArgumentException($"Unsupported sample attribute value for '{key}'.", nameof(pairs)),
            };
            entries[i] = new KeyValuePair<string, AttributeValue?>(key, node);
        }

        return Attributes.From(entries);
    }
}

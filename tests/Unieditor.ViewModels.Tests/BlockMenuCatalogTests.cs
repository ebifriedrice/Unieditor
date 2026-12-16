using Unieditor.ViewModels;
using Unieditor.ViewModels.Menus;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class BlockMenuCatalogTests
{
    [Fact]
    public void CreateDefaultReturnsOrderedGroupsWithCopyIconsKeywordsAndShortcutHints()
    {
        var items = BlockMenuCatalog.CreateDefault();

        Assert.Equal(17, items.Count);
        Assert.Equal(
            [
                BlockInsertKind.Paragraph,
                BlockInsertKind.Heading1,
                BlockInsertKind.Heading2,
                BlockInsertKind.Heading3,
                BlockInsertKind.BulletedList,
                BlockInsertKind.NumberedList,
                BlockInsertKind.TodoList,
                BlockInsertKind.Quote,
                BlockInsertKind.Divider,
                BlockInsertKind.Table,
                BlockInsertKind.Callout,
                BlockInsertKind.CodeBlock,
                BlockInsertKind.MathBlock,
                BlockInsertKind.Columns2,
                BlockInsertKind.Columns3,
                BlockInsertKind.Image,
                BlockInsertKind.File,
            ],
            items.Select(item => item.Kind));
        Assert.Equal(10, items.Count(item => item.Group == "Basic blocks"));
        Assert.Equal(7, items.Count(item => item.Group == "Media & layout"));
        Assert.Equal(items.Count, items.Select(item => item.Key).Distinct(StringComparer.Ordinal).Count());
        Assert.All(items, item =>
        {
            Assert.False(string.IsNullOrWhiteSpace(item.Key));
            Assert.False(string.IsNullOrWhiteSpace(item.Title));
            Assert.False(string.IsNullOrWhiteSpace(item.Description));
            Assert.False(string.IsNullOrWhiteSpace(item.IconKey));
            Assert.NotEmpty(item.Keywords);
            Assert.True(item.IsAvailable);
        });

        var byKind = items.ToDictionary(item => item.Kind);
        Assert.Equal("Text", byKind[BlockInsertKind.Paragraph].Title);
        Assert.Equal("Just start writing with plain text.", byKind[BlockInsertKind.Paragraph].Description);
        Assert.Equal("text", byKind[BlockInsertKind.Paragraph].IconKey);
        Assert.Equal(["text", "paragraph", "plain", "body", "p"], byKind[BlockInsertKind.Paragraph].Keywords);
        Assert.Null(byKind[BlockInsertKind.Paragraph].ShortcutHint);

        Assert.Equal("Heading 1", byKind[BlockInsertKind.Heading1].Title);
        Assert.Equal("Big section heading.", byKind[BlockInsertKind.Heading1].Description);
        Assert.Equal("heading1", byKind[BlockInsertKind.Heading1].IconKey);
        Assert.Equal(["h1", "heading", "title", "#"], byKind[BlockInsertKind.Heading1].Keywords);
        Assert.Equal("#", byKind[BlockInsertKind.Heading1].ShortcutHint);

        Assert.Equal("Heading 2", byKind[BlockInsertKind.Heading2].Title);
        Assert.Equal("Medium section heading.", byKind[BlockInsertKind.Heading2].Description);
        Assert.Equal("heading2", byKind[BlockInsertKind.Heading2].IconKey);
        Assert.Equal(["h2", "heading", "##"], byKind[BlockInsertKind.Heading2].Keywords);
        Assert.Equal("##", byKind[BlockInsertKind.Heading2].ShortcutHint);

        Assert.Equal("Heading 3", byKind[BlockInsertKind.Heading3].Title);
        Assert.Equal("Small section heading.", byKind[BlockInsertKind.Heading3].Description);
        Assert.Equal("heading3", byKind[BlockInsertKind.Heading3].IconKey);
        Assert.Equal(["h3", "heading", "###"], byKind[BlockInsertKind.Heading3].Keywords);
        Assert.Equal("###", byKind[BlockInsertKind.Heading3].ShortcutHint);

        Assert.Equal("Bulleted list", byKind[BlockInsertKind.BulletedList].Title);
        Assert.Equal("Create a simple bulleted list.", byKind[BlockInsertKind.BulletedList].Description);
        Assert.Equal("bulleted", byKind[BlockInsertKind.BulletedList].IconKey);
        Assert.Equal(["bullet", "list", "unordered", "ul", "-"], byKind[BlockInsertKind.BulletedList].Keywords);
        Assert.Equal("-", byKind[BlockInsertKind.BulletedList].ShortcutHint);

        Assert.Equal("Numbered list", byKind[BlockInsertKind.NumberedList].Title);
        Assert.Equal("Create a list with numbering.", byKind[BlockInsertKind.NumberedList].Description);
        Assert.Equal("numbered", byKind[BlockInsertKind.NumberedList].IconKey);
        Assert.Equal(["numbered", "ordered", "ol", "1."], byKind[BlockInsertKind.NumberedList].Keywords);
        Assert.Equal("1.", byKind[BlockInsertKind.NumberedList].ShortcutHint);

        Assert.Equal("To-do list", byKind[BlockInsertKind.TodoList].Title);
        Assert.Equal("Track tasks with a to-do list.", byKind[BlockInsertKind.TodoList].Description);
        Assert.Equal("todo", byKind[BlockInsertKind.TodoList].IconKey);
        Assert.Equal(["todo", "checkbox", "task", "check", "[]"], byKind[BlockInsertKind.TodoList].Keywords);
        Assert.Equal("[]", byKind[BlockInsertKind.TodoList].ShortcutHint);

        Assert.Equal("Quote", byKind[BlockInsertKind.Quote].Title);
        Assert.Equal("Capture a quote.", byKind[BlockInsertKind.Quote].Description);
        Assert.Equal("quote", byKind[BlockInsertKind.Quote].IconKey);
        Assert.Equal(["quote", "blockquote", "\""], byKind[BlockInsertKind.Quote].Keywords);
        Assert.Equal("\"", byKind[BlockInsertKind.Quote].ShortcutHint);

        Assert.Equal("Divider", byKind[BlockInsertKind.Divider].Title);
        Assert.Equal("Visually divide blocks.", byKind[BlockInsertKind.Divider].Description);
        Assert.Equal("divider", byKind[BlockInsertKind.Divider].IconKey);
        Assert.Equal(["divider", "hr", "line", "---"], byKind[BlockInsertKind.Divider].Keywords);
        Assert.Equal("---", byKind[BlockInsertKind.Divider].ShortcutHint);

        Assert.Equal("Table", byKind[BlockInsertKind.Table].Title);
        Assert.Equal("Create a simple table.", byKind[BlockInsertKind.Table].Description);
        Assert.Equal("table", byKind[BlockInsertKind.Table].IconKey);
        Assert.Equal(["table", "grid", "spreadsheet"], byKind[BlockInsertKind.Table].Keywords);
        Assert.Equal("Basic blocks", byKind[BlockInsertKind.Table].Group);
        Assert.Null(byKind[BlockInsertKind.Table].ShortcutHint);

        Assert.Equal("Callout", byKind[BlockInsertKind.Callout].Title);
        Assert.Equal("Make writing stand out.", byKind[BlockInsertKind.Callout].Description);
        Assert.Equal("callout", byKind[BlockInsertKind.Callout].IconKey);
        Assert.Equal(["callout", "note", "tip"], byKind[BlockInsertKind.Callout].Keywords);
        Assert.Equal("Media & layout", byKind[BlockInsertKind.Callout].Group);
        Assert.Null(byKind[BlockInsertKind.Callout].ShortcutHint);

        Assert.Equal("Code block", byKind[BlockInsertKind.CodeBlock].Title);
        Assert.Equal("Capture a code snippet.", byKind[BlockInsertKind.CodeBlock].Description);
        Assert.Equal("code", byKind[BlockInsertKind.CodeBlock].IconKey);
        Assert.Equal(["code", "snippet", "monospace"], byKind[BlockInsertKind.CodeBlock].Keywords);

        Assert.Equal("Math block", byKind[BlockInsertKind.MathBlock].Title);
        Assert.Equal("Insert a LaTeX equation.", byKind[BlockInsertKind.MathBlock].Description);
        Assert.Equal("math", byKind[BlockInsertKind.MathBlock].IconKey);
        Assert.Equal(["math", "equation", "latex", "tex", "formula"], byKind[BlockInsertKind.MathBlock].Keywords);

        Assert.Equal("2 columns", byKind[BlockInsertKind.Columns2].Title);
        Assert.Equal("Create a 2-column layout.", byKind[BlockInsertKind.Columns2].Description);
        Assert.Equal("columns2", byKind[BlockInsertKind.Columns2].IconKey);
        Assert.Equal(["columns", "column", "layout", "2 columns"], byKind[BlockInsertKind.Columns2].Keywords);

        Assert.Equal("3 columns", byKind[BlockInsertKind.Columns3].Title);
        Assert.Equal("Create a 3-column layout.", byKind[BlockInsertKind.Columns3].Description);
        Assert.Equal("columns3", byKind[BlockInsertKind.Columns3].IconKey);
        Assert.Equal(["columns", "column", "layout", "3 columns"], byKind[BlockInsertKind.Columns3].Keywords);

        Assert.Equal("Image", byKind[BlockInsertKind.Image].Title);
        Assert.Equal("Add an image from your device.", byKind[BlockInsertKind.Image].Description);
        Assert.Equal("image", byKind[BlockInsertKind.Image].IconKey);
        Assert.Equal("Media & layout", byKind[BlockInsertKind.Image].Group);
        Assert.Equal(["image", "photo", "picture", "gif", "upload"], byKind[BlockInsertKind.Image].Keywords);
        Assert.Null(byKind[BlockInsertKind.Image].ShortcutHint);

        Assert.Equal("File", byKind[BlockInsertKind.File].Title);
        Assert.Equal("Upload any file.", byKind[BlockInsertKind.File].Description);
        Assert.Equal("file", byKind[BlockInsertKind.File].IconKey);
        Assert.Equal("Media & layout", byKind[BlockInsertKind.File].Group);
        Assert.Equal(["file", "attachment", "upload", "pdf", "video", "document"], byKind[BlockInsertKind.File].Keywords);
        Assert.Null(byKind[BlockInsertKind.File].ShortcutHint);
    }

    [Fact]
    public void CreateTurnIntoReusesSharedCatalogItemInstances()
    {
        var defaultItems = BlockMenuCatalog.CreateDefault();
        var secondDefault = BlockMenuCatalog.CreateDefault();

        Assert.Same(defaultItems, secondDefault);
        for (var i = 0; i < defaultItems.Count; i++)
        {
            Assert.Same(defaultItems[i], secondDefault[i]);
            Assert.Equal(defaultItems[i].Keywords, secondDefault[i].Keywords);
        }

        var turnInto = BlockMenuCatalog.CreateTurnInto();
        Assert.Equal(
            [
                BlockInsertKind.Paragraph,
                BlockInsertKind.Heading1,
                BlockInsertKind.Heading2,
                BlockInsertKind.Heading3,
                BlockInsertKind.BulletedList,
                BlockInsertKind.NumberedList,
                BlockInsertKind.TodoList,
                BlockInsertKind.Quote,
                BlockInsertKind.Callout,
                BlockInsertKind.CodeBlock,
            ],
            turnInto.Select(item => item.Kind));
        Assert.Equal(turnInto.Count, turnInto.Select(item => item.Key).Distinct(StringComparer.Ordinal).Count());
        foreach (var item in turnInto)
        {
            var shared = Assert.Single(defaultItems, candidate => candidate.Kind == item.Kind);
            Assert.Same(shared, item);
            Assert.Equal(shared.Title, item.Title);
            Assert.Equal(shared.Description, item.Description);
            Assert.Equal(shared.IconKey, item.IconKey);
            Assert.Equal(shared.Group, item.Group);
            Assert.Equal(shared.Keywords, item.Keywords);
            Assert.Equal(shared.ShortcutHint, item.ShortcutHint);
        }
    }
}

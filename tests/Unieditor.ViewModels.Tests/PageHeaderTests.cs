using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class PageHeaderTests
{
    private static Document PageWithHeader(
        string? title,
        string? icon,
        string? cover,
        params Node[] children)
    {
        var attributes = Attributes.Empty;
        if (title is not null)
        {
            attributes = attributes.Set(AttributeKeys.PageTitle, title);
        }

        if (icon is not null)
        {
            attributes = attributes.Set(AttributeKeys.PageIcon, icon);
        }

        if (cover is not null)
        {
            attributes = attributes.Set(AttributeKeys.PageCover, cover);
        }

        return new Document(new Node(BlockTypes.Page, attributes, children: children));
    }

    [Fact]
    public void ConstructorAndReplaceDocumentRefreshHeaderPropertiesFromRootAttributes()
    {
        var initial = PageWithHeader("My page", "📝", "violet", TestHelpers.Paragraph("body"));
        var editor = new EditorViewModel(initial);

        Assert.Equal("My page", editor.PageTitle);
        Assert.Equal("📝", editor.PageIcon);
        Assert.Equal("violet", editor.PageCover);
        Assert.True(editor.HasPageIcon);
        Assert.True(editor.HasPageCover);
        Assert.Single(editor.Blocks);

        var changed = new List<string?>();
        editor.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        editor.ReplaceDocument(PageWithHeader("Other", null, null, TestHelpers.Paragraph("other")));

        Assert.Equal("Other", editor.PageTitle);
        Assert.Equal(string.Empty, editor.PageIcon);
        Assert.Equal(string.Empty, editor.PageCover);
        Assert.False(editor.HasPageIcon);
        Assert.False(editor.HasPageCover);
        Assert.Contains(nameof(EditorViewModel.PageTitle), changed);
        Assert.Contains(nameof(EditorViewModel.PageIcon), changed);
        Assert.Contains(nameof(EditorViewModel.HasPageIcon), changed);
        Assert.Contains(nameof(EditorViewModel.PageCover), changed);
        Assert.Contains(nameof(EditorViewModel.HasPageCover), changed);

        var oldEditor = new EditorViewModel(Document.Blank());
        Assert.Equal(string.Empty, oldEditor.PageTitle);
        Assert.Equal(string.Empty, oldEditor.PageIcon);
        Assert.Equal(string.Empty, oldEditor.PageCover);
        Assert.False(oldEditor.HasPageIcon);
        Assert.False(oldEditor.HasPageCover);
    }

    [Fact]
    public void SetPageHeaderUpdatesRootAttributesPreservesChildrenAndClearsWithNullOrEmpty()
    {
        var body = TestHelpers.TextBlock(BlockTypes.Paragraph, "body", id: "body-id");
        var document = new Document(
            new Node(
                BlockTypes.Page,
                Attributes.Empty.Set("custom", "keep"),
                children: [body]));
        var selection = DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2));
        var state = new EditorState(document, selection);
        var editor = new EditorViewModel(state);
        var block = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(editor.Blocks));

        Assert.True(editor.SetPageTitle("Hello world"));
        Assert.Equal("Hello world", editor.PageTitle);
        Assert.Equal("Hello world", state.Document.Root.Attributes.GetString(AttributeKeys.PageTitle));
        Assert.Equal("keep", state.Document.Root.Attributes.GetString("custom"));
        Assert.Same(body, Assert.Single(state.Document.Root.Children));
        Assert.Same(block, Assert.Single(editor.Blocks));
        Assert.Equal("body", block.Content.Text);
        Assert.Equal(selection, state.Selection);
        Assert.Equal(1, state.History.UndoCount);

        Assert.False(editor.SetPageTitle("Hello world"));
        Assert.Equal(1, state.History.UndoCount);

        Assert.True(editor.SetPageIcon("📝"));
        Assert.Equal("📝", editor.PageIcon);
        Assert.True(editor.HasPageIcon);
        Assert.Equal("📝", state.Document.Root.Attributes.GetString(AttributeKeys.PageIcon));
        Assert.Equal(2, state.History.UndoCount);

        Assert.False(editor.SetPageIcon("📝"));

        Assert.True(editor.SetPageCover("violet"));
        Assert.Equal("violet", editor.PageCover);
        Assert.True(editor.HasPageCover);
        Assert.Equal("violet", state.Document.Root.Attributes.GetString(AttributeKeys.PageCover));
        Assert.Equal(3, state.History.UndoCount);

        Assert.False(editor.SetPageCover("violet"));

        Assert.True(editor.SetPageTitle(string.Empty));
        Assert.Equal(string.Empty, editor.PageTitle);
        Assert.False(state.Document.Root.Attributes.ContainsKey(AttributeKeys.PageTitle));
        Assert.Equal("keep", state.Document.Root.Attributes.GetString("custom"));

        Assert.True(editor.SetPageIcon(null));
        Assert.Equal(string.Empty, editor.PageIcon);
        Assert.False(editor.HasPageIcon);
        Assert.False(state.Document.Root.Attributes.ContainsKey(AttributeKeys.PageIcon));

        Assert.True(editor.SetPageCover(string.Empty));
        Assert.Equal(string.Empty, editor.PageCover);
        Assert.False(editor.HasPageCover);
        Assert.False(state.Document.Root.Attributes.ContainsKey(AttributeKeys.PageCover));
        Assert.False(editor.SetPageCover(null));
        Assert.Same(body, Assert.Single(state.Document.Root.Children));
    }

    [Fact]
    public void ConsecutiveTitleEditsCoalesceIntoOneTypingUndoStepAndRefreshOnUndoRedo()
    {
        var state = TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph("body")),
            new NodePath(0),
            2);
        var editor = new EditorViewModel(state);
        var changed = new List<string?>();
        editor.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        Assert.True(editor.SetPageTitle("H"));
        Assert.True(editor.SetPageTitle("He"));
        Assert.True(editor.SetPageTitle("Hello"));

        Assert.Equal("Hello", editor.PageTitle);
        Assert.Equal("Hello", state.Document.Root.Attributes.GetString(AttributeKeys.PageTitle));
        Assert.Equal(1, state.History.UndoCount);
        Assert.Equal(HistoryKind.Typing, state.History.UndoEntries[^1].Kind);
        Assert.Contains(nameof(EditorViewModel.PageTitle), changed);

        editor.UndoCommand.Execute(null);

        Assert.Equal(string.Empty, editor.PageTitle);
        Assert.False(state.Document.Root.Attributes.ContainsKey(AttributeKeys.PageTitle));
        Assert.False(state.CanUndo);
        Assert.True(state.CanRedo);
        Assert.Equal("body", Assert.IsType<ParagraphBlockViewModel>(Assert.Single(editor.Blocks)).Content.Text);
        Assert.Equal(
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 2)),
            state.Selection);

        editor.RedoCommand.Execute(null);

        Assert.Equal("Hello", editor.PageTitle);
        Assert.Equal("Hello", state.Document.Root.Attributes.GetString(AttributeKeys.PageTitle));
        Assert.Equal(1, state.History.UndoCount);

        editor.SetSelection(DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)));

        Assert.True(editor.SetPageTitle("Hello!"));
        Assert.Equal(2, state.History.UndoCount);

        Assert.True(editor.SetPageIcon("🔥"));
        Assert.True(editor.SetPageTitle("Hello! 🔥"));
        Assert.Equal(4, state.History.UndoCount);

        editor.UndoCommand.Execute(null);
        Assert.Equal("Hello!", editor.PageTitle);
        Assert.Equal("🔥", editor.PageIcon);

        editor.UndoCommand.Execute(null);
        Assert.Equal("Hello!", editor.PageTitle);
        Assert.Equal(string.Empty, editor.PageIcon);

        editor.UndoCommand.Execute(null);
        Assert.Equal("Hello", editor.PageTitle);
    }

    [Fact]
    public void IconAndCoverEditsAreSeparateStructuralHistorySteps()
    {
        var editor = new EditorViewModel(TestHelpers.Page(TestHelpers.Paragraph("body")));

        Assert.True(editor.SetPageIcon("📝"));
        Assert.True(editor.SetPageIcon("🔥"));
        Assert.Equal(2, editor.State.History.UndoCount);
        Assert.All(
            editor.State.History.UndoEntries,
            entry => Assert.Equal(HistoryKind.Structural, entry.Kind));

        editor.UndoCommand.Execute(null);
        Assert.Equal("📝", editor.PageIcon);

        editor.UndoCommand.Execute(null);
        Assert.Equal(string.Empty, editor.PageIcon);

        editor.RedoCommand.Execute(null);
        Assert.Equal("📝", editor.PageIcon);

        Assert.True(editor.SetPageCover("violet"));
        Assert.True(editor.SetPageCover("blue"));
        Assert.Equal(3, editor.State.History.UndoCount);
        Assert.Equal("blue", editor.PageCover);

        editor.UndoCommand.Execute(null);
        Assert.Equal("violet", editor.PageCover);

        editor.UndoCommand.Execute(null);
        Assert.Equal(string.Empty, editor.PageCover);

        editor.RedoCommand.Execute(null);
        Assert.Equal("violet", editor.PageCover);
    }

    [Fact]
    public void PageHeaderPersistsThroughSaveAndLoadXml()
    {
        var editor = new EditorViewModel(TestHelpers.Page(TestHelpers.Paragraph("Body text")));

        Assert.True(editor.SetPageTitle("Persisted page"));
        Assert.True(editor.SetPageIcon("📝"));
        Assert.True(editor.SetPageCover("blue"));

        var xml = editor.SaveDocumentXml();
        var loaded = new EditorViewModel(Document.Blank());
        loaded.LoadDocumentXml(xml);

        Assert.Equal("Persisted page", loaded.PageTitle);
        Assert.Equal("📝", loaded.PageIcon);
        Assert.Equal("blue", loaded.PageCover);
        Assert.True(loaded.HasPageIcon);
        Assert.True(loaded.HasPageCover);
        Assert.Equal("Body text", Assert.IsType<ParagraphBlockViewModel>(Assert.Single(loaded.Blocks)).Content.Text);
        Assert.Equal("Persisted page", loaded.State.Document.Root.Attributes.GetString(AttributeKeys.PageTitle));
        Assert.Equal("📝", loaded.State.Document.Root.Attributes.GetString(AttributeKeys.PageIcon));
        Assert.Equal("blue", loaded.State.Document.Root.Attributes.GetString(AttributeKeys.PageCover));

        var oldEditor = new EditorViewModel(Document.Blank());
        oldEditor.SetPageTitle("Will be replaced");
        oldEditor.LoadDocumentXml(
            """<uneditor version="1"><document><page><paragraph><text>Old</text></paragraph></page></document></uneditor>""");

        Assert.Equal(string.Empty, oldEditor.PageTitle);
        Assert.Equal(string.Empty, oldEditor.PageIcon);
        Assert.Equal(string.Empty, oldEditor.PageCover);
        Assert.False(oldEditor.HasPageIcon);
        Assert.False(oldEditor.HasPageCover);
        Assert.Equal("Old", Assert.IsType<ParagraphBlockViewModel>(Assert.Single(oldEditor.Blocks)).Content.Text);
    }

    [Fact]
    public void PageHeaderMutationsRespectIsEditable()
    {
        var document = PageWithHeader("Existing", "📝", "violet", TestHelpers.Paragraph("body"));
        var state = TestHelpers.Collapsed(document, new NodePath(0), 1);
        var editor = new EditorViewModel(state) { IsEditable = false };

        Assert.False(editor.SetPageTitle("New title"));
        Assert.False(editor.SetPageTitle(string.Empty));
        Assert.False(editor.SetPageIcon("🔥"));
        Assert.False(editor.SetPageIcon(null));
        Assert.False(editor.SetPageCover("blue"));
        Assert.False(editor.SetPageCover(null));

        Assert.Same(document, state.Document);
        Assert.Equal("Existing", editor.PageTitle);
        Assert.Equal("📝", editor.PageIcon);
        Assert.Equal("violet", editor.PageCover);
        Assert.True(editor.HasPageIcon);
        Assert.True(editor.HasPageCover);
        Assert.Equal("Existing", state.Document.Root.Attributes.GetString(AttributeKeys.PageTitle));
        Assert.Equal("📝", state.Document.Root.Attributes.GetString(AttributeKeys.PageIcon));
        Assert.Equal("violet", state.Document.Root.Attributes.GetString(AttributeKeys.PageCover));
        Assert.Equal(0, state.History.UndoCount);
    }
}

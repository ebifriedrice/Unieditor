using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class DocumentMetadataViewModelTests
{
    [Fact]
    public void SettersUpdateDocumentPreserveSelectionCaretAndPendingMarksAsUndoSteps()
    {
        var document = new Document(new Node(BlockTypes.Page, children: [TestHelpers.Paragraph("abc")]));
        var selection = DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1));
        var state = new EditorState(document, selection);
        var editor = new EditorViewModel(state);
        try
        {
            editor.ToggleBoldCommand.Execute(null);
            Assert.True(FormattingCommands.IsBoldActive(state));
            var pending = state.PendingMarks;
            var block = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(editor.Blocks));
            var changed = new List<string?>();
            editor.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

            Assert.True(editor.SetDocumentMetadata("title", "Doc"));
            Assert.Equal("Doc", editor.DocumentMetadata.GetString("title"));
            Assert.Equal("Doc", editor.GetMetadata("title")!.AsText());
            Assert.Equal("Doc", editor.GetDocumentMetadata("title")!.AsText());
            Assert.Equal(selection, state.Selection);
            Assert.Equal(pending, state.PendingMarks);
            Assert.Same(block, Assert.Single(editor.Blocks));
            Assert.True(block.HasCaret);
            Assert.Equal(1, block.CaretOffset);
            Assert.Equal("abc", block.Content.Text);
            Assert.Equal(1, state.History.UndoCount);
            Assert.Equal(HistoryKind.Structural, state.History.UndoEntries[^1].Kind);
            Assert.Contains(nameof(EditorViewModel.DocumentMetadata), changed);

            Assert.True(editor.SetDocumentMetadata("count", XmlValue.Integer(3)));
            Assert.Equal(3, editor.DocumentMetadata.GetInt("count"));
            Assert.Equal(2, state.History.UndoCount);
            Assert.Equal(selection, state.Selection);
            Assert.Equal(pending, state.PendingMarks);

            Assert.False(editor.SetDocumentMetadata("title", "Doc"));
            Assert.False(editor.SetDocumentMetadata("count", XmlValue.Integer(3)));
            Assert.Equal(2, state.History.UndoCount);
            Assert.Equal(selection, state.Selection);
            Assert.Equal(pending, state.PendingMarks);

            editor.Undo();
            Assert.False(editor.DocumentMetadata.ContainsKey("count"));
            Assert.True(editor.DocumentMetadata.ContainsKey("title"));
            Assert.Equal("Doc", editor.DocumentMetadata.GetString("title"));
            Assert.Equal(selection, state.Selection);
            Assert.Equal(pending, state.PendingMarks);
            Assert.Same(block, Assert.Single(editor.Blocks));
            Assert.True(block.HasCaret);
            Assert.Equal(1, block.CaretOffset);

            editor.Undo();
            Assert.True(editor.DocumentMetadata.IsEmpty);
            Assert.Equal(selection, state.Selection);
            Assert.Equal(pending, state.PendingMarks);

            editor.Redo();
            Assert.Equal("Doc", editor.DocumentMetadata.GetString("title"));
            Assert.Equal(selection, state.Selection);
            Assert.Equal(pending, state.PendingMarks);

            editor.Redo();
            Assert.Equal(3, editor.DocumentMetadata.GetInt("count"));
            Assert.Equal(selection, state.Selection);
            Assert.Equal(pending, state.PendingMarks);
            Assert.Same(block, Assert.Single(editor.Blocks));
            Assert.True(block.HasCaret);
            Assert.Equal(1, block.CaretOffset);
            Assert.Equal("abc", block.Content.Text);
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void NullOrEmptySetRemovesKeysAndRemoveIsIdempotentWithUndo()
    {
        var metadata = new DocumentMetadata(
        [
            new("existing", XmlValue.Text("keep")),
            new("nullable", null),
            new("emptyCandidate", XmlValue.Text("value")),
        ]);
        var document = new Document(
            new Node(BlockTypes.Page, children: [TestHelpers.Paragraph("abc")]),
            metadata);
        var state = TestHelpers.Collapsed(document, new NodePath(0), 1);
        var editor = new EditorViewModel(state);
        try
        {
            Assert.True(editor.DocumentMetadata.ContainsKey("nullable"));
            Assert.Null(editor.GetMetadata("nullable"));

            Assert.True(editor.SetDocumentMetadata("nullable", null));
            Assert.False(editor.DocumentMetadata.ContainsKey("nullable"));
            Assert.Null(editor.GetMetadata("nullable"));
            Assert.Equal(1, state.History.UndoCount);

            editor.Undo();
            Assert.True(editor.DocumentMetadata.ContainsKey("nullable"));
            Assert.Null(editor.GetMetadata("nullable"));
            editor.Redo();
            Assert.False(editor.DocumentMetadata.ContainsKey("nullable"));

            Assert.True(editor.SetDocumentMetadata("emptyCandidate", XmlValue.Text("")));
            Assert.False(editor.DocumentMetadata.ContainsKey("emptyCandidate"));
            Assert.Equal("keep", editor.GetMetadata("existing")!.AsText());
            Assert.Equal(2, state.History.UndoCount);
            editor.Undo();
            Assert.Equal("value", editor.GetMetadata("emptyCandidate")!.AsText());
            editor.Redo();
            Assert.False(editor.DocumentMetadata.ContainsKey("emptyCandidate"));

            Assert.False(editor.SetDocumentMetadata("missing", null));
            Assert.False(editor.SetDocumentMetadata("missing", XmlValue.Text("")));
            Assert.False(editor.RemoveDocumentMetadata("missing"));
            Assert.Equal(2, state.History.UndoCount);

            Assert.True(editor.RemoveDocumentMetadata("existing"));
            Assert.False(editor.DocumentMetadata.ContainsKey("existing"));
            Assert.Equal(3, state.History.UndoCount);
            editor.Undo();
            Assert.Equal("keep", editor.DocumentMetadata.GetString("existing"));
            editor.Redo();
            Assert.False(editor.DocumentMetadata.ContainsKey("existing"));

            Assert.Throws<ArgumentNullException>(() => editor.GetMetadata(null!));
            Assert.Throws<ArgumentNullException>(() => editor.GetDocumentMetadata(null!));
            Assert.Throws<ArgumentNullException>(() => editor.SetDocumentMetadata(null!, "x"));
            Assert.Throws<ArgumentNullException>(() => editor.RemoveDocumentMetadata(null!));
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void MetadataEditsAreGuardedByHostEditableNotPageContentEditable()
    {
        var document = new Document(new Node(
            BlockTypes.Page,
            Attributes.Empty.Set(AttributeKeys.ContentEditable, false),
            children: [TestHelpers.Paragraph("abc")]));
        var state = TestHelpers.Collapsed(document, new NodePath(0), 1);
        var editor = new EditorViewModel(state);
        try
        {
            Assert.True(editor.IsEditable);
            Assert.False(editor.IsPageContentEditable);
            Assert.True(editor.SetDocumentMetadata("title", "Doc"));
            Assert.Equal("Doc", editor.GetMetadata("title")!.AsText());
            Assert.True(editor.RemoveDocumentMetadata("title"));
            Assert.True(editor.DocumentMetadata.IsEmpty);

            var undoBefore = state.History.UndoCount;
            editor.IsEditable = false;
            Assert.False(editor.SetDocumentMetadata("title", "Locked"));
            Assert.False(editor.SetDocumentMetadata("count", XmlValue.Integer(1)));
            Assert.False(editor.RemoveDocumentMetadata("existing"));
            Assert.True(editor.DocumentMetadata.IsEmpty);
            Assert.Equal(undoBefore, state.History.UndoCount);

            editor.IsEditable = true;
            Assert.True(editor.SetDocumentMetadata("count", XmlValue.Integer(1)));
            Assert.Equal(1, editor.DocumentMetadata.GetInt("count"));
        }
        finally
        {
            editor.Dispose();
        }
    }

    [Fact]
    public void MetadataRoundTripsThroughSaveAndLoadXmlIncludingExplicitNullAndEmptyEntries()
    {
        var metadata = new DocumentMetadata(
        [
            new("title", XmlValue.Text("Saved")),
            new("count", XmlValue.Integer(4)),
            new("tags", XmlValue.List(XmlValue.Text("a"), XmlValue.Text("b"))),
            new("nullable", null),
            new("emptyText", XmlValue.Text("")),
            new("bad key", XmlValue.Text("rated")),
        ]);
        var document = new Document(
            new Node(BlockTypes.Page, children: [TestHelpers.Paragraph("body")]),
            metadata);
        var editor = new EditorViewModel(TestHelpers.Collapsed(document, new NodePath(0), 2));
        try
        {
            var compact = editor.SaveDocumentXml(indented: false);
            var indented = editor.SaveDocumentXml();
            Assert.Contains("<metadata ", compact);
            Assert.Contains("nullable=\"null\"", compact);
            Assert.Contains("emptyText=\"\"", compact);
            Assert.Contains("<meta name=\"bad key\" value=\"rated\"/>", compact);
            Assert.Contains('\n', indented);

            var loaded = new EditorViewModel(Document.Blank());
            try
            {
                loaded.LoadDocumentXml(compact);
                Assert.Equal(metadata, loaded.DocumentMetadata);
                Assert.Equal(metadata, loaded.State.Document.Metadata);
                Assert.Equal("Saved", loaded.GetMetadata("title")!.AsText());
                Assert.Equal(4, loaded.GetMetadata("count")!.GetValue<int>());
                Assert.True(loaded.DocumentMetadata.ContainsKey("nullable"));
                Assert.Null(loaded.GetMetadata("nullable"));
                Assert.Equal("", loaded.GetMetadata("emptyText")!.AsText());
                Assert.Equal("rated", loaded.GetMetadata("bad key")!.AsText());
                Assert.False(loaded.CanUndo);
                var paragraph = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(loaded.Blocks));
                Assert.Equal("body", paragraph.Content.Text);
                Assert.Equal(compact, loaded.SaveDocumentXml(indented: false));
                Assert.Equal(indented, loaded.SaveDocumentXml());

                Assert.True(loaded.SetDocumentMetadata("nullable", null));
                Assert.False(loaded.DocumentMetadata.ContainsKey("nullable"));
                Assert.Equal(1, loaded.State.History.UndoCount);
                loaded.Undo();
                Assert.True(loaded.State.Document.Metadata.ContainsKey("nullable"));
                Assert.Null(loaded.GetMetadata("nullable"));
                loaded.Redo();
                Assert.False(loaded.DocumentMetadata.ContainsKey("nullable"));
            }
            finally
            {
                loaded.Dispose();
            }

            var loadedIndented = new EditorViewModel(Document.Blank());
            try
            {
                loadedIndented.LoadDocumentXml(indented);
                Assert.Equal(metadata, loadedIndented.DocumentMetadata);
                Assert.Equal(indented, loadedIndented.SaveDocumentXml());
            }
            finally
            {
                loadedIndented.Dispose();
            }

            var created = new EditorViewModel(Document.Blank());
            try
            {
                Assert.True(created.SetDocumentMetadata("title", "Created"));
                Assert.True(created.SetDocumentMetadata("count", XmlValue.Integer(2)));
                var createdXml = created.SaveDocumentXml(indented: false);
                var reloaded = new EditorViewModel(Document.Blank());
                try
                {
                    reloaded.LoadDocumentXml(createdXml);
                    Assert.Equal(created.State.Document.Metadata, reloaded.DocumentMetadata);
                    Assert.Equal("Created", reloaded.GetMetadata("title")!.AsText());
                    Assert.Equal(2, reloaded.DocumentMetadata.GetInt("count"));
                    Assert.False(reloaded.CanUndo);
                }
                finally
                {
                    reloaded.Dispose();
                }
            }
            finally
            {
                created.Dispose();
            }
        }
        finally
        {
            editor.Dispose();
        }
    }
}

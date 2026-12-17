using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class DocumentMetadataTests
{
    [Fact]
    public void NewDocumentsDefaultToSharedEmptyMetadata()
    {
        var blank = Document.Blank();
        var constructed = new Document(new Node(BlockTypes.Page));

        Assert.Same(DocumentMetadata.Empty, blank.Metadata);
        Assert.Same(DocumentMetadata.Empty, constructed.Metadata);
        Assert.True(blank.Metadata.IsEmpty);
        Assert.Empty(blank.Metadata);
        Assert.Empty(blank.Metadata.Keys);
        Assert.Empty(blank.Metadata.Values);
    }

    [Fact]
    public void MetadataPreservesTypedAndNullEntriesAndProvidesTypedReaders()
    {
        var source = new Dictionary<string, AttributeValue?>(StringComparer.Ordinal)
        {
            ["title"] = AttributeValue.Text("My Doc"),
            ["count"] = AttributeValue.Integer(2),
            ["longValue"] = AttributeValue.Integer(5_000_000_000L),
            ["ratio"] = AttributeValue.Number(1.5),
            ["flag"] = AttributeValue.Boolean(true),
            ["listValue"] = AttributeValue.List(AttributeValue.Text("a"), AttributeValue.Integer(1), null),
            ["objectValue"] = AttributeValue.Object(("theme", AttributeValue.Text("dark"))),
            ["nullable"] = null,
        };

        var metadata = new DocumentMetadata(source);
        source["title"] = AttributeValue.Text("Mutated");
        source["extra"] = AttributeValue.Boolean(true);
        source["nullable"] = AttributeValue.Boolean(false);

        Assert.Equal(8, metadata.Count);
        Assert.Equal("My Doc", metadata.GetString("title"));
        Assert.Equal("fallback", metadata.GetString("missing", "fallback"));        Assert.Equal(2, metadata.GetInt("count"));
        Assert.Equal(5_000_000_000L, metadata.GetLong("longValue"));
        Assert.Equal(1.5d, metadata.GetDouble("ratio"));
        Assert.True(metadata.GetBool("flag"));
        Assert.False(metadata.ContainsKey("extra"));
        Assert.True(metadata.ContainsKey("nullable"));
        Assert.Null(metadata["nullable"]);
        Assert.Null(metadata.Get("nullable"));
        Assert.Null(metadata.Get("missing"));
        Assert.True(metadata.TryGetValue("nullable", out var nullable));
        Assert.Null(nullable);
        Assert.False(metadata.TryGetValue("missing", out _));
        Assert.Equal(3, metadata["listValue"]!.Count);
        Assert.Equal("a", metadata["listValue"]![0]!.AsText());
        Assert.Equal(1, metadata["listValue"]![1]!.GetValue<int>());
        Assert.Null(metadata["listValue"]![2]);
        Assert.Equal("dark", metadata["objectValue"]!["theme"]!.AsText());
        Assert.Equal("My Doc", metadata.GetString("title"));
        Assert.Contains("nullable", metadata.Keys);
        Assert.Contains(metadata.Values, value => value is null);
    }

    [Fact]
    public void MetadataSetRemoveEqualityAndHashAreValueBasedAndPersistent()
    {
        var first = new DocumentMetadata(
        [
            new("b", AttributeValue.Integer(2)),
            new("a", AttributeValue.Text("one")),
            new("nullable", null),
        ]);
        var second = new DocumentMetadata(
        [
            new("nullable", null),
            new("a", AttributeValue.Text("one")),
            new("b", AttributeValue.Integer(2)),
        ]);

        Assert.Equal(first, second);
        Assert.True(first == second);
        Assert.False(first != second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.Equal(first, DocumentMetadata.From(first));
        Assert.Same(first, DocumentMetadata.From(first));
        Assert.Equal(DocumentMetadata.Empty, DocumentMetadata.From(null));
        Assert.Same(DocumentMetadata.Empty, DocumentMetadata.From(null));

        Assert.Same(first, first.Set("a", AttributeValue.Text("one")));
        Assert.Same(first, first.Set("nullable", null));
        Assert.Same(first, first.Remove("missing"));

        var changed = first.Set("a", AttributeValue.Text("two"));
        Assert.NotSame(first, changed);
        Assert.Equal("one", first.GetString("a"));
        Assert.Equal("two", changed.GetString("a"));
        Assert.False(changed.Equals(second));

        var explicitNull = first.Set("nullable", AttributeValue.Boolean(false));
        Assert.True(explicitNull.ContainsKey("nullable"));
        Assert.Equal(AttributeValue.Boolean(false), explicitNull.Get("nullable"));
        var clearedNull = explicitNull.Set("nullable", null);
        Assert.True(clearedNull.ContainsKey("nullable"));
        Assert.Null(clearedNull.Get("nullable"));
        Assert.NotEqual(explicitNull, clearedNull);

        var removed = first.Remove("a");
        Assert.False(removed.ContainsKey("a"));
        Assert.True(first.ContainsKey("a"));

        var emptied = new DocumentMetadata([new("only", null)]).Remove("only");
        Assert.Same(DocumentMetadata.Empty, emptied);
    }

    [Fact]
    public void MetadataValidatesNullKeysAndAcceptsLastDuplicateDuringConstruction()
    {
        Assert.Throws<ArgumentNullException>(() => DocumentMetadata.Empty.ContainsKey(null!));
        Assert.Throws<ArgumentNullException>(() => DocumentMetadata.Empty.TryGetValue(null!, out _));
        Assert.Throws<ArgumentNullException>(() => DocumentMetadata.Empty.Get(null!));
        Assert.Throws<ArgumentNullException>(() => DocumentMetadata.Empty.Set(null!, "x"));
        Assert.Throws<ArgumentNullException>(() => DocumentMetadata.Empty.Remove(null!));
        Assert.Throws<ArgumentException>(() => new DocumentMetadata([new(null!, "x")]));
        Assert.Throws<ArgumentException>(() => DocumentMetadata.From([new(null!, "x")]));
        Assert.Throws<ArgumentNullException>(() => new Document(null!));

        var duplicate = new DocumentMetadata(
        [
            new("key", AttributeValue.Text("first")),
            new("key", AttributeValue.Text("second")),
        ]);
        Assert.Equal("second", duplicate.GetString("key"));
        Assert.True(duplicate.ContainsKey("key"));
    }

    [Fact]
    public void DocumentMetadataApisPreserveRootAndReturnSameInstanceForNoOps()
    {
        var root = new Node(BlockTypes.Page, children: [new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("A"))]);
        var document = new Document(root);

        var metadata = new DocumentMetadata([new("title", AttributeValue.Text("Doc"))]);
        var withMetadata = document.WithMetadata(metadata);
        Assert.Same(root, withMetadata.Root);
        Assert.Same(metadata, withMetadata.Metadata);
        Assert.True(document.Metadata.IsEmpty);

        var equivalent = document.WithMetadata(new Dictionary<string, AttributeValue?> { ["title"] = AttributeValue.Text("Doc") });
        Assert.Equal(withMetadata.Metadata, equivalent.Metadata);
        Assert.Same(withMetadata, withMetadata.WithMetadata(metadata));
        Assert.Same(withMetadata, withMetadata.WithMetadata(new DocumentMetadata([new("title", AttributeValue.Text("Doc"))])));
        Assert.Same(document, document.WithMetadata(null));
        Assert.Same(document, document.WithMetadata(DocumentMetadata.Empty));

        var set = document.SetMetadata("title", AttributeValue.Text("Doc"));
        Assert.Same(root, set.Root);
        Assert.Equal(withMetadata.Metadata, set.Metadata);
        Assert.Same(set, set.SetMetadata("title", AttributeValue.Text("Doc")));

        var explicitNull = set.SetMetadata("nullable", null);
        Assert.NotSame(set, explicitNull);
        Assert.True(explicitNull.Metadata.ContainsKey("nullable"));
        Assert.Null(explicitNull.Metadata.Get("nullable"));
        Assert.False(set.Metadata.ContainsKey("nullable"));
        Assert.Same(explicitNull, explicitNull.SetMetadata("nullable", null));

        var removed = explicitNull.RemoveMetadata("nullable");
        Assert.False(removed.Metadata.ContainsKey("nullable"));
        Assert.True(explicitNull.Metadata.ContainsKey("nullable"));
        Assert.Same(removed, removed.RemoveMetadata("nullable"));
        Assert.Same(document, document.RemoveMetadata("missing"));

        Assert.Throws<ArgumentNullException>(() => document.SetMetadata(null!, "x"));
        Assert.Throws<ArgumentNullException>(() => document.RemoveMetadata(null!));
    }

    [Fact]
    public void DocumentMutationsPreserveMetadataSnapshots()
    {
        var leaf = new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("leaf"));
        var root = new Node(BlockTypes.Page, children: [leaf, new Node(BlockTypes.Divider)]);
        var metadata = new DocumentMetadata(
        [
            new("title", AttributeValue.Text("Doc")),
            new("nullable", null),
        ]);
        var document = new Document(root, metadata);

        var setReplacement = new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("replacement"));
        var afterSetNode = document.SetNode(new NodePath(0), setReplacement);
        Assert.Equal(metadata, afterSetNode.Metadata);
        Assert.Equal(metadata, document.Metadata);

        var afterUpdateRoot = document.UpdateNode(NodePath.Root, node => node.WithAttributes(Attributes.Empty.Set("cover", "violet")));
        Assert.Equal(metadata, afterUpdateRoot.Metadata);

        var inserted = new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("inserted"));
        var afterInsert = document.InsertChildren(NodePath.Root, 1, [inserted]);
        Assert.Equal(metadata, afterInsert.Metadata);

        var afterReplace = document.ReplaceChildren(NodePath.Root, 0, 1, [setReplacement]);
        Assert.Equal(metadata, afterReplace.Metadata);

        var afterRemove = document.RemoveChildren(NodePath.Root, 0, 1, out var removed);
        Assert.Single(removed);
        Assert.Equal(metadata, afterRemove.Metadata);

        var newRoot = new Node(BlockTypes.Page, children: [new Node(BlockTypes.Paragraph)]);
        var afterRoot = document.SetRoot(newRoot);
        Assert.Same(newRoot, afterRoot.Root);
        Assert.Equal(metadata, afterRoot.Metadata);
        Assert.Same(metadata, afterRoot.Metadata);
        Assert.Equal(metadata, document.Metadata);
        Assert.Same(leaf, document.Root.Children[0]);

        var afterWithMetadataOnMutated = afterSetNode.WithMetadata(null);
        Assert.True(afterWithMetadataOnMutated.Metadata.IsEmpty);
        Assert.Equal(metadata, afterSetNode.Metadata);
    }

    [Fact]
    public void EditorStateHistorySnapshotsRetainDocumentMetadata()
    {
        var document = new Document(
            new Node(BlockTypes.Page, children: [new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("abc"))]),
            new DocumentMetadata([new("title", AttributeValue.Text("Before"))]));
        var selection = DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 1));
        var state = new EditorState(document, selection);
        var pending = Attributes.Empty.Set("bold", true);
        var marksTransaction = state.CreateTransaction();
        marksTransaction.SetPendingMarks(pending);
        marksTransaction.HistoryKind = HistoryKind.Structural;
        state.Apply(marksTransaction);

        var transaction = state.CreateTransaction();
        transaction.SetDocumentMetadata("title", AttributeValue.Text("After"));
        transaction.SetPendingMarks(state.PendingMarks);
        transaction.HistoryKind = HistoryKind.Structural;
        Assert.True(state.Apply(transaction));

        Assert.Equal("After", state.Document.Metadata.GetString("title"));
        Assert.Equal(selection, state.Selection);
        Assert.Equal(pending, state.PendingMarks);
        Assert.Single(transaction.Operations);
        var operation = Assert.IsType<UpdateDocumentMetadataOperation>(transaction.Operations[0]);
        Assert.Equal("Before", operation.OldMetadata.GetString("title"));
        Assert.Equal("After", operation.NewMetadata.GetString("title"));

        Assert.True(state.Undo());
        Assert.Equal("Before", state.Document.Metadata.GetString("title"));
        Assert.Equal(selection, state.Selection);
        Assert.Equal(pending, state.PendingMarks);

        Assert.True(state.Redo());
        Assert.Equal("After", state.Document.Metadata.GetString("title"));
        Assert.Equal(selection, state.Selection);
        Assert.Equal(pending, state.PendingMarks);
    }

    [Fact]
    public void TransactionQueuesMetadataOperationsAndIgnoresNoOps()
    {
        var document = new Document(new Node(BlockTypes.Page));
        var transaction = new Transaction(document);

        transaction.SetDocumentMetadata("title", AttributeValue.Text("Doc"));
        transaction.SetDocumentMetadata("nullable", null);
        Assert.Equal(2, transaction.Operations.Count);
        Assert.Equal("Doc", transaction.Document.Metadata.GetString("title"));
        Assert.True(transaction.Document.Metadata.ContainsKey("nullable"));
        Assert.Null(transaction.Document.Metadata.Get("nullable"));
        Assert.True(document.Metadata.IsEmpty);

        transaction.SetDocumentMetadata("title", AttributeValue.Text("Doc"));
        transaction.RemoveDocumentMetadata("missing");
        Assert.Equal(2, transaction.Operations.Count);

        transaction.SetDocumentMetadata("next", AttributeValue.Text("Second"));
        Assert.Equal(3, transaction.Operations.Count);
        var operation = Assert.IsType<UpdateDocumentMetadataOperation>(transaction.Operations[2]);
        Assert.Equal("Second", operation.NewMetadata.GetString("next"));
        Assert.True(operation.OldMetadata.ContainsKey("title"));

        transaction.RemoveDocumentMetadata("nullable");
        Assert.Equal(4, transaction.Operations.Count);
        Assert.False(transaction.Document.Metadata.ContainsKey("nullable"));

        var replaced = new DocumentMetadata([new("only", AttributeValue.Boolean(true))]);
        transaction.SetDocumentMetadata(replaced);
        Assert.Same(replaced, transaction.Document.Metadata);
        Assert.Equal(5, transaction.Operations.Count);
        transaction.SetDocumentMetadata(replaced);
        Assert.Equal(5, transaction.Operations.Count);

        Assert.Throws<ArgumentNullException>(() => transaction.SetDocumentMetadata((DocumentMetadata)null!));
        Assert.Throws<ArgumentNullException>(() => transaction.SetDocumentMetadata((string)null!, "x"));
        Assert.Throws<ArgumentNullException>(() => transaction.RemoveDocumentMetadata(null!));
    }
}

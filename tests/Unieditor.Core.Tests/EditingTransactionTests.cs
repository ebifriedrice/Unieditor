using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class EditingTransactionTests
{
    [Fact]
    public void ConstructorInitializesDefaultsAndBeforeSelection()
    {
        var document = EditingTestHelpers.TwoParagraphDocument();
        var before = DocumentSelection.Create(new NodePath(0), 1, 3);

        var transaction = new Transaction(document, before);

        Assert.Same(document, transaction.Document);
        Assert.Equal(before, transaction.BeforeSelection);
        Assert.Null(transaction.AfterSelection);
        Assert.False(transaction.HasAfterSelection);
        Assert.Empty(transaction.Operations);
        Assert.Equal(HistoryKind.Structural, transaction.HistoryKind);
        Assert.Null(transaction.PendingMarks);
        Assert.False(transaction.HasPendingMarks);

        var withoutSelection = new Transaction(document);
        Assert.Null(withoutSelection.BeforeSelection);
    }

    [Fact]
    public void SelectionPendingMarksAndHistoryKindAreCallerControlled()
    {
        var document = EditingTestHelpers.SingleParagraphDocument();
        var transaction = new Transaction(document);
        var selection = DocumentSelection.Create(new NodePath(0), 0, 2);

        transaction.SetSelection(selection);
        transaction.HistoryKind = HistoryKind.Typing;

        Assert.Equal(selection, transaction.AfterSelection);
        Assert.True(transaction.HasAfterSelection);
        Assert.Equal(HistoryKind.Typing, transaction.HistoryKind);

        transaction.SetSelection(null);
        Assert.Null(transaction.AfterSelection);
        Assert.True(transaction.HasAfterSelection);

        var marks = Attributes.From(
            [
                new KeyValuePair<string, System.Text.Json.Nodes.JsonNode?>(InlineKeys.Bold, true),
                new KeyValuePair<string, System.Text.Json.Nodes.JsonNode?>(InlineKeys.Italic, null),
            ],
            includeNulls: true);
        transaction.SetPendingMarks(marks);

        Assert.True(transaction.HasPendingMarks);
        Assert.Equal(marks, transaction.PendingMarks);
        Assert.True(transaction.PendingMarks!.ContainsKey(InlineKeys.Italic));
        Assert.True(transaction.PendingMarks.GetBool(InlineKeys.Bold));

        transaction.SetPendingMarks(Attributes.Empty);
        Assert.True(transaction.HasPendingMarks);
        Assert.Equal(Attributes.Empty, transaction.PendingMarks);

        var kind = new Transaction(document);
        kind.HistoryKind = HistoryKind.None;
        Assert.Equal(HistoryKind.None, kind.HistoryKind);
    }

    [Fact]
    public void InsertChildrenRecordsOperationAndAdvancesWorkingDocument()
    {
        var original = EditingTestHelpers.TwoParagraphDocument("A", "B");
        var transaction = new Transaction(original);
        var divider = EditingTestHelpers.Divider();

        transaction.InsertChildren(NodePath.Root, 1, [divider]);

        Assert.Single(transaction.Operations);
        var operation = Assert.IsType<InsertChildrenOperation>(transaction.Operations[0]);
        Assert.Equal(NodePath.Root, operation.ParentPath);
        Assert.Equal(1, operation.Index);
        Assert.Single(operation.Nodes);
        Assert.Same(divider, operation.Nodes[0]);

        Assert.NotSame(original, transaction.Document);
        Assert.Equal(3, transaction.Document.Root.Children.Count);
        Assert.Same(divider, transaction.Document.Root.Children[1]);
        Assert.Equal("B", transaction.Document.GetNode(new NodePath(2)).Delta!.PlainText);

        Assert.Equal(2, original.Root.Children.Count);
        Assert.Equal("A", original.GetNode(new NodePath(0)).Delta!.PlainText);
    }

    [Fact]
    public void SingleNodeInsertAndSequentialPathsUseEvolvingDocument()
    {
        var original = EditingTestHelpers.SingleParagraphDocument("A");
        var transaction = new Transaction(original);
        var inserted = EditingTestHelpers.Paragraph("X");

        transaction.InsertChildren(NodePath.Root, 0, inserted);

        Assert.Equal("X", transaction.Document.GetNode(new NodePath(0)).Delta!.PlainText);
        Assert.Equal("A", transaction.Document.GetNode(new NodePath(1)).Delta!.PlainText);

        transaction.UpdateNode(new NodePath(1), node => node.WithDelta(TextDelta.FromPlainText("AB")));

        Assert.Equal(2, transaction.Document.Root.Children.Count);
        Assert.Equal("AB", transaction.Document.GetNode(new NodePath(1)).Delta!.PlainText);
        Assert.Equal("A", original.GetNode(new NodePath(0)).Delta!.PlainText);
        Assert.Equal(2, transaction.Operations.Count);
        Assert.IsType<InsertChildrenOperation>(transaction.Operations[0]);
        var update = Assert.IsType<UpdateNodeOperation>(transaction.Operations[1]);
        Assert.Equal(new NodePath(1), update.Path);

        var appended = transaction.Document.GetNode(new NodePath(0));
        transaction.InsertChildren(NodePath.Root, 1, [EditingTestHelpers.Paragraph("Y")]);
        transaction.RemoveChildren(NodePath.Root, 0, 1);

        Assert.Equal(2, transaction.Document.Root.Children.Count);
        Assert.Equal("Y", transaction.Document.GetNode(new NodePath(0)).Delta!.PlainText);
        Assert.Equal("AB", transaction.Document.GetNode(new NodePath(1)).Delta!.PlainText);
        Assert.NotSame(appended, transaction.Document.GetNode(new NodePath(0)));
    }

    [Fact]
    public void RemoveChildrenReturnsRemovedNodesAndRecordsOperation()
    {
        var original = EditingTestHelpers.TwoParagraphDocument("A", "B");
        var second = original.GetNode(new NodePath(1));
        var transaction = new Transaction(original);

        var removed = transaction.RemoveChildren(NodePath.Root, 1, 1);

        Assert.Single(removed);
        Assert.Same(second, removed[0]);
        Assert.Single(transaction.Document.Root.Children);
        Assert.Equal("A", transaction.Document.GetNode(new NodePath(0)).Delta!.PlainText);
        Assert.Equal(2, original.Root.Children.Count);

        Assert.Single(transaction.Operations);
        var operation = Assert.IsType<RemoveChildrenOperation>(transaction.Operations[0]);
        Assert.Equal(NodePath.Root, operation.ParentPath);
        Assert.Equal(1, operation.Index);
        Assert.Single(operation.Nodes);
        Assert.Same(second, operation.Nodes[0]);
    }

    [Fact]
    public void RemovingZeroChildrenValidatesButRecordsNoOperation()
    {
        var document = EditingTestHelpers.TwoParagraphDocument();
        var transaction = new Transaction(document);

        var removed = transaction.RemoveChildren(NodePath.Root, 2, 0);

        Assert.Empty(removed);
        Assert.Same(document, transaction.Document);
        Assert.Empty(transaction.Operations);
        Assert.Throws<ArgumentOutOfRangeException>(
            () => transaction.RemoveChildren(NodePath.Root, 3, 0));
        Assert.Same(document, transaction.Document);
    }

    [Fact]
    public void ReplaceChildrenRecordsRemovalThenInsertion()
    {
        var document = EditingTestHelpers.ParagraphDocument("A", "B", "C");
        var oldSecond = document.GetNode(new NodePath(1));
        var replacement = EditingTestHelpers.Paragraph("X");
        var transaction = new Transaction(document);

        transaction.ReplaceChildren(NodePath.Root, 1, 1, [replacement]);

        Assert.Equal(3, transaction.Document.Root.Children.Count);
        Assert.Equal("A", transaction.Document.GetNode(new NodePath(0)).Delta!.PlainText);
        Assert.Same(replacement, transaction.Document.GetNode(new NodePath(1)));
        Assert.Equal("C", transaction.Document.GetNode(new NodePath(2)).Delta!.PlainText);
        Assert.Equal(3, document.Root.Children.Count);

        Assert.Equal(2, transaction.Operations.Count);
        var remove = Assert.IsType<RemoveChildrenOperation>(transaction.Operations[0]);
        Assert.Equal(1, remove.Index);
        Assert.Same(oldSecond, remove.Nodes[0]);
        var insert = Assert.IsType<InsertChildrenOperation>(transaction.Operations[1]);
        Assert.Equal(1, insert.Index);
        Assert.Same(replacement, insert.Nodes[0]);
    }

    [Fact]
    public void ReplaceChildrenHandlesInsertOnlyAndRemoveOnlyShapes()
    {
        var document = EditingTestHelpers.ParagraphDocument("A", "B");
        var insertOnly = new Transaction(document);
        var inserted = EditingTestHelpers.Paragraph("X");

        insertOnly.ReplaceChildren(NodePath.Root, 1, 0, [inserted]);

        Assert.Equal(3, insertOnly.Document.Root.Children.Count);
        Assert.Same(inserted, insertOnly.Document.GetNode(new NodePath(1)));
        var insertOperation = Assert.IsType<InsertChildrenOperation>(Assert.Single(insertOnly.Operations));
        Assert.Equal(1, insertOperation.Index);

        var removeOnly = new Transaction(document);
        removeOnly.ReplaceChildren(NodePath.Root, 0, 1, []);

        Assert.Single(removeOnly.Document.Root.Children);
        Assert.Equal("B", removeOnly.Document.GetNode(new NodePath(0)).Delta!.PlainText);
        var removeOperation = Assert.IsType<RemoveChildrenOperation>(Assert.Single(removeOnly.Operations));
        Assert.Equal(0, removeOperation.Index);
        Assert.Equal("A", removeOperation.Nodes[0].Delta!.PlainText);
    }

    [Fact]
    public void SetNodeRecordsUpdateWithOldAndNewInstances()
    {
        var document = EditingTestHelpers.TwoParagraphDocument("A", "B");
        var oldFirst = document.GetNode(new NodePath(0));
        var replacement = EditingTestHelpers.Paragraph("Z");
        var transaction = new Transaction(document);

        transaction.SetNode(new NodePath(0), replacement);

        Assert.Same(replacement, transaction.Document.GetNode(new NodePath(0)));
        Assert.Same(oldFirst, document.GetNode(new NodePath(0)));
        var operation = Assert.IsType<UpdateNodeOperation>(Assert.Single(transaction.Operations));
        Assert.Equal(new NodePath(0), operation.Path);
        Assert.Same(oldFirst, operation.OldNode);
        Assert.Same(replacement, operation.NewNode);
    }

    [Fact]
    public void UpdateNodeRecordsDerivedNodeAndPreservesIdentity()
    {
        var document = EditingTestHelpers.TwoParagraphDocument("A", "B");
        var oldSecond = document.GetNode(new NodePath(1));
        var transaction = new Transaction(document);

        transaction.UpdateNode(
            new NodePath(1),
            node => node.WithAttributes(node.Attributes.Set("custom", true)));

        var updated = transaction.Document.GetNode(new NodePath(1));
        Assert.Equal(oldSecond.Id, updated.Id);
        Assert.True(updated.Attributes.GetBool("custom"));
        Assert.Same(oldSecond, document.GetNode(new NodePath(1)));

        var operation = Assert.IsType<UpdateNodeOperation>(Assert.Single(transaction.Operations));
        Assert.Equal(new NodePath(1), operation.Path);
        Assert.Same(oldSecond, operation.OldNode);
        Assert.Same(updated, operation.NewNode);
    }

    [Fact]
    public void UpdateNodeFailureOrIdentityLeavesStateUntouched()
    {
        var document = EditingTestHelpers.TwoParagraphDocument("A", "B");
        var transaction = new Transaction(document);
        var working = transaction.Document;

        Assert.Throws<InvalidOperationException>(
            () => transaction.UpdateNode(new NodePath(0), _ => null!));
        Assert.Same(working, transaction.Document);
        Assert.Empty(transaction.Operations);

        transaction.UpdateNode(new NodePath(0), node => node);
        Assert.Same(working, transaction.Document);
        Assert.Empty(transaction.Operations);

        Assert.Throws<KeyNotFoundException>(() => transaction.SetNode(new NodePath(5), EditingTestHelpers.Paragraph("X")));
        Assert.Same(working, transaction.Document);
        Assert.Empty(transaction.Operations);
    }

    [Fact]
    public void SetDeltaUpdatesNodeDeltaAndSkipsEqualDelta()
    {
        var document = EditingTestHelpers.SingleParagraphDocument("Hello");
        var originalNode = document.GetNode(new NodePath(0));
        var transaction = new Transaction(document);

        transaction.SetDelta(new NodePath(0), TextDelta.FromPlainText("Bye"));

        var updated = transaction.Document.GetNode(new NodePath(0));
        Assert.Equal("Bye", updated.Delta!.PlainText);
        Assert.Equal(originalNode.Id, updated.Id);
        Assert.Equal("Hello", originalNode.Delta!.PlainText);
        var operation = Assert.IsType<UpdateNodeOperation>(Assert.Single(transaction.Operations));
        Assert.Same(originalNode, operation.OldNode);
        Assert.Same(updated, operation.NewNode);

        transaction.SetDelta(new NodePath(0), TextDelta.FromPlainText("Bye"));
        Assert.Single(transaction.Operations);
        Assert.Throws<ArgumentNullException>(() => transaction.SetDelta(new NodePath(0), null!));
        Assert.Throws<KeyNotFoundException>(() => transaction.SetDelta(new NodePath(3), TextDelta.Empty));
    }

    [Fact]
    public void FailedMutationsLeaveWorkingDocumentAndOperationsUnchanged()
    {
        var document = EditingTestHelpers.TwoParagraphDocument();
        var transaction = new Transaction(document);
        var working = transaction.Document;

        Assert.Throws<ArgumentOutOfRangeException>(
            () => transaction.InsertChildren(NodePath.Root, 5, [EditingTestHelpers.Divider()]));
        Assert.Same(working, transaction.Document);
        Assert.Empty(transaction.Operations);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => transaction.ReplaceChildren(NodePath.Root, 0, 5, []));
        Assert.Same(working, transaction.Document);
        Assert.Empty(transaction.Operations);

        Assert.Throws<KeyNotFoundException>(
            () => transaction.InsertChildren(new NodePath(9), 0, [EditingTestHelpers.Divider()]));
        Assert.Same(working, transaction.Document);
        Assert.Empty(transaction.Operations);
    }

    [Fact]
    public void OperationsExposesReadOnlyView()
    {
        var transaction = new Transaction(EditingTestHelpers.SingleParagraphDocument());
        transaction.InsertChildren(NodePath.Root, 1, EditingTestHelpers.Paragraph("B"));

        var operations = transaction.Operations;
        var list = Assert.IsAssignableFrom<IList<DocumentOperation>>(operations);
        Assert.Throws<NotSupportedException>(
            () => list.Add(new UpdateNodeOperation(
                new NodePath(0),
                EditingTestHelpers.Paragraph("A"),
                EditingTestHelpers.Paragraph("B"))));
        Assert.Single(operations);
    }

    [Fact]
    public void OperationRecordsCopyNodesAndRejectNulls()
    {
        var paragraph = EditingTestHelpers.Paragraph("A");
        var source = new List<Node> { paragraph };
        var insert = new InsertChildrenOperation(NodePath.Root, 0, source);
        source.Clear();

        Assert.Single(insert.Nodes);
        Assert.Same(paragraph, insert.Nodes[0]);
        Assert.Throws<ArgumentNullException>(
            () => new InsertChildrenOperation(NodePath.Root, 0, null!));
        Assert.Throws<ArgumentException>(
            () => new RemoveChildrenOperation(NodePath.Root, 0, new Node[] { null! }));
        Assert.Throws<ArgumentNullException>(
            () => new UpdateNodeOperation(NodePath.Root, null!, paragraph));
        Assert.Throws<ArgumentNullException>(
            () => new UpdateNodeOperation(NodePath.Root, paragraph, null!));
    }
}

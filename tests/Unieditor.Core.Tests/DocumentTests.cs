using Unieditor.Core.Documents;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class DocumentTests
{
    [Fact]
    public void BlankCreatesPageWithOptionalEmptyParagraph()
    {
        var withText = Document.Blank();
        Assert.Equal(BlockTypes.Page, withText.Root.Type);
        Assert.False(withText.Root.IsTextBlock);
        Assert.Single(withText.Root.Children);
        var paragraph = withText.Root.Children[0];
        Assert.Equal(BlockTypes.Paragraph, paragraph.Type);
        Assert.True(paragraph.IsTextBlock);
        Assert.Equal(TextDelta.Empty, paragraph.Delta);
        Assert.Empty(paragraph.Children);

        var withoutText = Document.Blank(withInitialText: false);
        Assert.Equal(BlockTypes.Page, withoutText.Root.Type);
        Assert.Empty(withoutText.Root.Children);
    }

    [Fact]
    public void LookupTraversalAndParentsUsePaths()
    {
        var document = CreateNestedDocument();
        var left = document.Root.Children[0];
        var leafA = left.Children[0];
        var right = document.Root.Children[1];
        var leafB = right.Children[0];

        Assert.Same(document.Root, document.GetNode(NodePath.Root));
        Assert.Same(left, document.GetNode(new NodePath(0)));
        Assert.Same(leafA, document.GetNode(new NodePath(0, 0)));
        Assert.Same(right, document.GetNode(new NodePath(1)));
        Assert.Same(leafB, document.GetNode(new NodePath(1, 0)));

        Assert.Null(document.GetParent(NodePath.Root));
        Assert.Same(document.Root, document.GetParent(new NodePath(0)));
        Assert.Same(left, document.GetParent(new NodePath(0, 0)));
        Assert.Same(document.Root, document.GetParent(new NodePath(1)));
        Assert.Same(right, document.GetParent(new NodePath(1, 0)));

        Assert.Equal(2, document.GetChildCount(NodePath.Root));
        Assert.Equal(1, document.GetChildCount(new NodePath(0)));
        Assert.Equal(0, document.GetChildCount(new NodePath(0, 0)));

        Assert.False(document.TryGetNode(new NodePath(2), out var missing));
        Assert.Null(missing);
        Assert.False(document.TryGetNode(new NodePath(0, 5), out _));
        Assert.Throws<KeyNotFoundException>(() => document.GetNode(new NodePath(2)));
        Assert.Throws<KeyNotFoundException>(() => document.GetNode(new NodePath(0, 1)));
        Assert.Throws<KeyNotFoundException>(() => document.GetParent(new NodePath(3)));
    }

    [Fact]
    public void EnumerateIsPreOrderWithRootAtMinusOneDepth()
    {
        var document = CreateNestedDocument();
        var entries = document.Enumerate().ToArray();

        Assert.Equal(5, entries.Length);

        Assert.Same(document.Root, entries[0].Node);
        Assert.Equal(NodePath.Root, entries[0].Path);
        Assert.Equal(-1, entries[0].Depth);

        Assert.Equal(BlockTypes.BulletedList, entries[1].Node.Type);
        Assert.Equal(new NodePath(0), entries[1].Path);
        Assert.Equal(0, entries[1].Depth);

        Assert.Equal("A", entries[2].Node.Delta!.PlainText);
        Assert.Equal(new NodePath(0, 0), entries[2].Path);
        Assert.Equal(1, entries[2].Depth);

        Assert.Equal(BlockTypes.Quote, entries[3].Node.Type);
        Assert.Equal(new NodePath(1), entries[3].Path);
        Assert.Equal(0, entries[3].Depth);

        Assert.Equal("B", entries[4].Node.Delta!.PlainText);
        Assert.Equal(new NodePath(1, 0), entries[4].Path);
        Assert.Equal(1, entries[4].Depth);
    }

    [Fact]
    public void FindByIdReturnsMatchingNode()
    {
        var document = CreateNestedDocument();
        var target = document.GetNode(new NodePath(1, 0));

        Assert.Same(target, document.FindById(target.Id));
        Assert.Null(document.FindById("does-not-exist"));
        Assert.Throws<ArgumentNullException>(() => document.FindById(null!));
    }

    [Fact]
    public void SetAndUpdateNodeCopyOnlyAncestorsAndPreserveIds()
    {
        var document = CreateNestedDocument();
        var originalRoot = document.Root;
        var originalLeft = document.GetNode(new NodePath(0));
        var originalRight = document.GetNode(new NodePath(1));
        var originalLeafA = document.GetNode(new NodePath(0, 0));
        var originalLeafB = document.GetNode(new NodePath(1, 0));

        var replacement = new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("new A"));
        var updated = document.SetNode(new NodePath(0, 0), replacement);

        Assert.NotSame(originalRoot, updated.Root);
        Assert.Equal(originalRoot.Id, updated.Root.Id);
        Assert.Same(replacement, updated.GetNode(new NodePath(0, 0)));
        Assert.NotSame(originalLeft, updated.GetNode(new NodePath(0)));
        Assert.Equal(originalLeft.Id, updated.GetNode(new NodePath(0)).Id);
        Assert.Same(originalRight, updated.GetNode(new NodePath(1)));
        Assert.Same(originalLeafB, updated.GetNode(new NodePath(1, 0)));

        Assert.Same(originalRoot, document.Root);
        Assert.Same(originalLeafA, document.GetNode(new NodePath(0, 0)));
        Assert.Equal("A", document.GetNode(new NodePath(0, 0)).Delta!.PlainText);

        var modified = document.UpdateNode(
            new NodePath(1),
            node => node.WithAttributes(node.Attributes.Set("custom", true)));
        Assert.NotSame(originalRoot, modified.Root);
        Assert.Equal(originalRoot.Id, modified.Root.Id);
        Assert.Same(originalLeft, modified.GetNode(new NodePath(0)));
        Assert.Same(originalLeafB, modified.GetNode(new NodePath(1, 0)));
        Assert.Same(originalRight.Id, modified.GetNode(new NodePath(1)).Id);
        Assert.True(modified.GetNode(new NodePath(1)).Attributes.GetBool("custom"));
        Assert.False(originalRight.Attributes.GetBool("custom"));

        Assert.Same(document, document.UpdateNode(new NodePath(0), node => node));
        Assert.Same(document, document.SetNode(new NodePath(0), originalLeft));
    }

    [Fact]
    public void ChildListOperationsPersistentlyEditOnlyTheParentPath()
    {
        var document = CreateNestedDocument();
        var originalRoot = document.Root;
        var originalLeft = document.GetNode(new NodePath(0));
        var originalRight = document.GetNode(new NodePath(1));
        var originalLeafB = document.GetNode(new NodePath(1, 0));

        var inserted = new Node(BlockTypes.Divider);
        var afterInsert = document.InsertChildren(NodePath.Root, 1, [inserted]);
        Assert.NotSame(originalRoot, afterInsert.Root);
        Assert.Equal(originalRoot.Id, afterInsert.Root.Id);
        Assert.Equal(3, afterInsert.GetChildCount(NodePath.Root));
        Assert.Same(originalLeft, afterInsert.GetNode(new NodePath(0)));
        Assert.Same(inserted, afterInsert.GetNode(new NodePath(1)));
        Assert.Same(originalRight, afterInsert.GetNode(new NodePath(2)));
        Assert.Equal(2, document.GetChildCount(NodePath.Root));

        var replacement = new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("replaced"));
        var afterReplace = document.ReplaceChildren(new NodePath(0), 0, 1, [replacement]);
        Assert.NotSame(originalLeft, afterReplace.GetNode(new NodePath(0)));
        Assert.Equal(originalLeft.Id, afterReplace.GetNode(new NodePath(0)).Id);
        Assert.Same(replacement, afterReplace.GetNode(new NodePath(0, 0)));
        Assert.Same(originalRight, afterReplace.GetNode(new NodePath(1)));
        Assert.Same(originalLeft, document.GetNode(new NodePath(0)));

        var afterRemove = document.RemoveChildren(NodePath.Root, 0, 1, out var removed);
        Assert.Single(removed);
        Assert.Same(originalLeft, removed[0]);
        Assert.Single(afterRemove.Root.Children);
        Assert.Same(originalRight, afterRemove.GetNode(new NodePath(0)));
        Assert.Same(originalLeafB, afterRemove.GetNode(new NodePath(0, 0)));
        Assert.Equal(2, document.Root.Children.Count);

        var afterRemoveWithoutResult = document.RemoveChildren(new NodePath(1), 0, 1);
        Assert.Empty(afterRemoveWithoutResult.GetNode(new NodePath(1)).Children);
        Assert.Same(originalLeafB, document.GetNode(new NodePath(1, 0)));
    }

    [Fact]
    public void EmptyEditsReturnSameDocumentAfterValidating()
    {
        var document = CreateNestedDocument();

        Assert.Same(document, document.InsertChildren(NodePath.Root, 0, []));
        Assert.Same(
            document,
            document.ReplaceChildren(new NodePath(0), 1, 0, []));
        Assert.Same(document, document.RemoveChildren(NodePath.Root, 0, 0));
        var unchanged = document.RemoveChildren(NodePath.Root, 0, 0, out var removed);
        Assert.Same(document, unchanged);
        Assert.Empty(removed);
        Assert.Throws<ArgumentOutOfRangeException>(
            () => document.InsertChildren(NodePath.Root, 3, []));
    }

    [Fact]
    public void SetRootReplacesRootWithoutMutatingOldDocument()
    {
        var document = CreateNestedDocument();
        var newRoot = new Node(BlockTypes.Page, children: [new Node(BlockTypes.Paragraph)]);
        var updated = document.SetRoot(newRoot);

        Assert.Same(newRoot, updated.Root);
        Assert.Same(document.Root, DocumentRoot(document));
        Assert.Same(updated, updated.SetRoot(newRoot));
        Assert.Throws<ArgumentNullException>(() => document.SetRoot(null!));
        Assert.Throws<ArgumentNullException>(() => document.UpdateNode(NodePath.Root, null!));
        Assert.Throws<InvalidOperationException>(
            () => document.UpdateNode(NodePath.Root, _ => null!));
    }

    [Fact]
    public void InvalidChildOperationsThrowClearExceptions()
    {
        var document = CreateNestedDocument();
        var node = new Node(BlockTypes.Paragraph);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => document.InsertChildren(NodePath.Root, -1, [node]));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => document.InsertChildren(NodePath.Root, 3, [node]));
        Assert.Throws<ArgumentNullException>(
            () => document.InsertChildren(NodePath.Root, 0, null!));
        Assert.Throws<ArgumentException>(
            () => document.InsertChildren(NodePath.Root, 0, new Node[] { null! }));
        Assert.Throws<KeyNotFoundException>(
            () => document.InsertChildren(new NodePath(5), 0, [node]));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => document.ReplaceChildren(NodePath.Root, -1, 0, [node]));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => document.ReplaceChildren(NodePath.Root, 3, 0, [node]));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => document.ReplaceChildren(NodePath.Root, 0, -1, [node]));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => document.ReplaceChildren(NodePath.Root, 1, 2, [node]));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => document.ReplaceChildren(NodePath.Root, 2, 1, [node]));
        Assert.Throws<ArgumentNullException>(
            () => document.ReplaceChildren(NodePath.Root, 0, 0, null!));
        Assert.Throws<ArgumentException>(
            () => document.ReplaceChildren(NodePath.Root, 0, 0, new Node[] { null! }));
        Assert.Throws<KeyNotFoundException>(
            () => document.ReplaceChildren(new NodePath(5), 0, 0, [node]));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => document.RemoveChildren(NodePath.Root, -1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => document.RemoveChildren(NodePath.Root, 0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => document.RemoveChildren(NodePath.Root, 1, 2));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => document.RemoveChildren(NodePath.Root, 2, 1));
        Assert.Throws<KeyNotFoundException>(
            () => document.RemoveChildren(new NodePath(5), 0, 0));
    }

    [Fact]
    public void ReplaceChildrenCanAppendWhenRemoveCountIsZero()
    {
        var document = CreateNestedDocument();
        var appended = new Node(BlockTypes.Divider);
        var updated = document.ReplaceChildren(NodePath.Root, 2, 0, [appended]);
        Assert.Equal(3, updated.Root.Children.Count);
        Assert.Same(appended, updated.Root.Children[2]);
    }

    private static Document CreateNestedDocument()
    {
        var leafA = new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("A"));
        var leafB = new Node(BlockTypes.Paragraph, delta: TextDelta.FromPlainText("B"));
        var left = new Node(
            BlockTypes.BulletedList,
            delta: TextDelta.FromPlainText("left"),
            children: [leafA]);
        var right = new Node(
            BlockTypes.Quote,
            delta: TextDelta.FromPlainText("right"),
            children: [leafB]);
        return new Document(new Node(BlockTypes.Page, children: [left, right]));
    }

    private static Node DocumentRoot(Document document) => document.Root;
}

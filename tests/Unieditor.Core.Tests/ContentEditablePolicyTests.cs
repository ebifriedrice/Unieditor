using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class ContentEditablePolicyTests
{
    private static Node Paragraph(string text, bool? contentEditable = null, string? id = null)
    {
        var attributes = contentEditable.HasValue
            ? Attributes.Empty.Set(AttributeKeys.ContentEditable, contentEditable.Value)
            : Attributes.Empty;
        return new Node(BlockTypes.Paragraph, attributes, TextDelta.FromPlainText(text), id: id);
    }

    [Fact]
    public void AbsentAttributeDefaultsToEditable()
    {
        var document = new Document(new Node(BlockTypes.Page, children: [Paragraph("text")]));

        Assert.True(ContentEditablePolicy.IsContentEditable(document.Root));
        Assert.True(ContentEditablePolicy.IsPageContentEditable(document));
        Assert.True(ContentEditablePolicy.IsContentEditable(document, NodePath.Root));
        Assert.True(ContentEditablePolicy.IsContentEditable(document, new NodePath(0)));
        Assert.Null(ContentEditablePolicy.GetExplicitContentEditable(document.Root.Children[0]));
        Assert.False(ContentEditablePolicy.IsExplicitlyNonEditable(document.Root.Children[0]));
    }

    [Fact]
    public void ExplicitFalseIsInheritedAndExplicitTrueReenablesSubtree()
    {
        var leaf = Paragraph("leaf");
        var grandchild = Paragraph("grandchild");
        var enabledChild = new Node(
            BlockTypes.Column,
            Attributes.Empty.Set(AttributeKeys.ContentEditable, true),
            children: [leaf, new Node(BlockTypes.Column, children: [grandchild])]);
        var disabledChild = new Node(
            BlockTypes.Column,
            children: [Paragraph("disabled")]);
        var list = new Node(
            BlockTypes.ColumnList,
            Attributes.Empty.Set(AttributeKeys.ContentEditable, false),
            children: [enabledChild, disabledChild]);
        var document = new Document(new Node(BlockTypes.Page, children: [list, Paragraph("sibling")]));

        Assert.True(ContentEditablePolicy.IsContentEditable(document, NodePath.Root));
        Assert.False(ContentEditablePolicy.IsContentEditable(document, new NodePath(0)));
        Assert.True(ContentEditablePolicy.IsContentEditable(document, new NodePath(0, 0)));
        Assert.True(ContentEditablePolicy.IsContentEditable(document, new NodePath(0, 0, 0)));
        Assert.True(ContentEditablePolicy.IsContentEditable(document, new NodePath(0, 0, 1, 0)));
        Assert.False(ContentEditablePolicy.IsContentEditable(document, new NodePath(0, 1)));
        Assert.False(ContentEditablePolicy.IsContentEditable(document, new NodePath(0, 1, 0)));
        Assert.True(ContentEditablePolicy.IsContentEditable(document, new NodePath(1)));
    }

    [Fact]
    public void NearestExplicitAttributeWinsInBothDirections()
    {
        var reDisabled = new Node(
            BlockTypes.Column,
            Attributes.Empty.Set(AttributeKeys.ContentEditable, false),
            children: [Paragraph("off")]);
        var reEnabled = new Node(
            BlockTypes.Column,
            Attributes.Empty.Set(AttributeKeys.ContentEditable, true),
            children: [reDisabled]);
        var editableParent = new Node(BlockTypes.Page, children: [reEnabled]);
        var document = new Document(editableParent);

        Assert.True(ContentEditablePolicy.IsContentEditable(document, new NodePath(0)));
        Assert.False(ContentEditablePolicy.IsContentEditable(document, new NodePath(0, 0)));
        Assert.False(ContentEditablePolicy.IsContentEditable(document, new NodePath(0, 0, 0)));
    }

    [Fact]
    public void PageRootFalseDisablesPageButExplicitTrueChildCanOptIn()
    {
        var enabled = Paragraph("enabled", contentEditable: true);
        var normal = Paragraph("normal");
        var document = new Document(new Node(
            BlockTypes.Page,
            Attributes.Empty.Set(AttributeKeys.ContentEditable, false),
            children: [normal, enabled]));

        Assert.False(ContentEditablePolicy.IsPageContentEditable(document));
        Assert.False(ContentEditablePolicy.IsContentEditable(document, new NodePath(0)));
        Assert.True(ContentEditablePolicy.IsContentEditable(document, new NodePath(1)));
        Assert.False(ContentEditablePolicy.IsSubtreeContentEditable(document, NodePath.Root));
    }

    [Fact]
    public void HostEditableFlagIsMasterSwitchOverExplicitTrue()
    {
        var document = new Document(new Node(BlockTypes.Page, children: [Paragraph("text")]));

        Assert.True(ContentEditablePolicy.IsContentEditable(document, new NodePath(0)));
        Assert.False(ContentEditablePolicy.IsContentEditable(document, new NodePath(0), editorEditable: false));
        Assert.True(ContentEditablePolicy.IsSelectionContentEditable(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            editorEditable: true));
        Assert.False(ContentEditablePolicy.IsSelectionContentEditable(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(0), 0)),
            editorEditable: false));
    }

    [Fact]
    public void SelectionIsEditableOnlyWhenInteriorNodesAreEditable()
    {
        var document = new Document(new Node(BlockTypes.Page, children:
        [
            Paragraph("one"),
            Paragraph("two", contentEditable: false),
            Paragraph("three"),
            Paragraph("four", contentEditable: true),
        ]));

        Assert.True(ContentEditablePolicy.IsSelectionContentEditable(
            document,
            new DocumentSelection(new DocumentPosition(new NodePath(0), 0), new DocumentPosition(new NodePath(0), 3))));
        Assert.False(ContentEditablePolicy.IsSelectionContentEditable(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(1), 1))));
        Assert.False(ContentEditablePolicy.IsSelectionContentEditable(
            document,
            new DocumentSelection(new DocumentPosition(new NodePath(0), 1), new DocumentPosition(new NodePath(1), 2))));
        Assert.False(ContentEditablePolicy.IsSelectionContentEditable(
            document,
            new DocumentSelection(new DocumentPosition(new NodePath(0), 1), new DocumentPosition(new NodePath(2), 1))));
        Assert.True(ContentEditablePolicy.IsSelectionContentEditable(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(new NodePath(3), 1))));
    }

    [Fact]
    public void SelectionCoveringNonEditableNonTextBlockIsRejected()
    {
        var document = new Document(new Node(BlockTypes.Page, children:
        [
            Paragraph("before"),
            new Node(BlockTypes.Divider, Attributes.Empty.Set(AttributeKeys.ContentEditable, false)),
            Paragraph("after"),
        ]));

        var selection = new DocumentSelection(
            new DocumentPosition(new NodePath(0), 2),
            new DocumentPosition(new NodePath(2), 1));
        Assert.False(ContentEditablePolicy.IsSelectionContentEditable(document, selection));
        Assert.False(ContentEditablePolicy.IsSelectionStructureContentEditable(document, selection));
    }

    [Fact]
    public void NullSelectionFollowsPageRootEditability()
    {
        var editable = EditingTestHelpers.SingleParagraphDocument();
        Assert.True(ContentEditablePolicy.IsSelectionContentEditable(editable, null));

        var disabled = new Document(new Node(
            BlockTypes.Page,
            Attributes.Empty.Set(AttributeKeys.ContentEditable, false),
            children: [Paragraph("a")]));
        Assert.False(ContentEditablePolicy.IsSelectionContentEditable(disabled, null));
        Assert.False(ContentEditablePolicy.IsSelectionStructureContentEditable(disabled, null));
    }

    [Fact]
    public void SubtreeAndParentEditabilityRequireEveryNodeToBeEditable()
    {
        var document = new Document(new Node(BlockTypes.Page, children:
        [
            new Node(BlockTypes.ColumnList, children:
            [
                new Node(BlockTypes.Column, children: [Paragraph("editable")]),
                new Node(BlockTypes.Column, children: [Paragraph("off", contentEditable: false)]),
            ]),
            new Node(BlockTypes.ColumnList, Attributes.Empty.Set(AttributeKeys.ContentEditable, false), children:
            [
                new Node(BlockTypes.Column, Attributes.Empty.Set(AttributeKeys.ContentEditable, true), children:
                [
                    Paragraph("island"),
                ]),
            ]),
        ]));

        Assert.False(ContentEditablePolicy.IsSubtreeContentEditable(document, new NodePath(0)));
        Assert.False(ContentEditablePolicy.IsSubtreeContentEditable(document, new NodePath(0, 1)));
        Assert.True(ContentEditablePolicy.IsSubtreeContentEditable(document, new NodePath(0, 0)));
        Assert.False(ContentEditablePolicy.IsSubtreeContentEditable(document, new NodePath(1)));
        Assert.True(ContentEditablePolicy.IsParentContentEditable(document, new NodePath(0, 0, 0)));
        Assert.True(ContentEditablePolicy.IsParentContentEditable(document, new NodePath(0, 1, 0)));
        Assert.True(ContentEditablePolicy.IsParentContentEditable(document, new NodePath(1, 0, 0)));
        Assert.False(ContentEditablePolicy.IsParentContentEditable(document, new NodePath(1, 0)));
        Assert.True(ContentEditablePolicy.IsContentEditable(document, new NodePath(1, 0, 0)));
    }

    [Fact]
    public void SelectionStructureEditabilityRequiresEditableParentsAcrossBlocks()
    {
        var island = Paragraph("island", contentEditable: true);
        var container = new Node(
            BlockTypes.Column,
            Attributes.Empty.Set(AttributeKeys.ContentEditable, false),
            children: [island]);
        var document = new Document(new Node(BlockTypes.Page, children: [container, Paragraph("root")]));

        var singleBlock = new DocumentSelection(new DocumentPosition(new NodePath(0, 0), 0), new DocumentPosition(new NodePath(0, 0), 3));
        Assert.True(ContentEditablePolicy.IsSelectionStructureContentEditable(document, singleBlock));
        Assert.False(ContentEditablePolicy.IsParentContentEditable(document, new NodePath(0, 0)));

        var crossBlock = new DocumentSelection(new DocumentPosition(new NodePath(0, 0), 1), new DocumentPosition(new NodePath(1), 1));
        Assert.True(ContentEditablePolicy.IsSelectionContentEditable(document, crossBlock));
        Assert.False(ContentEditablePolicy.IsSelectionStructureContentEditable(document, crossBlock));

        var editableDoc = EditingTestHelpers.TwoParagraphDocument();
        var editableRange = new DocumentSelection(new DocumentPosition(new NodePath(0), 1), new DocumentPosition(new NodePath(1), 1));
        Assert.True(ContentEditablePolicy.IsSelectionStructureContentEditable(editableDoc, editableRange));
    }

    [Fact]
    public void UndoRedoPolicyAllowsContentEditableOnlyDifferenceAndEditsInExplicitTrueIsland()
    {
        var unlocked = new Document(new Node(BlockTypes.Page, children: [Paragraph("ab", id: "block")]));
        var disabled = new Document(new Node(BlockTypes.Page, children:
        [
            Paragraph("ab", contentEditable: false, id: "block"),
        ]));
        var editedLocked = new Document(new Node(BlockTypes.Page, children:
        [
            Paragraph("changed", contentEditable: false, id: "block"),
        ]));

        Assert.True(ContentEditablePolicy.IsUndoRedoAllowed(disabled, unlocked));
        Assert.False(ContentEditablePolicy.IsUndoRedoAllowed(disabled, editedLocked));
        Assert.True(ContentEditablePolicy.IsUndoRedoAllowed(unlocked, disabled));

        var islandBefore = new Document(new Node(BlockTypes.Page, children:
        [
            new Node(BlockTypes.Column, Attributes.Empty.Set(AttributeKeys.ContentEditable, false), children:
            [
                Paragraph("before", contentEditable: true, id: "island"),
            ], id: "island-column"),
        ]));
        var islandAfter = new Document(new Node(BlockTypes.Page, children:
        [
            new Node(BlockTypes.Column, Attributes.Empty.Set(AttributeKeys.ContentEditable, false), children:
            [
                Paragraph("after", contentEditable: true, id: "island"),
            ], id: "island-column"),
        ]));
        Assert.True(ContentEditablePolicy.IsUndoRedoAllowed(islandBefore, islandAfter));
    }

    [Fact]
    public void UndoRedoPolicyRejectsContentChangesInsideNonEditableContainer()
    {
        Node Container(string text, bool? contentEditable)
        {
            var attributes = contentEditable.HasValue
                ? Attributes.Empty.Set(AttributeKeys.ContentEditable, contentEditable.Value)
                : Attributes.Empty;
            return new Node(
                BlockTypes.ColumnList,
                attributes,
                children:
                [
                    new Node(
                        BlockTypes.Column,
                        children: [Paragraph(text, id: "leaf")],
                        id: "column"),
                ],
                id: "container");
        }

        var current = new Document(new Node(BlockTypes.Page, children: [Container("same", false)]));
        var same = new Document(new Node(BlockTypes.Page, children: [Container("same", null)]));
        var changed = new Document(new Node(BlockTypes.Page, children: [Container("different", null)]));

        Assert.True(ContentEditablePolicy.IsUndoRedoAllowed(current, same));
        Assert.False(ContentEditablePolicy.IsUndoRedoAllowed(current, changed));
    }
}

using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Text;
using Unieditor.ViewModels.Toolbar;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class SelectionToolbarColorTests
{
    private static SelectionToolbarViewModel CreateToolbar(EditorState state, out EditorViewModel editor)
    {
        editor = new EditorViewModel(state);
        return new SelectionToolbarViewModel(editor);
    }

    private static EditorState RangedParagraph(string text)
    {
        return TestHelpers.Ranged(
            TestHelpers.Page(TestHelpers.Paragraph(text)),
            new NodePath(0),
            0,
            new NodePath(0),
            text.Length);
    }

    private static Node ColoredParagraph()
    {
        return new Node(
            BlockTypes.Paragraph,
            delta: TextDelta.FromOperations(
            [
                new TextInsert("ab", TestHelpers.Attrs((InlineKeys.FontColor, "#D44C47"), (InlineKeys.BgColor, "#4DD44C47"))),
                new TextInsert("cd"),
                new TextInsert("ef", TestHelpers.Attrs((InlineKeys.FontColor, "#337EA9"), (InlineKeys.BgColor, "#4D337EA9"))),
            ]));
    }

    [Fact]
    public void ColorSwatchesExposeEightNotionHuesAndStableCommands()
    {
        var state = RangedParagraph("hello");
        using var toolbar = CreateToolbar(state, out _);

        Assert.Equal(8, toolbar.ColorSwatches.Count);
        Assert.Equal(
            ["gray", "brown", "yellow", "green", "blue", "purple", "pink", "red"],
            toolbar.ColorSwatches.Select(item => item.Key));
        Assert.Equal(
            ["Gray", "Brown", "Yellow", "Green", "Blue", "Purple", "Pink", "Red"],
            toolbar.ColorSwatches.Select(item => item.Label));
        Assert.All(toolbar.ColorSwatches, swatch =>
        {
            Assert.NotNull(swatch.Command);
            Assert.True(swatch.Command.CanExecute(null));
            Assert.StartsWith("#", swatch.TextColor, StringComparison.Ordinal);
            Assert.StartsWith("#", swatch.BackgroundColor, StringComparison.Ordinal);
            Assert.NotEqual(swatch.TextColor, swatch.BackgroundColor);
            Assert.Equal(swatch.TextColor, swatch.SwatchColor);
            Assert.Equal($"{swatch.Label} text color", swatch.AccessibleName);
            Assert.False(swatch.IsActive);
        });

        var collection = toolbar.ColorSwatches;
        var snapshot = toolbar.ColorSwatches.ToArray();
        state.SetSelection(DocumentSelection.Create(new NodePath(0), 1, 4));
        toolbar.Refresh();

        Assert.Same(collection, toolbar.ColorSwatches);
        for (var i = 0; i < snapshot.Length; i++)
        {
            Assert.Same(snapshot[i], toolbar.ColorSwatches[i]);
        }
    }

    [Fact]
    public void OpenColorMenuSwitchesTargetsAndUpdatesSwatchMetadata()
    {
        var state = RangedParagraph("hello");
        using var toolbar = CreateToolbar(state, out _);

        Assert.False(toolbar.IsColorMenuOpen);
        Assert.True(toolbar.IsTextColorTarget);
        Assert.False(toolbar.IsBackgroundColorTarget);

        toolbar.OpenColorMenuCommand.Execute(null);

        Assert.True(toolbar.IsColorMenuOpen);
        Assert.True(toolbar.IsTextColorTarget);
        Assert.Equal(ColorMenuTarget.Text, toolbar.ColorTarget);
        Assert.True(toolbar.IsDefaultColorActive);
        Assert.All(toolbar.ColorSwatches, swatch => Assert.Equal(swatch.TextColor, swatch.SwatchColor));

        toolbar.SelectBackgroundColorCommand.Execute(null);

        Assert.False(toolbar.IsTextColorTarget);
        Assert.True(toolbar.IsBackgroundColorTarget);
        Assert.Equal(ColorMenuTarget.Background, toolbar.ColorTarget);
        Assert.All(toolbar.ColorSwatches, swatch =>
        {
            Assert.Equal(swatch.BackgroundColor, swatch.SwatchColor);
            Assert.Equal($"{swatch.Label} background color", swatch.AccessibleName);
        });
        Assert.True(toolbar.IsDefaultColorActive);

        toolbar.SelectTextColorCommand.Execute(null);

        Assert.True(toolbar.IsTextColorTarget);
        Assert.All(toolbar.ColorSwatches, swatch => Assert.Equal(swatch.TextColor, swatch.SwatchColor));

        toolbar.CloseColorMenuCommand.Execute(null);
        Assert.False(toolbar.IsColorMenuOpen);

        toolbar.ToggleColorMenuCommand.Execute(null);
        Assert.True(toolbar.IsColorMenuOpen);
        toolbar.ToggleColorMenuCommand.Execute(null);
        Assert.False(toolbar.IsColorMenuOpen);
    }

    [Fact]
    public void ApplyTextColorSetsSelectionColorClosesMenuAndSupportsUndo()
    {
        var state = RangedParagraph("hello");
        var selectionBefore = state.Selection;
        using var toolbar = CreateToolbar(state, out var editor);
        var blue = toolbar.ColorSwatches.Single(swatch => swatch.Key == "blue");
        toolbar.OpenColorMenuCommand.Execute(null);

        blue.Command.Execute(null);

        Assert.False(toolbar.IsColorMenuOpen);
        Assert.Equal(selectionBefore, state.Selection);
        Assert.Equal(blue.TextColor, editor.GetTextColorAtSelection());
        Assert.Equal(ColorSelectionState.Current, toolbar.TextColorState);
        Assert.Equal(ColorSelectionState.Current, toolbar.ActiveColorState);
        Assert.Equal(blue.TextColor, toolbar.CurrentColor);
        Assert.True(toolbar.IsColorActive);
        Assert.False(toolbar.IsDefaultColorActive);
        Assert.True(blue.IsActive);
        Assert.All(toolbar.ColorSwatches.Where(swatch => swatch != blue), swatch => Assert.False(swatch.IsActive));
        Assert.Equal(1, state.History.UndoCount);

        editor.UndoCommand.Execute(null);

        Assert.Null(editor.GetTextColorAtSelection());
        Assert.Equal(ColorSelectionState.None, toolbar.TextColorState);
        Assert.False(toolbar.IsColorActive);
        Assert.True(toolbar.IsDefaultColorActive);
        Assert.All(toolbar.ColorSwatches, swatch => Assert.False(swatch.IsActive));
    }

    [Fact]
    public void ApplyBackgroundColorUsesBackgroundVariantAndTracksState()
    {
        var state = RangedParagraph("hello");
        using var toolbar = CreateToolbar(state, out var editor);
        var purple = toolbar.ColorSwatches.Single(swatch => swatch.Key == "purple");
        toolbar.OpenColorMenuCommand.Execute(null);
        toolbar.SelectBackgroundColorCommand.Execute(null);

        purple.Command.Execute(null);

        Assert.False(toolbar.IsColorMenuOpen);
        Assert.Null(editor.GetTextColorAtSelection());
        Assert.Equal(purple.BackgroundColor, editor.GetBackgroundColorAtSelection());
        Assert.Equal(ColorSelectionState.None, toolbar.TextColorState);
        Assert.Equal(ColorSelectionState.Current, toolbar.BackgroundColorState);
        Assert.Equal(ColorSelectionState.Current, toolbar.ActiveColorState);
        Assert.True(toolbar.IsColorActive);
        Assert.True(purple.IsActive);
        Assert.Equal(purple.BackgroundColor, purple.SwatchColor);
        Assert.Equal(1, state.History.UndoCount);

        toolbar.OpenColorMenuCommand.Execute(null);

        Assert.True(toolbar.IsBackgroundColorTarget);
        Assert.True(purple.IsActive);
        Assert.Equal(purple.BackgroundColor, purple.SwatchColor);

        toolbar.SelectTextColorCommand.Execute(null);
        Assert.All(toolbar.ColorSwatches, swatch => Assert.False(swatch.IsActive));
    }

    [Fact]
    public void ResetColorRemovesActiveTargetColorClosesMenuAndRestoresDefault()
    {
        var state = RangedParagraph("hello");
        using var toolbar = CreateToolbar(state, out var editor);
        var blue = toolbar.ColorSwatches.Single(swatch => swatch.Key == "blue");
        toolbar.OpenColorMenuCommand.Execute(null);
        blue.Command.Execute(null);
        toolbar.OpenColorMenuCommand.Execute(null);
        Assert.True(blue.IsActive);

        toolbar.ResetColorCommand.Execute(null);

        Assert.False(toolbar.IsColorMenuOpen);
        Assert.Null(editor.GetTextColorAtSelection());
        Assert.Equal(ColorSelectionState.None, toolbar.TextColorState);
        Assert.True(toolbar.IsDefaultColorActive);
        Assert.All(toolbar.ColorSwatches, swatch => Assert.False(swatch.IsActive));
        Assert.Equal(2, state.History.UndoCount);

        editor.UndoCommand.Execute(null);

        Assert.Equal(blue.TextColor, editor.GetTextColorAtSelection());
        Assert.True(blue.IsActive);

        toolbar.OpenColorMenuCommand.Execute(null);
        toolbar.SelectBackgroundColorCommand.Execute(null);
        var red = toolbar.ColorSwatches.Single(swatch => swatch.Key == "red");
        red.Command.Execute(null);
        toolbar.OpenColorMenuCommand.Execute(null);
        Assert.True(toolbar.IsBackgroundColorTarget);
        Assert.True(red.IsActive);

        toolbar.ResetColorCommand.Execute(null);

        Assert.Null(editor.GetBackgroundColorAtSelection());
        Assert.Equal(blue.TextColor, editor.GetTextColorAtSelection());
        Assert.True(toolbar.IsDefaultColorActive);
        Assert.All(toolbar.ColorSwatches, swatch => Assert.False(swatch.IsActive));
    }

    [Fact]
    public void ColorSelectionStateReportsNoneMixedAndCurrentAcrossSelection()
    {
        var document = TestHelpers.Page(ColoredParagraph());
        var state = TestHelpers.Ranged(document, new NodePath(0), 0, new NodePath(0), 6);
        using var toolbar = CreateToolbar(state, out _);
        toolbar.OpenColorMenuCommand.Execute(null);

        Assert.Equal(ColorSelectionState.Mixed, toolbar.TextColorState);
        Assert.Equal(ColorSelectionState.Mixed, toolbar.BackgroundColorState);
        Assert.Equal(ColorSelectionState.Mixed, toolbar.ActiveColorState);
        Assert.True(toolbar.IsColorActive);
        Assert.False(toolbar.IsDefaultColorActive);
        Assert.Null(toolbar.CurrentColor);
        Assert.All(toolbar.ColorSwatches, swatch => Assert.False(swatch.IsActive));

        state.SetSelection(DocumentSelection.Create(new NodePath(0), 0, 2));

        Assert.Equal(ColorSelectionState.Current, toolbar.TextColorState);
        Assert.Equal(ColorSelectionState.Current, toolbar.BackgroundColorState);
        Assert.False(toolbar.IsDefaultColorActive);
        var red = toolbar.ColorSwatches.Single(swatch => swatch.Key == "red");
        Assert.Equal("#D44C47", red.TextColor);
        Assert.True(red.IsActive);
        Assert.All(toolbar.ColorSwatches.Where(swatch => swatch != red), swatch => Assert.False(swatch.IsActive));

        state.SetSelection(DocumentSelection.Create(new NodePath(0), 2, 4));

        Assert.Equal(ColorSelectionState.None, toolbar.TextColorState);
        Assert.Equal(ColorSelectionState.None, toolbar.BackgroundColorState);
        Assert.False(toolbar.IsColorActive);
        Assert.True(toolbar.IsDefaultColorActive);
        Assert.All(toolbar.ColorSwatches, swatch => Assert.False(swatch.IsActive));

        state.SetSelection(DocumentSelection.Create(new NodePath(0), 1, 3));

        Assert.Equal(ColorSelectionState.Mixed, toolbar.TextColorState);
        Assert.Equal(ColorSelectionState.Mixed, toolbar.BackgroundColorState);
        Assert.True(toolbar.IsColorActive);
        Assert.False(toolbar.IsDefaultColorActive);
        Assert.All(toolbar.ColorSwatches, swatch => Assert.False(swatch.IsActive));

        state.SetSelection(DocumentSelection.Create(new NodePath(0), 4, 6));

        Assert.Equal(ColorSelectionState.Current, toolbar.TextColorState);
        var blue = toolbar.ColorSwatches.Single(swatch => swatch.Key == "blue");
        Assert.Equal("#337EA9", blue.TextColor);
        Assert.True(blue.IsActive);

        toolbar.SelectBackgroundColorCommand.Execute(null);
        Assert.Equal(ColorSelectionState.Current, toolbar.BackgroundColorState);
        Assert.Equal(blue.BackgroundColor, blue.SwatchColor);
        Assert.True(blue.IsActive);

        state.SetSelection(DocumentSelection.Create(new NodePath(0), 0, 2));
        toolbar.OpenColorMenuCommand.Execute(null);
        Assert.True(toolbar.IsColorMenuOpen);
        state.SetSelection(DocumentSelection.Create(new NodePath(0), 1, 5));
        Assert.False(toolbar.IsColorMenuOpen);
    }

    [Fact]
    public void ColorMenuClosesAndCommandsDisableWhenEditorBecomesReadOnly()
    {
        var state = RangedParagraph("hello");
        using var toolbar = CreateToolbar(state, out var editor);
        toolbar.OpenColorMenuCommand.Execute(null);
        Assert.True(toolbar.IsColorMenuOpen);

        editor.IsEditable = false;

        Assert.False(toolbar.IsColorMenuOpen);
        Assert.False(toolbar.OpenColorMenuCommand.CanExecute(null));
        Assert.False(toolbar.ToggleColorMenuCommand.CanExecute(null));
        Assert.False(toolbar.ResetColorCommand.CanExecute(null));
        Assert.All(toolbar.ColorSwatches, swatch => Assert.False(swatch.Command.CanExecute(null)));

        editor.IsEditable = true;

        Assert.True(toolbar.OpenColorMenuCommand.CanExecute(null));
        Assert.True(toolbar.ResetColorCommand.CanExecute(null));
        Assert.All(toolbar.ColorSwatches, swatch => Assert.True(swatch.Command.CanExecute(null)));
    }
}

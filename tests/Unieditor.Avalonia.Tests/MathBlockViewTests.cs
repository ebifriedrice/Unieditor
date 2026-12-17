using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CSharpMath.Avalonia;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;
using MathLineStyle = CSharpMath.Atom.LineStyle;
using MathPaintStyle = CSharpMath.Rendering.FrontEnd.PaintStyle;
using MathTextAlignment = CSharpMath.Rendering.FrontEnd.TextAlignment;

namespace Unieditor.Avalonia.Tests;

public sealed class MathBlockViewTests
{
    private static (EditorViewModel Editor, MathBlockViewModel Block) CreateMathEditor(string? latex = "x^2")
    {
        var attributes = latex is null
            ? null
            : BlockTestSupport.Attrs((AttributeKeys.Latex, latex));
        var document = BlockTestSupport.Page(
            BlockTestSupport.NonTextBlock(BlockTypes.Math, attributes),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "after"));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(1), 0);
        return (editor, Assert.IsType<MathBlockViewModel>(editor.Blocks[0]));
    }

    private static (EditorViewModel Editor, MathBlockViewModel Block) CreateClickEditor()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "alpha"),
            BlockTestSupport.NonTextBlock(
                BlockTypes.Math,
                BlockTestSupport.Attrs((AttributeKeys.Latex, "x^2"))),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "tail"));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 2);
        return (editor, Assert.IsType<MathBlockViewModel>(editor.Blocks[1]));
    }

    private static Border FindCard(MathBlockView view)
    {
        return Assert.Single(
            view.GetVisualDescendants().OfType<Border>(),
            border => border.Classes.Contains("math-block"));
    }

    private static MathView FindMathView(MathBlockView view)
    {
        return Assert.Single(view.GetVisualDescendants().OfType<MathView>());
    }

    private static TextBox FindTextBox(MathBlockView view)
    {
        return Assert.Single(view.GetVisualDescendants().OfType<TextBox>());
    }

    private static Border FindFormulaHost(MathBlockView view)
    {
        return Assert.Single(
            view.GetVisualDescendants().OfType<Border>(),
            border => border.Classes.Contains("math-formula-host"));
    }

    private static Button FindButton(MathBlockView view, string className)
    {
        return Assert.Single(
            view.GetVisualDescendants().OfType<Button>(),
            button => button.Classes.Contains(className));
    }

    private static Point CenterInWindow(Control control, Window window)
    {
        window.UpdateLayout();
        Assert.True(control.Bounds.Width > 0d);
        Assert.True(control.Bounds.Height > 0d);
        var point = control.TranslatePoint(
            new Point(control.Bounds.Width / 2d, control.Bounds.Height / 2d),
            window);
        Assert.True(point.HasValue);
        return point!.Value;
    }

    private static Point OriginInWindow(Visual visual, Window window)
    {
        window.UpdateLayout();
        var point = visual.TranslatePoint(default, window);
        Assert.True(point.HasValue);
        return point!.Value;
    }

    private static Point OriginRelativeTo(Visual visual, Visual ancestor)
    {
        var point = visual.TranslatePoint(default, ancestor);
        Assert.True(point.HasValue);
        return point!.Value;
    }

    private static byte[] CapturePixels(Window window, Rect region)
    {
        window.UpdateLayout();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        try
        {
            int width = frame.PixelSize.Width;
            int height = frame.PixelSize.Height;
            Assert.True(width > 0);
            Assert.True(height > 0);
            var pixels = new byte[width * height * 4];
            var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                frame.CopyPixels(
                    new PixelRect(0, 0, width, height),
                    handle.AddrOfPinnedObject(),
                    pixels.Length,
                    width * 4);
            }
            finally
            {
                handle.Free();
            }

            int left = Math.Clamp((int)Math.Floor(region.X), 0, width);
            int top = Math.Clamp((int)Math.Floor(region.Y), 0, height);
            int right = Math.Clamp((int)Math.Ceiling(region.Right), 0, width);
            int bottom = Math.Clamp((int)Math.Ceiling(region.Bottom), 0, height);
            Assert.True(right > left, $"empty capture width for {region}");
            Assert.True(bottom > top, $"empty capture height for {region}");

            int rowBytes = (right - left) * 4;
            var cropped = new byte[rowBytes * (bottom - top)];
            for (int y = top; y < bottom; y++)
            {
                Array.Copy(
                    pixels,
                    (y * width + left) * 4,
                    cropped,
                    (y - top) * rowBytes,
                    rowBytes);
            }

            return cropped;
        }
        finally
        {
            frame.Dispose();
        }
    }

    private static (EditorViewModel Editor, MathBlockViewModel Block) CreateScrollableMathEditor(
        string latex = "x^2")
    {
        var nodes = new List<Node>();
        for (int i = 0; i < 10; i++)
        {
            nodes.Add(BlockTestSupport.TextBlock(BlockTypes.Paragraph, $"before {i}"));
        }

        nodes.Add(BlockTestSupport.NonTextBlock(
            BlockTypes.Math,
            BlockTestSupport.Attrs((AttributeKeys.Latex, latex))));
        for (int i = 0; i < 40; i++)
        {
            nodes.Add(BlockTestSupport.TextBlock(BlockTypes.Paragraph, $"after {i}"));
        }

        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(nodes.ToArray()),
            new NodePath(0),
            0);
        return (editor, Assert.IsType<MathBlockViewModel>(editor.Blocks[10]));
    }

    private static void CaptureFrame(Window window)
    {
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        try
        {
            Assert.True(frame.PixelSize.Width > 0);
            Assert.True(frame.PixelSize.Height > 0);
        }
        finally
        {
            frame.Dispose();
        }
    }

    [AvaloniaFact]
    public void DisplayModeRendersDisplayMathViewPlaceholderHiddenAndThemeStyling()
    {
        var (editor, block) = CreateMathEditor();
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var view = Assert.IsType<MathBlockView>(surface.FindBlockView(block));
            var card = FindCard(view);
            Assert.Contains("math-display", card.Classes);
            Assert.Equal(new Thickness(16, 16), card.Padding);
            Assert.Equal(new CornerRadius(10), card.CornerRadius);
            Assert.Equal(new Thickness(0), card.BorderThickness);
            Assert.Equal(Color.Parse("#FFF9F8F7"), Assert.IsAssignableFrom<ISolidColorBrush>(card.Background).Color);
            Assert.Equal(Color.Parse("#FFE6E5E3"), Assert.IsAssignableFrom<ISolidColorBrush>(card.BorderBrush).Color);
            Assert.Equal("Edit equation", ToolTip.GetTip(card));
            Assert.Equal("Edit equation", AutomationProperties.GetName(card));

            var mathView = FindMathView(view);
            Assert.Equal("x^2", mathView.LaTeX);
            Assert.Equal(MathPaintStyle.Fill, mathView.PaintStyle);
            Assert.Equal(MathLineStyle.Display, mathView.LineStyle);
            Assert.Equal(MathTextAlignment.Center, mathView.TextAlignment);
            Assert.True(mathView.DisplayErrorInline);
            Assert.False(mathView.EnablePanning);
            Assert.Equal(24f, mathView.FontSize);
            Assert.Equal(Color.Parse("#FF2C2C2B"), mathView.TextColor);
            Assert.Equal(Color.Parse("#FFEB5757"), mathView.ErrorColor);
            Assert.True(string.IsNullOrEmpty(mathView.ErrorMessage));

            Assert.True(FindFormulaHost(view).IsVisible);
            Assert.True(mathView.IsVisible);
            Assert.Empty(view.GetVisualDescendants().OfType<ScrollViewer>());
            Assert.False(FindButton(view, "math-placeholder").IsVisible);
            Assert.False(FindTextBox(view).IsVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void EmptyLatexShowsMutedClickablePlaceholderAndClickBeginsEditing()
    {
        var (editor, block) = CreateMathEditor("   ");
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var view = Assert.IsType<MathBlockView>(surface.FindBlockView(block));
            var placeholder = FindButton(view, "math-placeholder");
            Assert.True(placeholder.IsVisible);
            Assert.Equal("Add equation", placeholder.Content);
            Assert.Equal("Add equation", AutomationProperties.GetName(placeholder));
            Assert.Equal("Add equation", ToolTip.GetTip(placeholder));
            Assert.NotNull(placeholder.Command);
            Assert.Equal(
                Color.Parse("#FF7D7A75"),
                Assert.IsAssignableFrom<ISolidColorBrush>(placeholder.Foreground).Color);
            Assert.False(FindFormulaHost(view).IsVisible);
            Assert.False(FindTextBox(view).IsVisible);

            InputTestSupport.Click(window, CenterInWindow(placeholder, window));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.True(block.IsEditing);
            Assert.True(FindTextBox(view).IsVisible);
            Assert.False(placeholder.IsEffectivelyVisible);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void BeginEditShowsTextBoxWithDraftAndUpdatesPreviewOnTextChange()
    {
        var (editor, block) = CreateMathEditor();
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var view = Assert.IsType<MathBlockView>(surface.FindBlockView(block));
            block.BeginEditCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.True(block.IsEditing);
            var card = FindCard(view);
            Assert.Contains("math-editing", card.Classes);
            Assert.DoesNotContain("math-display", card.Classes);

            var textBox = FindTextBox(view);
            Assert.True(textBox.IsVisible);
            Assert.Equal("x^2", textBox.Text);
            Assert.True(textBox.AcceptsReturn);
            Assert.Contains("JetBrains Mono", textBox.FontFamily.Name);
            Assert.Equal(13.6d, textBox.FontSize);
            Assert.Equal(new Thickness(8, 6), textBox.Padding);
            Assert.True(textBox.Focus());
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var inputBorder = Assert.Single(
                textBox.GetVisualDescendants().OfType<Border>(),
                border => border.Name == "PART_BorderElement");
            Assert.Equal(new Thickness(1), inputBorder.BorderThickness);
            Assert.Equal(
                Color.Parse("#FFE6E5E3"),
                Assert.IsAssignableFrom<ISolidColorBrush>(inputBorder.BorderBrush).Color);
            Assert.Equal(
                Color.Parse("#FFFFFFFF"),
                Assert.IsAssignableFrom<ISolidColorBrush>(inputBorder.Background).Color);

            var apply = FindButton(view, "math-apply");
            var cancel = FindButton(view, "math-cancel");
            Assert.True(apply.IsVisible);
            Assert.True(cancel.IsVisible);
            Assert.Equal("Apply", apply.Content);
            Assert.Equal("Cancel", cancel.Content);
            Assert.NotNull(apply.Command);
            Assert.NotNull(cancel.Command);

            var mathView = FindMathView(view);
            Assert.Equal("x^2", mathView.LaTeX);

            textBox.Text = "\\frac{1}{2}";
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal("\\frac{1}{2}", block.DraftLatex);
            Assert.Equal("\\frac{1}{2}", block.PreviewLatex);
            Assert.Equal("\\frac{1}{2}", mathView.LaTeX);
            Assert.True(string.IsNullOrEmpty(mathView.ErrorMessage));

            block.DraftLatex = "y^2";
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("y^2", textBox.Text);
            Assert.Equal("y^2", mathView.LaTeX);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ApplyButtonCommitsLatexToDocumentAndUndoRestoresPrevious()
    {
        var (editor, block) = CreateMathEditor();
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var view = Assert.IsType<MathBlockView>(surface.FindBlockView(block));
            block.BeginEditCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var textBox = FindTextBox(view);
            textBox.Text = "\\frac{1}{2}";
            Dispatcher.UIThread.RunJobs();

            var apply = FindButton(view, "math-apply");
            Assert.True(apply.Command!.CanExecute(null));
            apply.Command.Execute(null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.False(block.IsEditing);
            Assert.Equal("\\frac{1}{2}", block.Latex);
            Assert.Equal("\\frac{1}{2}", block.DraftLatex);
            Assert.Equal(
                "\\frac{1}{2}",
                editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Latex));
            Assert.Equal(1, editor.State.History.UndoCount);
            Assert.Equal(HistoryKind.Structural, editor.State.History.UndoEntries[^1].Kind);
            Assert.True(editor.CanUndo);
            Assert.False(FindTextBox(view).IsVisible);
            Assert.Contains("math-display", FindCard(view).Classes);
            Assert.Equal("\\frac{1}{2}", FindMathView(view).LaTeX);

            editor.UndoCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal("x^2", editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Latex));
            Assert.Equal("x^2", block.Latex);
            Assert.Equal("x^2", block.DraftLatex);
            Assert.Equal("x^2", block.PreviewLatex);
            Assert.Equal("x^2", FindMathView(view).LaTeX);
            Assert.Equal("x^2", FindTextBox(view).Text);
            Assert.False(block.IsEditing);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CancelButtonRevertsDraftAndLeavesDocumentAndHistoryUntouched()
    {
        var (editor, block) = CreateMathEditor();
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var view = Assert.IsType<MathBlockView>(surface.FindBlockView(block));
            block.BeginEditCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var textBox = FindTextBox(view);
            textBox.Text = "changed";
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("changed", block.DraftLatex);

            var cancel = FindButton(view, "math-cancel");
            Assert.True(cancel.Command!.CanExecute(null));
            cancel.Command.Execute(null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.False(block.IsEditing);
            Assert.Equal("x^2", block.Latex);
            Assert.Equal("x^2", block.DraftLatex);
            Assert.Equal("x^2", block.PreviewLatex);
            Assert.Equal("x^2", FindMathView(view).LaTeX);
            Assert.Equal("x^2", textBox.Text);
            Assert.Equal(
                "x^2",
                editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Latex));
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.False(editor.CanUndo);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void MalformedLatexShowsInlineErrorAndDoesNotCrashRendering()
    {
        var (editor, block) = CreateMathEditor();
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var view = Assert.IsType<MathBlockView>(surface.FindBlockView(block));
            block.BeginEditCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var textBox = FindTextBox(view);
            textBox.Text = "\\frac{1";
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var mathView = FindMathView(view);
            Assert.True(mathView.DisplayErrorInline);
            Assert.False(string.IsNullOrEmpty(mathView.ErrorMessage));
            Assert.Contains("Missing closing brace", mathView.ErrorMessage);
            Assert.Equal(Color.Parse("#FFEB5757"), mathView.ErrorColor);
            CaptureFrame(window);

            textBox.Text = "\\frac{1}{2}";
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.True(string.IsNullOrEmpty(mathView.ErrorMessage));
            CaptureFrame(window);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ReadOnlyEditorDisablesApplyAndCannotCommitDraft()
    {
        var (editor, block) = CreateMathEditor();
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var view = Assert.IsType<MathBlockView>(surface.FindBlockView(block));
            block.BeginEditCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var textBox = FindTextBox(view);
            textBox.Text = "changed";
            Dispatcher.UIThread.RunJobs();

            editor.IsEditable = false;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var apply = FindButton(view, "math-apply");
            Assert.False(apply.IsEnabled);
            apply.Command!.Execute(null);
            Dispatcher.UIThread.RunJobs();

            Assert.True(block.IsEditing);
            Assert.Equal("changed", block.DraftLatex);
            Assert.Equal("x^2", block.Latex);
            Assert.Equal(
                "x^2",
                editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Latex));
            Assert.Equal(0, editor.State.History.UndoCount);
            Assert.False(editor.CanUndo);

            editor.IsEditable = true;
            Dispatcher.UIThread.RunJobs();
            Assert.True(apply.IsEnabled);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ThemeOverridesChangeMathViewPropertiesAndCardTokens()
    {
        var (editor, _) = CreateMathEditor();
        var overrides = new ResourceDictionary
        {
            ["UnieditorMathFontSize"] = 32d,
            ["UnieditorMathTextColor"] = Color.Parse("#FF00AA00"),
            ["UnieditorMathErrorColor"] = Color.Parse("#FF0000FF"),
            ["UnieditorMathBackgroundBrush"] = new SolidColorBrush(Color.Parse("#FF112233")),
            ["UnieditorMathBorderBrush"] = new SolidColorBrush(Color.Parse("#FF445566")),
            ["UnieditorMathBlockPadding"] = new Thickness(5, 6),
        };
        var window = TestThemeSupport.ShowEditor(editor, overrides: overrides);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var block = Assert.IsType<MathBlockViewModel>(editor.Blocks[0]);
            var view = Assert.IsType<MathBlockView>(surface.FindBlockView(block));
            var card = FindCard(view);
            Assert.Equal(Color.Parse("#FF112233"), Assert.IsAssignableFrom<ISolidColorBrush>(card.Background).Color);
            Assert.Equal(Color.Parse("#FF445566"), Assert.IsAssignableFrom<ISolidColorBrush>(card.BorderBrush).Color);
            Assert.Equal(new Thickness(5, 6), card.Padding);
            var mathView = FindMathView(view);
            Assert.Equal(32f, mathView.FontSize);
            Assert.Equal(Color.Parse("#FF00AA00"), mathView.TextColor);
            Assert.Equal(Color.Parse("#FF0000FF"), mathView.ErrorColor);

            window.Resources["UnieditorMathFontSize"] = 40d;
            window.Resources["UnieditorMathTextColor"] = Color.Parse("#FF0000FF");
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Equal(40f, mathView.FontSize);
            Assert.Equal(Color.Parse("#FF0000FF"), mathView.TextColor);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ClickCardEntersEditingWithoutMovingCaretAndButtonsCommitAndCancel()
    {
        var (editor, block) = CreateClickEditor();
        var originalSelection = editor.Selection;
        Assert.NotNull(originalSelection);
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            InputTestSupport.FocusSurface(surface);
            var view = Assert.IsType<MathBlockView>(surface.FindBlockView(block));
            var card = FindCard(view);

            InputTestSupport.Click(window, CenterInWindow(card, window));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.True(block.IsEditing);
            Assert.Equal(originalSelection, editor.Selection);
            var textBox = FindTextBox(view);
            Assert.True(textBox.IsVisible);
            Assert.True(textBox.IsFocused);
            Assert.Equal("x^2", textBox.Text);

            textBox.Text = "y^2";
            Dispatcher.UIThread.RunJobs();
            var apply = FindButton(view, "math-apply");
            InputTestSupport.Click(window, CenterInWindow(apply, window));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.False(block.IsEditing);
            Assert.Equal("y^2", block.Latex);
            Assert.Equal("y^2", editor.State.Document.Root.Children[1].Attributes.GetString(AttributeKeys.Latex));
            Assert.Equal(originalSelection, editor.Selection);
            Assert.True(surface.IsFocused);

            InputTestSupport.Click(window, CenterInWindow(card, window));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.True(block.IsEditing);
            textBox = FindTextBox(view);
            textBox.Text = "z^2";
            Dispatcher.UIThread.RunJobs();
            var cancel = FindButton(view, "math-cancel");
            InputTestSupport.Click(window, CenterInWindow(cancel, window));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.False(block.IsEditing);
            Assert.Equal("y^2", block.Latex);
            Assert.Equal("y^2", block.DraftLatex);
            Assert.Equal("y^2", editor.State.Document.Root.Children[1].Attributes.GetString(AttributeKeys.Latex));
            Assert.Equal(originalSelection, editor.Selection);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DragOverFormulaKeepsCardAndRenderedMathStaticWithoutEnteringEdit()
    {
        var (editor, block) = CreateMathEditor("a^2 + b^2 = c^2 + d^2 + e^2");
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            InputTestSupport.FocusSurface(surface);
            var view = Assert.IsType<MathBlockView>(surface.FindBlockView(block));
            var card = FindCard(view);
            var mathView = FindMathView(view);
            window.UpdateLayout();
            var start = CenterInWindow(mathView, window);
            window.MouseMove(start, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var beforeCardOrigin = OriginInWindow(card, window);
            var beforeMathOrigin = OriginInWindow(mathView, window);
            var beforeCardBounds = card.Bounds;
            var beforeMathBounds = mathView.Bounds;
            var beforeRelative = OriginRelativeTo(mathView, card);
            var beforePixels = CapturePixels(
                window,
                new Rect(beforeMathOrigin, beforeMathBounds.Size));
            var beforeSelection = editor.Selection;
            var scrollViewer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            var beforeOffset = scrollViewer.Offset;

            double dragX = mathView.Bounds.Width * 0.25;
            Assert.True(dragX > 4d, $"formula too narrow to exceed click threshold: {dragX}");
            var end = new Point(start.X + dragX, start.Y);
            window.MouseDown(start, MouseButton.Left, RawInputModifiers.None);
            window.MouseMove(end, RawInputModifiers.LeftMouseButton);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var duringMathOrigin = OriginInWindow(mathView, window);
            var duringPixels = CapturePixels(
                window,
                new Rect(duringMathOrigin, mathView.Bounds.Size));
            Assert.Equal(beforePixels, duringPixels);

            window.MouseUp(end, MouseButton.Left, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.False(block.IsEditing);
            Assert.Equal(beforeSelection, editor.Selection);
            Assert.Equal(beforeOffset, scrollViewer.Offset);
            Assert.Equal(beforeCardBounds, card.Bounds);
            Assert.Equal(beforeMathBounds, mathView.Bounds);
            Assert.Equal(beforeCardOrigin, OriginInWindow(card, window));
            Assert.Equal(beforeMathOrigin, OriginInWindow(mathView, window));
            Assert.Equal(beforeRelative, OriginRelativeTo(mathView, card));
            Assert.Equal(0f, mathView.DisplacementX);
            Assert.Equal(0f, mathView.DisplacementY);
            var afterPixels = CapturePixels(
                window,
                new Rect(OriginInWindow(mathView, window), mathView.Bounds.Size));
            Assert.Equal(beforePixels, afterPixels);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void SmallPointerMoveWithinClickThresholdStillEntersEditingWithoutMovingFormula()
    {
        var (editor, block) = CreateMathEditor();
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            InputTestSupport.FocusSurface(surface);
            var view = Assert.IsType<MathBlockView>(surface.FindBlockView(block));
            var card = FindCard(view);
            var mathView = FindMathView(view);
            window.UpdateLayout();
            var start = CenterInWindow(card, window);
            var beforeMathOrigin = OriginInWindow(mathView, window);
            var beforeMathBounds = mathView.Bounds;
            var beforePixels = CapturePixels(
                window,
                new Rect(beforeMathOrigin, beforeMathBounds.Size));
            var beforeSelection = editor.Selection;
            var end = new Point(start.X + 2d, start.Y + 1d);

            window.MouseDown(start, MouseButton.Left, RawInputModifiers.None);
            window.MouseMove(end, RawInputModifiers.LeftMouseButton);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal(beforeMathBounds, mathView.Bounds);
            Assert.Equal(beforeMathOrigin, OriginInWindow(mathView, window));
            Assert.Equal(
                beforePixels,
                CapturePixels(window, new Rect(beforeMathOrigin, beforeMathBounds.Size)));

            window.MouseUp(end, MouseButton.Left, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.True(block.IsEditing);
            Assert.Equal(beforeSelection, editor.Selection);
            Assert.True(FindTextBox(view).IsVisible);
            Assert.True(FindTextBox(view).IsFocused);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void WheelOverMathBlockScrollsOuterSurfaceWhileFormulaStaysFixedInCard()
    {
        var (editor, block) = CreateScrollableMathEditor("\\frac{1}{2} + x^2");
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var view = Assert.IsType<MathBlockView>(surface.FindBlockView(block));
            var card = FindCard(view);
            var mathView = FindMathView(view);
            var scrollViewer = Assert.IsType<ScrollViewer>(surface.ScrollViewer);
            Assert.Empty(view.GetVisualDescendants().OfType<ScrollViewer>());
            window.UpdateLayout();

            double cardTopInWindow = OriginInWindow(card, window).Y;
            double targetOffset = Math.Round(
                Math.Max(0d, scrollViewer.Offset.Y + cardTopInWindow - 160d));
            scrollViewer.Offset = new Vector(0, targetOffset);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal(targetOffset, scrollViewer.Offset.Y, 3);
            var cardAtStart = OriginInWindow(card, window);
            Assert.True(cardAtStart.Y >= 0d, $"card starts above viewport: {cardAtStart.Y}");
            Assert.True(
                cardAtStart.Y + card.Bounds.Height <= window.ClientSize.Height + 0.01d,
                $"card starts below viewport: {cardAtStart.Y}+{card.Bounds.Height}");

            var beforeOffset = scrollViewer.Offset;
            var beforeCardOrigin = cardAtStart;
            var beforeMathOrigin = OriginInWindow(mathView, window);
            var beforeCardBounds = card.Bounds;
            var beforeMathBounds = mathView.Bounds;
            var beforeRelative = OriginRelativeTo(mathView, card);
            var beforePixels = CapturePixels(
                window,
                new Rect(beforeMathOrigin, beforeMathBounds.Size));

            window.MouseWheel(
                CenterInWindow(mathView, window),
                new Vector(0, -1),
                RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal(beforeOffset.X, scrollViewer.Offset.X, 3);
            Assert.Equal(beforeOffset.Y + 50d, scrollViewer.Offset.Y, 3);
            Assert.Equal(beforeCardBounds, card.Bounds);
            Assert.Equal(beforeMathBounds, mathView.Bounds);
            Assert.Equal(beforeRelative, OriginRelativeTo(mathView, card));
            Assert.Equal(
                beforeCardOrigin.Y - 50d,
                OriginInWindow(card, window).Y,
                3);
            Assert.Equal(
                beforeMathOrigin.Y - 50d,
                OriginInWindow(mathView, window).Y,
                3);
            Assert.Equal(0f, mathView.DisplacementX);
            Assert.Equal(0f, mathView.DisplacementY);
            Assert.Empty(view.GetVisualDescendants().OfType<ScrollViewer>());
            var afterPixels = CapturePixels(
                window,
                new Rect(OriginInWindow(mathView, window), mathView.Bounds.Size));
            Assert.Equal(beforePixels, afterPixels);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void WideFormulaStaysCenteredAndClippedInsideCard()
    {
        var latex = string.Join(" + ", Enumerable.Repeat("x^2", 40));
        var (editor, block) = CreateMathEditor(latex);
        var window = TestThemeSupport.ShowEditor(editor, width: 400);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var view = Assert.IsType<MathBlockView>(surface.FindBlockView(block));
            var card = FindCard(view);
            var host = FindFormulaHost(view);
            var mathView = FindMathView(view);
            window.UpdateLayout();

            Assert.True(host.ClipToBounds);
            Assert.Equal(
                card.BorderThickness.Left + card.Padding.Left,
                OriginRelativeTo(host, card).X,
                3);
            double cardContentWidth = card.Bounds.Width
                - card.BorderThickness.Left
                - card.BorderThickness.Right
                - card.Padding.Left
                - card.Padding.Right;
            Assert.True(
                host.Bounds.Width <= cardContentWidth + 0.01d,
                $"host {host.Bounds.Width} wider than card content {cardContentWidth}");
            Assert.True(
                host.Bounds.Width <= surface.Bounds.Width,
                $"host {host.Bounds.Width} wider than surface {surface.Bounds.Width}");
            var cardOrigin = OriginInWindow(card, window);
            Assert.True(cardOrigin.X >= -0.01d, $"card starts left of window: {cardOrigin.X}");
            Assert.True(
                cardOrigin.X + card.Bounds.Width <= window.ClientSize.Width + 0.01d,
                $"card right {cardOrigin.X + card.Bounds.Width} exceeds window {window.ClientSize.Width}");
            float naturalWidth = mathView.Painter.Measure().Width;
            Assert.True(
                naturalWidth > host.Bounds.Width,
                $"formula natural width {naturalWidth} not wider than host {host.Bounds.Width}");
            Assert.Equal(
                host.Bounds.Width / 2d,
                OriginRelativeTo(mathView, host).X + mathView.Bounds.Width / 2d,
                3);
            Assert.Empty(view.GetVisualDescendants().OfType<ScrollViewer>());
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void MathBlockViewCapturesRenderedFrameWithDisplayFormula()
    {
        var (editor, block) = CreateMathEditor("x^2");
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var view = Assert.IsType<MathBlockView>(surface.FindBlockView(block));
            window.UpdateLayout();
            Assert.True(FindMathView(view).Bounds.Width > 0d);
            Assert.True(FindMathView(view).Bounds.Height > 0d);
            CaptureFrame(window);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}

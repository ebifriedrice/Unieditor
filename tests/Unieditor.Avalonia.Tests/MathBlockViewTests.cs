using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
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

    private static ScrollViewer FindFormulaScroller(MathBlockView view)
    {
        return Assert.Single(
            view.GetVisualDescendants().OfType<ScrollViewer>(),
            scroller => scroller.Classes.Contains("math-scroll"));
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
            Assert.Equal(new Thickness(16, 12), card.Padding);
            Assert.Equal(new CornerRadius(8), card.CornerRadius);
            Assert.Equal(new Thickness(1), card.BorderThickness);
            Assert.Equal(Color.Parse("#FFF8FAFC"), Assert.IsAssignableFrom<ISolidColorBrush>(card.Background).Color);
            Assert.Equal(Color.Parse("#FFD1D5DB"), Assert.IsAssignableFrom<ISolidColorBrush>(card.BorderBrush).Color);
            Assert.Equal("Edit equation", ToolTip.GetTip(card));
            Assert.Equal("Edit equation", AutomationProperties.GetName(card));

            var mathView = FindMathView(view);
            Assert.Equal("x^2", mathView.LaTeX);
            Assert.Equal(MathPaintStyle.Fill, mathView.PaintStyle);
            Assert.Equal(MathLineStyle.Display, mathView.LineStyle);
            Assert.Equal(MathTextAlignment.Center, mathView.TextAlignment);
            Assert.True(mathView.DisplayErrorInline);
            Assert.True(mathView.EnablePanning);
            Assert.Equal(24f, mathView.FontSize);
            Assert.Equal(Color.Parse("#FF1F2937"), mathView.TextColor);
            Assert.Equal(Color.Parse("#FFB91C1C"), mathView.ErrorColor);
            Assert.True(string.IsNullOrEmpty(mathView.ErrorMessage));

            Assert.True(FindFormulaScroller(view).IsVisible);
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
                Color.Parse("#FF6B7280"),
                Assert.IsAssignableFrom<ISolidColorBrush>(placeholder.Foreground).Color);
            Assert.False(FindFormulaScroller(view).IsVisible);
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

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class ExtensionBlockViewTests
{
    private sealed class CustomParagraphView : UserControl
    {
    }

    private static EditorViewModel EditorWithSelection(Document document, NodePath path, int offset)
    {
        return BlockTestSupport.EditorAt(document, path, offset);
    }

    private static EditorViewModel BlankEditorWithColumns(int count = 2)
    {
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.Page(BlockTestSupport.TextBlock(BlockTypes.Paragraph, string.Empty)),
            new NodePath(0),
            0);
        Assert.True(editor.InsertColumns(count));
        return editor;
    }

    [AvaloniaFact]
    public void CodeBlockViewRendersContentLanguageAndStyledContainer()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(
                BlockTypes.Code,
                "var x = 1;",
                BlockTestSupport.Attrs((AttributeKeys.Language, "csharp"))),
            BlockTestSupport.TextBlock(BlockTypes.Code, "plain"));
        var editor = EditorWithSelection(document, new NodePath(0), 2);
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var code = Assert.IsType<CodeBlockViewModel>(editor.Blocks[0]);
            var view = Assert.IsType<CodeBlockView>(surface.FindBlockView(code));
            var container = Assert.Single(
                view.GetVisualDescendants().OfType<Border>(),
                border => border.Classes.Contains("code-block"));
            var line = Assert.IsType<RichTextLine>(surface.FindLine(code));
            Assert.Contains("code-line", line.Classes);
            Assert.Same(code.Content, line.Content);
            Assert.Equal("var x = 1;", line.Content!.Text);
            Assert.True(line.HasCaret);
            Assert.Equal(2, line.CaretOffset);
            Assert.Equal(13.6d, line.FontSize);
            Assert.Equal(20.4d, line.LineHeight);
            Assert.Contains("JetBrains Mono", line.FontFamily.Name);

            var background = Assert.IsAssignableFrom<ISolidColorBrush>(container.Background);
            Assert.Equal(Color.Parse("#FFF7F7F5"), background.Color);
            Assert.Equal(new Thickness(22, 24), container.Padding);
            Assert.Equal(new CornerRadius(10), container.CornerRadius);

            Assert.Equal("csharp", line.SyntaxLanguage);
            Assert.NotEmpty(line.SyntaxTokens);
            Assert.Contains(line.SyntaxTokens, token => token.Kind == Unieditor.Core.Code.SyntaxTokenKind.Keyword);
            Assert.Contains(line.SyntaxTokens, token => token.Kind == Unieditor.Core.Code.SyntaxTokenKind.Number);

            var label = Assert.Single(
                view.GetVisualDescendants().OfType<TextBlock>(),
                text => text.Classes.Contains("code-language"));
            Assert.True(label.IsVisible);
            Assert.Equal("C#", label.Text);
            var languageButton = Assert.Single(
                view.GetVisualDescendants().OfType<Button>(),
                button => button.Classes.Contains("code-language-button"));
            Assert.True(languageButton.IsEnabled);
            Assert.Equal("Code language: C#", AutomationProperties.GetName(languageButton));
            Assert.Equal("Code language: C#", ToolTip.GetTip(languageButton));
            Assert.Single(
                view.GetVisualDescendants().OfType<Unieditor.Avalonia.Controls.Icon>(),
                icon => icon.Classes.Contains("code-language-chevron"));

            var plain = Assert.IsType<CodeBlockViewModel>(editor.Blocks[1]);
            Assert.False(plain.HasLanguage);
            var plainView = Assert.IsType<CodeBlockView>(surface.FindBlockView(plain));
            var plainLabel = Assert.Single(
                plainView.GetVisualDescendants().OfType<TextBlock>(),
                text => text.Classes.Contains("code-language"));
            Assert.True(plainLabel.IsVisible);
            Assert.Equal("Plain text", plainLabel.Text);
            var plainButton = Assert.Single(
                plainView.GetVisualDescendants().OfType<Button>(),
                button => button.Classes.Contains("code-language-button"));
            Assert.Equal("Code language: Plain text", AutomationProperties.GetName(plainButton));
            var plainLine = Assert.IsType<RichTextLine>(surface.FindLine(plain));
            Assert.Equal(string.Empty, plainLine.SyntaxLanguage);
            Assert.Empty(plainLine.SyntaxTokens);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CalloutBlockViewRendersIconContentAndThemeTokens()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(
                BlockTypes.Callout,
                "Remember this",
                BlockTestSupport.Attrs(
                    (AttributeKeys.Icon, "🔥"),
                    (AttributeKeys.BackgroundColor, "#FDE68A"))),
            BlockTestSupport.TextBlock(BlockTypes.Callout, "Default icon"));
        var editor = EditorWithSelection(document, new NodePath(0), 3);
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var callout = Assert.IsType<CalloutBlockViewModel>(editor.Blocks[0]);
            var view = Assert.IsType<CalloutBlockView>(surface.FindBlockView(callout));
            var container = Assert.Single(
                view.GetVisualDescendants().OfType<Border>(),
                border => border.Classes.Contains("callout"));
            var icon = Assert.Single(
                view.GetVisualDescendants().OfType<TextBlock>(),
                text => text.Classes.Contains("callout-icon"));
            Assert.Equal("🔥", icon.Text);
            Assert.Equal(callout, icon.DataContext);

            var line = Assert.IsType<RichTextLine>(surface.FindLine(callout));
            Assert.Same(callout.Content, line.Content);
            Assert.Equal("Remember this", line.Content!.Text);
            Assert.True(line.HasCaret);
            Assert.Equal(3, line.CaretOffset);

            var background = Assert.IsAssignableFrom<ISolidColorBrush>(container.Background);
            Assert.Equal(Color.Parse("#FFF7F6F3"), background.Color);
            var border = Assert.IsAssignableFrom<ISolidColorBrush>(container.BorderBrush);
            Assert.Equal(Color.Parse("#FFEDECE9"), border.Color);
            Assert.Equal(new Thickness(1), container.BorderThickness);
            Assert.Equal(new Thickness(14, 12), container.Padding);
            Assert.Equal(new CornerRadius(8), container.CornerRadius);

            var defaultCallout = Assert.IsType<CalloutBlockViewModel>(editor.Blocks[1]);
            var defaultView = Assert.IsType<CalloutBlockView>(surface.FindBlockView(defaultCallout));
            var defaultIcon = Assert.Single(
                defaultView.GetVisualDescendants().OfType<TextBlock>(),
                text => text.Classes.Contains("callout-icon"));
            Assert.Equal("💡", defaultIcon.Text);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ExtensionStylesFollowThemeResourceOverrides()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(
                BlockTypes.Code,
                "x",
                BlockTestSupport.Attrs((AttributeKeys.Language, "text"))),
            BlockTestSupport.TextBlock(
                BlockTypes.Callout,
                "y",
                BlockTestSupport.Attrs((AttributeKeys.Icon, "💡"))),
            BlockTestSupport.NonTextBlock(
                BlockTypes.ColumnList,
                children:
                [
                    BlockTestSupport.NonTextBlock(
                        BlockTypes.Column,
                        children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "left")]),
                    BlockTestSupport.NonTextBlock(
                        BlockTypes.Column,
                        children: [BlockTestSupport.TextBlock(BlockTypes.Paragraph, "right")]),
                ]));
        var editor = EditorWithSelection(document, new NodePath(0), 0);
        var overrides = new ResourceDictionary
        {
            ["UnieditorCalloutBackgroundBrush"] = new SolidColorBrush(Color.Parse("#FF112233")),
            ["UnieditorCalloutBorderBrush"] = new SolidColorBrush(Color.Parse("#FF445566")),
            ["UnieditorCalloutPadding"] = new Thickness(5, 6),
            ["UnieditorCodeBlockBackgroundBrush"] = new SolidColorBrush(Color.Parse("#FF778899")),
            ["UnieditorCodeBlockPadding"] = new Thickness(7, 8),
            ["UnieditorColumnGap"] = 24d,
            ["UnieditorColumnBreakpoint"] = 400d,
        };
        var window = TestThemeSupport.ShowEditor(editor, overrides: overrides);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var code = Assert.IsType<CodeBlockViewModel>(editor.Blocks[0]);
            var codeContainer = Assert.Single(
                surface.FindBlockView(code)!.GetVisualDescendants().OfType<Border>(),
                border => border.Classes.Contains("code-block"));
            var codeBackground = Assert.IsAssignableFrom<ISolidColorBrush>(codeContainer.Background);
            Assert.Equal(Color.Parse("#FF778899"), codeBackground.Color);
            Assert.Equal(new Thickness(7, 8), codeContainer.Padding);

            var callout = Assert.IsType<CalloutBlockViewModel>(editor.Blocks[1]);
            var calloutContainer = Assert.Single(
                surface.FindBlockView(callout)!.GetVisualDescendants().OfType<Border>(),
                border => border.Classes.Contains("callout"));
            var calloutBackground = Assert.IsAssignableFrom<ISolidColorBrush>(calloutContainer.Background);
            Assert.Equal(Color.Parse("#FF112233"), calloutBackground.Color);
            var calloutBorder = Assert.IsAssignableFrom<ISolidColorBrush>(calloutContainer.BorderBrush);
            Assert.Equal(Color.Parse("#FF445566"), calloutBorder.Color);
            Assert.Equal(new Thickness(5, 6), calloutContainer.Padding);

            var panel = Assert.Single(surface.GetVisualDescendants().OfType<ColumnListPanel>());
            Assert.Equal(24d, panel.Gap);
            Assert.Equal(400d, panel.Breakpoint);
            Assert.Equal(2, panel.Children.Count);
            Assert.InRange(Math.Abs(panel.Children[0].Bounds.Width - panel.Children[1].Bounds.Width), 0d, 0.5d);
            Assert.InRange(panel.Children[1].Bounds.X - panel.Children[0].Bounds.Right, 23.5d, 24.5d);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void EnterInCodeInsertsNewlineAndEnterInCalloutCreatesParagraph()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(BlockTypes.Code, "ab"),
            BlockTestSupport.TextBlock(BlockTypes.Callout, "hi"),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "tail"));
        var editor = EditorWithSelection(document, new NodePath(0), 1);
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);
            InputTestSupport.PressKey(window, Key.Enter);

            Assert.Equal(3, editor.Blocks.Count);
            Assert.IsType<CodeBlockViewModel>(editor.Blocks[0]);
            Assert.Equal("a\nb", InputTestSupport.TextOf(editor, 0));
            Assert.Equal(new NodePath(0), editor.Selection!.Start.Path);
            Assert.Equal(2, editor.Selection.Start.Offset);

            editor.SetCaret(new DocumentPosition(new NodePath(1), 2));
            InputTestSupport.PressKey(window, Key.Enter);

            Assert.Equal(4, editor.Blocks.Count);
            Assert.IsType<CalloutBlockViewModel>(editor.Blocks[1]);
            Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2]);
            Assert.Equal("hi", InputTestSupport.TextOf(editor, 1));
            Assert.Equal(string.Empty, InputTestSupport.TextOf(editor, 2));
            Assert.Equal(new NodePath(2), editor.Selection!.Start.Path);
            Assert.Equal(0, editor.Selection.Start.Offset);

            InputTestSupport.TypeText(window, "next");
            Assert.Equal("next", InputTestSupport.TextOf(editor, 2));
            window.UpdateLayout();
            Assert.NotNull(surface.FindLine(Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[2])));
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ColumnsViewRealizesChildrenAndLaysOutSideBySideAtWideWidth()
    {
        var editor = BlankEditorWithColumns();
        var window = TestThemeSupport.ShowEditor(editor, width: 900, height: 600);
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var list = Assert.IsType<ColumnListBlockViewModel>(Assert.Single(editor.Blocks));
            Assert.IsType<ColumnListBlockView>(surface.FindBlockView(list));
            var columnViews = surface.GetVisualDescendants().OfType<ColumnBlockView>().ToList();
            Assert.Equal(2, columnViews.Count);
            Assert.All(columnViews, view => Assert.IsType<ColumnBlockViewModel>(view.DataContext));

            var panel = Assert.Single(surface.GetVisualDescendants().OfType<ColumnListPanel>());
            Assert.Equal(16d, panel.Gap);
            Assert.Equal(520d, panel.Breakpoint);
            Assert.Equal(2, panel.Children.Count);
            var first = panel.Children[0];
            var second = panel.Children[1];
            Assert.True(first.Bounds.Width > 0d);
            Assert.True(second.Bounds.Width > 0d);
            Assert.InRange(Math.Abs(first.Bounds.Width - second.Bounds.Width), 0d, 0.5d);
            Assert.InRange(Math.Abs(first.Bounds.Y - second.Bounds.Y), 0d, 0.5d);
            Assert.InRange(second.Bounds.X - first.Bounds.Right, 15.5d, 16.5d);

            var firstCell = Assert.IsType<ParagraphBlockViewModel>(list.Columns[0].Children[0]);
            var secondCell = Assert.IsType<ParagraphBlockViewModel>(list.Columns[1].Children[0]);
            Assert.NotNull(surface.FindLine(firstCell));
            Assert.NotNull(surface.FindLine(secondCell));
            Assert.True(firstCell.HasCaret);
            Assert.False(secondCell.HasCaret);
            Assert.Equal(new NodePath(0, 0, 0), firstCell.Path);
            Assert.Equal(new NodePath(0, 1, 0), secondCell.Path);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ColumnsViewStacksVerticallyAtNarrowWidth()
    {
        var editor = BlankEditorWithColumns();
        var window = TestThemeSupport.ShowEditor(editor, width: 360, height: 640);
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var panel = Assert.Single(surface.GetVisualDescendants().OfType<ColumnListPanel>());
            var first = panel.Children[0];
            var second = panel.Children[1];
            Assert.True(first.Bounds.Width > 0d);
            Assert.True(second.Bounds.Width > 0d);
            Assert.InRange(Math.Abs(first.Bounds.X - second.Bounds.X), 0d, 0.5d);
            Assert.InRange(Math.Abs(first.Bounds.Width - second.Bounds.Width), 0d, 0.5d);
            Assert.InRange(second.Bounds.Y - first.Bounds.Bottom, 15.5d, 16.5d);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ColumnsSupportTypingClickingAndCrossColumnSelectionOverlay()
    {
        var editor = BlankEditorWithColumns();
        var (window, surface) = InputTestSupport.ShowEditor(editor);
        try
        {
            InputTestSupport.FocusSurface(surface);
            var list = Assert.IsType<ColumnListBlockViewModel>(Assert.Single(editor.Blocks));
            var firstColumn = Assert.IsType<ColumnBlockViewModel>(list.Columns[0]);
            var secondColumn = Assert.IsType<ColumnBlockViewModel>(list.Columns[1]);
            var first = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(firstColumn.Children));
            var second = Assert.IsType<ParagraphBlockViewModel>(Assert.Single(secondColumn.Children));

            InputTestSupport.TypeText(window, "left");
            Assert.Equal("left", first.Content.Text);
            Assert.Equal(4, first.CaretOffset);
            Assert.True(first.HasCaret);
            Assert.False(second.HasCaret);
            Assert.Equal(new NodePath(0, 0, 0), first.Path);
            Assert.Equal(new NodePath(0, 1, 0), second.Path);

            editor.SetSelection(new DocumentSelection(
                new DocumentPosition(new NodePath(0, 0, 0), 1),
                new DocumentPosition(new NodePath(0, 1, 0), 0)));
            Assert.False(first.HasCaret);
            Assert.Equal(1, first.SelectionStart);
            Assert.Equal(4, first.SelectionEnd);
            Assert.False(second.HasCaret);
            Assert.Equal(0, second.SelectionStart);
            Assert.Equal(0, second.SelectionEnd);
            Assert.Equal(1, surface.FindLine(first)!.SelectionStart);
            Assert.Equal(4, surface.FindLine(first)!.SelectionEnd);

            window.UpdateLayout();
            var secondLine = surface.FindLine(second);
            Assert.NotNull(secondLine);
            var clickPoint = InputTestSupport.LinePointSurface(surface, secondLine!, 0.25d, 0.5d);
            InputTestSupport.Click(window, clickPoint);
            Assert.Equal(new NodePath(0, 1, 0), editor.Selection!.Start.Path);

            InputTestSupport.TypeText(window, "right");
            Assert.Equal("right", second.Content.Text);
            Assert.True(second.HasCaret);
            Assert.Equal(5, second.CaretOffset);
            Assert.False(first.HasCaret);
            Assert.Same(first, surface.FindLine(first)!.DataContext);
            Assert.Same(second, surface.FindLine(second)!.DataContext);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void CustomViewRegistryPropagatesIntoColumnChildren()
    {
        var editor = BlankEditorWithColumns();
        var registry = BlockViewRegistry.CreateDefault();
        registry.Register<ParagraphBlockViewModel>(() => new CustomParagraphView());
        var window = TestThemeSupport.ShowEditor(editor, viewRegistry: registry);
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var surface = Assert.IsType<EditorSurface>(window.Content);
            var customViews = surface.GetVisualDescendants().OfType<CustomParagraphView>().ToList();
            Assert.Equal(2, customViews.Count);
            Assert.Empty(surface.GetVisualDescendants().OfType<ParagraphBlockView>());
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}

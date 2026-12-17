using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Core.Documents;
using Unieditor.ViewModels.Blocks;
using Unieditor.ViewModels.Presentation;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class BlockRowTests
{
    private static void Pump(Window window)
    {
        for (var i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    private static Rect RectIn(Control control, Visual relativeTo)
    {
        var topLeft = control.TranslatePoint(default, relativeTo);
        var bottomRight = control.TranslatePoint(
            new Point(control.Bounds.Width, control.Bounds.Height),
            relativeTo);
        Assert.NotNull(topLeft);
        Assert.NotNull(bottomRight);
        return new Rect(
            Math.Min(topLeft.Value.X, bottomRight.Value.X),
            Math.Min(topLeft.Value.Y, bottomRight.Value.Y),
            Math.Abs(bottomRight.Value.X - topLeft.Value.X),
            Math.Abs(bottomRight.Value.Y - topLeft.Value.Y));
    }

    private static (Window Window, StackPanel Host, BlockRow Row, Control Content) ShowRow(
        Control? content = null,
        double hostWidth = 300,
        ResourceDictionary? overrides = null)
    {
        content ??= new Border { Height = 24, Background = Brushes.LightGray };
        var row = new BlockRow
        {
            BlockContent = content,
        };
        var host = new StackPanel
        {
            Width = hostWidth,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        host.Children.Add(row);
        var window = new Window
        {
            Width = 500,
            Height = 300,
            Content = new Border
            {
                Padding = new Thickness(40),
                Child = host,
            },
        };
        TestThemeSupport.ApplyTheme(window, overrides);
        window.Show();
        Pump(window);
        return (window, host, row, content);
    }

    [AvaloniaFact]
    public void LeadingLaneReservesWidthWithoutChangingContentGeometry()
    {
        var (window, host, row, content) = ShowRow();
        try
        {
            Assert.True(row.HasLane);
            Assert.Equal(52d, row.EffectiveLaneWidth, precision: 1);
            Assert.Equal(52d, row.Lane.Bounds.Width, precision: 1);
            Assert.Equal(24d, row.Lane.Bounds.Height, precision: 1);
            Assert.Equal(0d, row.Lane.Bounds.X, precision: 1);
            // Right padding is the 4px trailing gap token.
            Assert.Equal(4d, row.Lane.Padding.Right, precision: 1);

            var hostRect = RectIn(host, window);
            var rowRect = RectIn(row, window);
            var contentRect = RectIn(content, window);
            var laneRect = RectIn(row.Lane, window);
            Assert.Equal(hostRect.Left - 52d, rowRect.Left, precision: 1);
            Assert.Equal(hostRect.Left, contentRect.Left, precision: 1);
            Assert.Equal(hostRect.Width, contentRect.Width, precision: 1);
            Assert.Equal(hostRect.Left - 52d, laneRect.Left, precision: 1);
            Assert.InRange(Math.Abs(laneRect.Right - contentRect.Left), 0d, 0.5d);
            Assert.Equal(hostRect.Left, rowRect.Left + row.EffectiveLaneWidth, precision: 1);

            row.IsLaneCollapsed = true;
            Pump(window);
            Assert.False(row.HasLane);
            Assert.False(row.Lane.IsVisible);
            Assert.Equal(hostRect.Left, RectIn(row, window).Left, precision: 1);
            Assert.Equal(hostRect.Left, RectIn(content, window).Left, precision: 1);
            Assert.Equal(hostRect.Width, RectIn(content, window).Width, precision: 1);
            Assert.Equal(0d, row.Margin.Left);

            row.IsLaneCollapsed = false;
            Pump(window);
            Assert.True(row.HasLane);
            Assert.Equal(hostRect.Left - 52d, RectIn(row, window).Left, precision: 1);
            Assert.Equal(hostRect.Left, RectIn(content, window).Left, precision: 1);

            row.IsLaneEnabled = false;
            Pump(window);
            Assert.False(row.HasLane);
            Assert.False(row.Lane.IsVisible);
            Assert.Equal(hostRect.Left, RectIn(content, window).Left, precision: 1);
            Assert.Equal(hostRect.Width, RectIn(content, window).Width, precision: 1);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void LaneTopAlignsToFirstRealizedTextLineAndFallsBackToContentTop()
    {
        var line = new RichTextLine
        {
            Content = new RichTextContent(new[] { new InlineRun("hello") }),
            ShowPlaceholder = false,
            HasCaret = false,
        };
        var textContent = new Border
        {
            Padding = new Thickness(6, 14, 6, 6),
            Child = line,
        };
        var (window, _, row, _) = ShowRow(textContent);
        try
        {
            var lineRect = RectIn(line, window);
            var laneRect = RectIn(row.Lane, window);
            var plusRect = RectIn(row.PlusButton, window);
            var dragRect = RectIn(row.DragHandle, window);
            Assert.Equal(lineRect.Top, laneRect.Top, precision: 1);
            Assert.Equal(lineRect.Top, plusRect.Top, precision: 1);
            Assert.Equal(lineRect.Top, dragRect.Top, precision: 1);
            Assert.Equal(24d, plusRect.Width, precision: 1);
            Assert.Equal(24d, plusRect.Height, precision: 1);
            Assert.Equal(24d, dragRect.Width, precision: 1);
            Assert.Equal(24d, dragRect.Height, precision: 1);
            Assert.Equal(plusRect.Right, dragRect.Left, precision: 1);
            Assert.Equal(4d, RectIn(row.Lane, window).Right - dragRect.Right, precision: 1);
        }
        finally
        {
            window.Close();
        }

        var noLineContent = new Border
        {
            Padding = new Thickness(6, 4, 6, 4),
            Height = 21,
        };
        var (noLineWindow, _, noLineRow, _) = ShowRow(noLineContent);
        try
        {
            var contentRect = RectIn(noLineContent, noLineWindow);
            var laneRect = RectIn(noLineRow.Lane, noLineWindow);
            Assert.Equal(contentRect.Top, laneRect.Top, precision: 1);
            Assert.Equal(contentRect.Height, noLineRow.Bounds.Height, precision: 1);
        }
        finally
        {
            noLineWindow.Close();
        }
    }

    [AvaloniaFact]
    public void RowClassesRevealLaneAndRowStateTokensOverrideAtRuntime()
    {
        var activeColor = Color.Parse("#FF112233");
        var pinnedColor = Color.Parse("#FF445566");
        var dropTargetColor = Color.Parse("#FF778899");
        var (window, host, row, content) = ShowRow();
        try
        {
            Assert.Equal(0d, row.Lane.Opacity, precision: 2);
            Assert.False(row.Lane.IsHitTestVisible);

            row.Classes.Add("row-hover");
            Pump(window);
            Assert.Equal(1d, row.Lane.Opacity, precision: 2);
            Assert.True(row.Lane.IsHitTestVisible);

            row.Classes.Add("row-active");
            window.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                ["UnieditorBlockRowControlsLaneWidth"] = 60d,
                ["UnieditorBlockRowControlsTrailingGap"] = 6d,
                ["UnieditorGutterButtonSize"] = 26d,
                ["UnieditorBlockRowControlsActiveOpacity"] = 0.8d,
                ["UnieditorBlockRowControlsActiveBackgroundBrush"] = new SolidColorBrush(activeColor),
                ["UnieditorBlockRowControlsPinnedBackgroundBrush"] = new SolidColorBrush(pinnedColor),
                ["UnieditorBlockRowDropTargetBackgroundBrush"] = new SolidColorBrush(dropTargetColor),
            });
            Pump(window);

            Assert.Equal(60d, row.EffectiveLaneWidth, precision: 1);
            Assert.Equal(0.8d, row.Lane.Opacity, precision: 2);
            Assert.Equal(6d, row.Lane.Padding.Right, precision: 1);
            Assert.Equal(26d, row.PlusButton.Bounds.Width, precision: 1);
            Assert.Equal(activeColor, Assert.IsAssignableFrom<ISolidColorBrush>(row.Background).Color);
            var hostRect = RectIn(host, window);
            Assert.Equal(hostRect.Left, RectIn(content, window).Left, precision: 1);
            Assert.Equal(hostRect.Width, RectIn(content, window).Width, precision: 1);
            var plusRect = RectIn(row.PlusButton, window);
            var dragRect = RectIn(row.DragHandle, window);
            Assert.Equal(26d, plusRect.Width, precision: 1);
            Assert.Equal(26d, dragRect.Width, precision: 1);
            Assert.InRange(Math.Abs(dragRect.Right - RectIn(content, window).Left), 7d, 9d);

            row.Classes.Add("row-pinned");
            Pump(window);
            Assert.Equal(1d, row.Lane.Opacity, precision: 2);
            Assert.Equal(pinnedColor, Assert.IsAssignableFrom<ISolidColorBrush>(row.Background).Color);

            row.Classes.Add("row-drop-target");
            Pump(window);
            Assert.Equal(dropTargetColor, Assert.IsAssignableFrom<ISolidColorBrush>(row.Background).Color);

            row.Classes.Remove("row-active");
            row.Classes.Remove("row-hover");
            row.Classes.Remove("row-pinned");
            row.Classes.Remove("row-drop-target");
            Pump(window);
            Assert.Equal(0d, row.Lane.Opacity, precision: 2);
            Assert.False(row.Lane.IsHitTestVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void FocusWithinRevealsLaneControls()
    {
        var input = new TextBox { Height = 24, Text = "content" };
        var (window, _, row, _) = ShowRow(input, hostWidth: 180);
        try
        {
            Assert.Equal(0d, row.Lane.Opacity, precision: 2);
            input.Focus();
            Pump(window);

            Assert.Contains("focus-within", row.Classes);
            Assert.Equal(1d, row.Lane.Opacity, precision: 2);
            Assert.True(row.Lane.IsHitTestVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void LaneControlsKeepNonFocusableInteractionSemanticsAndHintState()
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.TextBlock(
                BlockTypes.Paragraph,
                "locked",
                BlockTestSupport.Attrs((AttributeKeys.ContentEditable, false))));
        var editor = BlockTestSupport.EditorAt(document, new NodePath(0), 0);
        try
        {
            var block = Assert.IsType<ParagraphBlockViewModel>(editor.Blocks[0]);
            var row = new BlockRow
            {
                Block = block,
                BlockContent = new Border { Height = 24 },
            };
            Assert.False(row.PlusButton.Focusable);
            Assert.False(row.DragHandle.Focusable);
            Assert.False(row.ContentEditableButton.Focusable);
            Assert.IsType<FlexPanel>(row.LaneControls);
            Assert.Equal(FlexDirection.Row, ((FlexPanel)row.LaneControls).Direction);
            Assert.Equal(3, row.LaneControls.Children.Count);
            Assert.Equal("plus", Assert.IsType<Icon>(row.PlusButton.Content).IconKey);
            Assert.Equal("pencil-off", Assert.IsType<Icon>(row.ContentEditableButton.Content).IconKey);
            Assert.Equal("drag-handle", Assert.IsType<Icon>(row.DragHandle.Content).IconKey);
            Assert.False(row.PlusButton.IsVisible);
            Assert.True(row.ContentEditableButton.IsVisible);
            Assert.Contains("contenteditable-off", row.Lane.Classes);
            var plusHint = Assert.IsType<TooltipHint>(ToolTip.GetTip(row.PlusButton));
            Assert.Equal("Click to add below", plusHint.Primary);
            var dragHint = Assert.IsType<TooltipHint>(ToolTip.GetTip(row.DragHandle));
            Assert.Equal("Editable: off", dragHint.Primary);
            Assert.Equal(
                TooltipHint.GutterPlusAccessibleName,
                AutomationProperties.GetName(row.PlusButton));
            Assert.Equal(
                TooltipHint.GutterContentEditableOffAccessibleName,
                AutomationProperties.GetName(row.DragHandle));
        }
        finally
        {
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void DropIndicatorAndHighlightStayRowLocalAndReadTokens()
    {
        var (window, host, row, content) = ShowRow(new Border { Height = 40 });
        try
        {
            var contentRect = RectIn(content, window);
            row.SetDropIndicator(true, before: true);
            Pump(window);
            Assert.True(row.IsDropIndicatorVisible);
            Assert.True(row.DropIndicatorBefore);
            Assert.Contains("row-drop-before", row.Classes);
            Assert.Contains("row-drop-target", row.Classes);
            var indicatorRect = RectIn(row.DropIndicator, window);
            Assert.Equal(contentRect.Left, indicatorRect.Left, precision: 1);
            Assert.Equal(contentRect.Width, indicatorRect.Width, precision: 1);
            Assert.Equal(contentRect.Top, indicatorRect.Top, precision: 1);
            Assert.Equal(2d, indicatorRect.Height, precision: 1);

            row.SetDropIndicator(true, before: false);
            Pump(window);
            Assert.Contains("row-drop-after", row.Classes);
            Assert.DoesNotContain("row-drop-before", row.Classes);
            indicatorRect = RectIn(row.DropIndicator, window);
            Assert.Equal(contentRect.Bottom - 2d, indicatorRect.Top, precision: 1);
            Assert.True(indicatorRect.Bottom <= contentRect.Bottom + 0.5d);

            window.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                ["UnieditorDropIndicatorThickness"] = 3d,
            });
            Pump(window);
            Assert.Equal(3d, RectIn(row.DropIndicator, window).Height, precision: 1);

            row.SetDropIndicator(false, before: false);
            Pump(window);
            Assert.False(row.IsDropIndicatorVisible);
            Assert.DoesNotContain("row-drop-target", row.Classes);
            Assert.DoesNotContain("row-drop-after", row.Classes);

            row.SetDropHighlight(true);
            Pump(window);
            Assert.True(row.DropHighlight.IsVisible);
            Assert.Contains("row-drop-highlight", row.Classes);
            var highlightRect = RectIn(row.DropHighlight, window);
            Assert.Equal(contentRect.Left, highlightRect.Left, precision: 1);
            Assert.Equal(contentRect.Top, highlightRect.Top, precision: 1);
            Assert.Equal(contentRect.Width, highlightRect.Width, precision: 1);
            Assert.Equal(contentRect.Height, highlightRect.Height, precision: 1);
            Assert.False(row.DropHighlight.IsHitTestVisible);

            row.SetDropHighlight(false);
            Pump(window);
            Assert.False(row.DropHighlight.IsVisible);
            Assert.DoesNotContain("row-drop-highlight", row.Classes);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void DropPlacementShowsCompactIndentedLineInsideRowWithoutPlaceholderOrGuide()
    {
        var (window, _, row, content) = ShowRow(new Border { Height = 40 });
        try
        {
            var contentRect = RectIn(content, window);
            row.SetDropPlacement(BlockDropIntent.Into, indentOffset: 32d, placeholderHeight: 44d);
            Pump(window);

            Assert.Equal(BlockDropIntent.Into, row.DropIntent);
            Assert.True(row.IsDropIndicatorVisible);
            Assert.False(row.IsDropPlaceholderVisible);
            Assert.False(row.IsDropGuideVisible);
            Assert.False(row.DropPlaceholder.IsVisible);
            Assert.False(row.DropGuide.IsVisible);
            Assert.False(row.DropIndicatorBefore);
            Assert.Contains("row-drop-into", row.Classes);
            Assert.Contains("row-drop-target", row.Classes);
            Assert.DoesNotContain("row-drop-before", row.Classes);
            Assert.DoesNotContain("row-drop-after", row.Classes);
            Assert.Equal(52d + 32d, row.DropIndentX, precision: 1);
            Assert.Equal(300d - 32d, row.DropWidth, precision: 1);

            var indicatorRect = RectIn(row.DropIndicator, window);
            Assert.Equal(contentRect.Left + 32d, indicatorRect.Left, precision: 1);
            Assert.Equal(contentRect.Width - 32d, indicatorRect.Width, precision: 1);
            Assert.Equal(contentRect.Bottom - 2d, indicatorRect.Top, precision: 1);
            Assert.Equal(2d, indicatorRect.Height, precision: 1);
            Assert.True(indicatorRect.Top >= contentRect.Top);
            Assert.True(indicatorRect.Bottom <= contentRect.Bottom + 0.5d);
            Assert.False(row.DropIndicator.IsHitTestVisible);

            window.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                ["UnieditorDropIndicatorBrush"] = new SolidColorBrush(Color.Parse("#FF00AAFF")),
                ["UnieditorDropIndicatorThickness"] = 3d,
            });
            Pump(window);
            Assert.Equal(
                Color.Parse("#FF00AAFF"),
                Assert.IsAssignableFrom<ISolidColorBrush>(row.DropIndicator.Background).Color);
            Assert.Equal(3d, RectIn(row.DropIndicator, window).Height, precision: 1);

            row.SetDropPlacement(BlockDropIntent.Before, indentOffset: 0d, placeholderHeight: 30d);
            Pump(window);
            indicatorRect = RectIn(row.DropIndicator, window);
            Assert.Equal(contentRect.Left, indicatorRect.Left, precision: 1);
            Assert.Equal(contentRect.Width, indicatorRect.Width, precision: 1);
            Assert.Equal(contentRect.Top, indicatorRect.Top, precision: 1);
            Assert.Equal(3d, indicatorRect.Height, precision: 1);
            Assert.False(row.IsDropPlaceholderVisible);
            Assert.False(row.IsDropGuideVisible);
            Assert.Contains("row-drop-before", row.Classes);
            Assert.DoesNotContain("row-drop-into", row.Classes);
            Assert.True(row.DropIndicatorBefore);

            row.SetDropPlacement(BlockDropIntent.After, indentOffset: 0d, placeholderHeight: 30d);
            Pump(window);
            indicatorRect = RectIn(row.DropIndicator, window);
            Assert.Equal(contentRect.Bottom - 3d, indicatorRect.Top, precision: 1);
            Assert.True(indicatorRect.Bottom <= contentRect.Bottom + 0.5d);
            Assert.False(row.IsDropPlaceholderVisible);
            Assert.False(row.IsDropGuideVisible);
            Assert.Contains("row-drop-after", row.Classes);
            Assert.DoesNotContain("row-drop-before", row.Classes);
            Assert.False(row.DropIndicatorBefore);

            row.SetDropPlacement(BlockDropIntent.None, indentOffset: 0d, placeholderHeight: 0d);
            Pump(window);
            Assert.Equal(BlockDropIntent.None, row.DropIntent);
            Assert.False(row.IsDropIndicatorVisible);
            Assert.False(row.IsDropPlaceholderVisible);
            Assert.False(row.IsDropGuideVisible);
            Assert.DoesNotContain("row-drop-target", row.Classes);
            Assert.DoesNotContain("row-drop-into", row.Classes);
            Assert.DoesNotContain("row-drop-after", row.Classes);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void RowSelectedHighlightCoversContentOnlyWithTokensAndNoLayoutShift()
    {
        var (window, host, row, content) = ShowRow(new Border { Height = 40 }, hostWidth: 360);
        try
        {
            var contentRect = RectIn(content, window);
            var hostRect = RectIn(host, window);
            var rowRect = RectIn(row, window);
            Assert.False(row.IsRowSelected);
            Assert.False(row.IsRowSelectionHighlightVisible);

            row.SetRowSelected(true);
            Pump(window);
            Assert.True(row.IsRowSelected);
            Assert.True(row.IsRowSelectionHighlightVisible);
            Assert.Contains("row-selected", row.Classes);
            Assert.Equal(contentRect, RectIn(content, window));
            Assert.Equal(hostRect, RectIn(host, window));
            Assert.Equal(rowRect, RectIn(row, window));

            var highlightRect = RectIn(row.RowSelectionHighlight, window);
            Assert.Equal(contentRect.Left, highlightRect.Left, precision: 1);
            Assert.Equal(contentRect.Top, highlightRect.Top, precision: 1);
            Assert.Equal(contentRect.Width, highlightRect.Width, precision: 1);
            Assert.Equal(contentRect.Height, highlightRect.Height, precision: 1);
            Assert.True(highlightRect.Left > rowRect.Left + 10d);
            Assert.False(row.RowSelectionHighlight.IsHitTestVisible);
            Assert.Contains("row-selection-highlight", row.RowSelectionHighlight.Classes);
            Assert.Contains("block-row-selection-highlight", row.RowSelectionHighlight.Classes);
            Assert.Equal(
                Color.Parse("#1F2383E2"),
                Assert.IsAssignableFrom<ISolidColorBrush>(row.RowSelectionHighlight.Background).Color);
            Assert.Equal(
                Color.Parse("#4D2383E2"),
                Assert.IsAssignableFrom<ISolidColorBrush>(row.RowSelectionHighlight.BorderBrush).Color);
            Assert.Equal(new Thickness(1), row.RowSelectionHighlight.BorderThickness);
            Assert.Equal(new CornerRadius(6), row.RowSelectionHighlight.CornerRadius);

            window.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                ["UnieditorBlockRowSelectedBackgroundBrush"] = new SolidColorBrush(Color.Parse("#3300AAFF")),
                ["UnieditorBlockRowSelectedBorderBrush"] = new SolidColorBrush(Color.Parse("#FF0055FF")),
                ["UnieditorBlockRowSelectedBorderThickness"] = new Thickness(2),
                ["UnieditorBlockRowSelectedCornerRadius"] = new CornerRadius(9),
                ["UnieditorBlockRowSelectedOpacity"] = 0.8d,
            });
            Pump(window);
            Assert.Equal(
                Color.Parse("#3300AAFF"),
                Assert.IsAssignableFrom<ISolidColorBrush>(row.RowSelectionHighlight.Background).Color);
            Assert.Equal(
                Color.Parse("#FF0055FF"),
                Assert.IsAssignableFrom<ISolidColorBrush>(row.RowSelectionHighlight.BorderBrush).Color);
            Assert.Equal(new Thickness(2), row.RowSelectionHighlight.BorderThickness);
            Assert.Equal(new CornerRadius(9), row.RowSelectionHighlight.CornerRadius);
            Assert.Equal(0.8d, row.RowSelectionHighlight.Opacity, precision: 2);
            Assert.Equal(contentRect, RectIn(content, window));

            row.SetRowSelected(false);
            Pump(window);
            Assert.False(row.IsRowSelected);
            Assert.False(row.IsRowSelectionHighlightVisible);
            Assert.DoesNotContain("row-selected", row.Classes);
        }
        finally
        {
            window.Close();
        }
    }
}

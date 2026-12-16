using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Unieditor.Avalonia.Controls;
using Unieditor.ViewModels.Presentation;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class RichTextLineLayoutTests
{
    [AvaloniaFact]
    public void DefaultsAreNeutralAndNotFocusable()
    {
        var line = new RichTextLine();

        Assert.False(line.Focusable);
        Assert.Null(line.Content);
        Assert.Equal(16d, line.FontSize);
        Assert.Equal(TextWrapping.Wrap, line.TextWrapping);
        Assert.Equal(FontWeight.Bold, line.BoldFontWeight);
        Assert.Equal(FontStyle.Italic, line.ItalicFontStyle);
        Assert.True(double.IsNaN(line.LineHeight));
        Assert.True(double.IsNaN(line.CodeFontSize));
        Assert.Equal(-1, line.SelectionStart);
        Assert.Equal(-1, line.SelectionEnd);
        Assert.Equal(-1, line.CaretOffset);
        Assert.Equal(-1, line.CompositionStart);
        Assert.Equal(0, line.CompositionLength);
        Assert.Equal(1.5d, line.CaretWidth);
        Assert.False(line.HasCaret);
        Assert.Equal(0, line.LogicalLength);
        Assert.False(line.HasLayout);
    }
}

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Unieditor.Avalonia.Controls;
using Unieditor.Core.Documents;
using Unieditor.ViewModels;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class EditorSurfaceRenderTests
{
    [AvaloniaFact]
    public void SurfaceRendersComplexDocumentFrame()
    {
        var editor = BlockTestSupport.EditorAt(
            BlockTestSupport.CreateComplexDocument(),
            new NodePath(0),
            4);
        var window = TestThemeSupport.ShowEditor(editor);
        try
        {
            var surface = Assert.IsType<EditorSurface>(window.Content);
            Assert.True(surface.EnumerateRealizedLines().Any());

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
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}

using System.ComponentModel;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Styling;
using Avalonia.Threading;
using Unieditor.Avalonia.Controls;
using Unieditor.ViewModels.Menus;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class IconTests
{
    private static readonly string[] RequiredKeys =
    [
        "text",
        "heading1",
        "heading2",
        "heading3",
        "bulleted",
        "numbered",
        "todo",
        "quote",
        "divider",
        "callout",
        "code",
        "math",
        "columns2",
        "columns3",
        "plus",
        "drag-handle",
        "more-horizontal",
        "chevron-down",
        "chevron-right",
        "close",
        "search",
        "bold",
        "italic",
        "underline",
        "strikethrough",
        "code-inline",
        "link",
        "turn-into",
        "duplicate",
        "trash",
        "move-up",
        "move-down",
        "move",
        "copy",
        "insert-above",
        "insert-below",
        "color",
        "check",
        "reset",
    ];

    public static TheoryData<string> RequiredKeysData
    {
        get
        {
            var data = new TheoryData<string>();
            foreach (var key in RequiredKeys)
            {
                data.Add(key);
            }

            return data;
        }
    }

    [AvaloniaFact]
    public void EveryRequiredAndCatalogKeyResolves()
    {
        var catalogKeys = BlockMenuCatalog.CreateDefault()
            .Concat(BlockMenuCatalog.CreateTurnInto())
            .Select(item => item.IconKey)
            .Distinct()
            .ToList();
        Assert.All(catalogKeys, key => Assert.Contains(key, RequiredKeys));

        var icons = new List<(string Key, Icon Icon)>();
        var panel = new StackPanel { Spacing = 2 };
        foreach (var key in RequiredKeys)
        {
            var icon = new Icon { IconKey = key, Foreground = Brushes.Black };
            icons.Add((key, icon));
            panel.Children.Add(icon);
        }

        var window = new Window
        {
            Width = 300,
            Height = 900,
            RequestedThemeVariant = ThemeVariant.Light,
            Content = panel,
        };
        TestThemeSupport.ApplyTheme(window);
        window.Show();
        try
        {
            window.UpdateLayout();
            foreach (var (key, icon) in icons)
            {
                Assert.True(
                    icon.ResolvedGeometry is not null || icon.ResolvedGlyph is not null,
                    $"Icon key '{key}' did not resolve.");
                Assert.NotEqual(
                    icon.ResolvedGeometry is not null,
                    icon.ResolvedGlyph is not null);
            }

            var byKey = icons.ToDictionary(pair => pair.Key, pair => pair.Icon);
            Assert.NotNull(byKey["plus"].ResolvedGeometry);
            Assert.Equal("H1", byKey["heading1"].ResolvedGlyph);
            Assert.Equal("B", byKey["bold"].ResolvedGlyph);
            Assert.Equal("</>", byKey["code-inline"].ResolvedGlyph);
            Assert.Equal("DragHandle", byKey["drag-handle"].NormalizedIconKey);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(RequiredKeysData))]
    public void EachRequiredKeyResolvesIndividually(string key)
    {
        var icon = new Icon { IconKey = key, Foreground = Brushes.Black };
        var window = ShowIcon(icon);
        try
        {
            Assert.True(icon.ResolvedGeometry is not null || icon.ResolvedGlyph is not null);
            Assert.True(icon.Bounds.Width > 0);
            Assert.True(icon.Bounds.Height > 0);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void NormalizeKeyAndResourceKeyHelpersAreSemantic()
    {
        Assert.Equal("DragHandle", Icon.NormalizeKey("drag-handle"));
        Assert.Equal("DragHandle", Icon.NormalizeKey("drag_handle"));
        Assert.Equal("DragHandle", Icon.NormalizeKey("DragHandle"));
        Assert.Equal("Heading1", Icon.NormalizeKey("heading1"));
        Assert.Null(Icon.NormalizeKey(" "));
        Assert.Null(Icon.NormalizeKey("---"));
        Assert.Equal("UnieditorIconPlus", Icon.GeometryResourceKey("plus"));
        Assert.Equal("UnieditorIconDragHandle", Icon.GeometryResourceKey("drag-handle"));
        Assert.Equal("UnieditorIconGlyphBold", Icon.GlyphResourceKey("bold"));
        Assert.Throws<ArgumentException>(() => Icon.GeometryResourceKey("---"));
    }

    [AvaloniaFact]
    public void SizeAndForegroundDriveMeasureAndRenderedPixels()
    {
        var small = new Icon
        {
            IconKey = "plus",
            Size = 18,
            Foreground = new ImmutableSolidColorBrush(Colors.Red),
        };
        var smallInk = 0;
        var smallWindow = ShowIcon(small);
        try
        {
            Assert.Equal(18d, small.DesiredSize.Width);
            Assert.Equal(18d, small.DesiredSize.Height);
            Assert.Equal(18d, small.Bounds.Width);
            Assert.Equal(18d, small.Bounds.Height);
            var smallPixels = CapturePixels(smallWindow);
            smallInk = CountInkPixels(smallPixels);
            Assert.True(smallInk > 0);
        }
        finally
        {
            smallWindow.Close();
        }

        var large = new Icon
        {
            IconKey = "plus",
            Size = 36,
            Foreground = new ImmutableSolidColorBrush(Colors.Red),
        };
        var largeWindow = ShowIcon(large, size: 80);
        try
        {
            Assert.Equal(36d, large.DesiredSize.Width);
            Assert.Equal(36d, large.DesiredSize.Height);
            Assert.Equal(36d, large.Bounds.Width);
            Assert.Equal(36d, large.Bounds.Height);
            var largePixels = CapturePixels(largeWindow);
            var largeInk = CountInkPixels(largePixels);
            Assert.True(largeInk > smallInk);
        }
        finally
        {
            largeWindow.Close();
        }

        var blue = new Icon
        {
            IconKey = "plus",
            Size = 18,
            Foreground = new ImmutableSolidColorBrush(Colors.Blue),
        };
        var bluePixels = RenderIconPixels(blue, 80);
        var redPixels = RenderIconPixels(
            new Icon
            {
                IconKey = "plus",
                Size = 18,
                Foreground = new ImmutableSolidColorBrush(Colors.Red),
            },
            80);
        Assert.False(redPixels.SequenceEqual(bluePixels));
        Assert.True(CountInkPixels(bluePixels) > 0);
    }

    [AvaloniaFact]
    public void GlyphFallbackRendersVisibleInkAtRequestedSize()
    {
        var glyph = new Icon
        {
            IconKey = "bold",
            Size = 24,
            Foreground = Brushes.Black,
        };
        var window = ShowIcon(glyph, size: 100);
        try
        {
            Assert.Equal("B", glyph.ResolvedGlyph);
            Assert.Null(glyph.ResolvedGeometry);
            window.UpdateLayout();
            Assert.Equal(24d, glyph.Bounds.Width);
            Assert.Equal(24d, glyph.Bounds.Height);
            var pixels = CapturePixels(window);
            Assert.True(CountInkPixels(pixels) > 0);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void UnknownOrEmptyKeyRendersNothingAndDoesNotThrow()
    {
        var icon = new Icon
        {
            IconKey = "not-a-real-icon",
            Foreground = Brushes.Red,
        };
        var window = ShowIcon(icon);
        try
        {
            Assert.Null(icon.ResolvedGeometry);
            Assert.Null(icon.ResolvedGlyph);
            var pixels = CapturePixels(window);
            Assert.Equal(0, CountInkPixels(pixels));

            icon.IconKey = null;
            window.UpdateLayout();
            Assert.Null(icon.ResolvedGeometry);
            Assert.Null(icon.ResolvedGlyph);

            icon.IconKey = "check";
            window.UpdateLayout();
            Assert.NotNull(icon.ResolvedGeometry);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void IconKeyBindingUpdatesResolutionAndDataContextChanges()
    {
        var model = new IconBindingModel { IconKey = "plus" };
        var icon = new Icon { Foreground = Brushes.Black };
        icon.Bind(Icon.IconKeyProperty, new Binding(nameof(IconBindingModel.IconKey)));
        icon.DataContext = model;
        var window = ShowIcon(icon);
        try
        {
            Assert.NotNull(icon.ResolvedGeometry);
            Assert.Equal("Plus", icon.NormalizedIconKey);

            model.IconKey = "heading2";
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Equal("H2", icon.ResolvedGlyph);
            Assert.Equal("Heading2", icon.NormalizedIconKey);

            icon.DataContext = new IconBindingModel { IconKey = "close" };
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Equal("Close", icon.NormalizedIconKey);
            Assert.NotNull(icon.ResolvedGeometry);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ResourceOverridesReplaceGeometryAndGlyphAtRuntime()
    {
        var icon = new Icon
        {
            IconKey = "plus",
            Foreground = Brushes.Black,
        };
        var window = ShowIcon(icon);
        try
        {
            var originalGeometry = icon.ResolvedGeometry;
            Assert.NotNull(originalGeometry);
            var before = CapturePixels(window);

            var custom = StreamGeometry.Parse("M4 4h16v16H4z");
            var overrides = new ResourceDictionary
            {
                ["UnieditorIconPlus"] = custom,
            };
            window.Resources.MergedDictionaries.Add(overrides);
            window.UpdateLayout();

            Assert.Same(custom, icon.ResolvedGeometry);
            var after = CapturePixels(window);
            Assert.False(before.SequenceEqual(after));

            icon.IconKey = "bold";
            window.UpdateLayout();
            Assert.Equal("B", icon.ResolvedGlyph);

            var glyphOverrides = new ResourceDictionary
            {
                ["UnieditorIconGlyphBold"] = "X",
            };
            window.Resources.MergedDictionaries.Add(glyphOverrides);
            window.UpdateLayout();
            Assert.Equal("X", icon.ResolvedGlyph);

            glyphOverrides["UnieditorIconGlyphBold"] = "Y";
            window.UpdateLayout();
            Assert.Equal("Y", icon.ResolvedGlyph);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void PreconfiguredResourceOverrideWinsBeforeShowAndShortAliasWorks()
    {
        var custom = StreamGeometry.Parse("M5 5h14v14H5z");
        var overrides = new ResourceDictionary
        {
            ["UnedIconPlus"] = custom,
        };
        var icon = new Icon { IconKey = "plus", Foreground = Brushes.Black };
        var window = ShowIcon(icon, overrides: overrides);
        try
        {
            Assert.Same(custom, icon.ResolvedGeometry);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ForegroundInheritsFromParentControlWhenNotSetLocally()
    {
        var icon = new Icon { IconKey = "plus" };
        var parent = new ContentControl
        {
            Foreground = new ImmutableSolidColorBrush(Colors.Red),
            Content = icon,
            Width = 40,
            Height = 40,
        };
        var window = new Window
        {
            Width = 80,
            Height = 80,
            RequestedThemeVariant = ThemeVariant.Light,
            Content = parent,
        };
        TestThemeSupport.ApplyTheme(window);
        window.Show();
        try
        {
            window.UpdateLayout();
            var brush = Assert.IsAssignableFrom<ISolidColorBrush>(icon.Foreground);
            Assert.Equal(Colors.Red, brush.Color);
            Assert.NotNull(icon.ResolvedGeometry);
        }
        finally
        {
            window.Close();
        }
    }

    private static Window ShowIcon(
        Icon icon,
        double size = 60,
        ResourceDictionary? overrides = null)
    {
        var canvas = new Canvas
        {
            Width = size,
            Height = size,
            Background = Brushes.White,
        };
        canvas.Children.Add(icon);
        var window = new Window
        {
            Width = size,
            Height = size,
            RequestedThemeVariant = ThemeVariant.Light,
            Content = canvas,
        };
        TestThemeSupport.ApplyTheme(window, overrides);
        window.Show();
        window.UpdateLayout();
        return window;
    }

    private static byte[] RenderIconPixels(Icon icon, double size)
    {
        var window = ShowIcon(icon, size);
        try
        {
            return CapturePixels(window);
        }
        finally
        {
            window.Close();
        }
    }

    private static byte[] CapturePixels(Window window)
    {
        window.UpdateLayout();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        try
        {
            var width = frame.PixelSize.Width;
            var height = frame.PixelSize.Height;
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

            return pixels;
        }
        finally
        {
            frame.Dispose();
        }
    }

    private static int CountInkPixels(byte[] pixels)
    {
        var count = 0;
        for (var index = 0; index + 3 < pixels.Length; index += 4)
        {
            if (pixels[index + 3] > 0 &&
                (pixels[index] < 245 || pixels[index + 1] < 245 || pixels[index + 2] < 245))
            {
                count++;
            }
        }

        return count;
    }

    private sealed class IconBindingModel : INotifyPropertyChanged
    {
        private string? _iconKey;

        public event PropertyChangedEventHandler? PropertyChanged;

        public string? IconKey
        {
            get => _iconKey;
            set
            {
                if (_iconKey == value)
                {
                    return;
                }

                _iconKey = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IconKey)));
            }
        }
    }
}

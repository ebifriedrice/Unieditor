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
        "table",
        "table-header-row",
        "table-header-column",
        "arrow-left",
        "arrow-right",
        "circle-x",
        "fit-to-width",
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
        "pencil",
        "pencil-off",
        "copy",
        "insert-above",
        "insert-below",
        "color",
        "check",
        "reset",
        "maximize",
        "minimize",
        "highlight",
        "text-color",
        "align-left",
        "align-center",
        "align-right",
        "palette",
        "image",
        "file",
        "file-text",
        "upload",
        "external-link",
        "play",
        "pause",
        "volume",
        "volume-x",
        "emoji",
        "indent-increase",
        "indent-decrease",
        "undo",
        "redo",
        "keyboard",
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

    public static TheoryData<string> LetterformKeysData => new()
    {
        "heading1",
        "heading2",
        "heading3",
        "numbered",
        "bold",
        "italic",
        "underline",
        "strikethrough",
        "code-inline",
    };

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
            Height = 1200,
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
                    icon.ResolvedGeometry is not null,
                    $"Icon key '{key}' did not resolve geometry.");
                var bounds = icon.ResolvedGeometry!.Bounds;
                Assert.True(
                    bounds.Width > 0d || bounds.Height > 0d,
                    $"Icon key '{key}' resolved an empty geometry.");
                Assert.True(
                    bounds.X >= 0d &&
                    bounds.Y >= 0d &&
                    bounds.Right <= Icon.ViewBoxSize &&
                    bounds.Bottom <= Icon.ViewBoxSize,
                    $"Icon key '{key}' geometry {bounds} falls outside the {Icon.ViewBoxSize}-unit view box.");
                Assert.True(
                    Icon.TryGetLucideIconName(key, out var expectedName),
                    $"Icon key '{key}' is missing from the central Lucide mapping.");
                Assert.Equal(expectedName, icon.ResolvedLucideIconName);
                Assert.True(
                    window.TryFindResource(Icon.GeometryResourceKey(key), out var resource) &&
                    resource is Geometry,
                    $"Icon key '{key}' is missing its geometry resource.");
            }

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

            var byKey = icons.ToDictionary(pair => pair.Key, pair => pair.Icon);
            Assert.Equal("plus", byKey["plus"].ResolvedLucideIconName);
            Assert.Equal("heading-1", byKey["heading1"].ResolvedLucideIconName);
            Assert.Equal("letter-b", byKey["bold"].ResolvedLucideIconName);
            Assert.Equal("strikethrough", byKey["strikethrough"].ResolvedLucideIconName);
            Assert.Equal("list-ordered", byKey["numbered"].ResolvedLucideIconName);
            Assert.Equal("code", byKey["code-inline"].ResolvedLucideIconName);
            Assert.Equal("image", byKey["image"].ResolvedLucideIconName);
            Assert.Equal("smile", byKey["emoji"].ResolvedLucideIconName);
            Assert.Equal("DragHandle", byKey["drag-handle"].NormalizedIconKey);
            Assert.Equal("arrow-left", byKey["arrow-left"].ResolvedLucideIconName);
            Assert.Equal("arrow-right", byKey["arrow-right"].ResolvedLucideIconName);
            Assert.Equal("circle-x", byKey["circle-x"].ResolvedLucideIconName);
            Assert.Equal("move-horizontal", byKey["fit-to-width"].ResolvedLucideIconName);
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
            Assert.NotNull(icon.ResolvedGeometry);
            Assert.True(Icon.TryGetLucideIconName(key, out var expectedName));
            Assert.Equal(expectedName, icon.ResolvedLucideIconName);
            Assert.True(icon.Bounds.Width > 0);
            Assert.True(icon.Bounds.Height > 0);
            var pixels = CapturePixels(window);
            Assert.True(CountInkPixels(pixels) > 0, $"Icon key '{key}' rendered no ink.");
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
        Assert.Equal("UnieditorIconHeading1", Icon.GeometryResourceKey("heading1"));
        Assert.Throws<ArgumentException>(() => Icon.GeometryResourceKey("---"));
        Assert.True(Icon.TryGetLucideIconName("plus", out var plusName));
        Assert.Equal("plus", plusName);
        Assert.True(Icon.TryGetLucideIconName("drag-handle", out var dragHandleName));
        Assert.Equal("grip-vertical", dragHandleName);
        Assert.False(Icon.TryGetLucideIconName("not-a-real-icon", out _));
        Assert.Equal(24d, Icon.ViewBoxSize);
        Assert.Equal(2d, Icon.StrokeThickness);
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

    [AvaloniaTheory]
    [MemberData(nameof(LetterformKeysData))]
    public void LetterformLucideIconsRenderVisibleInkAtRequestedSize(string key)
    {
        var icon = new Icon
        {
            IconKey = key,
            Size = 24,
            Foreground = Brushes.Black,
        };
        var window = ShowIcon(icon, size: 100);
        try
        {
            Assert.NotNull(icon.ResolvedGeometry);
            Assert.True(Icon.TryGetLucideIconName(key, out var expectedName));
            Assert.Equal(expectedName, icon.ResolvedLucideIconName);
            window.UpdateLayout();
            Assert.Equal(24d, icon.Bounds.Width);
            Assert.Equal(24d, icon.Bounds.Height);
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
            Assert.Null(icon.ResolvedLucideIconName);
            var pixels = CapturePixels(window);
            Assert.Equal(0, CountInkPixels(pixels));

            icon.IconKey = null;
            window.UpdateLayout();
            Assert.Null(icon.ResolvedGeometry);
            Assert.Null(icon.ResolvedLucideIconName);

            icon.IconKey = "check";
            window.UpdateLayout();
            Assert.NotNull(icon.ResolvedGeometry);
            Assert.Equal("check", icon.ResolvedLucideIconName);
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
            Assert.Equal("plus", icon.ResolvedLucideIconName);
            Assert.Equal("Plus", icon.NormalizedIconKey);

            model.IconKey = "heading2";
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.NotNull(icon.ResolvedGeometry);
            Assert.Equal("heading-2", icon.ResolvedLucideIconName);
            Assert.Equal("Heading2", icon.NormalizedIconKey);

            icon.DataContext = new IconBindingModel { IconKey = "close" };
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Assert.Equal("Close", icon.NormalizedIconKey);
            Assert.Equal("x", icon.ResolvedLucideIconName);
            Assert.NotNull(icon.ResolvedGeometry);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ResourceOverridesReplaceGeometryAtRuntime()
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

            var replacement = StreamGeometry.Parse("M5 5h14v14H5z");
            overrides["UnieditorIconPlus"] = replacement;
            window.UpdateLayout();
            Assert.Same(replacement, icon.ResolvedGeometry);

            icon.IconKey = "bold";
            window.UpdateLayout();
            Assert.NotNull(icon.ResolvedGeometry);
            Assert.Equal("letter-b", icon.ResolvedLucideIconName);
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
            Assert.Equal("plus", icon.ResolvedLucideIconName);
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
            Assert.Equal("plus", icon.ResolvedLucideIconName);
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

using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Views;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class EmojiPickerViewTests
{
    private static void Pump(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static Window ShowPicker(EmojiPickerView picker, double width = 411, double height = 800)
    {
        var window = new Window
        {
            Width = width,
            Height = height,
            RequestedThemeVariant = ThemeVariant.Light,
        };
        TestThemeSupport.ApplyTheme(window);
        window.Content = picker;
        window.Show();
        Pump(window);
        return window;
    }

    private static void ClickButton(Button button, Window window)
    {
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Pump(window);
    }

    private static Button OptionButton(EmojiPickerView picker, string emoji)
    {
        return Assert.Single(
            picker.EmojiPanel.Children.OfType<Button>(),
            button => Equals(button.Content, emoji));
    }

    private static int CountColoredPixels(WriteableBitmap frame, Rect area)
    {
        using var buffer = frame.Lock();
        var left = Math.Clamp((int)Math.Floor(area.X), 0, buffer.Size.Width);
        var top = Math.Clamp((int)Math.Floor(area.Y), 0, buffer.Size.Height);
        var right = Math.Clamp((int)Math.Ceiling(area.Right), left, buffer.Size.Width);
        var bottom = Math.Clamp((int)Math.Ceiling(area.Bottom), top, buffer.Size.Height);
        var row = new byte[buffer.RowBytes];
        var colored = 0;
        for (var y = top; y < bottom; y++)
        {
            Marshal.Copy(buffer.Address + y * buffer.RowBytes, row, 0, row.Length);
            for (var x = left; x < right; x++)
            {
                var offset = x * 4;
                byte b = row[offset];
                byte g = row[offset + 1];
                byte r = row[offset + 2];
                byte a = row[offset + 3];
                if (a > 0 &&
                    (Math.Abs(r - g) > 25 || Math.Abs(g - b) > 25 || Math.Abs(r - b) > 25))
                {
                    colored++;
                }
            }
        }

        return colored;
    }

    [AvaloniaFact]
    public void CatalogProvidesRichNamedOptionsAcrossCommonCategories()
    {
        var options = EmojiPickerView.AllOptions;
        Assert.InRange(options.Count, 80, 120);
        Assert.Equal(options.Count, EmojiPickerView.AllEmojis.Count);
        Assert.Equal(options.Count, options.Select(option => option.Emoji).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(options.Count, options.Select(option => option.Name).Distinct(StringComparer.Ordinal).Count());
        var categories = options.GroupBy(option => option.Category, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        foreach (var expected in new[] { "faces", "work", "objects", "nature", "symbols" })
        {
            Assert.True(categories.TryGetValue(expected, out var count), $"missing category {expected}");
            Assert.True(count >= 15, $"category {expected} only has {count} options");
        }

        Assert.All(options, option =>
        {
            Assert.False(string.IsNullOrWhiteSpace(option.Emoji));
            Assert.False(string.IsNullOrWhiteSpace(option.Name));
            Assert.False(string.IsNullOrWhiteSpace(option.Keywords));
            Assert.True(option.Matches(option.Name));
            Assert.True(option.Matches(option.Emoji));
        });

        var picker = new EmojiPickerView();
        var window = ShowPicker(picker);
        try
        {
            var buttons = picker.EmojiPanel.Children.OfType<Button>().ToList();
            Assert.Equal(options.Count, buttons.Count);
            Assert.Equal(options.Count, picker.FilteredOptions.Count);
            Assert.True(picker.Bounds.Width > 0);
            Assert.True(picker.Bounds.Width <= 411d + 0.5d);
            Assert.Equal(EmojiPickerView.AllOptions.Count, buttons.Count(button => button.IsVisible));
            Assert.All(picker.EmojiPanel.Children.OfType<Button>(), button =>
            {
                var option = Assert.IsType<EmojiOption>(button.Tag);
                Assert.Equal(option.Emoji, Assert.IsType<string>(button.Content));
                Assert.Contains("emoji-option", button.Classes);
                Assert.Equal($"{option.Name} emoji", AutomationProperties.GetName(button));
                Assert.Equal(option.Category, AutomationProperties.GetHelpText(button));
                Assert.Equal(option.Name, ToolTip.GetTip(button));
                Assert.Contains("Noto Color Emoji", button.FontFamily.Name);
            });

            var remove = Assert.Single(
                picker.GetVisualDescendants().OfType<Button>(),
                button => button.Classes.Contains("emoji-remove-button"));
            Assert.Equal("Remove", remove.Content);
            Assert.Equal("Remove icon", AutomationProperties.GetName(remove));
            Assert.True(remove.IsVisible);
            var search = Assert.Single(
                picker.GetVisualDescendants().OfType<TextBox>(),
                box => box.Classes.Contains("emoji-search"));
            Assert.Equal("Search emoji", search.PlaceholderText);
            Assert.Equal("Search emoji", AutomationProperties.GetName(search));
            Assert.Equal(32d, search.Height);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void SearchFiltersByNameKeywordsAndCategoryAndRestoresAllOptions()
    {
        var picker = new EmojiPickerView();
        var window = ShowPicker(picker);
        try
        {
            var allCount = EmojiPickerView.AllOptions.Count;
            Assert.Equal(allCount, picker.FilteredOptions.Count);

            picker.SearchBox.Text = "heart";
            Pump(window);
            var hearts = picker.FilteredOptions;
            Assert.Contains(hearts, option => option.Emoji == "❤️");
            Assert.Contains(hearts, option => option.Emoji == "😍");
            Assert.All(hearts, option => Assert.Contains("heart", option.SearchText, StringComparison.OrdinalIgnoreCase));
            var heartButtons = picker.EmojiPanel.Children.OfType<Button>()
                .Where(button => button.Classes.Contains("emoji-option"))
                .ToList();
            Assert.Equal(hearts.Count, heartButtons.Count(button => button.IsVisible));
            Assert.False(OptionButton(picker, "📝").IsVisible);
            Assert.False(picker.NoResultsLabel.IsVisible);

            picker.SearchBox.Text = "work";
            Pump(window);
            Assert.True(picker.FilteredOptions.Count >= 20);
            Assert.All(picker.FilteredOptions, option => Assert.Equal("work", option.Category));
            Assert.Contains(picker.FilteredOptions, option => option.Emoji == "📝");
            Assert.Contains(picker.FilteredOptions, option => option.Emoji == "💼");

            picker.SearchBox.Text = "hot flame";
            Pump(window);
            var fire = Assert.Single(picker.FilteredOptions);
            Assert.Equal("🔥", fire.Emoji);
            Assert.True(OptionButton(picker, "🔥").IsVisible);
            Assert.False(OptionButton(picker, "💡").IsVisible);

            picker.SearchBox.Text = "zzzz";
            Pump(window);
            Assert.Empty(picker.FilteredOptions);
            Assert.True(picker.NoResultsLabel.IsVisible);
            Assert.False(picker.FilteredOptions.Count > 0);
            Assert.All(
                picker.EmojiPanel.Children.OfType<Button>(),
                button => Assert.False(button.IsVisible));
            var remove = Assert.Single(
                picker.GetVisualDescendants().OfType<Button>(),
                button => button.Classes.Contains("emoji-remove-button"));
            Assert.True(remove.IsVisible);

            picker.ApplyFilter("moon");
            Pump(window);
            Assert.Equal("moon", picker.SearchBox.Text);
            Assert.Contains(picker.FilteredOptions, option => option.Emoji == "🌙");
            Assert.False(picker.NoResultsLabel.IsVisible);

            picker.ResetFilter();
            Pump(window);
            Assert.Equal(string.Empty, picker.SearchBox.Text);
            Assert.Equal(allCount, picker.FilteredOptions.Count);
            Assert.False(picker.NoResultsLabel.IsVisible);
            Assert.All(
                picker.EmojiPanel.Children.OfType<Button>(),
                button => Assert.True(button.IsVisible));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void SelectingEmojiAndActivatingRemoveRaiseEvents()
    {
        var picker = new EmojiPickerView();
        var window = ShowPicker(picker);
        try
        {
            var events = new List<string?>();
            picker.EmojiSelected += (_, args) => events.Add(args.Emoji);

            ClickButton(OptionButton(picker, "🚀"), window);
            ClickButton(OptionButton(picker, "📝"), window);
            var remove = Assert.Single(
                picker.GetVisualDescendants().OfType<Button>(),
                button => button.Classes.Contains("emoji-remove-button"));
            ClickButton(remove, window);

            Assert.Equal(["🚀", "📝", null], events);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void PickerRendersColorEmojiWithBundledFontAndCapturesFrame()
    {
        var picker = new EmojiPickerView();
        var window = ShowPicker(picker);
        try
        {
            var button = OptionButton(picker, "😀");
            Assert.Contains("Noto Color Emoji", button.FontFamily.Name);
            Assert.NotNull(button.FontFamily.Key);
            Assert.Contains(
                "NotoColorEmoji.ttf",
                button.FontFamily.Key.Source.ToString(),
                StringComparison.Ordinal);
            var origin = button.TranslatePoint(default, window);
            Assert.NotNull(origin);
            var area = new Rect(origin.Value, button.Bounds.Size);

            var frame = window.CaptureRenderedFrame();
            Assert.NotNull(frame);
            try
            {
                Assert.True(frame.PixelSize.Width > 0);
                Assert.True(frame.PixelSize.Height > 0);
                var colored = CountColoredPixels(frame, area);
                Assert.True(colored > 20, $"expected colored emoji pixels, found {colored} in {area}");
            }
            finally
            {
                frame.Dispose();
            }
        }
        finally
        {
            window.Close();
        }
    }
}

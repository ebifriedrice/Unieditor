using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Themes;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Demo;
using Unieditor.Demo.Themes;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class DemoIntegrationTests
{
    private static readonly Uri LibraryBaseUri = new("avares://Unieditor.Avalonia/");
    private static readonly Uri DemoBaseUri = new("avares://Unieditor.Demo/");

    private static Window ShowMainView(MainView view, double width = 960, double height = 720)
    {
        var window = new Window
        {
            Width = width,
            Height = height,
            RequestedThemeVariant = ThemeVariant.Light,
        };
        window.Resources.MergedDictionaries.Add(new UnieditorTheme());
        window.Resources.MergedDictionaries.Add(new DemoBrand());
        window.Styles.Add(new FluentTheme());
        window.Styles.Add(new StyleInclude(LibraryBaseUri)
        {
            Source = new Uri("avares://Unieditor.Avalonia/Themes/UnieditorControls.axaml"),
        });
        window.Styles.Add(new StyleInclude(LibraryBaseUri)
        {
            Source = new Uri("avares://Unieditor.Avalonia/Themes/UnieditorBlockStyles.axaml"),
        });
        window.Styles.Add(new StyleInclude(LibraryBaseUri)
        {
            Source = new Uri("avares://Unieditor.Avalonia/Themes/UnieditorToolbarStyles.axaml"),
        });
        window.Styles.Add(new StyleInclude(DemoBaseUri)
        {
            Source = new Uri("avares://Unieditor.Demo/Themes/DemoStyles.axaml"),
        });
        window.Content = view;
        window.Show();
        window.UpdateLayout();
        return window;
    }

    [AvaloniaFact]
    public void MainViewShowsSampleDocumentAndAcceptsTyping()
    {
        var view = new MainView();
        var window = ShowMainView(view);
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var model = Assert.IsType<DemoViewModel>(view.DataContext);
            var editorView = view.GetVisualDescendants().OfType<UnieditorView>().Single();
            Assert.Same(model.Editor, editorView.Editor);
            Assert.NotNull(model.Editor.Selection);
            Assert.True(model.Editor.Selection.IsCollapsed);
            Assert.Equal(new NodePath(0), model.Editor.Selection.Start.Path);
            Assert.Equal(0, model.Editor.Selection.Start.Offset);

            var blocks = model.Editor.Blocks;
            Assert.Equal(13, blocks.Count);
            Assert.Equal(14, model.Editor.EnumerateBlocks().Count());
            Assert.Equal(
                [
                    BlockTypes.Heading,
                    BlockTypes.Paragraph,
                    BlockTypes.Heading,
                    BlockTypes.BulletedList,
                    BlockTypes.NumberedList,
                    BlockTypes.NumberedList,
                    BlockTypes.TodoList,
                    BlockTypes.TodoList,
                    BlockTypes.Quote,
                    BlockTypes.Divider,
                    BlockTypes.Heading,
                    BlockTypes.Paragraph,
                    BlockTypes.Paragraph,
                ],
                blocks.Select(block => block.Type));
            Assert.Single(blocks[3].Children);

            Assert.True(editorView.Surface.IsFocused);
            InputTestSupport.TypeText(window, "Hello ");
            window.UpdateLayout();

            Assert.Equal("Hello Unieditor Demo", InputTestSupport.TextOf(model.Editor, 0));

            model.Editor.SetSelection(DocumentSelection.Create(new NodePath(0), 0, 5));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.True(model.Editor.Toolbar.IsVisible);
            Assert.True(editorView.ToolbarView.IsVisible);
            Assert.True(editorView.ToolbarOverlay.IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void MainViewHostBarWrapsInsideNarrowPhoneWidth()
    {
        var view = new MainView();
        var window = ShowMainView(view, width: 360, height: 640);
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var hostBar = view.GetVisualDescendants().OfType<WrapPanel>()
                .Single(panel => panel.Classes.Contains("host-bar-row"));
            Assert.InRange(hostBar.Bounds.Width, 0d, 360.5d);
            Assert.True(hostBar.Bounds.Height > 40d);
            Assert.All(hostBar.Children, child => Assert.True(child.Bounds.Right <= hostBar.Bounds.Width + 0.5d));
            var editorView = view.GetVisualDescendants().OfType<UnieditorView>().Single();
            Assert.True(editorView.Bounds.Width <= 360.5d);
            Assert.True(editorView.Bounds.Height > 0d);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void DemoViewModelResetsNewSavesAndLoadsDocuments()
    {
        var model = new DemoViewModel();
        try
        {
            Assert.Equal(13, model.Editor.Blocks.Count);
            var json = model.SaveJson();
            Assert.Contains("\"document\"", json);
            Assert.Contains("Unieditor Demo", json);

            model.NewDocument();
            Assert.Single(model.Editor.Blocks);
            Assert.Contains("New", model.Status);

            model.ResetSample();
            Assert.Equal(13, model.Editor.Blocks.Count);
            Assert.Contains("restored", model.Status);

            Assert.False(model.LoadJson("not json"));
            Assert.Contains("Could not open JSON", model.Status);

            var loaded = model.LoadJson(json);
            Assert.True(loaded);
            Assert.Contains("Opened", model.Status);
            Assert.Equal(13, model.Editor.Blocks.Count);
            Assert.Equal("Unieditor Demo", InputTestSupport.TextOf(model.Editor, 0));
        }
        finally
        {
            model.Dispose();
        }
    }
}

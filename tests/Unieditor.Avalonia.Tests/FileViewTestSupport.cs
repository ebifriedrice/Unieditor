#pragma warning disable xUnit1051
using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Services;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Files;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

internal sealed class TempAttachmentStore : IDisposable
{
    public TempAttachmentStore()
    {
        Root = Path.Combine(Path.GetTempPath(), "unieditor-view-" + Guid.NewGuid().ToString("N"));
        Store = new FileAttachmentStore(Root);
        Reader = new FileAttachmentReader(Store);
    }

    public string Root { get; }

    public FileAttachmentStore Store { get; }

    public FileAttachmentReader Reader { get; }

    public StoredFileAttachment SaveFixture(string fixture, string? name = null)
    {
        var bytes = TestFixtures.BytesOf(fixture);
        var mime = FileAttachmentClassifier.GetMimeTypeForFileName(name ?? fixture);
        return Task.Run(() => Store.SaveAsync(
            new MemoryStream(bytes),
            name ?? fixture,
            string.IsNullOrEmpty(mime) ? null : mime)).GetAwaiter().GetResult();
    }

    public StoredFileAttachment SaveBytes(string name, byte[] bytes, string? mime = null)
    {
        return Task.Run(() => Store.SaveAsync(new MemoryStream(bytes), name, mime)).GetAwaiter().GetResult();
    }

    public StoredFileAttachment SaveStream(
        string name,
        Stream stream,
        string? mime = null,
        IProgress<double>? progress = null)
    {
        return Task.Run(() => Store.SaveAsync(stream, name, mime, progress)).GetAwaiter().GetResult();
    }

    public string MissingUrl(string name)
    {
        Directory.CreateDirectory(Store.RootDirectory);
        return new Uri(Path.Combine(Store.RootDirectory, name)).AbsoluteUri;
    }

    public void Dispose()
    {
        Reader.Dispose();
        try
        {
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }
        }
        catch
        {
        }
    }
}

internal static class FileViewTestSupport
{
    public static void Pump(Window window, int passes = 4)
    {
        for (var i = 0; i < passes; i++)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    public static bool WaitUntil(
        Window window,
        Func<bool> condition,
        int timeoutMs = 8000)
    {
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.ElapsedMilliseconds < timeoutMs)
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            if (condition())
            {
                return true;
            }

            Thread.Sleep(5);
        }

        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        return condition();
    }

    public static Node AttachmentBlock(string type, StoredFileAttachment attachment, string? id = null)
    {
        return BlockTestSupport.NonTextBlock(type, FileAttachmentAttributes.CreatePatch(attachment), id: id);
    }

    public static Button FindButton(Visual root, string automationName)
    {
        return Assert.Single(
            root.GetVisualDescendants().OfType<Button>(),
            button => string.Equals(AutomationProperties.GetName(button), automationName, StringComparison.Ordinal));
    }

    public static IReadOnlyList<Button> ButtonsNamed(Visual root, string automationName)
    {
        return root.GetVisualDescendants()
            .OfType<Button>()
            .Where(button => string.Equals(AutomationProperties.GetName(button), automationName, StringComparison.Ordinal))
            .ToList();
    }

    public static T FindClass<T>(Visual root, string className) where T : Control
    {
        return Assert.Single(
            root.GetVisualDescendants().OfType<T>(),
            control => control.Classes.Contains(className));
    }

    public static void Click(Button button)
    {
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }

    public static FileImportSource FixtureSource(string fixture, string? mime = null)
    {
        var inferred = mime ?? FileAttachmentClassifier.GetMimeTypeForFileName(fixture);
        return FileImportSource.FromBytes(
            fixture,
            TestFixtures.BytesOf(fixture),
            string.IsNullOrEmpty(inferred) ? null : inferred);
    }

    public static FileImportSource BlockingSource(string fileName, string mime, TaskCompletionSource<Stream> gate)
    {
        return new FileImportSource(
            fileName,
            10,
            mime,
            null,
            _ => gate.Task);
    }

    public static Point CenterInWindow(Window window, Visual control)
    {
        window.UpdateLayout();
        var visual = Assert.IsAssignableFrom<Control>(control);
        Assert.True(visual.Bounds.Width > 0d, $"{visual} has zero width");
        Assert.True(visual.Bounds.Height > 0d, $"{visual} has zero height");
        var point = visual.TranslatePoint(
            new Point(visual.Bounds.Width / 2d, visual.Bounds.Height / 2d),
            window);
        Assert.True(point.HasValue);
        return point!.Value;
    }

    public static (EditorViewModel Editor, ImageBlockViewModel Block, ImageBlockView View, Window Window) ShowImageEditor(
        TempAttachmentStore store,
        Node[] blocks,
        Func<FileImportSource, FileImportSource>? mapPicker = null,
        Action<ImageBlockView>? configureView = null,
        bool editable = true,
        double height = 700)
    {
        var document = BlockTestSupport.Page(blocks);
        var start = Unieditor.Core.Editing.DocumentText.GetDocumentStartPosition(document)!.Value;
        var editor = new EditorViewModel(new Unieditor.Core.Editing.EditorState(
            document,
            Unieditor.Core.Editing.DocumentSelection.Collapsed(start)))
        {
            IsEditable = editable,
        };
        var view = new ImageBlockView();
        view.StoreOverride = store.Store;
        view.ReaderOverride = store.Reader;
        configureView?.Invoke(view);
        var registry = BlockViewRegistry.CreateDefault();
        registry.Register<ImageBlockViewModel>(_ => view);
        var window = TestThemeSupport.ShowEditor(editor, viewRegistry: registry, height: height);
        Pump(window);
        return (editor, (ImageBlockViewModel)editor.Blocks[0], view, window);
    }

    public static EditorViewModel CreateEditor(params Node[] blocks)
    {
        var document = BlockTestSupport.Page(blocks);
        var start = Unieditor.Core.Editing.DocumentText.GetDocumentStartPosition(document)!.Value;
        return new EditorViewModel(new Unieditor.Core.Editing.EditorState(
            document,
            Unieditor.Core.Editing.DocumentSelection.Collapsed(start)));
    }

    public static Window ShowFileEditor(
        EditorViewModel editor,
        FileBlockView view,
        double width = 760,
        double height = 760)
    {
        var registry = BlockViewRegistry.CreateDefault();
        registry.Register<FileBlockViewModel>(_ => view);
        var window = TestThemeSupport.ShowEditor(editor, viewRegistry: registry, width: width, height: height);
        Pump(window);
        return window;
    }
}

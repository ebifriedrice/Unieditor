using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Unieditor.Demo;

public partial class MainView : UserControl, IDisposable
{
    private static readonly FilePickerFileType JsonFileType = new("JSON document")
    {
        Patterns = ["*.json"],
        MimeTypes = ["application/json"],
        AppleUniformTypeIdentifiers = ["public.json"],
    };

    private readonly DemoViewModel _viewModel;
    private bool _disposed;

    public MainView()
    {
        InitializeComponent();
        _viewModel = new DemoViewModel();
        DataContext = _viewModel;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (!_disposed)
        {
            FocusEditor();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Dispose();
        base.OnDetachedFromVisualTree(e);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _viewModel.Dispose();
        GC.SuppressFinalize(this);
    }

    private void OnNewClick(object? sender, RoutedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        _viewModel.NewDocument();
        FocusEditor();
    }

    private void OnResetClick(object? sender, RoutedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        _viewModel.ResetSample();
        FocusEditor();
    }

    private async void OnOpenClick(object? sender, RoutedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel?.StorageProvider is not { CanOpen: true } storage)
        {
            _viewModel.Status = "File picker is not available.";
            return;
        }

        try
        {
            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Open document JSON",
                AllowMultiple = false,
                FileTypeFilter = [JsonFileType],
            });

            if (files.Count == 0 || _disposed)
            {
                return;
            }

            await using var stream = await files[0].OpenReadAsync();
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            var json = await reader.ReadToEndAsync();
            if (_disposed)
            {
                return;
            }

            if (_viewModel.LoadJson(json))
            {
                FocusEditor();
            }
        }
        catch (Exception ex)
        {
            if (!_disposed)
            {
                _viewModel.Status = $"Could not open file: {ex.Message}";
            }
        }
    }

    private async void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel?.StorageProvider is not { CanSave: true } storage)
        {
            _viewModel.Status = "File picker is not available.";
            return;
        }

        try
        {
            var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Save document JSON",
                SuggestedFileName = "document.json",
                DefaultExtension = "json",
                FileTypeChoices = [JsonFileType],
                ShowOverwritePrompt = true,
            });

            if (file is null || _disposed)
            {
                return;
            }

            var json = _viewModel.SaveJson();
            await using var stream = await file.OpenWriteAsync();
            if (stream.CanSeek)
            {
                stream.SetLength(0);
            }

            await using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            await writer.WriteAsync(json);
            await writer.FlushAsync();
            if (!_disposed)
            {
                _viewModel.Status = $"Saved JSON to {file.Name}.";
            }
        }
        catch (Exception ex)
        {
            if (!_disposed)
            {
                _viewModel.Status = $"Could not save file: {ex.Message}";
            }
        }
    }

    private void OnInsertCodeClick(object? sender, RoutedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        _viewModel.Editor.InsertCodeBlock();
        FocusEditor();
    }

    private void OnInsertCalloutClick(object? sender, RoutedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        _viewModel.Editor.InsertCallout();
        FocusEditor();
    }

    private void OnInsertMathClick(object? sender, RoutedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        _viewModel.Editor.InsertMathBlock();
        FocusEditor();
    }

    private void OnInsertColumnsClick(object? sender, RoutedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        _viewModel.Editor.InsertColumns(2);
        FocusEditor();
    }

    private void FocusEditor()
    {
        Dispatcher.UIThread.Post(
            () =>
            {
                if (!_disposed && EditorView.IsAttachedToVisualTree())
                {
                    EditorView.FocusEditor();
                }
            },
            DispatcherPriority.Input);
    }
}

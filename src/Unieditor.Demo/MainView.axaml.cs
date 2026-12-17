using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Services;
using Unieditor.ViewModels;

namespace Unieditor.Demo;

public partial class MainView : UserControl, IDisposable
{
    private static readonly FilePickerFileType XmlFileType = new("Unieditor XML document")
    {
        Patterns = ["*.xml"],
        MimeTypes = ["application/xml", "text/xml"],
        AppleUniformTypeIdentifiers = ["public.xml"],
    };

    private readonly DemoViewModel _viewModel;
    private CancellationTokenSource? _linkInsertionCts;
    private long _linkInsertionVersion;
    private bool _isSubmittingLink;
    private bool _disposed;
    private bool _linkFlyoutDismissedByOutsidePointer;
    private TopLevel? _hookedTopLevel;

    public MainView()
    {
        InitializeComponent();
        _viewModel = new DemoViewModel();
        DataContext = _viewModel;
    }

    /// <summary>
    /// Optional metadata service override used by headless tests to supply a fake handler and
    /// DNS resolver. Production code leaves this null and uses <see cref="LinkMetadataService.Default"/>.
    /// </summary>
    internal LinkMetadataService? LinkMetadataServiceOverride { get; set; }

    private Flyout LinkFlyout => (Flyout)AddLinkButton.Flyout!;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        HookTopLevel();
        if (!_disposed)
        {
            FocusEditor();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        UnhookTopLevel();
        Dispose();
        base.OnDetachedFromVisualTree(e);
    }

    private void HookTopLevel()
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (ReferenceEquals(_hookedTopLevel, topLevel))
        {
            return;
        }

        UnhookTopLevel();
        _hookedTopLevel = topLevel;
        _hookedTopLevel?.AddHandler(
            PointerPressedEvent,
            OnTopLevelPointerPressed,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
    }

    private void UnhookTopLevel()
    {
        if (_hookedTopLevel is null)
        {
            return;
        }

        _hookedTopLevel.RemoveHandler(PointerPressedEvent, OnTopLevelPointerPressed);
        _hookedTopLevel = null;
    }

    private void OnTopLevelPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_linkFlyoutDismissedByOutsidePointer ||
            e.Pointer.Type == PointerType.Touch ||
            !LinkFlyout.IsOpen ||
            LinkFlyout.Content is not Visual content ||
            e.Source is not Visual source)
        {
            return;
        }

        if (!IsVisualWithin(source, content))
        {
            _linkFlyoutDismissedByOutsidePointer = true;
        }
    }

    private static bool IsVisualWithin(Visual source, Visual ancestor)
    {
        for (Visual? current = source; current is not null; current = current.GetVisualParent())
        {
            if (ReferenceEquals(current, ancestor))
            {
                return true;
            }
        }

        return false;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CancelLinkInsertion();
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
            FocusEditor();
            return;
        }

        try
        {
            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Open document XML",
                AllowMultiple = false,
                FileTypeFilter = [XmlFileType],
            });

            if (files.Count == 0 || _disposed)
            {
                if (!_disposed)
                {
                    FocusEditor();
                }

                return;
            }

            await using var stream = await files[0].OpenReadAsync();
            using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            var xml = await reader.ReadToEndAsync();
            if (_disposed)
            {
                return;
            }

            _viewModel.LoadXml(xml);
            FocusEditor();
        }
        catch (Exception ex)
        {
            if (!_disposed)
            {
                _viewModel.Status = $"Could not open file: {ex.Message}";
                FocusEditor();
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
            FocusEditor();
            return;
        }

        try
        {
            var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Save document XML",
                SuggestedFileName = "document.xml",
                DefaultExtension = "xml",
                FileTypeChoices = [XmlFileType],
                ShowOverwritePrompt = true,
            });

            if (file is null || _disposed)
            {
                if (!_disposed)
                {
                    FocusEditor();
                }

                return;
            }

            var xml = _viewModel.SaveXml();
            await using var stream = await file.OpenWriteAsync();
            if (stream.CanSeek)
            {
                stream.SetLength(0);
            }

            await using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            await writer.WriteAsync(xml);
            await writer.FlushAsync();
            if (!_disposed)
            {
                _viewModel.Status = $"Saved XML to {file.Name}.";
                FocusEditor();
            }
        }
        catch (Exception ex)
        {
            if (!_disposed)
            {
                _viewModel.Status = $"Could not save file: {ex.Message}";
                FocusEditor();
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

    private void OnInsertImageClick(object? sender, RoutedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        _viewModel.Editor.InsertBlockKind(BlockInsertKind.Image);
        FocusEditor();
    }

    private void OnInsertFileClick(object? sender, RoutedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        _viewModel.Editor.InsertBlockKind(BlockInsertKind.File);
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

    private void OnInsertTableClick(object? sender, RoutedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        _viewModel.Editor.InsertTable();
        FocusEditor();
    }

    private void OnAddLinkClick(object? sender, RoutedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        if (AddLinkButton.Flyout is Flyout flyout && !flyout.IsOpen)
        {
            flyout.ShowAt(AddLinkButton);
        }
    }

    private void OnLinkFlyoutOpened(object? sender, EventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        LinkUrlTextBox.Text = string.Empty;
        LinkKindComboBox.SelectedIndex = 0;
        _linkFlyoutDismissedByOutsidePointer = false;
        if (!LinkUrlTextBox.Focus() &&
            TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is not TextBox)
        {
            Dispatcher.UIThread.Post(
                () =>
                {
                    if (!_disposed &&
                        LinkFlyout.IsOpen &&
                        !_linkFlyoutDismissedByOutsidePointer &&
                        !LinkUrlTextBox.IsFocused)
                    {
                        LinkUrlTextBox.Focus();
                    }
                },
                DispatcherPriority.Input);
        }
    }

    private void OnLinkFlyoutClosed(object? sender, EventArgs e)
    {
        CancelLinkInsertion();
        if (_disposed)
        {
            return;
        }

        _isSubmittingLink = false;
        LinkAddButton.IsEnabled = true;
        var dismissedByOutsidePointer = _linkFlyoutDismissedByOutsidePointer;
        _linkFlyoutDismissedByOutsidePointer = false;
        if (!dismissedByOutsidePointer)
        {
            RestoreEditorFocusAfterLinkFlyout();
        }
    }

    private void RestoreEditorFocusAfterLinkFlyout()
    {
        if (_disposed || !EditorView.IsAttachedToVisualTree())
        {
            return;
        }

        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        if (focused is null ||
            ReferenceEquals(focused, AddLinkButton) ||
            focused is Visual visual && (!visual.IsAttachedToVisualTree() || !visual.IsEffectivelyVisible))
        {
            FocusEditor();
        }
    }

    private void OnLinkFormKeyDown(object? sender, KeyEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            LinkFlyout.Hide();
        }
    }

    private async void OnLinkUrlKeyDown(object? sender, KeyEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await SubmitLinkAsync();
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            LinkFlyout.Hide();
        }
    }

    private async void OnLinkAddClick(object? sender, RoutedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        await SubmitLinkAsync();
    }

    private void OnLinkCancelClick(object? sender, RoutedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        LinkFlyout.Hide();
    }

    private async Task SubmitLinkAsync()
    {
        if (_disposed || _isSubmittingLink)
        {
            return;
        }

        var kind = GetSelectedLinkKind();
        var rawUrl = LinkUrlTextBox.Text;
        var service = LinkMetadataServiceOverride ?? LinkMetadataService.Default;
        var version = ++_linkInsertionVersion;
        var cts = new CancellationTokenSource();
        _linkInsertionCts = cts;
        _isSubmittingLink = true;
        LinkAddButton.IsEnabled = false;
        _viewModel.Status = kind == LinkCardKind.Bookmark
            ? "Fetching link preview..."
            : "Adding link card...";

        try
        {
            var result = await LinkCardInsertion.CreateAsync(service, kind, rawUrl, cts.Token);
            if (_disposed || version != _linkInsertionVersion || cts.IsCancellationRequested)
            {
                return;
            }

            if (!result.Success || result.Data is null)
            {
                if (!result.IsCancelled)
                {
                    _viewModel.Status = result.Error ?? result.StatusMessage;
                }

                return;
            }

            if (!_viewModel.Editor.InsertLinkCard(LinkCardInsertion.BlockTypeFor(kind), result.Data))
            {
                _viewModel.Status = "Could not insert link card. The document may be read-only.";
                return;
            }

            _viewModel.Status = result.StatusMessage;
            CancelLinkInsertion();
            _isSubmittingLink = false;
            LinkAddButton.IsEnabled = true;
            LinkFlyout.Hide();
            FocusEditor();
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            if (!_disposed && version == _linkInsertionVersion)
            {
                _viewModel.Status = $"Could not add link: {ex.Message}";
            }
        }
        finally
        {
            if (ReferenceEquals(_linkInsertionCts, cts))
            {
                _linkInsertionCts = null;
            }

            if (!_disposed && version == _linkInsertionVersion)
            {
                _isSubmittingLink = false;
                LinkAddButton.IsEnabled = true;
            }

            cts.Dispose();
        }
    }

    private LinkCardKind GetSelectedLinkKind()
    {
        return LinkKindComboBox.SelectedIndex switch
        {
            1 => LinkCardKind.Video,
            2 => LinkCardKind.Pdf,
            _ => LinkCardKind.Bookmark,
        };
    }

    private void CancelLinkInsertion()
    {
        _linkInsertionVersion++;
        var cts = _linkInsertionCts;
        _linkInsertionCts = null;
        if (cts is null)
        {
            return;
        }

        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void FocusEditor()
    {
        if (_disposed)
        {
            return;
        }

        if (EditorView.IsAttachedToVisualTree())
        {
            EditorView.FocusEditor();
            return;
        }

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

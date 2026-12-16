using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Unieditor.Avalonia.Views;

/// <summary>
/// Reusable inline upload card shared by image and file blocks. It presents three states
/// driven by the bound block view model: an empty browse affordance (whole-card and Browse
/// button activation), an uploading state with filename, size, progress bar and Cancel, and an
/// error state with the failure message plus Retry/Replace. Read-only editors disable all
/// mutations through bindings while leaving preview/open controls in the owning block view
/// functional. The card is a drop target (AllowDrop) but relies on the hosting view to inspect
/// the drop target, so it exposes a visual drag-over class through <see cref="SetDragOver"/>.
/// </summary>
public partial class FileUploadCard : UserControl
{
    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<FileUploadCard, string>(nameof(Title), "Upload a file");

    public static readonly StyledProperty<string> SubtitleProperty =
        AvaloniaProperty.Register<FileUploadCard, string>(nameof(Subtitle), "Click to browse or drag and drop");

    public static readonly StyledProperty<string> BrowseLabelProperty =
        AvaloniaProperty.Register<FileUploadCard, string>(nameof(BrowseLabel), "Browse");

    public static readonly StyledProperty<string> IconKeyProperty =
        AvaloniaProperty.Register<FileUploadCard, string>(nameof(IconKey), "file");

    public static readonly StyledProperty<bool> CanRetryProperty =
        AvaloniaProperty.Register<FileUploadCard, bool>(nameof(CanRetry));

    private bool _isDragOver;

    public FileUploadCard()
    {
        InitializeComponent();
        DragDrop.SetAllowDrop(this, true);
        UpdateOwnContent();
    }

    public event EventHandler? BrowseRequested;

    public event EventHandler? RetryRequested;

    public event EventHandler? CancelRequested;

    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Subtitle
    {
        get => GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    public string BrowseLabel
    {
        get => GetValue(BrowseLabelProperty);
        set => SetValue(BrowseLabelProperty, value);
    }

    public string IconKey
    {
        get => GetValue(IconKeyProperty);
        set => SetValue(IconKeyProperty, value);
    }

    public bool CanRetry
    {
        get => GetValue(CanRetryProperty);
        set => SetValue(CanRetryProperty, value);
    }

    public bool IsDragOver => _isDragOver;

    internal Button BrowseAreaButton => PART_BrowseAreaButton;

    internal Button BrowseButton => PART_BrowseButton;

    internal Button RetryButton => PART_RetryButton;

    internal Button ReplaceButton => PART_ReplaceButton;

    internal Button CancelButton => PART_CancelButton;

    internal Border CardBorder => PART_CardBorder;

    public void SetDragOver(bool isDragOver)
    {
        if (_isDragOver == isDragOver)
        {
            return;
        }

        _isDragOver = isDragOver;
        if (isDragOver)
        {
            if (!PART_CardBorder.Classes.Contains("drag-over"))
            {
                PART_CardBorder.Classes.Add("drag-over");
            }
        }
        else
        {
            PART_CardBorder.Classes.Remove("drag-over");
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TitleProperty ||
            change.Property == SubtitleProperty ||
            change.Property == BrowseLabelProperty ||
            change.Property == IconKeyProperty ||
            change.Property == CanRetryProperty)
        {
            UpdateOwnContent();
        }
    }

    private void UpdateOwnContent()
    {
        if (PART_Title is null)
        {
            return;
        }

        PART_Title.Text = Title;
        PART_Subtitle.Text = Subtitle;
        PART_Icon.IconKey = IconKey;
        PART_BrowseButton.Content = BrowseLabel;
        PART_RetryButton.IsVisible = CanRetry;
        AutomationProperties.SetName(PART_BrowseAreaButton, Title);
        AutomationProperties.SetName(PART_BrowseButton, BrowseLabel);
    }

    private void OnBrowseClicked(object? sender, RoutedEventArgs e)
    {
        BrowseRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnRetryClicked(object? sender, RoutedEventArgs e)
    {
        RetryRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnCancelClicked(object? sender, RoutedEventArgs e)
    {
        CancelRequested?.Invoke(this, EventArgs.Empty);
    }
}

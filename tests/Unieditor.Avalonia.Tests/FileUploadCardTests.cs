#pragma warning disable xUnit1051
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Unieditor.Avalonia.Controls;
using Unieditor.Avalonia.Views;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class FileUploadCardTests
{
    private static (Window Window, FileUploadCard Card, ImageBlockViewModel Block, EditorViewModel Editor) ShowCard(
        bool editable = true)
    {
        var document = BlockTestSupport.Page(
            BlockTestSupport.NonTextBlock(BlockTypes.Image, id: "image-id"),
            BlockTestSupport.TextBlock(BlockTypes.Paragraph, "tail"));
        var editor = new EditorViewModel(new EditorState(document))
        {
            IsEditable = editable,
        };
        var block = Assert.IsType<ImageBlockViewModel>(editor.Blocks[0]);
        var card = new FileUploadCard
        {
            Title = "Add an image",
            Subtitle = "Click to browse or drag and drop",
            BrowseLabel = "Browse",
            IconKey = "image",
            DataContext = block,
        };
        var host = new Window { Width = 520, Height = 220 };
        TestThemeSupport.ApplyTheme(host);
        host.Content = card;
        host.Show();
        FileViewTestSupport.Pump(host);
        return (host, card, block, editor);
    }

    [AvaloniaFact]
    public void BrowseUploadingErrorAndDragOverStatesRenderFromViewModel()
    {
        var (window, card, block, editor) = ShowCard();
        try
        {
            var browseState = FileViewTestSupport.FindClass<Grid>(card, "file-upload-browse-state");
            var uploadingState = FileViewTestSupport.FindClass<Grid>(card, "file-upload-uploading-state");
            var errorState = FileViewTestSupport.FindClass<Grid>(card, "file-upload-error-state");
            var title = FileViewTestSupport.FindClass<TextBlock>(card, "file-upload-title");
            var subtitle = browseState.GetVisualDescendants().OfType<TextBlock>()
                .Single(text => text.Classes.Contains("file-upload-subtitle"));
            var icon = Assert.Single(
                browseState.GetVisualDescendants().OfType<Icon>(),
                candidate => candidate.Classes.Contains("file-upload-icon"));

            Assert.True(browseState.IsVisible);
            Assert.False(uploadingState.IsVisible);
            Assert.False(errorState.IsVisible);
            Assert.Equal("Add an image", title.Text);
            Assert.Equal("Click to browse or drag and drop", subtitle.Text);
            Assert.Equal("image", icon.IconKey);
            Assert.Equal("Browse", card.BrowseButton.Content);
            Assert.True(card.BrowseAreaButton.IsEnabled);
            Assert.True(card.BrowseButton.IsEnabled);
            Assert.Equal("Add an image", AutomationProperties.GetName(card.BrowseAreaButton));

            var browseRequested = 0;
            var retryRequested = 0;
            var cancelRequested = 0;
            card.BrowseRequested += (_, _) => browseRequested++;
            card.RetryRequested += (_, _) => retryRequested++;
            card.CancelRequested += (_, _) => cancelRequested++;
            FileViewTestSupport.Click(card.BrowseButton);
            Assert.Equal(1, browseRequested);

            card.SetDragOver(true);
            Assert.True(card.IsDragOver);
            Assert.Contains("drag-over", card.CardBorder.Classes);
            card.SetDragOver(false);
            Assert.False(card.IsDragOver);
            Assert.DoesNotContain("drag-over", card.CardBorder.Classes);

            block.BeginUpload("doc.pdf", 6790);
            FileViewTestSupport.Pump(window);
            Assert.False(browseState.IsVisible);
            Assert.True(uploadingState.IsVisible);
            Assert.False(errorState.IsVisible);
            Assert.Equal("doc.pdf", FileViewTestSupport.FindClass<TextBlock>(card, "file-upload-filename").Text);
            Assert.Equal(
                "6.6 KB",
                uploadingState.GetVisualDescendants().OfType<TextBlock>()
                    .Single(text => text.Classes.Contains("file-upload-subtitle")).Text);
            var progress = FileViewTestSupport.FindClass<ProgressBar>(card, "file-upload-progress");
            Assert.Equal(0d, progress.Value);
            Assert.Equal("0%", FileViewTestSupport.FindClass<TextBlock>(card, "file-upload-percent").Text);

            block.SetUploadProgress(0.42);
            FileViewTestSupport.Pump(window);
            Assert.Equal(0.42d, progress.Value, precision: 3);
            Assert.Equal("42%", FileViewTestSupport.FindClass<TextBlock>(card, "file-upload-percent").Text);

            FileViewTestSupport.Click(card.CancelButton);
            Assert.Equal(1, cancelRequested);

            block.SetUploadError("Disk is full.", "doc.pdf", 6790);
            FileViewTestSupport.Pump(window);
            Assert.False(uploadingState.IsVisible);
            Assert.True(errorState.IsVisible);
            var errorTitle = FileViewTestSupport.FindClass<TextBlock>(card, "file-upload-error-title");
            Assert.Equal("Disk is full.", errorTitle.Text);
            Assert.False(card.RetryButton.IsVisible);
            card.CanRetry = true;
            Assert.True(card.RetryButton.IsVisible);
            FileViewTestSupport.Click(card.RetryButton);
            Assert.Equal(1, retryRequested);
            Assert.True(card.ReplaceButton.IsEnabled);
            FileViewTestSupport.Click(card.ReplaceButton);
            Assert.Equal(2, browseRequested);

            block.ClearUploadState();
            FileViewTestSupport.Pump(window);
            Assert.True(browseState.IsVisible);
            Assert.False(errorState.IsVisible);
            Assert.Null(block.UploadError);
            Assert.False(block.HasUploadError);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }

    [AvaloniaFact]
    public void ReadOnlyCardDisablesBrowseAndReplaceButtons()
    {
        var (window, card, block, editor) = ShowCard(editable: false);
        try
        {
            Assert.False(card.BrowseAreaButton.IsEnabled);
            Assert.False(card.BrowseButton.IsEnabled);
            block.SetUploadError("Only images can be added here.", "doc.pdf", 100);
            FileViewTestSupport.Pump(window);
            Assert.False(card.ReplaceButton.IsEnabled);
        }
        finally
        {
            window.Close();
            editor.Dispose();
        }
    }
}

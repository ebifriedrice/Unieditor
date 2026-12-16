using CommunityToolkit.Mvvm.ComponentModel;
using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.ViewModels;

namespace Unieditor.Demo;

public partial class DemoViewModel : ObservableObject, IDisposable
{
    private bool _disposed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasStatus))]
    private string _status = string.Empty;

    public DemoViewModel()
    {
        Editor = CreateEditor(SampleDocument.Create());
    }

    public EditorViewModel Editor { get; }

    /// <summary>
    /// Whether <see cref="Status"/> has a message worth showing in the quiet host strip.
    /// </summary>
    public bool HasStatus => !string.IsNullOrEmpty(Status);

    public void NewDocument()
    {
        ThrowIfDisposed();
        Editor.ReplaceDocument(Document.Blank(withInitialText: true));
        Status = "New blank document ready.";
    }

    public void ResetSample()
    {
        ThrowIfDisposed();
        Editor.ReplaceDocument(SampleDocument.Create());
        Status = "Sample document restored.";
    }

    public bool LoadJson(string json)
    {
        ThrowIfDisposed();
        try
        {
            Editor.LoadDocumentJson(json);
            Status = "Opened document from JSON.";
            return true;
        }
        catch (Exception ex)
        {
            Status = $"Could not open JSON: {ex.Message}";
            return false;
        }
    }

    public string SaveJson()
    {
        ThrowIfDisposed();
        return Editor.SaveDocumentJson(indented: true);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Editor.Dispose();
        GC.SuppressFinalize(this);
    }

    private static EditorViewModel CreateEditor(Document document)
    {
        var start = DocumentText.GetDocumentStartPosition(document);
        var selection = start.HasValue ? DocumentSelection.Collapsed(start.Value) : null;
        return new EditorViewModel(new EditorState(document, selection));
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }
}

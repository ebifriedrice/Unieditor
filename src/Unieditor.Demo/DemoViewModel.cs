using System.ComponentModel;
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
        Editor.PropertyChanged += OnEditorPropertyChanged;
    }

    public EditorViewModel Editor { get; }

    /// <summary>
    /// Whether <see cref="Status"/> has a message worth showing in the quiet host strip.
    /// </summary>
    public bool HasStatus => !string.IsNullOrEmpty(Status);

    /// <summary>
    /// Host-strip action label for the page width toggle, mirroring the page header control
    /// so touch users have a discoverable target outside the hover-revealed header controls.
    /// </summary>
    public string FullWidthActionLabel => Editor.IsFullWidth ? "Default width" : "Full width";

    /// <summary>Flips the editor's persisted full-width page presentation.</summary>
    public bool ToggleFullWidth()
    {
        ThrowIfDisposed();
        return Editor.ToggleFullWidth();
    }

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

    public bool LoadXml(string xml)
    {
        ThrowIfDisposed();
        try
        {
            Editor.LoadDocumentXml(xml);
            Status = "Opened document from XML.";
            return true;
        }
        catch (Exception ex)
        {
            Status = $"Could not open XML: {ex.Message}";
            return false;
        }
    }

    public string SaveXml()
    {
        ThrowIfDisposed();
        return Editor.SaveDocumentXml(indented: true);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Editor.PropertyChanged -= OnEditorPropertyChanged;
        Editor.Dispose();
        GC.SuppressFinalize(this);
    }

    private void OnEditorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(EditorViewModel.IsFullWidth) or null or "")
        {
            OnPropertyChanged(nameof(FullWidthActionLabel));
        }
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

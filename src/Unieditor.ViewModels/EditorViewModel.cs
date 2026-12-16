using CommunityToolkit.Mvvm.ComponentModel;
using Unieditor.Core.Editing;

namespace Unieditor.ViewModels;

/// <summary>
/// Presentation-layer owner of an <see cref="EditorState"/>.
/// </summary>
public partial class EditorViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isEditable = true;

    public EditorViewModel(EditorState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        State = state;
    }

    public EditorState State { get; }
}

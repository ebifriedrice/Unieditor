using CommunityToolkit.Mvvm.Input;
using Unieditor.Core.Commands;

namespace Unieditor.ViewModels;

public partial class EditorViewModel
{
    public bool CanCopy => Clipboard is not null && State.Selection is { IsCollapsed: false };

    public bool CanCut => IsEditable && CanCopy;

    public bool CanPaste => IsEditable && Clipboard is not null;

    [RelayCommand(CanExecute = nameof(CanCopy))]
    public async Task CopyAsync(CancellationToken cancellationToken = default)
    {
        var clipboard = Clipboard;
        if (clipboard is null)
        {
            return;
        }

        var payload = ClipboardCommands.Copy(State);
        if (payload is null)
        {
            return;
        }

        await clipboard.SetAsync(payload, cancellationToken);
    }

    [RelayCommand(CanExecute = nameof(CanCut))]
    public async Task CutAsync(CancellationToken cancellationToken = default)
    {
        var clipboard = Clipboard;
        if (clipboard is null || !IsEditable)
        {
            return;
        }

        var selection = State.Selection;
        var payload = ClipboardCommands.Copy(State);
        if (payload is null)
        {
            return;
        }

        await clipboard.SetAsync(payload, cancellationToken);
        if (!IsEditable || State.Selection != selection)
        {
            return;
        }

        ClipboardCommands.Cut(State);
    }

    [RelayCommand(CanExecute = nameof(CanPaste))]
    public async Task PasteAsync(CancellationToken cancellationToken = default)
    {
        var clipboard = Clipboard;
        if (clipboard is null || !IsEditable)
        {
            return;
        }

        var payload = await clipboard.GetAsync(cancellationToken);
        if (payload is null || !IsEditable)
        {
            return;
        }

        ClipboardCommands.Paste(State, payload);
    }

    private void NotifyClipboardCommands()
    {
        OnPropertyChanged(nameof(CanCopy));
        OnPropertyChanged(nameof(CanCut));
        OnPropertyChanged(nameof(CanPaste));
        CopyCommand.NotifyCanExecuteChanged();
        CutCommand.NotifyCanExecuteChanged();
        PasteCommand.NotifyCanExecuteChanged();
    }

    partial void OnClipboardChanged(IEditorClipboard? value)
    {
        NotifyClipboardCommands();
    }

    partial void OnIsEditableChanged(bool value)
    {
        NotifyClipboardCommands();
        if (!value)
        {
            Slash.Dismiss();
        }
    }
}

using CommunityToolkit.Mvvm.Input;
using Unieditor.Core.Commands;
using Unieditor.Core.Editing;

namespace Unieditor.ViewModels;

public partial class EditorViewModel
{
    public bool CanCopy => Clipboard is not null && State.Selection is { IsCollapsed: false };

    public bool CanCut => IsEditable &&
        CanCopy &&
        State.Selection is { } selection &&
        ContentEditablePolicy.IsSelectionStructureContentEditable(State.Document, selection, IsEditable);

    public bool CanPaste => IsEditable &&
        Clipboard is not null &&
        IsSelectionContentEditable;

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
        if (clipboard is null ||
            !IsEditable ||
            State.Selection is not { } selection ||
            !ContentEditablePolicy.IsSelectionStructureContentEditable(State.Document, selection, IsEditable))
        {
            return;
        }

        var payload = ClipboardCommands.Copy(State);
        if (payload is null)
        {
            return;
        }

        await clipboard.SetAsync(payload, cancellationToken);
        if (!IsEditable ||
            State.Selection != selection ||
            State.Selection is not { } currentSelection ||
            !ContentEditablePolicy.IsSelectionStructureContentEditable(
                State.Document,
                currentSelection,
                IsEditable))
        {
            return;
        }

        ClipboardCommands.Cut(State);
    }

    [RelayCommand(CanExecute = nameof(CanPaste))]
    public async Task PasteAsync(CancellationToken cancellationToken = default)
    {
        var clipboard = Clipboard;
        if (clipboard is null || !IsEditable || !IsSelectionContentEditable)
        {
            return;
        }

        var payload = await clipboard.GetAsync(cancellationToken);
        if (payload is null || !IsEditable || !IsSelectionContentEditable)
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
        RefreshBlockContentEditableState();
        RefreshDerivedState();
        if (!value)
        {
            Slash.Dismiss();
        }
    }
}

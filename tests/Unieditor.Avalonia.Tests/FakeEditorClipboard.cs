using Unieditor.Core.Commands;
using Unieditor.ViewModels;

namespace Unieditor.Avalonia.Tests;

internal sealed class FakeEditorClipboard : IEditorClipboard
{
    public ClipboardPayload? Payload { get; set; }

    public int SetCount { get; private set; }

    public int GetCount { get; private set; }

    public TaskCompletionSource<bool>? SetGate { get; set; }

    public TaskCompletionSource<bool>? GetGate { get; set; }

    public async Task SetAsync(ClipboardPayload payload, CancellationToken ct = default)
    {
        if (SetGate is not null)
        {
            await SetGate.Task;
        }

        ct.ThrowIfCancellationRequested();
        Payload = payload;
        SetCount++;
    }

    public async Task<ClipboardPayload?> GetAsync(CancellationToken ct = default)
    {
        var gate = GetGate;
        if (gate is not null)
        {
            await gate.Task;
        }

        ct.ThrowIfCancellationRequested();
        GetCount++;
        return Payload;
    }
}

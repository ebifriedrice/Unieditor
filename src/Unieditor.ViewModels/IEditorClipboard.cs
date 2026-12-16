using Unieditor.Core.Commands;

namespace Unieditor.ViewModels;

/// <summary>
/// Platform clipboard boundary used by async copy, cut and paste editor commands. Tests and
/// adapters supply their own implementation; the view model never depends on a UI toolkit's
/// clipboard API directly.
/// </summary>
public interface IEditorClipboard
{
    Task SetAsync(ClipboardPayload payload, CancellationToken ct = default);

    Task<ClipboardPayload?> GetAsync(CancellationToken ct = default);
}

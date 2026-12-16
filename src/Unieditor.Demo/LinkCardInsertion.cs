using Unieditor.ViewModels;

namespace Unieditor.Demo;

/// <summary>
/// Identifies which link card block the demo's add-link form should insert.
/// </summary>
public enum LinkCardKind
{
    Bookmark,
    Video,
    Pdf,
}

/// <summary>
/// Outcome of preparing a link card from user input. When <see cref="Success"/> is true,
/// <see cref="Data"/> holds the metadata to pass to the editor and <see cref="StatusMessage"/>
/// is ready to show in the host status line. Failures carry a user-facing message in
/// <see cref="Error"/> and never throw into the UI.
/// </summary>
public sealed record LinkCardInsertionResult(
    bool Success,
    LinkCardData? Data,
    string StatusMessage,
    string? Error = null,
    bool IsFallback = false,
    bool IsCancelled = false)
{
    public static LinkCardInsertionResult Failed(string error)
    {
        return new LinkCardInsertionResult(false, null, error, Error: error);
    }
}

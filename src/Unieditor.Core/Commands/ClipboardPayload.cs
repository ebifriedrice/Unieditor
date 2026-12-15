namespace Unieditor.Core.Commands;

/// <summary>
/// Data placed on the clipboard by copy and cut commands. <see cref="PlainText"/> is always
/// available as a fallback, while <see cref="RichJson"/> carries a serialized page document
/// with trimmed selected blocks and inline attributes when the source editor produced one.
/// </summary>
public sealed record ClipboardPayload(string PlainText, string? RichJson = null)
{
    public bool HasRichContent => !string.IsNullOrWhiteSpace(RichJson);
}

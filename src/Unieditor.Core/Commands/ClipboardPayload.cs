namespace Unieditor.Core.Commands;

/// <summary>
/// Data placed on the clipboard by copy and cut commands. <see cref="PlainText"/> is always
/// available as a fallback, while <see cref="RichXml"/> carries a serialized XML page document
/// with trimmed selected blocks and inline attributes when the source editor produced one.
/// </summary>
public sealed record ClipboardPayload(string PlainText, string? RichXml = null)
{
    public bool HasRichContent => !string.IsNullOrWhiteSpace(RichXml);
}

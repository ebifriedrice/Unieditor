using Unieditor.Core.Documents;

namespace Unieditor.Core.Commands;

/// <summary>
/// Data placed on the clipboard by copy and cut commands. <see cref="PlainText"/> is always
/// available as a fallback, while <see cref="RichDocument"/> carries the immutable document
/// tree trimmed to the selected blocks when the source editor produced one.
/// </summary>
public sealed record ClipboardPayload(string PlainText, Document? RichDocument = null)
{
    public bool HasRichContent => RichDocument is not null;
}

using System.Text.Json.Nodes;
using Unieditor.Core.Documents;

namespace Unieditor.ViewModels.Presentation;

/// <summary>
/// A presentation-friendly projection of one Core text run. Boolean marks reflect the
/// truthiness of the original attributes, string attributes are copied verbatim, and the
/// original Core attributes are kept in <see cref="RawAttributes"/> so extensions can inspect
/// attributes that have no dedicated presentation field.
/// </summary>
public sealed record InlineRun(
    string Text,
    bool Bold = false,
    bool Italic = false,
    bool Underline = false,
    bool Strikethrough = false,
    bool Code = false,
    string? Href = null,
    string? FontColor = null,
    string? BackgroundColor = null,
    string? InlineMath = null,
    Attributes? RawAttributes = null)
{
    /// <summary>
    /// Inline attribute key used by the future inline math extension. The run's raw text holds
    /// the U+FFFC placeholder while this attribute carries the LaTeX source.
    /// </summary>
    public const string InlineMathKey = InlineKeys.InlineMath;

    /// <summary>
    /// Projects a text string and its Core inline attributes into a presentation run.
    /// Missing attributes become false flags or null strings; any non-null, non-false value
    /// counts as a truthy boolean mark.
    /// </summary>
    public static InlineRun FromAttributes(string text, Attributes? attributes)
    {
        ArgumentNullException.ThrowIfNull(text);
        var source = attributes ?? Attributes.Empty;
        return new InlineRun(
            text,
            Bold: IsTruthy(source, InlineKeys.Bold),
            Italic: IsTruthy(source, InlineKeys.Italic),
            Underline: IsTruthy(source, InlineKeys.Underline),
            Strikethrough: IsTruthy(source, InlineKeys.Strikethrough),
            Code: IsTruthy(source, InlineKeys.Code),
            Href: source.GetString(InlineKeys.Href),
            FontColor: source.GetString(InlineKeys.FontColor),
            BackgroundColor: source.GetString(InlineKeys.BgColor),
            InlineMath: source.GetString(InlineMathKey),
            RawAttributes: attributes);
    }

    private static bool IsTruthy(Attributes attributes, string key)
    {
        if (!attributes.TryGetValue(key, out var value) || value is null)
        {
            return false;
        }

        return !(value is JsonValue jsonValue &&
            jsonValue.TryGetValue<bool>(out var flag) &&
            !flag);
    }
}

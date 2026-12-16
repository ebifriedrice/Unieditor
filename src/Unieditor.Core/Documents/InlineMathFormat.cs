using System.Text;
using System.Text.Json.Nodes;
using Unieditor.Core.Text;

namespace Unieditor.Core.Documents;

/// <summary>
/// Constants and plain-text helpers for inline math atoms. An inline math run stores a U+FFFC
/// object replacement placeholder in the delta text while its <c>inline_math</c> attribute
/// holds the LaTeX source; plain-text rendering expands such runs to <c>$latex$</c>.
/// </summary>
public static class InlineMathFormat
{
    public const string Placeholder = "\uFFFC";

    public const char PlaceholderChar = '\uFFFC';

    /// <summary>
    /// Builds the inline attributes for a math atom carrying <paramref name="latex"/> as its
    /// LaTeX source.
    /// </summary>
    public static Attributes CreateAttributes(string latex)
    {
        ArgumentNullException.ThrowIfNull(latex);
        return Attributes.Empty.Set(InlineKeys.InlineMath, JsonValue.Create(latex));
    }

    /// <summary>
    /// Reads the LaTeX source from an inline math run's attributes. Returns false when the
    /// run carries no string <c>inline_math</c> value.
    /// </summary>
    public static bool TryGetLatex(Attributes? attributes, out string latex)
    {
        var value = attributes?.GetString(InlineKeys.InlineMath);
        if (value is null)
        {
            latex = string.Empty;
            return false;
        }

        latex = value;
        return true;
    }

    /// <summary>
    /// Renders a delta's runs as plain text, expanding inline math runs to <c>$latex$</c> and
    /// copying all other runs verbatim.
    /// </summary>
    public static string ToPlainText(TextDelta delta)
    {
        ArgumentNullException.ThrowIfNull(delta);
        return ToPlainText(delta.Runs);
    }

    /// <summary>
    /// Renders runs as plain text, expanding inline math runs to <c>$latex$</c> and copying
    /// all other runs verbatim.
    /// </summary>
    public static string ToPlainText(IReadOnlyList<TextRun> runs)
    {
        ArgumentNullException.ThrowIfNull(runs);
        if (runs.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        foreach (var run in runs)
        {
            if (TryGetLatex(run.Attributes, out var latex))
            {
                builder.Append('$').Append(latex).Append('$');
            }
            else
            {
                builder.Append(run.Text);
            }
        }

        return builder.ToString();
    }
}

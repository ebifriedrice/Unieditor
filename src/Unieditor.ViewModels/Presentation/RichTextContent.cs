using System.Text;
using Unieditor.Core.Text;

namespace Unieditor.ViewModels.Presentation;

/// <summary>
/// An immutable presentation projection of a block's text delta. Adjacent runs are merged
/// whenever every presentation value matches; <see cref="InlineRun.RawAttributes"/> is not
/// part of the comparison and the earliest run's attributes are retained. Text keeps inline
/// math placeholders verbatim while <see cref="PlainText"/> renders inline math runs as
/// <c>$latex$</c> for display and clipboard helpers.
/// </summary>
public sealed class RichTextContent
{
    private readonly IReadOnlyList<InlineRun> _runs;
    private readonly string _text;
    private readonly string _plainText;

    public static RichTextContent Empty { get; } = new(Array.Empty<InlineRun>());

    public RichTextContent(IEnumerable<InlineRun>? runs = null)
    {
        var normalized = new List<InlineRun>();
        if (runs is not null)
        {
            foreach (var run in runs)
            {
                if (run is null)
                {
                    throw new ArgumentException("Runs cannot contain null.", nameof(runs));
                }

                if (run.Text.Length == 0)
                {
                    continue;
                }

                if (normalized.Count > 0 && HasSamePresentation(normalized[^1], run))
                {
                    var previous = normalized[^1];
                    normalized[^1] = previous with
                    {
                        Text = previous.Text + run.Text,
                        RawAttributes = previous.RawAttributes ?? run.RawAttributes,
                    };
                }
                else
                {
                    normalized.Add(run);
                }
            }
        }

        _runs = normalized.Count == 0 ? Array.Empty<InlineRun>() : Array.AsReadOnly(normalized.ToArray());

        var text = new StringBuilder();
        var plain = new StringBuilder();
        foreach (var run in _runs)
        {
            text.Append(run.Text);
            if (run.InlineMath is not null)
            {
                plain.Append('$').Append(run.InlineMath).Append('$');
            }
            else
            {
                plain.Append(run.Text);
            }
        }

        _text = text.ToString();
        _plainText = plain.ToString();
    }

    public IReadOnlyList<InlineRun> Runs => _runs;

    /// <summary>
    /// Concatenated raw run text, including the U+FFFC placeholder used by inline math runs.
    /// </summary>
    public string Text => _text;

    /// <summary>
    /// Display text where every inline math run is rendered as <c>$latex$</c>.
    /// </summary>
    public string PlainText => _plainText;

    /// <summary>
    /// Raw UTF-16 length matching the block's text offsets.
    /// </summary>
    public int Length => _text.Length;

    public bool IsEmpty => _runs.Count == 0;

    public static RichTextContent FromDelta(TextDelta delta)
    {
        ArgumentNullException.ThrowIfNull(delta);
        if (delta.IsEmpty)
        {
            return Empty;
        }

        var runs = new List<InlineRun>();
        foreach (var run in delta.Runs)
        {
            if (run.Text.Length == 0)
            {
                continue;
            }

            runs.Add(InlineRun.FromAttributes(run.Text, run.Attributes));
        }

        return runs.Count == 0 ? Empty : new RichTextContent(runs);
    }

    private static bool HasSamePresentation(InlineRun left, InlineRun right)
    {
        return left.Bold == right.Bold &&
            left.Italic == right.Italic &&
            left.Underline == right.Underline &&
            left.Strikethrough == right.Strikethrough &&
            left.Code == right.Code &&
            string.Equals(left.Href, right.Href, StringComparison.Ordinal) &&
            string.Equals(left.FontColor, right.FontColor, StringComparison.Ordinal) &&
            string.Equals(left.BackgroundColor, right.BackgroundColor, StringComparison.Ordinal) &&
            string.Equals(left.InlineMath, right.InlineMath, StringComparison.Ordinal);
    }
}

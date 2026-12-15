using Unieditor.Core.Documents;

namespace Unieditor.Core.Text;

/// <summary>
/// Base type for the three Quill-style text delta operations.
/// </summary>
public abstract record TextOperation;

/// <summary>
/// Inserts literal text, optionally carrying inline attributes. Insert attributes never
/// retain null entries.
/// </summary>
public sealed record TextInsert : TextOperation
{
    public TextInsert(string text, Attributes? attributes = null)
    {
        Text = text ?? throw new ArgumentNullException(nameof(text));
        attributes = attributes?.WithoutNulls();
        Attributes = attributes is null || attributes.IsEmpty ? null : attributes;
    }

    public string Text { get; init; }

    public Attributes? Attributes { get; init; }

    public int Length => Text.Length;
}

/// <summary>
/// Retains a range of the target text. A retain may carry an attribute patch; null values in
/// the patch mean "remove this attribute" when the retain is applied.
/// </summary>
public sealed record TextRetain : TextOperation
{
    public TextRetain(int length, Attributes? attributes = null)
    {
        if (length < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length), length, "Retain length cannot be negative.");
        }

        Length = length;
        Attributes = attributes is null || attributes.IsEmpty ? null : attributes;
    }

    public int Length { get; init; }

    public Attributes? Attributes { get; init; }
}

/// <summary>
/// Deletes a range of the target text.
/// </summary>
public sealed record TextDelete : TextOperation
{
    public TextDelete(int length)
    {
        if (length < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length), length, "Delete length cannot be negative.");
        }

        Length = length;
    }

    public int Length { get; init; }
}

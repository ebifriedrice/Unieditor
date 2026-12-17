namespace Unieditor.Core.Documents;

/// <summary>
/// Thrown when document XML is malformed or does not match the Unieditor document schema.
/// </summary>
public sealed class DocumentFormatException : FormatException
{
    public DocumentFormatException(string message)
        : base(message)
    {
    }

    public DocumentFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

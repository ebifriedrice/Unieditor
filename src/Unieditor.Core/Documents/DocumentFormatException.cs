namespace Unieditor.Core.Documents;

/// <summary>
/// Thrown when document JSON is malformed or does not match the AppFlowy document schema.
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

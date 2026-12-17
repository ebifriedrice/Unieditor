namespace Unieditor.Core.Files;

/// <summary>
/// High-level media category used to pick a preview experience for an uploaded file.
/// Classification is presentation-oriented: every file is still stored and opened the same way,
/// while images, videos and PDFs get richer inline previews.
/// </summary>
public enum FileMediaKind
{
    Generic,
    Image,
    Video,
    Pdf,
}

/// <summary>
/// Attribute conversion helpers for the document <c>media_kind</c> attribute. Unknown or
/// missing values fall back to <see cref="FileMediaKind.Generic"/> so documents written by
/// future versions keep loading safely.
/// </summary>
public static class FileMediaKindExtensions
{
    public const string GenericValue = "generic";
    public const string ImageValue = "image";
    public const string VideoValue = "video";
    public const string PdfValue = "pdf";

    public static string ToAttributeValue(this FileMediaKind kind)
    {
        return kind switch
        {
            FileMediaKind.Image => ImageValue,
            FileMediaKind.Video => VideoValue,
            FileMediaKind.Pdf => PdfValue,
            _ => GenericValue,
        };
    }

    public static bool TryParseAttribute(string? value, out FileMediaKind kind)
    {
        switch (value?.Trim().ToLowerInvariant())
        {
            case ImageValue:
                kind = FileMediaKind.Image;
                return true;
            case VideoValue:
                kind = FileMediaKind.Video;
                return true;
            case PdfValue:
                kind = FileMediaKind.Pdf;
                return true;
            case GenericValue:
            case "file":
                kind = FileMediaKind.Generic;
                return true;
            default:
                kind = FileMediaKind.Generic;
                return false;
        }
    }
}

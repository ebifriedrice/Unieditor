using System.Globalization;

namespace Unieditor.Core.Files;

/// <summary>
/// Pure file metadata helpers shared by the document model, attachment store and views:
/// extension/MIME classification, MIME inference, file name sanitization and human-readable
/// size formatting. None of these helpers touch the file system or platform APIs.
/// </summary>
public static class FileAttachmentClassifier
{
    public const string OctetStreamMimeType = "application/octet-stream";

    private const int MaxSanitizedFileNameLength = 140;

    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "png", "jpg", "jpeg", "gif", "webp", "bmp", "ico",
    };

    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "mp4", "m4v", "mov", "webm", "ogv", "mkv", "avi", "3gp", "3g2", "mpeg", "mpg",
    };

    private static readonly Dictionary<string, string> MimeTypesByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        ["png"] = "image/png",
        ["jpg"] = "image/jpeg",
        ["jpeg"] = "image/jpeg",
        ["gif"] = "image/gif",
        ["webp"] = "image/webp",
        ["bmp"] = "image/bmp",
        ["ico"] = "image/x-icon",
        ["svg"] = "image/svg+xml",
        ["mp4"] = "video/mp4",
        ["m4v"] = "video/x-m4v",
        ["mov"] = "video/quicktime",
        ["webm"] = "video/webm",
        ["ogv"] = "video/ogg",
        ["mkv"] = "video/x-matroska",
        ["avi"] = "video/x-msvideo",
        ["3gp"] = "video/3gpp",
        ["3g2"] = "video/3gpp2",
        ["mpeg"] = "video/mpeg",
        ["mpg"] = "video/mpeg",
        ["pdf"] = "application/pdf",
        ["txt"] = "text/plain",
        ["md"] = "text/markdown",
        ["csv"] = "text/csv",
        ["json"] = "application/json",
        ["html"] = "text/html",
        ["htm"] = "text/html",
        ["zip"] = "application/zip",
        ["doc"] = "application/msword",
        ["docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        ["xls"] = "application/vnd.ms-excel",
        ["xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        ["ppt"] = "application/vnd.ms-powerpoint",
        ["pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        ["mp3"] = "audio/mpeg",
        ["wav"] = "audio/wav",
        ["m4a"] = "audio/mp4",
        ["ogg"] = "audio/ogg",
    };

    /// <summary>
    /// Classifies a file from its declared MIME type, file name and optional URL. Specific
    /// MIME types win over extensions; generic binary types fall back to the extension. SVG
    /// is intentionally classified as a generic file because the SkiaSharp image decoder
    /// cannot render vector images and generic cards open the system viewer instead.
    /// </summary>
    public static FileMediaKind Classify(
        string? fileName,
        string? mimeType = null,
        string? url = null)
    {
        var normalizedMime = NormalizeMimeType(mimeType, fileName, url);
        if (normalizedMime.Length > 0)
        {
            if (string.Equals(normalizedMime, "application/pdf", StringComparison.OrdinalIgnoreCase))
            {
                return FileMediaKind.Pdf;
            }

            if (normalizedMime.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            {
                return string.Equals(normalizedMime, "image/svg+xml", StringComparison.OrdinalIgnoreCase)
                    ? FileMediaKind.Generic
                    : FileMediaKind.Image;
            }

            if (normalizedMime.StartsWith("video/", StringComparison.OrdinalIgnoreCase))
            {
                return FileMediaKind.Video;
            }
        }

        var extension = GetExtension(fileName);
        if (extension.Length == 0)
        {
            extension = GetExtensionFromUrl(url);
        }

        return ClassifyExtension(extension);
    }

    public static FileMediaKind ClassifyExtension(string? extension)
    {
        var normalized = NormalizeExtension(extension);
        if (normalized.Length == 0)
        {
            return FileMediaKind.Generic;
        }

        if (string.Equals(normalized, "pdf", StringComparison.OrdinalIgnoreCase))
        {
            return FileMediaKind.Pdf;
        }

        if (ImageExtensions.Contains(normalized))
        {
            return FileMediaKind.Image;
        }

        if (VideoExtensions.Contains(normalized))
        {
            return FileMediaKind.Video;
        }

        return FileMediaKind.Generic;
    }

    public static bool IsImageExtension(string? extension)
    {
        return ImageExtensions.Contains(NormalizeExtension(extension));
    }

    public static bool IsVideoExtension(string? extension)
    {
        return VideoExtensions.Contains(NormalizeExtension(extension));
    }

    /// <summary>
    /// Returns a concrete MIME type: the declared type stripped of parameters when it is
    /// specific, otherwise one inferred from the file name or URL extension, otherwise
    /// <see cref="OctetStreamMimeType"/>.
    /// </summary>
    public static string NormalizeMimeType(
        string? declaredMimeType,
        string? fileName = null,
        string? url = null)
    {
        var declared = NormalizeDeclaredMime(declaredMimeType);
        if (declared.Length > 0 && !IsGenericBinaryMime(declared))
        {
            return declared;
        }

        var inferred = GetMimeTypeForFileName(fileName);
        if (inferred.Length == 0)
        {
            var extension = GetExtensionFromUrl(url);
            inferred = GetMimeTypeForExtension(extension);
        }

        if (inferred.Length > 0)
        {
            return inferred;
        }

        return declared.Length > 0 ? declared : OctetStreamMimeType;
    }

    public static string GetMimeTypeForFileName(string? fileName)
    {
        return GetMimeTypeForExtension(GetExtension(fileName));
    }

    public static string GetMimeTypeForExtension(string? extension)
    {
        var normalized = NormalizeExtension(extension);
        return normalized.Length > 0 && MimeTypesByExtension.TryGetValue(normalized, out var mime)
            ? mime
            : string.Empty;
    }

    /// <summary>
    /// Returns the lowercase extension without a leading dot from a file name or URL path.
    /// Query strings and fragments are ignored for URLs.
    /// </summary>
    public static string GetExtension(string? fileNameOrPath)
    {
        if (string.IsNullOrWhiteSpace(fileNameOrPath))
        {
            return string.Empty;
        }

        var trimmed = PathTextFromUri(fileNameOrPath.Trim());
        var query = trimmed.IndexOfAny(['?', '#']);
        if (query >= 0)
        {
            trimmed = trimmed[..query];
        }

        var slash = trimmed.LastIndexOfAny(['/', '\\']);
        var name = slash >= 0 ? trimmed[(slash + 1)..] : trimmed;
        var dot = name.LastIndexOf('.');
        if (dot < 0 || dot == name.Length - 1)
        {
            return string.Empty;
        }

        return name[(dot + 1)..].ToLowerInvariant();
    }

    public static string GetExtensionFromUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return string.Empty;
        }

        var path = PathTextFromUri(url.Trim());
        var slash = path.LastIndexOfAny(['/', '\\']);
        var name = slash >= 0 ? path[(slash + 1)..] : path;
        var dot = name.LastIndexOf('.');
        return dot >= 0 && dot < name.Length - 1
            ? name[(dot + 1)..].ToLowerInvariant()
            : string.Empty;
    }

    /// <summary>
    /// Returns the decoded last path segment of a file URL or plain path, or an empty string
    /// when the URL has no usable name. Used as a display fallback when a document lacks a
    /// <c>file_name</c> attribute.
    /// </summary>
    public static string GetFileNameFromUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return string.Empty;
        }

        var path = PathTextFromUri(url.Trim()).TrimEnd('/', '\\');
        var slash = path.LastIndexOfAny(['/', '\\']);
        var name = (slash >= 0 ? path[(slash + 1)..] : path).Trim();
        return IsUnsafeName(name) ? string.Empty : name;
    }

    private static string PathTextFromUri(string value)
    {
        if (Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp ||
             uri.Scheme == Uri.UriSchemeHttps ||
             uri.Scheme == Uri.UriSchemeFile))
        {
            try
            {
                return uri.IsFile
                    ? Uri.UnescapeDataString(uri.LocalPath)
                    : Uri.UnescapeDataString(uri.AbsolutePath);
            }
            catch (UriFormatException)
            {
                return value;
            }
        }

        var query = value.IndexOfAny(['?', '#']);
        return query >= 0 ? value[..query] : value;
    }

    /// <summary>
    /// Reduces arbitrary user or archive supplied names to a safe single path segment:
    /// directory separators and traversal are stripped, control and reserved characters are
    /// replaced, trailing dots/spaces are removed and over-long names keep their extension.
    /// </summary>
    public static string SanitizeFileName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return "file";
        }

        var normalized = fileName.Trim().Replace('\\', '/');
        var slash = normalized.LastIndexOf('/');
        if (slash >= 0)
        {
            normalized = normalized[(slash + 1)..];
        }

        var chars = new char[normalized.Length];
        var length = 0;
        foreach (var character in normalized)
        {
            if (char.IsControl(character) || IsReservedFileNameCharacter(character))
            {
                chars[length++] = '_';
            }
            else
            {
                chars[length++] = character;
            }
        }

        var cleaned = new string(chars, 0, length).Trim().TrimEnd('.', ' ');
        if (cleaned.Length == 0 || cleaned is "." or "..")
        {
            return "file";
        }

        if (cleaned.Length > MaxSanitizedFileNameLength)
        {
            var extension = GetExtension(cleaned);
            var suffix = extension.Length > 0 && extension.Length <= 16 ? "." + extension : string.Empty;
            var stemLength = MaxSanitizedFileNameLength - suffix.Length;
            if (stemLength < 1)
            {
                stemLength = MaxSanitizedFileNameLength;
                suffix = string.Empty;
            }

            cleaned = cleaned[..stemLength] + suffix;
        }

        return cleaned;
    }

    /// <summary>
    /// Formats a byte count using compact binary units (B, KB, MB, GB, TB) with one decimal
    /// place when useful: 512 B, 6.6 KB, 2.4 MB, 1 GB. Negative values clamp to 0 B.
    /// </summary>
    public static string FormatFileSize(long byteCount)
    {
        if (byteCount <= 0)
        {
            return "0 B";
        }

        if (byteCount < 1024)
        {
            return byteCount.ToString(CultureInfo.InvariantCulture) + " B";
        }

        string[] units = ["KB", "MB", "GB", "TB", "PB"];
        double value = byteCount;
        var unitIndex = -1;
        while (value >= 1024d && unitIndex < units.Length - 1)
        {
            value /= 1024d;
            unitIndex++;
        }

        return value.ToString("0.#", CultureInfo.InvariantCulture) + " " + units[unitIndex];
    }

    private static string NormalizeDeclaredMime(string? mimeType)
    {
        if (string.IsNullOrWhiteSpace(mimeType))
        {
            return string.Empty;
        }

        var trimmed = mimeType.Trim();
        var semicolon = trimmed.IndexOf(';');
        if (semicolon >= 0)
        {
            trimmed = trimmed[..semicolon].Trim();
        }

        if (trimmed.Length == 0 || !trimmed.Contains('/', StringComparison.Ordinal))
        {
            return string.Empty;
        }

        return trimmed.ToLowerInvariant();
    }

    private static bool IsGenericBinaryMime(string mime)
    {
        return mime is "application/octet-stream" or "binary/octet-stream" or "application/unknown" or "*/*";
    }

    private static string NormalizeExtension(string? extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
        {
            return string.Empty;
        }

        var trimmed = extension.Trim().TrimStart('.');
        return trimmed.ToLowerInvariant();
    }

    private static bool IsUnsafeName(string name)
    {
        return name.Length == 0 || name is "." or "..";
    }

    private static bool IsReservedFileNameCharacter(char character)
    {
        return character is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*';
    }
}

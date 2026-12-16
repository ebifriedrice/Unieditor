namespace Unieditor.ViewModels.Toolbar;

/// <summary>
/// Normalizes and validates inline link targets for the desktop and mobile link editors.
/// Absolute http, https and mailto URLs are accepted as typed, bare host names gain an https
/// prefix, and host:port shorthand is upgraded to https while any other scheme or whitespace
/// is rejected.
/// </summary>
internal static class LinkUrlValidator
{
    public static bool TryNormalizeLink(string trimmed, out string normalized)
    {
        normalized = string.Empty;
        if (trimmed.Any(char.IsWhiteSpace))
        {
            return false;
        }

        if (TryGetScheme(trimmed, out var scheme))
        {
            if (IsAllowedLinkScheme(scheme))
            {
                if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) &&
                    IsAllowedLinkScheme(uri.Scheme) &&
                    HasLinkTarget(uri))
                {
                    normalized = trimmed;
                    return true;
                }

                return false;
            }

            var colon = trimmed.IndexOf(':');
            if (!trimmed.Contains("://", StringComparison.Ordinal) &&
                colon >= 0 &&
                IsAllDigits(trimmed.AsSpan(colon + 1)))
            {
                return TryPrefixHttps(trimmed, out normalized);
            }

            return false;
        }

        return TryPrefixHttps(trimmed, out normalized);
    }

    private static bool TryGetScheme(string value, out string scheme)
    {
        scheme = string.Empty;
        var colon = value.IndexOf(':');
        if (colon <= 0 || !char.IsAsciiLetter(value[0]))
        {
            return false;
        }

        for (var i = 1; i < colon; i++)
        {
            var c = value[i];
            if (!char.IsAsciiLetterOrDigit(c) && c is not ('+' or '-' or '.'))
            {
                return false;
            }
        }

        scheme = value[..colon];
        return true;
    }

    private static bool IsAllowedLinkScheme(string scheme)
    {
        return string.Equals(scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            || string.Equals(scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            || string.Equals(scheme, "mailto", StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasLinkTarget(Uri uri)
    {
        if (string.Equals(uri.Scheme, "mailto", StringComparison.OrdinalIgnoreCase))
        {
            return uri.OriginalString.Length > uri.Scheme.Length + 1;
        }

        return !string.IsNullOrEmpty(uri.Host);
    }

    private static bool IsAllDigits(ReadOnlySpan<char> value)
    {
        if (value.IsEmpty)
        {
            return false;
        }

        foreach (var c in value)
        {
            if (!char.IsAsciiDigit(c))
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryPrefixHttps(string value, out string normalized)
    {
        normalized = string.Empty;
        var candidate = "https://" + value;
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrEmpty(uri.Host))
        {
            return false;
        }

        normalized = candidate;
        return true;
    }
}

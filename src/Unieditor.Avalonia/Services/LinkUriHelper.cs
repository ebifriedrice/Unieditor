using System.Diagnostics.CodeAnalysis;

namespace Unieditor.Avalonia.Services;

/// <summary>
/// Shared validation for external link targets launched by the editor. Inline links accept
/// absolute http, https and mailto URIs, while link cards keep their stricter http/https-only
/// rule. Whitespace-only, relative, malformed and unsafe schemes (javascript, file, data)
/// are rejected without throwing.
/// </summary>
internal static class LinkUriHelper
{
    public static bool TryCreateLaunchUri(
        string? url,
        bool allowMailto,
        [NotNullWhen(true)] out Uri? uri)
    {
        uri = null;
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        var trimmed = url.Trim();
        if (trimmed.Any(static c => char.IsWhiteSpace(c) || char.IsControl(c)))
        {
            return false;
        }

        try
        {
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var parsed))
            {
                return false;
            }

            if (string.Equals(parsed.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrEmpty(parsed.Host))
                {
                    return false;
                }

                uri = parsed;
                return true;
            }

            if (allowMailto &&
                string.Equals(parsed.Scheme, "mailto", StringComparison.OrdinalIgnoreCase))
            {
                var colon = trimmed.IndexOf(':');
                if (colon < 0 || colon + 1 >= trimmed.Length)
                {
                    return false;
                }

                var target = trimmed[(colon + 1)..];
                if (string.IsNullOrEmpty(target))
                {
                    return false;
                }

                uri = parsed;
                return true;
            }

            return false;
        }
        catch (UriFormatException)
        {
            return false;
        }
    }
}

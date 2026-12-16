using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace Unieditor.Avalonia.Services;

/// <summary>
/// Opens an attached file with the platform's default application. Stored local files are
/// resolved inside the attachment store and launched via the TopLevel launcher; remote
/// http(s) attachments launch their URL directly. Every failure is swallowed into false so
/// an unavailable launcher never crashes the editor.
/// </summary>
internal static class FileAttachmentOpenHelper
{
    public static async Task<bool> OpenAsync(
        TopLevel? topLevel,
        string? url,
        IFileAttachmentStore store,
        Func<string, Task<bool>>? openOverride = null)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        var trimmed = url.Trim();
        try
        {
            var hook = openOverride ?? FileAttachmentRuntime.OpenOverride;
            if (hook is not null)
            {
                return await hook(trimmed);
            }

            var launcher = topLevel?.Launcher;
            if (launcher is null)
            {
                return false;
            }

            var localPath = store.TryResolveLocalPath(trimmed);
            if (localPath is not null)
            {
                if (!File.Exists(localPath))
                {
                    return false;
                }

                var storageProvider = topLevel!.StorageProvider;
                if (storageProvider is not null)
                {
                    var storageFile = await storageProvider.TryGetFileFromPathAsync(localPath);
                    if (storageFile is not null &&
                        await launcher.LaunchFileAsync(storageFile).ConfigureAwait(true))
                    {
                        return true;
                    }
                }

                return Uri.TryCreate(new Uri(localPath).AbsoluteUri, UriKind.Absolute, out var fileUri) &&
                    await launcher.LaunchUriAsync(fileUri).ConfigureAwait(true);
            }

            if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) &&
                (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)))
            {
                return await launcher.LaunchUriAsync(uri).ConfigureAwait(true);
            }

            return false;
        }
        catch
        {
            return false;
        }
    }
}

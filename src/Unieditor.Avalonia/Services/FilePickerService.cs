using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace Unieditor.Avalonia.Services;

public enum FilePickerMode
{
    Images,
    AnyFile,
}

/// <summary>
/// Thin async wrapper around Avalonia's storage-provider file picker with filters tailored
/// to image and generic file blocks. Missing or unavailable storage providers return an empty
/// selection so headless hosts and platforms without pickers fail softly.
/// </summary>
public sealed class FilePickerService
{
    public static FilePickerService Default { get; } = new();

    public async Task<IReadOnlyList<FileImportSource>> PickAsync(
        TopLevel? topLevel,
        FilePickerMode mode,
        bool allowMultiple = false,
        CancellationToken cancellationToken = default)
    {
        if (topLevel?.StorageProvider is not { CanOpen: true } storage)
        {
            return Array.Empty<FileImportSource>();
        }

        var options = new FilePickerOpenOptions
        {
            Title = mode == FilePickerMode.Images ? "Choose image" : "Choose file",
            AllowMultiple = allowMultiple,
            FileTypeFilter = [CreateFileType(mode)],
        };

        var files = await storage.OpenFilePickerAsync(options);
        cancellationToken.ThrowIfCancellationRequested();
        return await FileImportSource.FromStorageItemsAsync(files.Cast<IStorageItem>(), cancellationToken);
    }

    public static FilePickerFileType CreateFileType(FilePickerMode mode)
    {
        if (mode == FilePickerMode.Images)
        {
            return new FilePickerFileType("Images")
            {
                Patterns = ["*.png", "*.jpg", "*.jpeg", "*.gif", "*.webp", "*.bmp", "*.ico"],
                MimeTypes =
                [
                    "image/png",
                    "image/jpeg",
                    "image/gif",
                    "image/webp",
                    "image/bmp",
                    "image/x-icon",
                ],
                AppleUniformTypeIdentifiers = ["public.image"],
            };
        }

        return new FilePickerFileType("All files")
        {
            Patterns = ["*"],
            MimeTypes = ["*/*"],
            AppleUniformTypeIdentifiers = ["public.data"],
        };
    }
}

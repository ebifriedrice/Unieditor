#pragma warning disable xUnit1051
using Unieditor.Avalonia.Services;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class FilePickerServiceTests
{
    [Fact]
    public void ImageFilterAcceptsOnlyImagePatternsAndMimeTypes()
    {
        var filter = FilePickerService.CreateFileType(FilePickerMode.Images);

        Assert.Equal("Images", filter.Name);
        Assert.Contains("*.png", filter.Patterns!);
        Assert.Contains("*.jpg", filter.Patterns!);
        Assert.Contains("*.jpeg", filter.Patterns!);
        Assert.Contains("*.gif", filter.Patterns!);
        Assert.Contains("*.webp", filter.Patterns!);
        Assert.DoesNotContain("*.pdf", filter.Patterns!);
        Assert.DoesNotContain("*.mp4", filter.Patterns!);
        Assert.Contains("image/png", filter.MimeTypes!);
        Assert.Contains("image/gif", filter.MimeTypes!);
        Assert.Contains("image/webp", filter.MimeTypes!);
        Assert.DoesNotContain("application/pdf", filter.MimeTypes!);
        Assert.Equal(["public.image"], filter.AppleUniformTypeIdentifiers);
    }

    [Fact]
    public async Task AnyFileFilterAllowsAllFilesAndMissingTopLevelReturnsEmpty()
    {
        var filter = FilePickerService.CreateFileType(FilePickerMode.AnyFile);

        Assert.Equal("All files", filter.Name);
        Assert.Equal(["*"], filter.Patterns);
        Assert.Equal(["*/*"], filter.MimeTypes);
        Assert.Equal(["public.data"], filter.AppleUniformTypeIdentifiers);

        var service = new FilePickerService();
        var picked = await service.PickAsync(null, FilePickerMode.Images);
        Assert.Empty(picked);
    }

    [Fact]
    public async Task FromPathReadsFileMetadataAndFreshStreamsAndFromBytesRejectsNull()
    {
        var directory = Path.Combine(Path.GetTempPath(), "unieditor-picker-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "notes.txt");
        File.WriteAllText(path, "hello");
        try
        {
            var source = FileImportSource.FromPath(path);

            Assert.Equal("notes.txt", source.FileName);
            Assert.Equal(5, source.FileSize);
            Assert.Equal(path, source.LocalPath);
            Assert.Null(source.MimeType);

            using (var first = await source.OpenReadAsync())
            using (var reader = new StreamReader(first))
            {
                Assert.Equal("hello", reader.ReadToEnd());
            }

            using (var second = await source.OpenReadAsync())
            using (var reader = new StreamReader(second))
            {
                Assert.Equal("hello", reader.ReadToEnd());
            }

            var bytes = FileImportSource.FromBytes("data.bin", new byte[] { 1, 2, 3 });
            Assert.Equal(3, bytes.FileSize);
            Assert.Null(bytes.LocalPath);
            Assert.Throws<ArgumentNullException>(() => FileImportSource.FromBytes("x.bin", null!));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}

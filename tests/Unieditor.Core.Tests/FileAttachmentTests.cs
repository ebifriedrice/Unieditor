using System.Text.Json.Nodes;
using Unieditor.Core.Documents;
using Unieditor.Core.Files;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class FileAttachmentTests
{
    [Theory]
    [InlineData("preview.png", null, null, FileMediaKind.Image)]
    [InlineData("photo.JPEG", "application/octet-stream", null, FileMediaKind.Image)]
    [InlineData("anim.gif", "image/gif", null, FileMediaKind.Image)]
    [InlineData("anim.webp", null, null, FileMediaKind.Image)]
    [InlineData("clip.mp4", null, null, FileMediaKind.Video)]
    [InlineData("movie.mov", "video/quicktime", null, FileMediaKind.Video)]
    [InlineData("doc.pdf", null, null, FileMediaKind.Pdf)]
    [InlineData("upload.bin", "application/pdf", null, FileMediaKind.Pdf)]
    [InlineData("notes.txt", null, null, FileMediaKind.Generic)]
    [InlineData("vector.svg", "image/svg+xml", null, FileMediaKind.Generic)]
    [InlineData("blob", "video/webm", null, FileMediaKind.Video)]
    [InlineData(null, null, "https://example.com/files/clip.mp4?token=1", FileMediaKind.Video)]
    [InlineData("", null, "file:///tmp/attachments/abc-doc.pdf", FileMediaKind.Pdf)]
    public void ClassifyUsesMimeThenFileNameThenUrl(
        string? fileName,
        string? mime,
        string? url,
        FileMediaKind expected)
    {
        Assert.Equal(expected, FileAttachmentClassifier.Classify(fileName, mime, url));
    }

    [Theory]
    [InlineData(null, "file")]
    [InlineData("", "file")]
    [InlineData("   ", "file")]
    [InlineData(".", "file")]
    [InlineData("..", "file")]
    [InlineData("../secret.txt", "secret.txt")]
    [InlineData("..\\..\\secret.txt", "secret.txt")]
    [InlineData("/etc/passwd", "passwd")]
    [InlineData("a<b>c:d\"e|f?g*h.png", "a_b_c_d_e_f_g_h.png")]
    [InlineData("  report.pdf.  ", "report.pdf")]
    [InlineData("line\nbreak.txt", "line_break.txt")]
    public void SanitizeFileNameReducesToSafeSingleSegment(string? input, string expected)
    {
        Assert.Equal(expected, FileAttachmentClassifier.SanitizeFileName(input));
    }

    [Fact]
    public void SanitizeFileNamePreservesExtensionWhenTruncating()
    {
        var input = new string('a', 300) + ".png";
        var sanitized = FileAttachmentClassifier.SanitizeFileName(input);

        Assert.Equal(140, sanitized.Length);
        Assert.EndsWith(".png", sanitized);
        Assert.StartsWith("aaa", sanitized);
    }

    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(-5, "0 B")]
    [InlineData(512, "512 B")]
    [InlineData(1024, "1 KB")]
    [InlineData(6790, "6.6 KB")]
    [InlineData(2516582, "2.4 MB")]
    [InlineData(1073741824, "1 GB")]
    [InlineData(1536, "1.5 KB")]
    public void FormatFileSizeUsesCompactBinaryUnits(long bytes, string expected)
    {
        Assert.Equal(expected, FileAttachmentClassifier.FormatFileSize(bytes));
    }

    [Theory]
    [InlineData("notes.txt", null, "text/plain")]
    [InlineData("preview.png", null, "image/png")]
    [InlineData("clip.mp4", null, "video/mp4")]
    [InlineData("doc.pdf", null, "application/pdf")]
    [InlineData("file.unknown", null, "application/octet-stream")]
    [InlineData("photo.jpg", "image/jpeg; charset=binary", "image/jpeg")]
    [InlineData("photo.jpg", "application/octet-stream", "image/jpeg")]
    [InlineData("blob", "application/x-thing", "application/x-thing")]
    public void NormalizeMimeTypePrefersSpecificDeclaredTypeAndInfersMissing(
        string fileName,
        string? declared,
        string expected)
    {
        Assert.Equal(expected, FileAttachmentClassifier.NormalizeMimeType(declared, fileName));
    }

    [Fact]
    public void GetFileNameFromUrlDecodesLastSegment()
    {
        Assert.Equal("my report.pdf", FileAttachmentClassifier.GetFileNameFromUrl("https://example.com/a/my%20report.pdf?x=1"));
        Assert.Equal("abc-preview.png", FileAttachmentClassifier.GetFileNameFromUrl("file:///tmp/attachments/abc-preview.png"));
        Assert.Equal(string.Empty, FileAttachmentClassifier.GetFileNameFromUrl("https://example.com/"));
        Assert.Equal(string.Empty, FileAttachmentClassifier.GetFileNameFromUrl(null));
    }

    [Fact]
    public void AttachmentAttributesRoundTripMetadataAndClassifyWhenHintIsMissing()
    {
        var attachment = new StoredFileAttachment(
            "file:///tmp/attachments/abc-clip.mp4",
            "clip.mp4",
            50320,
            "video/mp4",
            FileMediaKind.Video);

        var attributes = FileAttachmentAttributes.CreatePatch(attachment);
        Assert.Equal("file:///tmp/attachments/abc-clip.mp4", attributes.GetString(AttributeKeys.Url));
        Assert.Equal("clip.mp4", attributes.GetString(AttributeKeys.FileName));
        Assert.Equal(50320L, attributes.GetLong(AttributeKeys.FileSize));
        Assert.Equal("video/mp4", attributes.GetString(AttributeKeys.MimeType));
        Assert.Equal("video", attributes.GetString(AttributeKeys.MediaKind));
        Assert.Equal(attachment, FileAttachmentAttributes.Read(attributes));

        var legacy = Attributes.Empty
            .Set(AttributeKeys.Url, "file:///tmp/attachments/abc-doc.pdf")
            .Set(AttributeKeys.FileName, "doc.pdf")
            .Set(AttributeKeys.FileSize, 6789);
        var read = FileAttachmentAttributes.Read(legacy);
        Assert.NotNull(read);
        Assert.Equal(FileMediaKind.Pdf, read!.MediaKind);
        Assert.Equal(6789, read.FileSize);
        Assert.Equal(string.Empty, read.MimeType);
    }

    [Fact]
    public void AttachmentAttributesRemovalPatchDropsAllKeysAndKeepsUnknownAttributes()
    {
        var attributes = FileAttachmentAttributes.CreatePatch(
                new StoredFileAttachment("file:///a.png", "a.png", 10, "image/png", FileMediaKind.Image))
            .Set("custom", "keep");

        var cleared = attributes.Merge(FileAttachmentAttributes.CreateRemovalPatch()).WithoutNulls();

        Assert.False(cleared.ContainsKey(AttributeKeys.Url));
        Assert.False(cleared.ContainsKey(AttributeKeys.FileName));
        Assert.False(cleared.ContainsKey(AttributeKeys.FileSize));
        Assert.False(cleared.ContainsKey(AttributeKeys.MimeType));
        Assert.False(cleared.ContainsKey(AttributeKeys.MediaKind));
        Assert.Equal("keep", cleared.GetString("custom"));
        Assert.Null(FileAttachmentAttributes.Read(cleared));
    }

    [Fact]
    public void MediaKindAttributeValuesRoundTrip()
    {
        foreach (var kind in Enum.GetValues<FileMediaKind>())
        {
            var value = kind.ToAttributeValue();
            Assert.True(FileMediaKindExtensions.TryParseAttribute(value, out var parsed));
            Assert.Equal(kind, parsed);
        }

        Assert.True(FileMediaKindExtensions.TryParseAttribute("file", out var generic));
        Assert.Equal(FileMediaKind.Generic, generic);
        Assert.False(FileMediaKindExtensions.TryParseAttribute("future", out var fallback));
        Assert.Equal(FileMediaKind.Generic, fallback);
    }
}

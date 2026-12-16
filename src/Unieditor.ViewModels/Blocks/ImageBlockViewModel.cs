using Unieditor.Core.Documents;
using Unieditor.Core.Files;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// View model for an image block. An empty image block renders an inline upload card; once an
/// attachment is present the view renders a responsive image preview with static or animated
/// GIF/WebP decoding. Only image attachments are accepted so a drop or picker selection can
/// never leave a non-image file in an image block.
/// </summary>
public sealed partial class ImageBlockViewModel : FileAttachmentBlockViewModel
{
    public ImageBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
        : base(editor, node, path, depth)
    {
    }

    public override string ExpectedBlockType => BlockTypes.Image;

    public override bool CanAcceptImagesOnly => true;

    protected override FileMediaKind ResolveMediaKind(StoredFileAttachment attachment)
    {
        if (attachment.MediaKind == FileMediaKind.Image)
        {
            return FileMediaKind.Image;
        }

        // Tolerate hand-written documents with a missing hint: classify from metadata first.
        var classified = FileAttachmentClassifier.Classify(
            attachment.FileName,
            attachment.MimeType,
            attachment.Url);
        return classified == FileMediaKind.Image ? FileMediaKind.Image : attachment.MediaKind;
    }
}

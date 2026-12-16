using Unieditor.Core.Documents;
using Unieditor.Core.Files;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// View model for a generic file block. It accepts any file and dispatches on the resolved
/// media kind: images reuse the animated image preview, videos and PDFs get inline previews
/// through their dedicated views, and everything else renders as an attachment card. The
/// media kind comes from the stored hint when present and is otherwise reclassified from the
/// file name, MIME type and URL so legacy or hand-written documents still preview correctly.
/// </summary>
public sealed partial class FileBlockViewModel : FileAttachmentBlockViewModel
{
    public FileBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
        : base(editor, node, path, depth)
    {
    }

    public override string ExpectedBlockType => BlockTypes.File;

    public override bool CanAcceptImagesOnly => false;

}

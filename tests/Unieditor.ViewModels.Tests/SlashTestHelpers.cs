using Unieditor.Core.Documents;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Menus;

namespace Unieditor.ViewModels.Tests;

internal static class SlashTestHelpers
{
    public static EditorViewModel EditorAt(string text = "", int offset = 0)
    {
        return new EditorViewModel(TestHelpers.Collapsed(
            TestHelpers.Page(TestHelpers.Paragraph(text)),
            new NodePath(0),
            offset));
    }

    public static EditorViewModel EditorAt(NodePath path, int offset, params Node[] blocks)
    {
        return new EditorViewModel(TestHelpers.Collapsed(
            TestHelpers.Page(blocks),
            path,
            offset));
    }

    public static string BlockText(Document document, NodePath path)
    {
        return document.GetNode(path).Delta!.PlainText;
    }

    public static string TextOf(EditorViewModel editor, params int[] pathSegments)
    {
        var node = editor.State.Document.GetNode(new NodePath(pathSegments));
        return node.Delta!.PlainText;
    }

    public static BlockMenuItem CatalogItem(BlockInsertKind kind)
    {
        return BlockMenuCatalog.CreateDefault().Single(item => item.Kind == kind);
    }

    public static void TypeQuery(EditorViewModel editor, string query)
    {
        if (query.Length > 0)
        {
            editor.InsertText(query);
        }
    }
}

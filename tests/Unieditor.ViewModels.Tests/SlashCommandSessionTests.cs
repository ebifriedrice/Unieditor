using Unieditor.Core.Documents;
using Unieditor.Core.Editing;
using Unieditor.Core.Input;
using Unieditor.ViewModels;
using Unieditor.ViewModels.Menus;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class SlashCommandSessionTests
{
    [Fact]
    public void TypingQueryUpdatesDocumentQueryMenuFilterAndCaretInPlace()
    {
        (string Query, BlockInsertKind[] Expected)[] cases =
        [
            ("head", [BlockInsertKind.Heading1, BlockInsertKind.Heading2, BlockInsertKind.Heading3]),
            ("h2", [BlockInsertKind.Heading2]),
            ("bullet", [BlockInsertKind.BulletedList]),
            ("todo", [BlockInsertKind.TodoList]),
            ("columns", [BlockInsertKind.Columns2, BlockInsertKind.Columns3]),
            ("code", [BlockInsertKind.CodeBlock]),
            ("equation", [BlockInsertKind.MathBlock]),
        ];

        foreach (var (query, expected) in cases)
        {
            var editor = SlashTestHelpers.EditorAt();
            editor.InsertText("/");
            editor.InsertText(query);

            var path = new NodePath(0);
            Assert.Equal("/" + query, SlashTestHelpers.BlockText(editor.State.Document, path));
            Assert.Equal(
                DocumentSelection.Collapsed(new DocumentPosition(path, 1 + query.Length)),
                editor.State.Selection);
            Assert.True(editor.Slash.IsOpen);
            Assert.Equal(query, editor.Slash.Query);
            Assert.Equal(query, editor.Slash.Menu.Query);
            Assert.Equal(expected, editor.Slash.Menu.Items.Select(item => item.Kind));
            Assert.Equal(0, editor.Slash.Menu.SelectedIndex);
            Assert.Equal(expected[0], editor.Slash.Menu.SelectedItem?.Kind);
            Assert.True(editor.Slash.Menu.HasItems);
        }
    }
}

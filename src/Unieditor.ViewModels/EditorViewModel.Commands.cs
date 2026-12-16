using CommunityToolkit.Mvvm.Input;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;
using Unieditor.ViewModels.Blocks;

namespace Unieditor.ViewModels;

public partial class EditorViewModel
{
    [RelayCommand(CanExecute = nameof(CanUndo))]
    public void Undo()
    {
        State.Undo();
    }

    [RelayCommand(CanExecute = nameof(CanRedo))]
    public void Redo()
    {
        State.Redo();
    }

    [RelayCommand]
    public void ToggleBold()
    {
        if (!IsEditable)
        {
            return;
        }

        FormattingCommands.ToggleBold(State);
    }

    [RelayCommand]
    public void ToggleItalic()
    {
        if (!IsEditable)
        {
            return;
        }

        FormattingCommands.ToggleItalic(State);
    }

    [RelayCommand]
    public void ToggleUnderline()
    {
        if (!IsEditable)
        {
            return;
        }

        FormattingCommands.ToggleUnderline(State);
    }

    [RelayCommand]
    public void ToggleStrikethrough()
    {
        if (!IsEditable)
        {
            return;
        }

        FormattingCommands.ToggleStrikethrough(State);
    }

    [RelayCommand]
    public void ToggleInlineCode()
    {
        if (!IsEditable)
        {
            return;
        }

        FormattingCommands.ToggleInlineCode(State);
    }

    [RelayCommand]
    public void Indent()
    {
        if (!IsEditable)
        {
            return;
        }

        BlockCommands.Indent(State);
    }

    [RelayCommand]
    public void Outdent()
    {
        if (!IsEditable)
        {
            return;
        }

        BlockCommands.Outdent(State);
    }

    [RelayCommand]
    public void SelectAll()
    {
        SelectionCommands.SelectAll(State);
    }

    public bool SetBlockType(string type, int? level = null)
    {
        if (!IsEditable)
        {
            return false;
        }

        return BlockCommands.SetBlockType(State, type, level);
    }

    public bool SetParagraph()
    {
        return SetBlockType(BlockTypes.Paragraph);
    }

    public bool SetHeading(int level = 1)
    {
        return SetBlockType(BlockTypes.Heading, level);
    }

    public bool SetBulletedList()
    {
        return SetBlockType(BlockTypes.BulletedList);
    }

    public bool SetNumberedList()
    {
        return SetBlockType(BlockTypes.NumberedList);
    }

    public bool SetTodoList()
    {
        return SetBlockType(BlockTypes.TodoList);
    }

    public bool SetQuote()
    {
        return SetBlockType(BlockTypes.Quote);
    }

    public bool InsertCodeBlock()
    {
        return InsertExtensionBlock(BlockTypes.Code);
    }

    public bool InsertCallout()
    {
        return InsertExtensionBlock(BlockTypes.Callout);
    }

    /// <summary>
    /// Inserts a non-text math block at the current selection, replacing an empty plain
    /// paragraph in place or placing the block after the caret block. A non-empty
    /// <paramref name="latex"/> is stored in the block's latex attribute. Selection moves to
    /// the following paragraph as with other non-text insertions. Returns false when the
    /// editor is read-only or there is no usable caret block.
    /// </summary>
    public bool InsertMathBlock(string latex = "")
    {
        if (!IsEditable)
        {
            return false;
        }

        Attributes? attributes = string.IsNullOrEmpty(latex)
            ? null
            : Attributes.Empty.Set(AttributeKeys.Latex, latex);
        return BlockCommands.InsertBlockAtSelection(State, BlockTypes.Math, attributes).HasValue;
    }

    public bool InsertColumns(int count = 2)
    {
        if (!IsEditable)
        {
            return false;
        }

        return BlockCommands.InsertColumns(State, count).HasValue;
    }

    private bool InsertExtensionBlock(string type)
    {
        if (!IsEditable)
        {
            return false;
        }

        return BlockCommands.InsertBlockAtSelection(State, type).HasValue;
    }

    public bool ToggleTodo(TodoBlockViewModel? block)
    {
        if (!IsEditable || block is null)
        {
            return false;
        }

        return BlockCommands.ToggleTodo(State, block.Path);
    }
}

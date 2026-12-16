using Unieditor.Core.Blocks;
using Unieditor.Core.Documents;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class BlockRegistryTests
{
    [Fact]
    public void DefaultRegistryDescribesBuiltInBlocks()
    {
        var registry = BlockRegistry.CreateDefault();

        var page = registry.Get(BlockTypes.Page);
        Assert.True(page.IsContainer);
        Assert.True(page.AllowsChildren);
        Assert.False(page.IsTextBlock);

        var paragraph = registry.Get(BlockTypes.Paragraph);
        Assert.True(paragraph.IsTextBlock);
        Assert.True(paragraph.AllowsChildren);
        Assert.True(paragraph.IsIndentable);
        Assert.Equal(EnterMode.SplitTextBlock, paragraph.EnterMode);
        Assert.Equal(BlockTypes.Paragraph, paragraph.ContinuationType);

        var heading = registry.Get(BlockTypes.Heading);
        Assert.True(heading.IsTextBlock);
        Assert.False(heading.IsIndentable);
        Assert.Equal(BlockTypes.Paragraph, heading.ContinuationType);

        var bulleted = registry.Get(BlockTypes.BulletedList);
        Assert.True(bulleted.IsListLike);
        Assert.True(bulleted.IsIndentable);
        Assert.False(bulleted.IsChecklist);
        Assert.Equal(BlockTypes.BulletedList, bulleted.ContinuationType);
        Assert.Equal(BlockTypes.Paragraph, bulleted.EmptyEnterFallbackType);

        var numbered = registry.Get(BlockTypes.NumberedList);
        Assert.True(numbered.IsListLike);
        Assert.Equal(BlockTypes.NumberedList, numbered.ContinuationType);

        var todo = registry.Get(BlockTypes.TodoList);
        Assert.True(todo.IsListLike);
        Assert.True(todo.IsChecklist);
        Assert.Equal(BlockTypes.TodoList, todo.ContinuationType);
        Assert.Equal(BlockTypes.Paragraph, todo.EmptyEnterFallbackType);

        var quote = registry.Get(BlockTypes.Quote);
        Assert.True(quote.IsTextBlock);
        Assert.False(quote.IsIndentable);
        Assert.Equal(BlockTypes.Quote, quote.ContinuationType);

        var divider = registry.Get(BlockTypes.Divider);
        Assert.False(divider.IsTextBlock);
        Assert.True(divider.IsVoid);
        Assert.False(divider.AllowsChildren);
        Assert.Equal(EnterMode.InsertParagraphAfter, divider.EnterMode);

        var image = registry.Get(BlockTypes.Image);
        Assert.True(image.IsVoid);
        Assert.Equal(EnterMode.InsertParagraphAfter, image.EnterMode);

        var file = registry.Get(BlockTypes.File);
        Assert.False(file.IsTextBlock);
        Assert.True(file.IsVoid);
        Assert.False(file.AllowsChildren);
        Assert.False(file.IsIndentable);
        Assert.Equal(EnterMode.InsertParagraphAfter, file.EnterMode);

        var table = registry.Get(BlockTypes.Table);
        Assert.True(table.IsContainer);
        Assert.False(table.IsTextBlock);
        Assert.Equal(EnterMode.InsertParagraphAfter, table.EnterMode);

        var cell = registry.Get(BlockTypes.TableCell);
        Assert.True(cell.IsContainer);
        Assert.False(cell.IsTextBlock);

        var code = registry.Get(BlockTypes.Code);
        Assert.True(code.IsTextBlock);
        Assert.False(code.AllowsChildren);
        Assert.False(code.IsIndentable);
        Assert.Equal(EnterMode.SoftLineBreak, code.EnterMode);

        var math = registry.Get(BlockTypes.Math);
        Assert.False(math.IsTextBlock);
        Assert.False(math.AllowsChildren);
        Assert.False(math.IsContainer);
        Assert.False(math.IsIndentable);
        Assert.Equal(EnterMode.InsertParagraphAfter, math.EnterMode);

        var callout = registry.Get(BlockTypes.Callout);
        Assert.True(callout.IsTextBlock);
        Assert.False(callout.AllowsChildren);
        Assert.False(callout.IsIndentable);
        Assert.Equal(EnterMode.SplitTextBlock, callout.EnterMode);
        Assert.Equal(BlockTypes.Paragraph, callout.ContinuationType);
        Assert.Equal(BlockTypes.Paragraph, callout.EmptyEnterFallbackType);

        var columnList = registry.Get(BlockTypes.ColumnList);
        Assert.True(columnList.IsContainer);
        Assert.True(columnList.AllowsChildren);
        Assert.False(columnList.IsTextBlock);
        Assert.False(columnList.IsIndentable);
        Assert.Equal(EnterMode.InsertParagraphAfter, columnList.EnterMode);

        var column = registry.Get(BlockTypes.Column);
        Assert.True(column.IsContainer);
        Assert.True(column.AllowsChildren);
        Assert.False(column.IsTextBlock);
        Assert.False(column.IsIndentable);
        Assert.Equal(EnterMode.InsertParagraphAfter, column.EnterMode);

        Assert.Equal(20, registry.Count);
        Assert.True(registry.Definitions.Count == registry.Count);
    }

    [Theory]
    [InlineData(BlockTypes.Bookmark)]
    [InlineData(BlockTypes.Video)]
    [InlineData(BlockTypes.Pdf)]
    public void DefaultRegistryDescribesLinkCardsAsNonTextLeafBlocks(string type)
    {
        var registry = BlockRegistry.CreateDefault();

        Assert.True(registry.TryGet(type, out var definition));
        Assert.Equal(type, definition.Type);
        Assert.False(definition.IsTextBlock);
        Assert.False(definition.AllowsChildren);
        Assert.False(definition.IsIndentable);
        Assert.False(definition.IsContainer);
        Assert.False(definition.IsListLike);
        Assert.False(definition.IsChecklist);
        Assert.Equal(EnterMode.InsertParagraphAfter, definition.EnterMode);
    }

    [Fact]
    public void UnknownTypeGetsSafeNonTextLeafFallback()
    {
        var registry = BlockRegistry.CreateDefault();

        Assert.False(registry.TryGet("mystery", out _));
        var fallback = registry.Get("mystery");

        Assert.Equal("mystery", fallback.Type);
        Assert.False(fallback.IsTextBlock);
        Assert.False(fallback.AllowsChildren);
        Assert.False(fallback.IsIndentable);
        Assert.False(fallback.IsListLike);
        Assert.False(fallback.IsChecklist);
        Assert.Equal(EnterMode.InsertParagraphAfter, fallback.EnterMode);
        Assert.Throws<ArgumentNullException>(() => registry.Get(null!));
        Assert.Throws<ArgumentNullException>(() => registry.TryGet(null!, out _));
    }

    [Fact]
    public void RegisterAddsCustomDefinitionAndRejectsInvalidOrDuplicate()
    {
        var registry = BlockRegistry.CreateDefault();
        var codeBlock = new BlockDefinition
        {
            Type = "code_block",
            IsTextBlock = true,
            AllowsChildren = true,
            EnterMode = EnterMode.SoftLineBreak,
            ContinuationType = "code_block",
        };

        Assert.Same(registry, registry.Register(codeBlock));
        Assert.True(registry.TryGet("code_block", out var found));
        Assert.Same(codeBlock, found);
        Assert.Same(codeBlock, registry.Get("code_block"));

        Assert.Throws<ArgumentNullException>(() => registry.Register(null!));
        Assert.Throws<ArgumentException>(() => registry.Register(codeBlock));
        Assert.Throws<ArgumentException>(() => registry.Register(new BlockDefinition { Type = " " }));
        Assert.Throws<ArgumentException>(() => registry.Register(new BlockDefinition
        {
            Type = "bad",
            IsTextBlock = false,
            EnterMode = EnterMode.SplitTextBlock,
        }));
        Assert.Throws<ArgumentException>(() => registry.Register(new BlockDefinition
        {
            Type = "void_text",
            IsTextBlock = true,
            IsVoid = true,
        }));
        Assert.Throws<ArgumentException>(() => registry.Register(new BlockDefinition
        {
            Type = "void_children",
            IsVoid = true,
            AllowsChildren = true,
        }));
        Assert.Throws<ArgumentException>(() => registry.Register(new BlockDefinition
        {
            Type = "checklist_not_list",
            IsTextBlock = true,
            IsChecklist = true,
            IsListLike = false,
        }));
        Assert.Throws<ArgumentException>(() => registry.Register(new BlockDefinition
        {
            Type = "bad_continuation",
            IsTextBlock = true,
            ContinuationType = " ",
        }));
        Assert.Throws<ArgumentException>(() => registry.Register(new BlockDefinition
        {
            Type = "bad_fallback",
            IsTextBlock = true,
            EmptyEnterFallbackType = " ",
        }));
        Assert.Throws<ArgumentException>(() => registry.Register(new BlockDefinition
        {
            Type = "bad_mode",
            IsTextBlock = true,
            EnterMode = (EnterMode)99,
        }));
    }

    [Fact]
    public void RegistryIsExtensibleWithCustomContainerAndCallout()
    {
        var registry = BlockRegistry.CreateDefault();
        registry.Register(new BlockDefinition
        {
            Type = "panel",
            IsContainer = true,
            AllowsChildren = true,
            EnterMode = EnterMode.InsertParagraphAfter,
        });
        registry.Register(new BlockDefinition
        {
            Type = "card",
            IsTextBlock = true,
            AllowsChildren = true,
            EnterMode = EnterMode.SplitTextBlock,
            ContinuationType = "card",
        });

        var panel = registry.Get("panel");
        Assert.True(panel.IsContainer);
        Assert.True(panel.AllowsChildren);
        Assert.Equal(EnterMode.InsertParagraphAfter, panel.EnterMode);

        var card = registry.Get("card");
        Assert.True(card.IsTextBlock);
        Assert.Equal("card", card.ContinuationType);
        Assert.Equal(EnterMode.SplitTextBlock, card.EnterMode);
    }
}

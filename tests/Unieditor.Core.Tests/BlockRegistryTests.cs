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

        var table = registry.Get(BlockTypes.Table);
        Assert.True(table.IsContainer);
        Assert.False(table.IsTextBlock);
        Assert.Equal(EnterMode.InsertParagraphAfter, table.EnterMode);

        var cell = registry.Get(BlockTypes.TableCell);
        Assert.True(cell.IsContainer);
        Assert.False(cell.IsTextBlock);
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
            Type = "columns",
            IsContainer = true,
            AllowsChildren = true,
            EnterMode = EnterMode.InsertParagraphAfter,
        });
        registry.Register(new BlockDefinition
        {
            Type = "callout",
            IsTextBlock = true,
            AllowsChildren = true,
            EnterMode = EnterMode.SplitTextBlock,
            ContinuationType = "callout",
        });

        var columns = registry.Get("columns");
        Assert.True(columns.IsContainer);
        Assert.True(columns.AllowsChildren);
        Assert.Equal(EnterMode.InsertParagraphAfter, columns.EnterMode);

        var callout = registry.Get("callout");
        Assert.True(callout.IsTextBlock);
        Assert.Equal("callout", callout.ContinuationType);
        Assert.Equal(EnterMode.SplitTextBlock, callout.EnterMode);
    }
}

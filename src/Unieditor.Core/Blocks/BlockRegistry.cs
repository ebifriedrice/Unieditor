using Unieditor.Core.Documents;

namespace Unieditor.Core.Blocks;

/// <summary>
/// Maps block type strings to <see cref="BlockDefinition"/> metadata. Built-in definitions
/// cover the core document block types; extension code can register additional block types.
/// Unknown types resolve to a safe fallback definition: a non-text leaf whose Enter behavior
/// inserts a new paragraph after it.
/// </summary>
public sealed class BlockRegistry
{
    private readonly Dictionary<string, BlockDefinition> _definitions = new(StringComparer.Ordinal);

    public IReadOnlyCollection<BlockDefinition> Definitions => _definitions.Values;

    public int Count => _definitions.Count;

    /// <summary>
    /// Creates a registry populated with the built-in block definitions.
    /// </summary>
    public static BlockRegistry CreateDefault()
    {
        var registry = new BlockRegistry();
        registry.Register(new BlockDefinition
        {
            Type = BlockTypes.Page,
            IsContainer = true,
            AllowsChildren = true,
            EnterMode = EnterMode.InsertParagraphAfter,
        });
        registry.Register(new BlockDefinition
        {
            Type = BlockTypes.Paragraph,
            IsTextBlock = true,
            AllowsChildren = true,
            IsIndentable = true,
            EnterMode = EnterMode.SplitTextBlock,
            ContinuationType = BlockTypes.Paragraph,
        });
        registry.Register(new BlockDefinition
        {
            Type = BlockTypes.Heading,
            IsTextBlock = true,
            AllowsChildren = true,
            IsIndentable = false,
            EnterMode = EnterMode.SplitTextBlock,
            ContinuationType = BlockTypes.Paragraph,
        });
        registry.Register(new BlockDefinition
        {
            Type = BlockTypes.BulletedList,
            IsTextBlock = true,
            AllowsChildren = true,
            IsIndentable = true,
            IsListLike = true,
            EnterMode = EnterMode.SplitTextBlock,
            ContinuationType = BlockTypes.BulletedList,
            EmptyEnterFallbackType = BlockTypes.Paragraph,
        });
        registry.Register(new BlockDefinition
        {
            Type = BlockTypes.NumberedList,
            IsTextBlock = true,
            AllowsChildren = true,
            IsIndentable = true,
            IsListLike = true,
            EnterMode = EnterMode.SplitTextBlock,
            ContinuationType = BlockTypes.NumberedList,
            EmptyEnterFallbackType = BlockTypes.Paragraph,
        });
        registry.Register(new BlockDefinition
        {
            Type = BlockTypes.TodoList,
            IsTextBlock = true,
            AllowsChildren = true,
            IsIndentable = true,
            IsListLike = true,
            IsChecklist = true,
            EnterMode = EnterMode.SplitTextBlock,
            ContinuationType = BlockTypes.TodoList,
            EmptyEnterFallbackType = BlockTypes.Paragraph,
        });
        registry.Register(new BlockDefinition
        {
            Type = BlockTypes.Quote,
            IsTextBlock = true,
            AllowsChildren = true,
            IsIndentable = false,
            EnterMode = EnterMode.SplitTextBlock,
            ContinuationType = BlockTypes.Quote,
        });
        registry.Register(new BlockDefinition
        {
            Type = BlockTypes.Divider,
            IsVoid = true,
            EnterMode = EnterMode.InsertParagraphAfter,
        });
        registry.Register(new BlockDefinition
        {
            Type = BlockTypes.Image,
            IsVoid = true,
            EnterMode = EnterMode.InsertParagraphAfter,
        });
        registry.Register(new BlockDefinition
        {
            Type = BlockTypes.File,
            IsVoid = true,
            EnterMode = EnterMode.InsertParagraphAfter,
        });
        registry.Register(new BlockDefinition
        {
            Type = BlockTypes.Table,
            IsContainer = true,
            AllowsChildren = true,
            EnterMode = EnterMode.InsertParagraphAfter,
        });
        registry.Register(new BlockDefinition
        {
            Type = BlockTypes.TableCell,
            IsContainer = true,
            AllowsChildren = true,
            EnterMode = EnterMode.InsertParagraphAfter,
        });
        registry.Register(new BlockDefinition
        {
            Type = BlockTypes.Code,
            IsTextBlock = true,
            EnterMode = EnterMode.SoftLineBreak,
        });
        registry.Register(new BlockDefinition
        {
            Type = BlockTypes.Math,
            IsTextBlock = false,
            AllowsChildren = false,
            IsIndentable = false,
            EnterMode = EnterMode.InsertParagraphAfter,
        });
        registry.Register(new BlockDefinition
        {
            Type = BlockTypes.Callout,
            IsTextBlock = true,
            EnterMode = EnterMode.SplitTextBlock,
            ContinuationType = BlockTypes.Paragraph,
            EmptyEnterFallbackType = BlockTypes.Paragraph,
        });
        registry.Register(new BlockDefinition
        {
            Type = BlockTypes.ColumnList,
            IsContainer = true,
            AllowsChildren = true,
            EnterMode = EnterMode.InsertParagraphAfter,
        });
        registry.Register(new BlockDefinition
        {
            Type = BlockTypes.Column,
            IsContainer = true,
            AllowsChildren = true,
            EnterMode = EnterMode.InsertParagraphAfter,
        });
        registry.Register(new BlockDefinition
        {
            Type = BlockTypes.Bookmark,
            IsTextBlock = false,
            AllowsChildren = false,
            IsIndentable = false,
            EnterMode = EnterMode.InsertParagraphAfter,
        });
        registry.Register(new BlockDefinition
        {
            Type = BlockTypes.Video,
            IsTextBlock = false,
            AllowsChildren = false,
            IsIndentable = false,
            EnterMode = EnterMode.InsertParagraphAfter,
        });
        registry.Register(new BlockDefinition
        {
            Type = BlockTypes.Pdf,
            IsTextBlock = false,
            AllowsChildren = false,
            IsIndentable = false,
            EnterMode = EnterMode.InsertParagraphAfter,
        });
        return registry;
    }

    /// <summary>
    /// Registers a new block definition. Returns this registry so registrations can be chained.
    /// </summary>
    public BlockRegistry Register(BlockDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        Validate(definition);

        if (_definitions.ContainsKey(definition.Type))
        {
            throw new ArgumentException(
                $"A block definition for type '{definition.Type}' is already registered.",
                nameof(definition));
        }

        _definitions.Add(definition.Type, definition);
        return this;
    }

    public bool TryGet(string type, out BlockDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (_definitions.TryGetValue(type, out var found))
        {
            definition = found;
            return true;
        }

        definition = null!;
        return false;
    }

    /// <summary>
    /// Returns the registered definition for <paramref name="type"/>, or a safe fallback for
    /// unknown types that treats the block as a non-text leaf whose Enter inserts a paragraph.
    /// </summary>
    public BlockDefinition Get(string type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (_definitions.TryGetValue(type, out var definition))
        {
            return definition;
        }

        return new BlockDefinition
        {
            Type = type,
            IsTextBlock = false,
            AllowsChildren = false,
            IsIndentable = false,
            IsListLike = false,
            IsChecklist = false,
            EnterMode = EnterMode.InsertParagraphAfter,
        };
    }

    private static void Validate(BlockDefinition definition)
    {
        if (string.IsNullOrWhiteSpace(definition.Type))
        {
            throw new ArgumentException("Block definition type must be a non-empty string.", nameof(definition));
        }

        if (!Enum.IsDefined(definition.EnterMode))
        {
            throw new ArgumentException(
                $"Block definition '{definition.Type}' has an unknown enter mode.",
                nameof(definition));
        }

        if (definition.EnterMode == EnterMode.SplitTextBlock && !definition.IsTextBlock)
        {
            throw new ArgumentException(
                $"Block definition '{definition.Type}' cannot split text because it is not a text block.",
                nameof(definition));
        }

        if (definition.IsVoid && definition.IsTextBlock)
        {
            throw new ArgumentException(
                $"Void block definition '{definition.Type}' cannot be a text block.",
                nameof(definition));
        }

        if (definition.IsVoid && definition.AllowsChildren)
        {
            throw new ArgumentException(
                $"Void block definition '{definition.Type}' cannot allow children.",
                nameof(definition));
        }

        if (definition.IsChecklist && !definition.IsListLike)
        {
            throw new ArgumentException(
                $"Checklist block definition '{definition.Type}' must also be list-like.",
                nameof(definition));
        }

        if (definition.ContinuationType is not null && string.IsNullOrWhiteSpace(definition.ContinuationType))
        {
            throw new ArgumentException(
                $"Block definition '{definition.Type}' has an empty continuation type.",
                nameof(definition));
        }

        if (definition.EmptyEnterFallbackType is not null &&
            string.IsNullOrWhiteSpace(definition.EmptyEnterFallbackType))
        {
            throw new ArgumentException(
                $"Block definition '{definition.Type}' has an empty empty-enter fallback type.",
                nameof(definition));
        }
    }
}

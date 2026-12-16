using Unieditor.ViewModels.Blocks;

namespace Unieditor.ViewModels.Toolbar;

/// <summary>
/// Shared word and character counts for a block's plain text. Desktop action menus and the
/// mobile actions sheet both format the same summary so footers never drift apart.
/// </summary>
public static class BlockTextStatistics
{
    /// <summary>
    /// Returns the plain text of a block, preferring the presentation content for text blocks
    /// and falling back to the underlying node delta for non-text or detached blocks.
    /// </summary>
    public static string GetBlockText(BlockViewModel? block)
    {
        if (block is null)
        {
            return string.Empty;
        }

        if (block is TextBlockViewModel textBlock)
        {
            return textBlock.Content.PlainText;
        }

        return block.Node.Delta?.PlainText ?? string.Empty;
    }

    /// <summary>Counts whitespace-separated words in <paramref name="text"/>.</summary>
    public static int CountWords(string text)
    {
        var words = 0;
        var inWord = false;
        foreach (var character in text)
        {
            if (char.IsWhiteSpace(character))
            {
                inWord = false;
            }
            else if (!inWord)
            {
                words++;
                inWord = true;
            }
        }

        return words;
    }

    /// <summary>
    /// Formats the summary line (for example "5 words, 34 characters") for a block, or an
    /// empty string when the block is missing.
    /// </summary>
    public static string Format(BlockViewModel? block)
    {
        if (block is null)
        {
            return string.Empty;
        }

        var text = GetBlockText(block);
        var words = CountWords(text);
        var characters = text.Length;
        return $"{words} {(words == 1 ? "word" : "words")}, " +
            $"{characters} {(characters == 1 ? "character" : "characters")}";
    }
}

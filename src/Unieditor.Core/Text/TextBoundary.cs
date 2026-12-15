using System.Globalization;
using System.Text;

namespace Unieditor.Core.Text;

/// <summary>
/// Grapheme, word and line boundary helpers for UTF-16 text offsets. Indices follow .NET
/// string conventions: they are code-unit offsets in the range [0, text.Length].
/// </summary>
public static class TextBoundary
{
    public static int PreviousGrapheme(string text, int index)
    {
        Validate(text, index);
        if (index <= 0)
        {
            return 0;
        }

        var boundaries = GetBoundaries(text);
        var i = boundaries.Length - 1;
        while (i > 0 && boundaries[i] >= index)
        {
            i--;
        }

        return boundaries[i];
    }

    public static int NextGrapheme(string text, int index)
    {
        Validate(text, index);
        if (index >= text.Length)
        {
            return text.Length;
        }

        var boundaries = GetBoundaries(text);
        foreach (var boundary in boundaries)
        {
            if (boundary > index)
            {
                return boundary;
            }
        }

        return text.Length;
    }

    /// <summary>
    /// Returns the double-click word range containing <paramref name="index"/>. Letters,
    /// digits, underscore and CJK ideographs form words; combining marks stay with their
    /// base grapheme. When the position is not on a word, the containing grapheme is returned.
    /// </summary>
    public static (int Start, int Length) WordAt(string text, int index)
    {
        Validate(text, index);
        if (text.Length == 0)
        {
            return (0, 0);
        }

        var clusters = GetClusters(text);
        var target = FindClusterAtOrAfter(clusters, index);
        if (!clusters[target].IsWord)
        {
            var cluster = clusters[target];
            return (cluster.Start, cluster.Length);
        }

        var startCluster = target;
        while (startCluster > 0 && clusters[startCluster - 1].IsWord)
        {
            startCluster--;
        }

        var endCluster = target;
        while (endCluster + 1 < clusters.Count && clusters[endCluster + 1].IsWord)
        {
            endCluster++;
        }

        var start = clusters[startCluster].Start;
        var end = clusters[endCluster].Start + clusters[endCluster].Length;
        return (start, end - start);
    }

    public static int PreviousWordStart(string text, int index)
    {
        Validate(text, index);
        if (index <= 0 || text.Length == 0)
        {
            return 0;
        }

        var clusters = GetClusters(text);
        var i = clusters.Count - 1;
        while (i >= 0 && clusters[i].Start >= index)
        {
            i--;
        }

        while (i >= 0 && !clusters[i].IsWord)
        {
            i--;
        }

        while (i >= 0 && clusters[i].IsWord)
        {
            i--;
        }

        return i + 1 < clusters.Count ? clusters[i + 1].Start : 0;
    }

    public static int NextWordStart(string text, int index)
    {
        Validate(text, index);
        if (index >= text.Length)
        {
            return text.Length;
        }

        var clusters = GetClusters(text);
        var i = 0;
        while (i < clusters.Count && clusters[i].Start + clusters[i].Length <= index)
        {
            i++;
        }

        while (i < clusters.Count && clusters[i].IsWord)
        {
            i++;
        }

        while (i < clusters.Count && !clusters[i].IsWord)
        {
            i++;
        }

        return i < clusters.Count ? clusters[i].Start : text.Length;
    }

    /// <summary>
    /// Returns the exclusive end offset of the next word at or after <paramref name="index"/>.
    /// Non-word clusters before that word are skipped; when no word remains the end of the text
    /// is returned so forward word deletion still consumes trailing punctuation.
    /// </summary>
    public static int NextWordEnd(string text, int index)
    {
        Validate(text, index);
        if (index >= text.Length)
        {
            return text.Length;
        }

        var clusters = GetClusters(text);
        var i = 0;
        while (i < clusters.Count && clusters[i].Start + clusters[i].Length <= index)
        {
            i++;
        }

        while (i < clusters.Count && !clusters[i].IsWord)
        {
            i++;
        }

        if (i >= clusters.Count)
        {
            return text.Length;
        }

        while (i < clusters.Count && clusters[i].IsWord)
        {
            i++;
        }

        return i < clusters.Count ? clusters[i].Start : text.Length;
    }

    public static int LineStart(string text, int index)
    {
        Validate(text, index);
        if (index == 0)
        {
            return 0;
        }

        var newline = text.LastIndexOf('\n', index - 1);
        return newline < 0 ? 0 : newline + 1;
    }

    public static int LineEnd(string text, int index)
    {
        Validate(text, index);
        if (index >= text.Length)
        {
            return text.Length;
        }

        var newline = text.IndexOf('\n', index);
        return newline < 0 ? text.Length : newline;
    }

    private static void Validate(string text, int index)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (index < 0 || index > text.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(index),
                index,
                $"Index must be between 0 and {text.Length}.");
        }
    }

    private static int[] GetBoundaries(string text)
    {
        if (text.Length == 0)
        {
            return [0];
        }

        var starts = StringInfo.ParseCombiningCharacters(text);
        var boundaries = new int[starts.Length + 1];
        Array.Copy(starts, boundaries, starts.Length);
        boundaries[^1] = text.Length;
        return boundaries;
    }

    private static List<GraphemeCluster> GetClusters(string text)
    {
        var boundaries = GetBoundaries(text);
        var clusters = new List<GraphemeCluster>(Math.Max(0, boundaries.Length - 1));
        for (var i = 0; i < boundaries.Length - 1; i++)
        {
            var start = boundaries[i];
            var length = boundaries[i + 1] - start;
            clusters.Add(new GraphemeCluster(start, length, IsWordCluster(text.AsSpan(start, length))));
        }

        return clusters;
    }

    private static int FindClusterAtOrAfter(List<GraphemeCluster> clusters, int index)
    {
        if (index >= clusters[^1].Start + clusters[^1].Length)
        {
            return clusters.Count - 1;
        }

        for (var i = 0; i < clusters.Count; i++)
        {
            if (index < clusters[i].Start + clusters[i].Length)
            {
                return i;
            }
        }

        return clusters.Count - 1;
    }

    private static bool IsWordCluster(ReadOnlySpan<char> cluster)
    {
        foreach (var rune in cluster.EnumerateRunes())
        {
            if (Rune.IsLetterOrDigit(rune) || rune.Value == '_')
            {
                return true;
            }
        }

        return false;
    }

    private readonly record struct GraphemeCluster(int Start, int Length, bool IsWord);
}

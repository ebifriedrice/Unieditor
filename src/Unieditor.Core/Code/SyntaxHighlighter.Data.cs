namespace Unieditor.Core.Code;

public static partial class SyntaxHighlighter
{
    private static readonly HashSet<string> JsonConstants = Words("true false null", ignoreCase: true);

    private static void LexJson(string text, List<SyntaxToken> tokens)
    {
        var length = text.Length;
        var i = 0;
        while (i < length)
        {
            var c = text[i];
            if (IsWhitespace(c))
            {
                i++;
                continue;
            }

            if (c == '/' && i + 1 < length && text[i + 1] == '/')
            {
                var end = ScanLineComment(text, i);
                Emit(tokens, i, end, SyntaxTokenKind.Comment);
                i = end;
                continue;
            }

            if (c == '/' && i + 1 < length && text[i + 1] == '*')
            {
                var end = ScanBlockComment(text, i, "/*", "*/");
                Emit(tokens, i, end, SyntaxTokenKind.Comment);
                i = end;
                continue;
            }

            if (c is '"' or '\'')
            {
                var end = ScanQuoted(text, i, allowEscapes: true, allowNewline: false);
                var next = SkipAllWhitespace(text, end);
                var kind = next < length && text[next] == ':'
                    ? SyntaxTokenKind.Property
                    : SyntaxTokenKind.String;
                Emit(tokens, i, end, kind);
                i = end;
                continue;
            }

            if (c == '-' || char.IsAsciiDigit(c))
            {
                var start = i;
                var numberStart = c == '-' ? i + 1 : i;
                if (numberStart < length &&
                    (char.IsAsciiDigit(text[numberStart]) ||
                     (text[numberStart] == '.' && numberStart + 1 < length && char.IsAsciiDigit(text[numberStart + 1]))))
                {
                    var end = ScanNumber(text, numberStart);
                    Emit(tokens, start, end, SyntaxTokenKind.Number);
                    i = end;
                    continue;
                }
            }

            if (IsIdentStart(c))
            {
                var end = ScanIdentifier(text, i);
                var word = Slice(text, i, end);
                if (JsonConstants.Contains(word))
                {
                    Emit(tokens, i, end, SyntaxTokenKind.Constant);
                }

                i = end;
                continue;
            }

            if ("{}[]:,".IndexOf(c) >= 0)
            {
                Emit(tokens, i, i + 1, SyntaxTokenKind.Punctuation);
                i++;
                continue;
            }

            i++;
        }
    }

    private static int SkipAllWhitespace(string text, int index)
    {
        while (index < text.Length && IsWhitespace(text[index]))
        {
            index++;
        }

        return index;
    }

    private static readonly HashSet<string> YamlConstants = Words(
        "true false null yes no on off",
        ignoreCase: true);

    private static void LexYaml(string text, List<SyntaxToken> tokens)
    {
        var length = text.Length;
        var i = 0;
        var atLineStart = true;

        while (i < length)
        {
            var c = text[i];
            if (c == '\n' || c == '\r')
            {
                atLineStart = true;
                i++;
                continue;
            }

            if (c == ' ' || c == '\t')
            {
                i++;
                continue;
            }

            if (c == '#' && (atLineStart || (i > 0 && (text[i - 1] == ' ' || text[i - 1] == '\t'))))
            {
                var end = ScanLineComment(text, i);
                Emit(tokens, i, end, SyntaxTokenKind.Comment);
                i = end;
                continue;
            }

            if (atLineStart &&
                i + 2 < length &&
                ((text[i] == '-' && text[i + 1] == '-' && text[i + 2] == '-') ||
                 (text[i] == '.' && text[i + 1] == '.' && text[i + 2] == '.')))
            {
                Emit(tokens, i, i + 3, SyntaxTokenKind.Keyword);
                i += 3;
                atLineStart = false;
                continue;
            }

            if (c == '-' && (i + 1 >= length || text[i + 1] is ' ' or '\t' or '\r' or '\n'))
            {
                Emit(tokens, i, i + 1, SyntaxTokenKind.Punctuation);
                i++;
                continue;
            }

            if ((c == '&' || c == '*') && i + 1 < length && IsIdentStart(text[i + 1]))
            {
                var end = ScanIdentifier(text, i + 1);
                Emit(tokens, i, end, SyntaxTokenKind.Property);
                i = end;
                atLineStart = false;
                continue;
            }

            if (c == '!' && i + 1 < length && !IsWhitespace(text[i + 1]))
            {
                var end = i + 1;
                while (end < length && !IsWhitespace(text[end]) && text[end] != ',' && text[end] != ']' && text[end] != '}')
                {
                    end++;
                }

                Emit(tokens, i, end, SyntaxTokenKind.Attribute);
                i = end;
                atLineStart = false;
                continue;
            }

            if (c is '"' or '\'')
            {
                var doubleEscapedQuote = c == '\'';
                var end = ScanQuoted(text, i, allowEscapes: c == '"', allowNewline: false, doubleQuoteEscape: doubleEscapedQuote);
                var next = SkipHorizontalWhitespace(text, end);
                var kind = next < length && text[next] == ':'
                    ? SyntaxTokenKind.Property
                    : SyntaxTokenKind.String;
                Emit(tokens, i, end, kind);
                i = end;
                atLineStart = false;
                continue;
            }

            if (":,[]{}?".IndexOf(c) >= 0)
            {
                Emit(tokens, i, i + 1, SyntaxTokenKind.Punctuation);
                i++;
                if (c == '[' || c == '{' || c == ',')
                {
                    atLineStart = true;
                }

                continue;
            }

            if (c == '|' || c == '>')
            {
                Emit(tokens, i, i + 1, SyntaxTokenKind.Operator);
                i++;
                atLineStart = false;
                continue;
            }

            var tokenStart = i;
            var tokenEnd = i;
            while (tokenEnd < length &&
                   !IsWhitespace(text[tokenEnd]) &&
                   ":,[]{}#".IndexOf(text[tokenEnd]) < 0)
            {
                tokenEnd++;
            }

            if (tokenEnd == tokenStart)
            {
                i++;
                atLineStart = false;
                continue;
            }

            var lookahead = SkipHorizontalWhitespace(text, tokenEnd);
            var isKey = lookahead < length &&
                text[lookahead] == ':' &&
                (lookahead + 1 >= length ||
                 IsWhitespace(text[lookahead + 1]) ||
                 text[lookahead + 1] is '#' or ',' or ']' or '}');
            var token = Slice(text, tokenStart, tokenEnd);
            if (isKey)
            {
                Emit(tokens, tokenStart, tokenEnd, SyntaxTokenKind.Property);
            }
            else if (YamlConstants.Contains(token))
            {
                Emit(tokens, tokenStart, tokenEnd, SyntaxTokenKind.Constant);
            }
            else if (IsYamlNumber(token))
            {
                Emit(tokens, tokenStart, tokenEnd, SyntaxTokenKind.Number);
            }

            i = tokenEnd;
            atLineStart = false;
        }
    }

    private static bool IsYamlNumber(string token)
    {
        if (token.Length == 0)
        {
            return false;
        }

        var hasDigit = false;
        foreach (var c in token)
        {
            if (char.IsAsciiDigit(c))
            {
                hasDigit = true;
            }
            else if (c is not ('+' or '-' or '.' or 'e' or 'E' or '_'))
            {
                return false;
            }
        }

        return hasDigit && double.TryParse(
            token.Replace("_", string.Empty, StringComparison.Ordinal),
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture,
            out _);
    }

    private static void LexMarkdown(string text, List<SyntaxToken> tokens)
    {
        var length = text.Length;
        var i = 0;
        var inFence = false;
        var fenceChar = '`';
        var fenceLength = 3;

        while (i < length)
        {
            var lineStart = i;
            var lineEnd = i;
            while (lineEnd < length && text[lineEnd] != '\n' && text[lineEnd] != '\r')
            {
                lineEnd++;
            }

            LexMarkdownLine(text, lineStart, lineEnd, tokens, ref inFence, ref fenceChar, ref fenceLength);

            i = lineEnd;
            if (i < length && text[i] == '\r')
            {
                i++;
            }

            if (i < length && text[i] == '\n')
            {
                i++;
            }
        }
    }

    private static void LexMarkdownLine(
        string text,
        int lineStart,
        int lineEnd,
        List<SyntaxToken> tokens,
        ref bool inFence,
        ref char fenceChar,
        ref int fenceLength)
    {
        if (lineEnd <= lineStart)
        {
            return;
        }

        var contentStart = lineStart;
        while (contentStart < lineEnd && (text[contentStart] == ' ' || text[contentStart] == '\t'))
        {
            contentStart++;
        }

        if (contentStart >= lineEnd)
        {
            return;
        }

        if (inFence)
        {
            if (IsFenceClosing(text, contentStart, lineEnd, fenceChar, fenceLength))
            {
                Emit(tokens, contentStart, lineEnd, SyntaxTokenKind.String);
                inFence = false;
                return;
            }

            Emit(tokens, lineStart, lineEnd, SyntaxTokenKind.String);
            return;
        }

        if (TryScanFenceOpening(text, contentStart, lineEnd, out var openingFence, out var openingLength))
        {
            fenceChar = openingFence;
            fenceLength = openingLength;
            Emit(tokens, contentStart, lineEnd, SyntaxTokenKind.String);
            inFence = true;
            return;
        }

        var content = contentStart;
        if (text[content] == '#')
        {
            var hashes = content;
            while (hashes < lineEnd && text[hashes] == '#' && hashes - content < 6)
            {
                hashes++;
            }

            if (hashes > content && (hashes == lineEnd || text[hashes] is ' ' or '\t'))
            {
                Emit(tokens, content, hashes, SyntaxTokenKind.Keyword);
                content = hashes;
            }
        }
        else if (text[content] == '>')
        {
            Emit(tokens, content, content + 1, SyntaxTokenKind.Punctuation);
            content++;
            while (content < lineEnd && text[content] == ' ')
            {
                content++;
            }
        }
        else if (IsMarkdownListMarker(text, content, lineEnd))
        {
            var markerEnd = ScanMarkdownListMarker(text, content, lineEnd);
            Emit(tokens, content, markerEnd, SyntaxTokenKind.Punctuation);
            content = markerEnd;
        }

        LexMarkdownInline(text, content, lineEnd, tokens);
    }

    private static bool TryScanFenceOpening(string text, int start, int lineEnd, out char fence, out int runLength)
    {
        fence = '\0';
        runLength = 0;
        if (start >= lineEnd || text[start] is not ('`' or '~'))
        {
            return false;
        }

        fence = text[start];
        var i = start;
        while (i < lineEnd && text[i] == fence)
        {
            i++;
        }

        runLength = i - start;
        return runLength >= 3;
    }

    private static bool IsFenceClosing(string text, int start, int lineEnd, char fence, int minLength)
    {
        if (start >= lineEnd || text[start] != fence)
        {
            return false;
        }

        var i = start;
        while (i < lineEnd && text[i] == fence)
        {
            i++;
        }

        if (i - start < Math.Max(3, minLength))
        {
            return false;
        }

        while (i < lineEnd)
        {
            if (text[i] is not (' ' or '\t'))
            {
                return false;
            }

            i++;
        }

        return true;
    }

    private static bool IsMarkdownListMarker(string text, int index, int lineEnd)
    {
        if (index >= lineEnd)
        {
            return false;
        }

        var c = text[index];
        if (c is '-' or '+' or '*')
        {
            return index + 1 < lineEnd && text[index + 1] is ' ' or '\t';
        }

        if (char.IsAsciiDigit(c))
        {
            var i = index;
            while (i < lineEnd && char.IsAsciiDigit(text[i]))
            {
                i++;
            }

            return i < lineEnd &&
                (text[i] == '.' || text[i] == ')') &&
                i + 1 < lineEnd &&
                text[i + 1] is ' ' or '\t';
        }

        return false;
    }

    private static int ScanMarkdownListMarker(string text, int index, int lineEnd)
    {
        if (char.IsAsciiDigit(text[index]))
        {
            var i = index;
            while (i < lineEnd && char.IsAsciiDigit(text[i]))
            {
                i++;
            }

            return Math.Min(i + 1, lineEnd);
        }

        return index + 1;
    }

    private static void LexMarkdownInline(string text, int start, int lineEnd, List<SyntaxToken> tokens)
    {
        var i = start;
        while (i < lineEnd)
        {
            var c = text[i];
            if (c == '`')
            {
                var run = 0;
                while (i + run < lineEnd && text[i + run] == '`')
                {
                    run++;
                }

                var close = FindBacktickClose(text, i + run, lineEnd, run);
                if (close >= 0)
                {
                    Emit(tokens, i, close, SyntaxTokenKind.String);
                    i = close;
                    continue;
                }

                Emit(tokens, i, i + run, SyntaxTokenKind.Punctuation);
                i += run;
                continue;
            }

            if ((c == '[' || (c == '!' && i + 1 < lineEnd && text[i + 1] == '[')))
            {
                var open = c == '!' ? i + 1 : i;
                var close = text.IndexOf(']', open + 1, lineEnd - (open + 1));
                if (close > open &&
                    close + 1 < lineEnd &&
                    text[close + 1] == '(')
                {
                    var closeParen = text.IndexOf(')', close + 2, lineEnd - (close + 2));
                    if (closeParen > close + 1)
                    {
                        if (c == '!')
                        {
                            Emit(tokens, i, i + 1, SyntaxTokenKind.Punctuation);
                        }

                        Emit(tokens, open, open + 1, SyntaxTokenKind.Punctuation);
                        Emit(tokens, close, close + 2, SyntaxTokenKind.Punctuation);
                        Emit(tokens, close + 2, closeParen, SyntaxTokenKind.String);
                        Emit(tokens, closeParen, closeParen + 1, SyntaxTokenKind.Punctuation);
                        i = closeParen + 1;
                        continue;
                    }
                }
            }

            if (c is '*' or '_' or '~')
            {
                var run = 0;
                while (i + run < lineEnd && text[i + run] == c && run < 2)
                {
                    run++;
                }

                if (run == 2 || (i + run < lineEnd && text[i + run] != ' '))
                {
                    Emit(tokens, i, i + run, SyntaxTokenKind.Operator);
                    i += run;
                    continue;
                }
            }

            i++;
        }
    }

    private static int FindBacktickClose(string text, int start, int lineEnd, int runLength)
    {
        var i = start;
        while (i < lineEnd)
        {
            if (text[i] == '`')
            {
                var run = 0;
                while (i + run < lineEnd && text[i + run] == '`')
                {
                    run++;
                }

                if (run == runLength)
                {
                    return i + run;
                }

                i += run;
                continue;
            }

            i++;
        }

        return -1;
    }
}

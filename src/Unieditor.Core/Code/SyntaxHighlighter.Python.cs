namespace Unieditor.Core.Code;

public static partial class SyntaxHighlighter
{
    private static readonly HashSet<string> PythonKeywords = Words(
        "and as assert async await break class continue def del elif else except finally for from global if import in " +
        "is lambda nonlocal not or pass raise return try while with yield match case");

    private static readonly HashSet<string> PythonTypes = Words(
        "int float complex str bool bytes bytearray list tuple dict set frozenset range object type memoryview " +
        "Exception ValueError TypeError KeyError IndexError RuntimeError StopIteration");

    private static readonly HashSet<string> PythonConstants = Words(
        "True False None NotImplemented Ellipsis");

    private static void LexPython(string text, List<SyntaxToken> tokens)
    {
        var length = text.Length;
        var i = 0;
        SyntaxTokenKind? pending = null;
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

            if (c == ' ' || c == '\t' || c == '\f' || c == '\v')
            {
                i++;
                continue;
            }

            if (pending is not null)
            {
                if (IsIdentStart(c))
                {
                    var end = ScanIdentifier(text, i);
                    Emit(tokens, i, end, pending.Value);
                    pending = null;
                    atLineStart = false;
                    i = end;
                    continue;
                }

                pending = null;
            }

            if (c == '#')
            {
                var end = ScanLineComment(text, i);
                Emit(tokens, i, end, SyntaxTokenKind.Comment);
                i = end;
                atLineStart = false;
                continue;
            }

            if (c == '@' && atLineStart && i + 1 < length && IsIdentStart(text[i + 1]))
            {
                var end = i + 1;
                while (end < length)
                {
                    if (IsIdentStart(text[end]))
                    {
                        end = ScanIdentifier(text, end);
                    }
                    else if (text[end] == '.' && end + 1 < length && IsIdentStart(text[end + 1]))
                    {
                        end++;
                    }
                    else
                    {
                        break;
                    }
                }

                Emit(tokens, i, end, SyntaxTokenKind.Function);
                i = end;
                atLineStart = false;
                continue;
            }

            var quoteIndex = FindPythonStringQuote(text, i);
            if (quoteIndex >= 0)
            {
                var quote = text[quoteIndex];
                var triple = quoteIndex + 2 < length &&
                    text[quoteIndex + 1] == quote &&
                    text[quoteIndex + 2] == quote;
                var end = triple
                    ? ScanTripleQuoted(text, quoteIndex, allowEscapes: true)
                    : ScanQuoted(text, quoteIndex, allowEscapes: true, allowNewline: false);
                Emit(tokens, i, end, SyntaxTokenKind.String);
                i = end;
                atLineStart = false;
                continue;
            }

            if (char.IsAsciiDigit(c) || (c == '.' && i + 1 < length && char.IsAsciiDigit(text[i + 1])))
            {
                var end = ScanNumber(text, i);
                Emit(tokens, i, end, SyntaxTokenKind.Number);
                i = end;
                atLineStart = false;
                continue;
            }

            if (IsIdentStart(c))
            {
                var end = ScanIdentifier(text, i);
                var word = Slice(text, i, end);
                SyntaxTokenKind kind;
                if (PythonConstants.Contains(word))
                {
                    kind = SyntaxTokenKind.Constant;
                }
                else if (PythonKeywords.Contains(word))
                {
                    kind = SyntaxTokenKind.Keyword;
                }
                else if (PythonTypes.Contains(word))
                {
                    kind = SyntaxTokenKind.Type;
                }
                else if (IsCallAfter(text, end))
                {
                    kind = SyntaxTokenKind.Function;
                }
                else if (IsMemberAccessBefore(text, i))
                {
                    kind = SyntaxTokenKind.Property;
                }
                else if (IsUpperStart(c))
                {
                    kind = IsAllUpper(word) ? SyntaxTokenKind.Constant : SyntaxTokenKind.Type;
                }
                else
                {
                    kind = SyntaxTokenKind.Plain;
                }

                Emit(tokens, i, end, kind);
                if (kind == SyntaxTokenKind.Keyword && word is "def" or "class")
                {
                    pending = word == "def" ? SyntaxTokenKind.Function : SyntaxTokenKind.Type;
                }

                i = end;
                atLineStart = false;
                continue;
            }

            var operatorEnd = ScanPythonOperator(text, i);
            if (operatorEnd > i)
            {
                Emit(tokens, i, operatorEnd, SyntaxTokenKind.Operator);
                i = operatorEnd;
                atLineStart = false;
                continue;
            }

            if ("()[]{};,.:".IndexOf(c) >= 0)
            {
                Emit(tokens, i, i + 1, SyntaxTokenKind.Punctuation);
                i++;
                atLineStart = false;
                continue;
            }

            i++;
            atLineStart = false;
        }
    }

    private static int FindPythonStringQuote(string text, int index)
    {
        var c = text[index];
        if (c is '"' or '\'')
        {
            return index;
        }

        if (c is not ('r' or 'R' or 'b' or 'B' or 'u' or 'U' or 'f' or 'F'))
        {
            return -1;
        }

        var i = index;
        var limit = Math.Min(text.Length, index + 2);
        while (i < limit && text[i] is 'r' or 'R' or 'b' or 'B' or 'u' or 'U' or 'f' or 'F')
        {
            i++;
        }

        return i < text.Length && text[i] is '"' or '\'' ? i : -1;
    }

    private static bool IsAllUpper(string word)
    {
        var hasLetter = false;
        foreach (var c in word)
        {
            if (char.IsLetter(c))
            {
                hasLetter = true;
                if (char.IsLower(c))
                {
                    return false;
                }
            }
        }

        return hasLetter;
    }

    private static int ScanPythonOperator(string text, int index)
    {
        var length = text.Length;
        var a = text[index];
        if (index + 2 < length)
        {
            var b = text[index + 1];
            var c = text[index + 2];
            if ((a == '*' && b == '*' && c == '=') ||
                (a == '/' && b == '/' && c == '=') ||
                (a == '<' && b == '<' && c == '=') ||
                (a == '>' && b == '>' && c == '=') ||
                (a == '.' && b == '.' && c == '.'))
            {
                return index + 3;
            }
        }

        if (index + 1 < length)
        {
            var b = text[index + 1];
            if ((a == '*' && b == '*') ||
                (a == '/' && b == '/') ||
                (a == ':' && b == '=') ||
                (a == '-' && b == '>') ||
                (a == '=' && b == '=') ||
                (a == '!' && b == '=') ||
                (a == '<' && b == '=') ||
                (a == '>' && b == '=') ||
                (a == '+' && b == '=') ||
                (a == '-' && b == '=') ||
                (a == '*' && b == '=') ||
                (a == '/' && b == '=') ||
                (a == '%' && b == '=') ||
                (a == '&' && b == '=') ||
                (a == '|' && b == '=') ||
                (a == '^' && b == '=') ||
                (a == '<' && b == '<') ||
                (a == '>' && b == '>') ||
                (a == '.' && b == '.'))
            {
                return index + 2;
            }
        }

        return a switch
        {
            '=' or '+' or '-' or '*' or '/' or '%' or '<' or '>' or '&' or '|' or '^' or '~' or '@' => index + 1,
            _ => index,
        };
    }
}

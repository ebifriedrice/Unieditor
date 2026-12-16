namespace Unieditor.Core.Code;

public static partial class SyntaxHighlighter
{
    private static readonly HashSet<string> ShellKeywords = Words(
        "if then else elif fi for in do done while until case esac function select time coproc");

    private static void LexShell(string text, List<SyntaxToken> tokens)
    {
        var length = text.Length;
        var i = 0;
        var expectCommand = true;
        var atLineStart = true;

        while (i < length)
        {
            var c = text[i];
            if (c == '\n' || c == '\r')
            {
                expectCommand = true;
                atLineStart = true;
                i++;
                continue;
            }

            if (c == ' ' || c == '\t')
            {
                i++;
                continue;
            }

            if (c == '#' && (atLineStart || i == 0 || IsShellBoundary(text[i - 1])))
            {
                var end = ScanLineComment(text, i);
                Emit(tokens, i, end, SyntaxTokenKind.Comment);
                i = end;
                atLineStart = false;
                continue;
            }

            if (c == '\'')
            {
                var end = ScanQuoted(text, i, allowEscapes: false, allowNewline: true);
                Emit(tokens, i, end, SyntaxTokenKind.String);
                i = end;
                expectCommand = false;
                atLineStart = false;
                continue;
            }

            if (c == '"')
            {
                i = LexShellDoubleQuoted(text, i, tokens);
                expectCommand = false;
                atLineStart = false;
                continue;
            }

            if (c == '`')
            {
                var end = ScanQuoted(text, i, allowEscapes: true, allowNewline: true);
                Emit(tokens, i, end, SyntaxTokenKind.String);
                i = end;
                expectCommand = false;
                atLineStart = false;
                continue;
            }

            if (c == '$')
            {
                var end = ScanShellVariable(text, i);
                if (end > i)
                {
                    Emit(tokens, i, end, SyntaxTokenKind.Property);
                    i = end;
                    expectCommand = false;
                    atLineStart = false;
                    continue;
                }

                i++;
                atLineStart = false;
                continue;
            }

            if (c == '-' && i + 1 < length && (char.IsLetter(text[i + 1]) || text[i + 1] == '-'))
            {
                var end = i + 1;
                while (end < length &&
                       (char.IsLetterOrDigit(text[end]) || text[end] is '-' or '_' or '.'))
                {
                    end++;
                }

                Emit(tokens, i, end, SyntaxTokenKind.Attribute);
                i = end;
                expectCommand = false;
                atLineStart = false;
                continue;
            }

            if (char.IsAsciiDigit(c))
            {
                var end = ScanNumber(text, i);
                Emit(tokens, i, end, SyntaxTokenKind.Number);
                i = end;
                expectCommand = false;
                atLineStart = false;
                continue;
            }

            if (IsIdentStart(c))
            {
                var end = ScanIdentifier(text, i);
                var word = Slice(text, i, end);
                if (end < length && text[end] == '=' && expectCommand)
                {
                    Emit(tokens, i, end, SyntaxTokenKind.Property);
                    i = end;
                    expectCommand = false;
                    atLineStart = false;
                    continue;
                }

                if (ShellKeywords.Contains(word))
                {
                    Emit(tokens, i, end, SyntaxTokenKind.Keyword);
                    expectCommand = word is not ("fi" or "done" or "esac" or "in");
                }
                else if (expectCommand)
                {
                    Emit(tokens, i, end, SyntaxTokenKind.Function);
                    expectCommand = false;
                }

                i = end;
                atLineStart = false;
                continue;
            }

            var operatorLength = ScanShellOperator(text, i);
            if (operatorLength > 0)
            {
                var end = i + operatorLength;
                Emit(tokens, i, end, SyntaxTokenKind.Operator);
                if (text[i] is ';' or '|' or '&' or '(' or '{')
                {
                    expectCommand = true;
                }

                i = end;
                atLineStart = false;
                continue;
            }

            if ("(){}[]".IndexOf(c) >= 0)
            {
                Emit(tokens, i, i + 1, SyntaxTokenKind.Punctuation);
                if (c is '(' or '{')
                {
                    expectCommand = true;
                }

                i++;
                atLineStart = false;
                continue;
            }

            i++;
            atLineStart = false;
        }
    }

    private static bool IsShellBoundary(char c)
    {
        return c is ' ' or '\t' or ';' or '|' or '&' or '(' or ')';
    }

    private static int ScanShellVariable(string text, int start)
    {
        var length = text.Length;
        var i = start + 1;
        if (i >= length)
        {
            return start;
        }

        if (text[i] == '{')
        {
            var j = i + 1;
            while (j < length && text[j] != '}' && text[j] != '\n' && text[j] != '\r')
            {
                j++;
            }

            if (j < length && text[j] == '}')
            {
                return j + 1;
            }

            return j > i + 1 ? j : start;
        }

        if (IsIdentStart(text[i]))
        {
            return ScanIdentifier(text, i);
        }

        if (char.IsAsciiDigit(text[i]) || text[i] is '?' or '$' or '#' or '@' or '*' or '!' or '-')
        {
            return i + 1;
        }

        return start;
    }

    private static int LexShellDoubleQuoted(string text, int quoteStart, List<SyntaxToken> tokens)
    {
        var length = text.Length;
        var i = quoteStart + 1;
        var segmentStart = quoteStart;
        while (i < length)
        {
            var c = text[i];
            if (c == '\\' && i + 1 < length)
            {
                i += 2;
                continue;
            }

            if (c == '"')
            {
                var close = i + 1;
                Emit(tokens, segmentStart, close, SyntaxTokenKind.String);
                return close;
            }

            if (c == '$')
            {
                var end = ScanShellVariable(text, i);
                if (end > i)
                {
                    if (i > segmentStart)
                    {
                        Emit(tokens, segmentStart, i, SyntaxTokenKind.String);
                    }

                    Emit(tokens, i, end, SyntaxTokenKind.Property);
                    i = end;
                    segmentStart = i;
                    continue;
                }
            }

            i++;
        }

        if (segmentStart < length)
        {
            Emit(tokens, segmentStart, length, SyntaxTokenKind.String);
        }

        return length;
    }

    private static int ScanShellOperator(string text, int index)
    {
        var length = text.Length;
        var a = text[index];
        if (index + 2 < length)
        {
            var b = text[index + 1];
            var c = text[index + 2];
            if ((a == ';' && b == ';' && c == '&') ||
                (a == '&' && b == '&' && c == ';'))
            {
                return 3;
            }
        }

        if (index + 1 < length)
        {
            var b = text[index + 1];
            if ((a == '&' && b == '&') ||
                (a == '|' && b == '|') ||
                (a == ';' && b == ';') ||
                (a == '|' && b == '&') ||
                (a == '>' && b == '>') ||
                (a == '<' && b == '<') ||
                (a == '>' && b == '&') ||
                (a == '<' && b == '&') ||
                (a == '&' && b == '>') ||
                (a == ';' && b == '&'))
            {
                return 2;
            }
        }

        return a switch
        {
            ';' or '|' or '&' or '>' or '<' or '=' or '!' or '+' or '-' or '*' or '/' or '%' or '?' or ':' or '~' or '^' => 1,
            _ => 0,
        };
    }
}

namespace Unieditor.Core.Code;

public static partial class SyntaxHighlighter
{
    private static readonly HashSet<string> CssValueConstants = Words(
        "inherit initial revert revert-layer unset auto none normal bold italic solid dashed dotted double hidden visible " +
        "transparent currentcolor pointer default block inline inline-block flex grid inline-flex inline-grid contents " +
        "absolute relative fixed sticky static center left right top bottom middle stretch baseline start end " +
        "space-between space-around space-evenly nowrap wrap pre pre-wrap break-word border-box content-box",
        ignoreCase: true);

    private static void LexMarkup(string text, List<SyntaxToken> tokens)
    {
        var length = text.Length;
        var i = 0;
        while (i < length)
        {
            var c = text[i];
            if (c == '<')
            {
                if (StartsWith(text, i, "<!--"))
                {
                    var end = text.IndexOf("-->", i + 4, StringComparison.Ordinal);
                    end = end < 0 ? length : end + 3;
                    Emit(tokens, i, end, SyntaxTokenKind.Comment);
                    i = end;
                    continue;
                }

                if (StartsWith(text, i, "<![CDATA["))
                {
                    var end = text.IndexOf("]]>", i + 9, StringComparison.Ordinal);
                    end = end < 0 ? length : end + 3;
                    Emit(tokens, i, end, SyntaxTokenKind.String);
                    i = end;
                    continue;
                }

                if (StartsWith(text, i, "<!"))
                {
                    var end = ScanMarkupDeclaration(text, i);
                    Emit(tokens, i, end, SyntaxTokenKind.Keyword);
                    i = end;
                    continue;
                }

                if (i + 1 < length && (text[i + 1] == '/' || text[i + 1] == '?' || IsMarkupNameStart(text[i + 1])))
                {
                    i = LexMarkupTag(text, tokens, i);
                    continue;
                }

                Emit(tokens, i, i + 1, SyntaxTokenKind.Punctuation);
                i++;
                continue;
            }

            if (c == '&')
            {
                var end = ScanMarkupEntity(text, i);
                if (end > i + 1)
                {
                    Emit(tokens, i, end, SyntaxTokenKind.Constant);
                    i = end;
                    continue;
                }

                i++;
                continue;
            }

            i++;
        }
    }

    private static bool StartsWith(string text, int index, string value)
    {
        return index + value.Length <= text.Length &&
            string.CompareOrdinal(text, index, value, 0, value.Length) == 0;
    }

    private static int ScanMarkupDeclaration(string text, int start)
    {
        var i = start + 2;
        var length = text.Length;
        while (i < length)
        {
            if (text[i] == '>')
            {
                return i + 1;
            }

            i++;
        }

        return length;
    }

    private static bool IsMarkupNameStart(char c)
    {
        return char.IsLetter(c) || c is '_' or ':';
    }

    private static bool IsMarkupNamePart(char c)
    {
        return char.IsLetterOrDigit(c) || c is '_' or ':' or '-' or '.';
    }

    private static bool IsMarkupAttributePart(char c)
    {
        return char.IsLetterOrDigit(c) || c is '_' or ':' or '-' or '.' or '@';
    }

    private static int LexMarkupTag(string text, List<SyntaxToken> tokens, int start)
    {
        var length = text.Length;
        var i = start;
        var j = i + 1;
        var processing = false;
        if (j < length && text[j] == '/')
        {
            j++;
        }
        else if (j < length && text[j] == '?')
        {
            processing = true;
            j++;
        }

        Emit(tokens, i, j, SyntaxTokenKind.Punctuation);
        if (j < length && IsMarkupNameStart(text[j]))
        {
            var nameStart = j;
            j++;
            while (j < length && IsMarkupNamePart(text[j]))
            {
                j++;
            }

            Emit(tokens, nameStart, j, SyntaxTokenKind.Tag);
        }

        var expectValue = false;
        while (j < length)
        {
            var c = text[j];
            if (processing)
            {
                if (c == '?' && j + 1 < length && text[j + 1] == '>')
                {
                    Emit(tokens, j, j + 2, SyntaxTokenKind.Punctuation);
                    return j + 2;
                }
            }
            else
            {
                if (c == '>')
                {
                    Emit(tokens, j, j + 1, SyntaxTokenKind.Punctuation);
                    return j + 1;
                }

                if (c == '/' && j + 1 < length && text[j + 1] == '>')
                {
                    Emit(tokens, j, j + 2, SyntaxTokenKind.Punctuation);
                    return j + 2;
                }
            }

            if (IsWhitespace(c))
            {
                j++;
                continue;
            }

            if (c == '=')
            {
                Emit(tokens, j, j + 1, SyntaxTokenKind.Operator);
                j++;
                expectValue = true;
                continue;
            }

            if (expectValue)
            {
                if (c is '"' or '\'')
                {
                    var end = ScanQuoted(text, j, allowEscapes: false, allowNewline: true);
                    Emit(tokens, j, end, SyntaxTokenKind.String);
                    j = end;
                    expectValue = false;
                    continue;
                }

                var valueStart = j;
                while (j < length &&
                       !IsWhitespace(text[j]) &&
                       text[j] != '>' &&
                       !(processing && text[j] == '?' && j + 1 < length && text[j + 1] == '>'))
                {
                    j++;
                }

                if (j == valueStart)
                {
                    j++;
                }
                else
                {
                    Emit(tokens, valueStart, j, SyntaxTokenKind.String);
                }

                expectValue = false;
                continue;
            }

            if (IsMarkupAttributePart(c))
            {
                var attrStart = j;
                j++;
                while (j < length && IsMarkupAttributePart(text[j]))
                {
                    j++;
                }

                Emit(tokens, attrStart, j, SyntaxTokenKind.Attribute);
                continue;
            }

            if (c is '"' or '\'')
            {
                var end = ScanQuoted(text, j, allowEscapes: false, allowNewline: true);
                Emit(tokens, j, end, SyntaxTokenKind.String);
                j = end;
                continue;
            }

            j++;
        }

        return j;
    }

    private static int ScanMarkupEntity(string text, int start)
    {
        var length = text.Length;
        var i = start + 1;
        if (i >= length)
        {
            return start;
        }

        if (text[i] == '#')
        {
            i++;
            if (i < length && (text[i] == 'x' || text[i] == 'X'))
            {
                i++;
            }
        }

        var digits = i;
        while (i < length && (char.IsLetterOrDigit(text[i]) || text[i] == '_'))
        {
            i++;
        }

        if (i > digits && i < length && text[i] == ';')
        {
            return i + 1;
        }

        return start;
    }

    private static void LexCss(string text, List<SyntaxToken> tokens)
    {
        var length = text.Length;
        var i = 0;
        var selectorContext = true;
        var pendingAtRule = false;
        var contextStack = new Stack<bool>();

        while (i < length)
        {
            var c = text[i];
            if (IsWhitespace(c))
            {
                i++;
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
                Emit(tokens, i, end, SyntaxTokenKind.String);
                i = end;
                continue;
            }

            if (c == '@')
            {
                var end = i + 1;
                if (end < length && IsCssIdentStart(text[end]))
                {
                    end = ScanCssIdentifier(text, end);
                }

                Emit(tokens, i, end, SyntaxTokenKind.Keyword);
                i = end;
                pendingAtRule = true;
                continue;
            }

            if (c == '{')
            {
                Emit(tokens, i, i + 1, SyntaxTokenKind.Punctuation);
                contextStack.Push(selectorContext);
                selectorContext = pendingAtRule;
                pendingAtRule = false;
                i++;
                continue;
            }

            if (c == '}')
            {
                Emit(tokens, i, i + 1, SyntaxTokenKind.Punctuation);
                selectorContext = contextStack.Count > 0 ? contextStack.Pop() : true;
                pendingAtRule = false;
                i++;
                continue;
            }

            if (c == ';')
            {
                Emit(tokens, i, i + 1, SyntaxTokenKind.Punctuation);
                pendingAtRule = false;
                i++;
                continue;
            }

            if (c == ':')
            {
                Emit(tokens, i, i + 1, SyntaxTokenKind.Punctuation);
                i++;
                continue;
            }

            if (c == '!')
            {
                Emit(tokens, i, i + 1, SyntaxTokenKind.Operator);
                i++;
                continue;
            }

            if (c == '#')
            {
                var colorEnd = ScanCssHexColor(text, i);
                if (colorEnd > i && !selectorContext)
                {
                    Emit(tokens, i, colorEnd, SyntaxTokenKind.Constant);
                    i = colorEnd;
                    continue;
                }

                var identEnd = i + 1 < length && IsCssIdentStart(text[i + 1])
                    ? ScanCssIdentifier(text, i + 1)
                    : i + 1;
                Emit(tokens, i, i + 1, SyntaxTokenKind.Punctuation);
                if (identEnd > i + 1)
                {
                    Emit(tokens, i + 1, identEnd, SyntaxTokenKind.Tag);
                }

                i = identEnd;
                continue;
            }

            if (c == '.' && i + 1 < length && IsCssIdentStart(text[i + 1]))
            {
                var end = ScanCssIdentifier(text, i + 1);
                Emit(tokens, i, i + 1, SyntaxTokenKind.Punctuation);
                Emit(tokens, i + 1, end, SyntaxTokenKind.Tag);
                i = end;
                continue;
            }

            if (char.IsAsciiDigit(c) ||
                (c == '.' && i + 1 < length && char.IsAsciiDigit(text[i + 1])) ||
                (c == '-' && i + 1 < length && char.IsAsciiDigit(text[i + 1])))
            {
                var end = ScanCssNumber(text, i);
                Emit(tokens, i, end, SyntaxTokenKind.Number);
                i = end;
                continue;
            }

            if (IsCssIdentStart(c) || (c == '-' && i + 1 < length && (IsCssIdentStart(text[i + 1]) || text[i + 1] == '-')))
            {
                var end = ScanCssIdentifier(text, i);
                var word = Slice(text, i, end);
                SyntaxTokenKind kind;
                if (IsCssPropertyAhead(text, end))
                {
                    kind = SyntaxTokenKind.Property;
                }
                else if (IsCallAfter(text, end))
                {
                    kind = SyntaxTokenKind.Function;
                }
                else if (CssValueConstants.Contains(word))
                {
                    kind = SyntaxTokenKind.Constant;
                }
                else if (selectorContext)
                {
                    kind = SyntaxTokenKind.Tag;
                }
                else
                {
                    kind = SyntaxTokenKind.Plain;
                }

                Emit(tokens, i, end, kind);
                i = end;
                continue;
            }

            if (c is '>' or '+' or '~' or '*' or '=' or '^' or '$' or '|' or '/')
            {
                Emit(tokens, i, i + 1, SyntaxTokenKind.Operator);
                i++;
                continue;
            }

            if ("()[],".IndexOf(c) >= 0)
            {
                Emit(tokens, i, i + 1, SyntaxTokenKind.Punctuation);
                i++;
                continue;
            }

            i++;
        }
    }

    private static bool IsCssIdentStart(char c)
    {
        return char.IsLetter(c) || c is '_' or '-' || c >= 0x80;
    }

    private static bool IsCssIdentPart(char c)
    {
        return char.IsLetterOrDigit(c) || c is '_' or '-' || c >= 0x80;
    }

    private static int ScanCssIdentifier(string text, int start)
    {
        var i = start + 1;
        while (i < text.Length && IsCssIdentPart(text[i]))
        {
            i++;
        }

        return i;
    }

    private static bool IsCssPropertyAhead(string text, int end)
    {
        var i = SkipHorizontalWhitespace(text, end);
        if (i >= text.Length || text[i] != ':')
        {
            return false;
        }

        if (i + 1 < text.Length && text[i + 1] == ':')
        {
            return false;
        }

        var after = i + 1;
        if (after >= text.Length)
        {
            return true;
        }

        var next = text[after];
        return IsWhitespace(next) || next is '#' or '"' or '\'' or '-' or '(' || char.IsDigit(next);
    }

    private static int ScanCssHexColor(string text, int start)
    {
        var i = start + 1;
        while (i < text.Length && char.IsAsciiHexDigit(text[i]))
        {
            i++;
        }

        var count = i - start - 1;
        if (count is not (3 or 4 or 6 or 8))
        {
            return start;
        }

        if (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] is '_' or '-'))
        {
            return start;
        }

        return i;
    }

    private static int ScanCssNumber(string text, int start)
    {
        var i = start;
        if (text[i] == '-' || text[i] == '+')
        {
            i++;
        }

        while (i < text.Length && (char.IsAsciiDigit(text[i]) || text[i] == '_'))
        {
            i++;
        }

        if (i < text.Length && text[i] == '.' && i + 1 < text.Length && char.IsAsciiDigit(text[i + 1]))
        {
            i++;
            while (i < text.Length && (char.IsAsciiDigit(text[i]) || text[i] == '_'))
            {
                i++;
            }
        }

        if (i < text.Length && text[i] is 'e' or 'E')
        {
            var exponent = i + 1;
            if (exponent < text.Length && text[exponent] is '+' or '-')
            {
                exponent++;
            }

            if (exponent < text.Length && char.IsAsciiDigit(text[exponent]))
            {
                i = exponent + 1;
                while (i < text.Length && char.IsAsciiDigit(text[i]))
                {
                    i++;
                }
            }
        }

        if (i < text.Length && text[i] == '%')
        {
            return i + 1;
        }

        while (i < text.Length && (char.IsLetter(text[i]) || text[i] == '%'))
        {
            i++;
        }

        return i;
    }
}

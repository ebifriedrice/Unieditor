
namespace Unieditor.Core.Code;

/// <summary>
/// Single-pass, allocation-conscious syntax tokenizers for code block content. The tokenizer
/// is deliberately independent of any UI framework: it maps a language key or alias to a
/// lexer and returns tokens whose UTF-16 spans exactly reconstruct the input text. Unknown
/// languages, Plain text and null input are treated as Plain text, and malformed or
/// unterminated constructs always terminate safely at a token boundary (or at the end of the
/// input) without throwing.
/// </summary>
public static partial class SyntaxHighlighter
{
    /// <summary>
    /// Tokenizes <paramref name="text"/> according to <paramref name="language"/>. The
    /// returned tokens are ordered, non-overlapping, within the bounds of the text and
    /// contiguous: concatenating the token spans reproduces <paramref name="text"/> exactly.
    /// An empty input returns an empty list; Plain text and unknown languages return a single
    /// <see cref="SyntaxTokenKind.Plain"/> token covering the whole input.
    /// </summary>
    public static IReadOnlyList<SyntaxToken> Tokenize(string? text, string? language)
    {
        if (string.IsNullOrEmpty(text))
        {
            return Array.Empty<SyntaxToken>();
        }

        var canonical = SyntaxLanguages.GetCanonicalKey(language);
        if (canonical is null)
        {
            return new[] { new SyntaxToken(0, text.Length, SyntaxTokenKind.Plain) };
        }

        var raw = new List<SyntaxToken>(Math.Max(8, text.Length / 6));
        switch (canonical)
        {
            case "csharp":
                LexCLike(text, raw, CSharpConfig);
                break;
            case "javascript":
                LexCLike(text, raw, JavaScriptConfig);
                break;
            case "typescript":
                LexCLike(text, raw, TypeScriptConfig);
                break;
            case "python":
                LexPython(text, raw);
                break;
            case "json":
                LexJson(text, raw);
                break;
            case "html":
            case "xml":
                LexMarkup(text, raw);
                break;
            case "css":
                LexCss(text, raw);
                break;
            case "sql":
                LexSql(text, raw);
                break;
            case "bash":
                LexShell(text, raw);
                break;
            case "java":
                LexCLike(text, raw, JavaConfig);
                break;
            case "c":
                LexCLike(text, raw, CConfig);
                break;
            case "cpp":
                LexCLike(text, raw, CppConfig);
                break;
            case "go":
                LexCLike(text, raw, GoConfig);
                break;
            case "rust":
                LexCLike(text, raw, RustConfig);
                break;
            case "kotlin":
                LexCLike(text, raw, KotlinConfig);
                break;
            case "swift":
                LexCLike(text, raw, SwiftConfig);
                break;
            case "ruby":
                LexCLike(text, raw, RubyConfig);
                break;
            case "php":
                LexCLike(text, raw, PhpConfig);
                break;
            case "yaml":
                LexYaml(text, raw);
                break;
            case "markdown":
                LexMarkdown(text, raw);
                break;
            default:
                return new[] { new SyntaxToken(0, text.Length, SyntaxTokenKind.Plain) };
        }

        return Complete(text.Length, raw);
    }

    private static SyntaxToken[] Complete(int length, List<SyntaxToken> raw)
    {
        if (raw.Count == 0)
        {
            return new[] { new SyntaxToken(0, length, SyntaxTokenKind.Plain) };
        }

        var ordered = true;
        for (var i = 1; i < raw.Count; i++)
        {
            if (raw[i].Start < raw[i - 1].Start)
            {
                ordered = false;
                break;
            }
        }

        if (!ordered)
        {
            raw.Sort(static (left, right) => left.Start.CompareTo(right.Start));
        }

        var result = new List<SyntaxToken>(raw.Count + 4);
        var cursor = 0;

        void Append(int start, int tokenLength, SyntaxTokenKind kind)
        {
            if (tokenLength <= 0)
            {
                return;
            }

            if (result.Count > 0)
            {
                var last = result[^1];
                if (last.Kind == kind && last.End == start)
                {
                    result[^1] = new SyntaxToken(last.Start, last.Length + tokenLength, kind);
                    return;
                }
            }

            result.Add(new SyntaxToken(start, tokenLength, kind));
        }

        foreach (var token in raw)
        {
            var start = Math.Max(token.Start, cursor);
            var end = Math.Min(token.End, length);
            if (end <= start)
            {
                continue;
            }

            if (start > cursor)
            {
                Append(cursor, start - cursor, SyntaxTokenKind.Plain);
            }

            Append(start, end - start, token.Kind == SyntaxTokenKind.Plain ? SyntaxTokenKind.Plain : token.Kind);
            cursor = end;
        }

        if (cursor < length)
        {
            Append(cursor, length - cursor, SyntaxTokenKind.Plain);
        }

        return result.ToArray();
    }

    private static void Emit(List<SyntaxToken> tokens, int start, int end, SyntaxTokenKind kind)
    {
        if (end > start)
        {
            tokens.Add(new SyntaxToken(start, end - start, kind));
        }
    }

    private static HashSet<string> Words(string words, bool ignoreCase = false)
    {
        var comparer = ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var set = new HashSet<string>(comparer);
        foreach (var word in words.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            set.Add(word);
        }

        return set;
    }

    private static bool IsIdentStart(char c, bool dollarAllowed = false)
    {
        if (char.IsLetter(c) || c == '_' || (dollarAllowed && c == '$'))
        {
            return true;
        }

        return c >= 0x80 &&
            !char.IsWhiteSpace(c) &&
            !char.IsPunctuation(c) &&
            !char.IsSymbol(c) &&
            !char.IsControl(c);
    }

    private static bool IsIdentPart(char c, bool dollarAllowed = false)
    {
        if (char.IsLetterOrDigit(c) || c == '_' || (dollarAllowed && c == '$'))
        {
            return true;
        }

        return c >= 0x80 &&
            !char.IsWhiteSpace(c) &&
            !char.IsPunctuation(c) &&
            !char.IsSymbol(c) &&
            !char.IsControl(c);
    }

    private static int ScanIdentifier(string text, int start, bool dollarAllowed = false)
    {
        var i = start + 1;
        while (i < text.Length && IsIdentPart(text[i], dollarAllowed))
        {
            i++;
        }

        return i;
    }

    private static int ScanNumber(string text, int start)
    {
        var i = start;
        var length = text.Length;
        if (text[i] == '0' && i + 1 < length && (text[i + 1] == 'x' || text[i + 1] == 'X'))
        {
            i += 2;
            while (i < length && (char.IsAsciiHexDigit(text[i]) || text[i] == '_'))
            {
                i++;
            }

            while (i < length && IsNumberSuffix(text[i]))
            {
                i++;
            }

            return i;
        }

        if (text[i] == '0' && i + 1 < length && (text[i + 1] == 'b' || text[i + 1] == 'B'))
        {
            i += 2;
            while (i < length && (text[i] is '0' or '1' or '_'))
            {
                i++;
            }

            while (i < length && IsNumberSuffix(text[i]))
            {
                i++;
            }

            return i;
        }

        if (text[i] == '.')
        {
            i++;
        }

        while (i < length && (char.IsAsciiDigit(text[i]) || text[i] == '_'))
        {
            i++;
        }

        if (i < length &&
            text[i] == '.' &&
            i + 1 < length &&
            char.IsAsciiDigit(text[i + 1]))
        {
            i++;
            while (i < length && (char.IsAsciiDigit(text[i]) || text[i] == '_'))
            {
                i++;
            }
        }

        if (i < length && (text[i] is 'e' or 'E'))
        {
            var exponent = i + 1;
            if (exponent < length && (text[exponent] is '+' or '-'))
            {
                exponent++;
            }

            if (exponent < length && char.IsAsciiDigit(text[exponent]))
            {
                i = exponent + 1;
                while (i < length && (char.IsAsciiDigit(text[i]) || text[i] == '_'))
                {
                    i++;
                }
            }
        }

        while (i < length && IsNumberSuffix(text[i]))
        {
            i++;
        }

        return i;
    }

    private static bool IsNumberSuffix(char c)
    {
        return c is 'f' or 'F' or 'd' or 'D' or 'm' or 'M' or 'u' or 'U' or 'l' or 'L';
    }

    private static int ScanQuoted(
        string text,
        int quoteStart,
        bool allowEscapes,
        bool allowNewline,
        bool doubleQuoteEscape = false)
    {
        var quote = text[quoteStart];
        var i = quoteStart + 1;
        while (i < text.Length)
        {
            var c = text[i];
            if (allowEscapes && c == '\\' && i + 1 < text.Length)
            {
                i += 2;
                continue;
            }

            if (doubleQuoteEscape && c == quote && i + 1 < text.Length && text[i + 1] == quote)
            {
                i += 2;
                continue;
            }

            if (c == quote)
            {
                return i + 1;
            }

            if (!allowNewline && (c == '\n' || c == '\r'))
            {
                return i;
            }

            i++;
        }

        return text.Length;
    }

    private static int ScanTripleQuoted(string text, int quoteStart, bool allowEscapes)
    {
        var quote = text[quoteStart];
        var i = quoteStart + 3;
        while (i < text.Length)
        {
            if (i + 2 < text.Length && text[i] == quote && text[i + 1] == quote && text[i + 2] == quote)
            {
                return i + 3;
            }

            if (allowEscapes && text[i] == '\\' && i + 1 < text.Length)
            {
                i += 2;
                continue;
            }

            i++;
        }

        return text.Length;
    }

    private static int ScanLineComment(string text, int start)
    {
        var i = start;
        while (i < text.Length && text[i] != '\n' && text[i] != '\r')
        {
            i++;
        }

        return i;
    }

    private static int ScanBlockComment(string text, int start, string open, string close)
    {
        var end = text.IndexOf(close, start + open.Length, StringComparison.Ordinal);
        return end < 0 ? text.Length : end + close.Length;
    }

    private static int SkipHorizontalWhitespace(string text, int index)
    {
        while (index < text.Length && (text[index] == ' ' || text[index] == '\t'))
        {
            index++;
        }

        return index;
    }

    private static bool IsMemberAccessBefore(string text, int index)
    {
        var i = index - 1;
        while (i >= 0 && (text[i] == ' ' || text[i] == '\t'))
        {
            i--;
        }

        if (i < 0)
        {
            return false;
        }

        if (text[i] == '.')
        {
            return true;
        }

        if (text[i] == ':' && i > 0 && text[i - 1] == ':')
        {
            return true;
        }

        return text[i] == '>' && i > 0 && text[i - 1] == '-';
    }

    private static bool IsCallAfter(string text, int index)
    {
        var i = SkipHorizontalWhitespace(text, index);
        return i < text.Length && text[i] == '(';
    }

    private static bool IsUpperStart(char c) => char.IsUpper(c);

    private static string Slice(string text, int start, int end) => text[start..end];

    private static bool IsWhitespace(char c) => c is ' ' or '\t' or '\r' or '\n' or '\f' or '\v';
}

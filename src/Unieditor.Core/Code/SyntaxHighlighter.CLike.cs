namespace Unieditor.Core.Code;

public static partial class SyntaxHighlighter
{
    private sealed class CLikeConfig
    {
        public required HashSet<string> Keywords { get; init; }
        public HashSet<string> Types { get; init; } = new(StringComparer.Ordinal);
        public HashSet<string> Constants { get; init; } = new(StringComparer.Ordinal);
        public HashSet<string> FunctionIntroducers { get; init; } = new(StringComparer.Ordinal);
        public HashSet<string> TypeIntroducers { get; init; } = new(StringComparer.Ordinal);
        public bool SlashComments { get; init; } = true;
        public bool BlockComments { get; init; } = true;
        public bool HashComments { get; init; }
        public bool SingleQuoteStrings { get; init; } = true;
        public bool DoubleQuoteStrings { get; init; } = true;
        public bool BacktickStrings { get; init; }
        public bool BacktickRaw { get; init; }
        public bool TripleDoubleStrings { get; init; }
        public bool VerbatimStrings { get; init; }
        public bool InterpolatedStrings { get; init; }
        public bool DollarInIdentifiers { get; init; }
        public bool DollarVariables { get; init; }
        public bool AtVariables { get; init; }
        public bool AtDecorators { get; init; }
        public bool ColonSymbols { get; init; }
        public bool RustLifetimes { get; init; }
        public bool RustMacros { get; init; }
        public bool UppercaseTypes { get; init; }
        public bool HashPreprocessor { get; init; }
        public bool MemberProperties { get; init; } = true;
    }

    private static readonly CLikeConfig CSharpConfig = new()
    {
        Keywords = Words(
            "abstract as base break case catch checked class const continue default delegate do else enum event " +
            "explicit extern finally fixed for foreach goto if implicit in interface internal is lock namespace new " +
            "operator out override params private protected public readonly ref return sealed sizeof stackalloc static " +
            "struct switch this throw try typeof unchecked unsafe using virtual volatile while async await yield record " +
            "init with required file global partial where get set value nameof when and or not select from let orderby " +
            "ascending descending join equals on by group into var"),
        Types = Words(
            "bool byte char decimal double dynamic float int long nint nuint object sbyte short string uint ulong ushort " +
            "void Task List Dictionary IEnumerable IReadOnlyList Span Array Exception Attribute"),
        Constants = Words("true false null"),
        TypeIntroducers = Words("class struct interface enum record namespace"),
        VerbatimStrings = true,
        InterpolatedStrings = true,
        TripleDoubleStrings = true,
        HashPreprocessor = true,
        UppercaseTypes = true,
    };

    private static readonly CLikeConfig JavaScriptConfig = new()
    {
        Keywords = Words(
            "await break case catch class const continue debugger default delete do else export extends finally for " +
            "function if import in instanceof let new return static super switch this throw try typeof var void while " +
            "with yield async of from as get set"),
        Types = Words(
            "Array Boolean Date Error Function Map Number Object Promise RegExp Set String Symbol WeakMap WeakSet BigInt " +
            "JSON Math Intl"),
        Constants = Words("true false null undefined NaN Infinity"),
        TypeIntroducers = Words("class"),
        BacktickStrings = true,
        DollarInIdentifiers = true,
    };

    private static readonly CLikeConfig TypeScriptConfig = new()
    {
        Keywords = Words(
            "abstract accessor as asserts async await break case catch class const constructor continue declare default " +
            "delete do else enum export extends finally for from function get if implements import in infer instanceof " +
            "interface is keyof let module namespace new of out override private protected public readonly return " +
            "satisfies set static super switch this throw try type typeof unique var void while with yield"),
        Types = Words(
            "any bigint boolean never number object string symbol undefined unknown void Array Boolean Date Error " +
            "Function Map Number Object Promise ReadonlyArray Record RegExp Set String Symbol WeakMap WeakSet BigInt " +
            "JSON Math Intl Partial Required Pick Omit"),
        Constants = Words("true false null undefined NaN Infinity"),
        TypeIntroducers = Words("class interface enum type namespace module"),
        BacktickStrings = true,
        DollarInIdentifiers = true,
        UppercaseTypes = true,
    };

    private static readonly CLikeConfig JavaConfig = new()
    {
        Keywords = Words(
            "abstract assert break case catch class const continue default do else enum extends final finally for goto " +
            "if implements import instanceof interface native new package private protected public record return sealed " +
            "static strictfp super switch synchronized this throw throws transient try var volatile while yield permits"),
        Types = Words(
            "boolean byte char double float int long short void String Object Integer Long Double Boolean Character " +
            "Byte Short Float List Map Set ArrayList HashMap HashSet Optional Stream Iterable Exception"),
        Constants = Words("true false null"),
        TypeIntroducers = Words("class interface enum record"),
        TripleDoubleStrings = true,
        AtDecorators = true,
        UppercaseTypes = true,
    };

    private static readonly CLikeConfig CConfig = new()
    {
        Keywords = Words(
            "auto break case const continue default do else enum extern for goto if inline register restrict return " +
            "sizeof static struct switch typedef union unsigned signed volatile while asm"),
        Types = Words(
            "char double float int long short void bool _Bool size_t ssize_t ptrdiff_t int8_t int16_t int32_t int64_t " +
            "uint8_t uint16_t uint32_t uint64_t FILE"),
        Constants = Words("true false NULL nullptr"),
        TypeIntroducers = Words("struct union enum"),
        HashPreprocessor = true,
        UppercaseTypes = true,
    };

    private static readonly CLikeConfig CppConfig = new()
    {
        Keywords = Words(
            "alignas alignof and and_eq asm auto bitand bitor break case catch class compl concept const consteval " +
            "constexpr constinit const_cast continue co_await co_return co_yield decltype default delete do dynamic_cast " +
            "else enum explicit export extern for friend goto if inline mutable namespace new noexcept not not_eq " +
            "operator or or_eq private protected public reinterpret_cast requires return sizeof static static_assert " +
            "static_cast struct switch template this thread_local throw try typedef typeid typename union using virtual " +
            "volatile while xor xor_eq"),
        Types = Words(
            "bool char char8_t char16_t char32_t double float int long short signed unsigned void wchar_t size_t " +
            "string vector map unordered_map set unordered_set unique_ptr shared_ptr optional variant pair tuple array"),
        Constants = Words("true false NULL nullptr"),
        TypeIntroducers = Words("class struct enum union namespace"),
        HashPreprocessor = true,
        UppercaseTypes = true,
    };

    private static readonly CLikeConfig GoConfig = new()
    {
        Keywords = Words(
            "break default func interface select case defer go map struct chan else goto package switch const " +
            "fallthrough if range type continue for import return var"),
        Types = Words(
            "bool byte complex64 complex128 error float32 float64 int int8 int16 int32 int64 rune string uint uint8 " +
            "uint16 uint32 uint64 uintptr any comparable"),
        Constants = Words("true false iota nil"),
        FunctionIntroducers = Words("func"),
        TypeIntroducers = Words("type struct interface"),
        BacktickRaw = true,
    };

    private static readonly CLikeConfig RustConfig = new()
    {
        Keywords = Words(
            "as async await break const continue crate dyn else enum extern fn for if impl in let loop match mod move " +
            "mut pub ref return self static struct super trait type unsafe use where while"),
        Types = Words(
            "bool char str i8 i16 i32 i64 i128 isize u8 u16 u32 u64 u128 usize f32 f64 String Vec Option Result Box " +
            "Arc Rc Cell RefCell HashMap HashSet BTreeMap BTreeSet Iterator Clone Copy Debug Default Eq PartialEq Ord " +
            "PartialOrd Send Sync Sized Self"),
        Constants = Words("true false"),
        FunctionIntroducers = Words("fn"),
        TypeIntroducers = Words("struct enum trait type impl union"),
        RustLifetimes = true,
        RustMacros = true,
        UppercaseTypes = true,
    };

    private static readonly CLikeConfig KotlinConfig = new()
    {
        Keywords = Words(
            "actual abstract annotation as break by catch class companion const constructor continue crossinline data " +
            "delegate do dynamic else enum expect external field file final finally for fun get if import in infix " +
            "init inline inner interface internal is lateinit noinline object open operator out override package param " +
            "private property protected public receiver reified return sealed set setparam super suspend tailrec this " +
            "throw try typealias typeof val var vararg where when while"),
        Types = Words(
            "Any Boolean Byte Char Double Float Int Long Nothing Short String Unit ULong UInt ByteArray Array List " +
            "MutableList Map MutableMap Set MutableSet Pair Triple Sequence Iterable"),
        Constants = Words("true false null"),
        FunctionIntroducers = Words("fun"),
        TypeIntroducers = Words("class interface object enum typealias"),
        TripleDoubleStrings = true,
        AtDecorators = true,
        UppercaseTypes = true,
    };

    private static readonly CLikeConfig SwiftConfig = new()
    {
        Keywords = Words(
            "associatedtype class deinit enum extension fileprivate func import init inout internal let open operator " +
            "private precedencegroup protocol public rethrows static struct subscript typealias var break case catch " +
            "continue default defer do else fallthrough for guard if in repeat return throw switch where while as is " +
            "super self Self throws try async await actor nonisolated isolated some any borrowing consuming package"),
        Types = Words(
            "Int UInt Int8 Int16 Int32 Int64 UInt8 UInt16 UInt32 UInt64 Float Double Bool String Character Void Any " +
            "Optional Array Dictionary Set Result Error"),
        Constants = Words("true false nil"),
        FunctionIntroducers = Words("func"),
        TypeIntroducers = Words("class struct enum protocol extension actor typealias"),
        TripleDoubleStrings = true,
        AtDecorators = true,
        UppercaseTypes = true,
    };

    private static readonly CLikeConfig RubyConfig = new()
    {
        Keywords = Words(
            "alias and begin break case class def defined? do else elsif end ensure for if in module next not or redo " +
            "rescue retry return self super then undef unless until when while yield __FILE__ __LINE__"),
        Types = Words(
            "String Integer Float Array Hash Symbol Range Regexp Proc Class Module Object NilClass TrueClass FalseClass " +
            "Numeric Struct Rational Complex"),
        Constants = Words("true false nil"),
        FunctionIntroducers = Words("def"),
        TypeIntroducers = Words("class module"),
        SlashComments = false,
        BlockComments = false,
        HashComments = true,
        BacktickStrings = true,
        AtVariables = true,
        DollarVariables = true,
        ColonSymbols = true,
        UppercaseTypes = true,
    };

    private static readonly CLikeConfig PhpConfig = new()
    {
        Keywords = Words(
            "abstract and array as break callable case catch class clone const continue declare default die do echo " +
            "else elseif empty enddeclare endfor endforeach endif endswitch endwhile enum eval exit extends final " +
            "finally fn for foreach function global goto if implements include include_once instanceof insteadof " +
            "interface isset list match namespace new or print private protected public readonly require require_once " +
            "return static switch throw trait try unset use var while xor yield",
            ignoreCase: true),
        Types = Words(
            "bool boolean int integer float double string object mixed void iterable never self parent callable",
            ignoreCase: true),
        Constants = Words("true false null", ignoreCase: true),
        FunctionIntroducers = Words("function fn", ignoreCase: true),
        TypeIntroducers = Words("class interface trait enum", ignoreCase: true),
        HashComments = true,
        DollarVariables = true,
    };

    private static void LexCLike(string text, List<SyntaxToken> tokens, CLikeConfig config)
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
                if (IsIdentStart(c, config.DollarInIdentifiers) && !(config.DollarVariables && c == '$'))
                {
                    var end = ScanIdentifier(text, i, config.DollarInIdentifiers);
                    Emit(tokens, i, end, pending.Value);
                    pending = null;
                    atLineStart = false;
                    i = end;
                    continue;
                }

                pending = null;
            }

            if (config.SlashComments && c == '/' && i + 1 < length && text[i + 1] == '/')
            {
                var end = ScanLineComment(text, i);
                Emit(tokens, i, end, SyntaxTokenKind.Comment);
                i = end;
                atLineStart = false;
                continue;
            }

            if (config.BlockComments && c == '/' && i + 1 < length && text[i + 1] == '*')
            {
                var end = ScanBlockComment(text, i, "/*", "*/");
                Emit(tokens, i, end, SyntaxTokenKind.Comment);
                i = end;
                atLineStart = false;
                continue;
            }

            if (config.HashComments && c == '#')
            {
                var end = ScanLineComment(text, i);
                Emit(tokens, i, end, SyntaxTokenKind.Comment);
                i = end;
                atLineStart = false;
                continue;
            }

            if (config.HashPreprocessor && atLineStart && c == '#')
            {
                var end = i + 1;
                while (end < length && (text[end] == ' ' || text[end] == '\t'))
                {
                    end++;
                }

                var directiveStart = end;
                while (end < length && (char.IsLetterOrDigit(text[end]) || text[end] == '_'))
                {
                    end++;
                }

                if (end > directiveStart)
                {
                    Emit(tokens, i, end, SyntaxTokenKind.Keyword);
                }
                else
                {
                    Emit(tokens, i, i + 1, SyntaxTokenKind.Punctuation);
                }

                i = end;
                atLineStart = false;
                continue;
            }

            if (config.AtDecorators && c == '@' && i + 1 < length && IsIdentStart(text[i + 1]))
            {
                Emit(tokens, i, i + 1, SyntaxTokenKind.Operator);
                var end = ScanIdentifier(text, i + 1);
                Emit(tokens, i + 1, end, SyntaxTokenKind.Function);
                i = end;
                atLineStart = false;
                continue;
            }

            if (config.VerbatimStrings && c == '@' && i + 1 < length && text[i + 1] == '"')
            {
                var end = ScanQuoted(text, i + 1, allowEscapes: false, allowNewline: true, doubleQuoteEscape: true);
                Emit(tokens, i, end, SyntaxTokenKind.String);
                i = end;
                atLineStart = false;
                continue;
            }

            if (config.InterpolatedStrings && c == '$')
            {
                if (i + 1 < length && text[i + 1] == '"')
                {
                    var end = config.TripleDoubleStrings &&
                        i + 3 < length &&
                        text[i + 2] == '"' &&
                        text[i + 3] == '"'
                        ? ScanTripleQuoted(text, i + 1, allowEscapes: true)
                        : ScanQuoted(text, i + 1, allowEscapes: true, allowNewline: false);
                    Emit(tokens, i, end, SyntaxTokenKind.String);
                    i = end;
                    atLineStart = false;
                    continue;
                }

                if (config.VerbatimStrings &&
                    i + 2 < length &&
                    text[i + 1] == '@' &&
                    text[i + 2] == '"')
                {
                    var end = ScanQuoted(text, i + 2, allowEscapes: false, allowNewline: true, doubleQuoteEscape: true);
                    Emit(tokens, i, end, SyntaxTokenKind.String);
                    i = end;
                    atLineStart = false;
                    continue;
                }
            }

            if (config.InterpolatedStrings &&
                config.VerbatimStrings &&
                c == '@' &&
                i + 2 < length &&
                text[i + 1] == '$' &&
                text[i + 2] == '"')
            {
                var end = ScanQuoted(text, i + 2, allowEscapes: false, allowNewline: true, doubleQuoteEscape: true);
                Emit(tokens, i, end, SyntaxTokenKind.String);
                i = end;
                atLineStart = false;
                continue;
            }

            if (config.DollarVariables && c == '$' && i + 1 < length && IsIdentStart(text[i + 1]))
            {
                var end = ScanIdentifier(text, i + 1);
                Emit(tokens, i, end, SyntaxTokenKind.Property);
                i = end;
                atLineStart = false;
                continue;
            }

            if (config.AtVariables && c == '@')
            {
                var start = i + 1;
                if (start < length && text[start] == '@')
                {
                    start++;
                }

                if (start < length && IsIdentStart(text[start]))
                {
                    var end = ScanIdentifier(text, start);
                    Emit(tokens, i, end, SyntaxTokenKind.Property);
                    i = end;
                    atLineStart = false;
                    continue;
                }
            }

            if (config.ColonSymbols &&
                c == ':' &&
                i + 1 < length &&
                IsIdentStart(text[i + 1]) &&
                !(i + 2 < length && text[i + 2] == ':'))
            {
                var end = ScanIdentifier(text, i + 1);
                Emit(tokens, i, end, SyntaxTokenKind.Constant);
                i = end;
                atLineStart = false;
                continue;
            }

            if (c == '"' && config.DoubleQuoteStrings)
            {
                if (config.TripleDoubleStrings &&
                    i + 2 < length &&
                    text[i + 1] == '"' &&
                    text[i + 2] == '"')
                {
                    var tripleEnd = ScanTripleQuoted(text, i, allowEscapes: true);
                    Emit(tokens, i, tripleEnd, SyntaxTokenKind.String);
                    i = tripleEnd;
                    atLineStart = false;
                    continue;
                }

                var end = ScanQuoted(text, i, allowEscapes: true, allowNewline: false);
                Emit(tokens, i, end, SyntaxTokenKind.String);
                i = end;
                atLineStart = false;
                continue;
            }

            if (c == '\'' && config.SingleQuoteStrings)
            {
                if (config.RustLifetimes)
                {
                    var charEnd = TryScanRustChar(text, i);
                    if (charEnd > i)
                    {
                        Emit(tokens, i, charEnd, SyntaxTokenKind.String);
                        i = charEnd;
                        atLineStart = false;
                        continue;
                    }

                    Emit(tokens, i, i + 1, SyntaxTokenKind.Punctuation);
                    i++;
                    atLineStart = false;
                    continue;
                }

                var end = ScanQuoted(text, i, allowEscapes: true, allowNewline: false);
                Emit(tokens, i, end, SyntaxTokenKind.String);
                i = end;
                atLineStart = false;
                continue;
            }

            if (c == '`' && (config.BacktickStrings || config.BacktickRaw))
            {
                var end = ScanQuoted(text, i, allowEscapes: !config.BacktickRaw, allowNewline: true);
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

            if (IsIdentStart(c, config.DollarInIdentifiers))
            {
                var end = ScanIdentifier(text, i, config.DollarInIdentifiers);
                var word = Slice(text, i, end);
                var kind = ClassifyWord(word, config);
                if (kind == SyntaxTokenKind.Plain)
                {
                    if (IsCallAfter(text, end) || (config.RustMacros && IsRustMacroCall(text, end)))
                    {
                        kind = SyntaxTokenKind.Function;
                    }
                    else if (config.MemberProperties && IsMemberAccessBefore(text, i))
                    {
                        kind = SyntaxTokenKind.Property;
                    }
                    else if (config.UppercaseTypes && IsUpperStart(c))
                    {
                        kind = SyntaxTokenKind.Type;
                    }
                }

                Emit(tokens, i, end, kind);
                if (kind == SyntaxTokenKind.Keyword)
                {
                    if (config.FunctionIntroducers.Contains(word))
                    {
                        pending = SyntaxTokenKind.Function;
                    }
                    else if (config.TypeIntroducers.Contains(word))
                    {
                        pending = SyntaxTokenKind.Type;
                    }
                }

                i = end;
                atLineStart = false;
                continue;
            }

            var operatorEnd = TryScanOperator(text, i);
            if (operatorEnd > i)
            {
                Emit(tokens, i, operatorEnd, SyntaxTokenKind.Operator);
                i = operatorEnd;
                atLineStart = false;
                continue;
            }

            if ("(){}[];,.".IndexOf(c) >= 0)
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

    private static SyntaxTokenKind ClassifyWord(string word, CLikeConfig config)
    {
        if (config.Constants.Contains(word))
        {
            return SyntaxTokenKind.Constant;
        }

        if (config.Keywords.Contains(word))
        {
            return SyntaxTokenKind.Keyword;
        }

        if (config.Types.Contains(word))
        {
            return SyntaxTokenKind.Type;
        }

        return SyntaxTokenKind.Plain;
    }

    private static bool IsRustMacroCall(string text, int index)
    {
        if (index >= text.Length || text[index] != '!')
        {
            return false;
        }

        var next = SkipHorizontalWhitespace(text, index + 1);
        return next < text.Length && text[next] is '(' or '[' or '{';
    }

    private static int TryScanRustChar(string text, int quoteStart)
    {
        var i = quoteStart + 1;
        if (i >= text.Length)
        {
            return quoteStart;
        }

        if (text[i] == '\\')
        {
            i++;
            if (i >= text.Length)
            {
                return quoteStart;
            }

            if (text[i] == 'u' && i + 1 < text.Length && text[i + 1] == '{')
            {
                var close = text.IndexOf('}', i + 2);
                if (close < 0)
                {
                    return quoteStart;
                }

                i = close + 1;
            }
            else
            {
                i++;
            }
        }
        else if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
        {
            i += 2;
        }
        else
        {
            i++;
        }

        return i < text.Length && text[i] == '\'' ? i + 1 : quoteStart;
    }

    private static int TryScanOperator(string text, int index)
    {
        var length = text.Length;
        var a = text[index];
        if (index + 2 < length)
        {
            var b = text[index + 1];
            var c = text[index + 2];
            if ((a == '=' && b == '=' && c == '=') ||
                (a == '!' && b == '=' && c == '=') ||
                (a == '>' && b == '>' && c == '>') ||
                (a == '<' && b == '<' && c == '=') ||
                (a == '>' && b == '>' && c == '=') ||
                (a == '*' && b == '*' && c == '=') ||
                (a == '<' && b == '=' && c == '>') ||
                (a == '.' && b == '.' && c == '=') ||
                (a == '.' && b == '.' && c == '.'))
            {
                return index + 3;
            }
        }

        if (index + 1 < length)
        {
            var b = text[index + 1];
            if ((a == ':' && b == ':') ||
                (a == '=' && b == '>') ||
                (a == '-' && b == '>') ||
                (a == '.' && b == '.') ||
                (a == '?' && b == '.') ||
                (a == '?' && b == '?') ||
                (a == '&' && b == '&') ||
                (a == '|' && b == '|') ||
                (a == '+' && b == '+') ||
                (a == '-' && b == '-') ||
                (a == '=' && b == '=') ||
                (a == '!' && b == '=') ||
                (a == '<' && b == '=') ||
                (a == '>' && b == '=') ||
                (a == '<' && b == '<') ||
                (a == '>' && b == '>') ||
                (a == '+' && b == '=') ||
                (a == '-' && b == '=') ||
                (a == '*' && b == '=') ||
                (a == '/' && b == '=') ||
                (a == '%' && b == '=') ||
                (a == '&' && b == '=') ||
                (a == '|' && b == '=') ||
                (a == '^' && b == '=') ||
                (a == '*' && b == '*') ||
                (a == '|' && b == '>') ||
                (a == '<' && b == '-') ||
                (a == ':' && b == '='))
            {
                return index + 2;
            }
        }

        return a switch
        {
            '=' or '+' or '-' or '*' or '/' or '%' or '<' or '>' or '!' or '&' or '|' or '^' or '~' or '?' or ':' or '@' or '\\' or '#' => index + 1,
            _ => index,
        };
    }
}

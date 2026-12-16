namespace Unieditor.Core.Code;

public static partial class SyntaxHighlighter
{
    private static readonly HashSet<string> SqlKeywords = Words(
        "add all alter and any as asc backup between by case check column constraint create database default delete desc " +
        "distinct drop else end exists foreign from full group having if in index inner insert into is join key left like " +
        "limit not offset on or order outer primary procedure references right rollback select set table then top " +
        "transaction trigger union unique update values view when where with",
        ignoreCase: true);

    private static readonly HashSet<string> SqlTypes = Words(
        "bigint binary bit blob boolean char character date datetime decimal double float int integer interval json " +
        "money numeric nvarchar real serial smallint text time timestamp tinyint uuid varbinary varchar",
        ignoreCase: true);

    private static readonly HashSet<string> SqlConstants = Words(
        "true false null current_date current_time current_timestamp",
        ignoreCase: true);

    private static void LexSql(string text, List<SyntaxToken> tokens)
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

            if (c == '-' && i + 1 < length && text[i + 1] == '-')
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

            if (c == '\'')
            {
                var end = ScanQuoted(text, i, allowEscapes: false, allowNewline: true, doubleQuoteEscape: true);
                Emit(tokens, i, end, SyntaxTokenKind.String);
                i = end;
                continue;
            }

            if (c is '"' or '`')
            {
                var end = ScanQuoted(text, i, allowEscapes: c == '"', allowNewline: false, doubleQuoteEscape: c == '"');
                Emit(tokens, i, end, SyntaxTokenKind.Property);
                i = end;
                continue;
            }

            if (c is '@' or '$')
            {
                if (i + 1 < length && IsIdentStart(text[i + 1]))
                {
                    var end = ScanIdentifier(text, i + 1);
                    Emit(tokens, i, end, SyntaxTokenKind.Property);
                    i = end;
                    continue;
                }
            }

            if (char.IsAsciiDigit(c) || (c == '.' && i + 1 < length && char.IsAsciiDigit(text[i + 1])))
            {
                var end = ScanNumber(text, i);
                Emit(tokens, i, end, SyntaxTokenKind.Number);
                i = end;
                continue;
            }

            if (IsIdentStart(c))
            {
                var end = ScanIdentifier(text, i);
                var word = Slice(text, i, end);
                SyntaxTokenKind kind;
                if (SqlConstants.Contains(word))
                {
                    kind = SyntaxTokenKind.Constant;
                }
                else if (SqlKeywords.Contains(word))
                {
                    kind = SyntaxTokenKind.Keyword;
                }
                else if (SqlTypes.Contains(word))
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
                else
                {
                    kind = SyntaxTokenKind.Plain;
                }

                Emit(tokens, i, end, kind);
                i = end;
                continue;
            }

            if ("(),;.".IndexOf(c) >= 0)
            {
                Emit(tokens, i, i + 1, SyntaxTokenKind.Punctuation);
                i++;
                continue;
            }

            var operatorEnd = TryScanOperator(text, i);
            if (operatorEnd > i)
            {
                Emit(tokens, i, operatorEnd, SyntaxTokenKind.Operator);
                i = operatorEnd;
                continue;
            }

            i++;
        }
    }
}

using System.Text;
using Unieditor.Core.Code;
using Xunit;

namespace Unieditor.Core.Tests;

public sealed class SyntaxHighlighterTests
{
    private static IReadOnlyList<SyntaxToken> AssertContract(string text, string? language)
    {
        var tokens = SyntaxHighlighter.Tokenize(text, language);
        if (text.Length == 0)
        {
            Assert.Empty(tokens);
            return tokens;
        }

        Assert.NotEmpty(tokens);
        var reconstructed = new StringBuilder(text.Length);
        var cursor = 0;
        SyntaxTokenKind? previousKind = null;
        foreach (var token in tokens)
        {
            Assert.True(token.Length > 0, $"Zero-length token at {token.Start}");
            Assert.Equal(cursor, token.Start);
            Assert.True(token.End <= text.Length, $"Token {token} exceeds text length {text.Length}");
            Assert.True(token.Kind >= SyntaxTokenKind.Plain && token.Kind <= SyntaxTokenKind.Constant);
            Assert.True(
                previousKind is null || previousKind != token.Kind,
                $"Adjacent {token.Kind} tokens adjacent at {token.Start}");
            reconstructed.Append(text.AsSpan(token.Start, token.Length));
            cursor = token.End;
            previousKind = token.Kind;
        }

        Assert.Equal(text.Length, cursor);
        Assert.Equal(text, reconstructed.ToString());

        var boundary = 0;
        foreach (var token in tokens)
        {
            if (boundary > 0 &&
                boundary < text.Length &&
                char.IsLowSurrogate(text[boundary]) &&
                char.IsHighSurrogate(text[boundary - 1]))
            {
                Assert.Fail($"Token boundary {boundary} splits a surrogate pair.");
            }

            boundary = token.End;
        }

        return tokens;
    }

    private static SyntaxToken TokenAt(IReadOnlyList<SyntaxToken> tokens, int index)
    {
        var token = tokens.FirstOrDefault(token => index >= token.Start && index < token.End);
        Assert.True(token.Length > 0, $"No token covers index {index}.");
        return token;
    }

    private static SyntaxTokenKind KindAt(IReadOnlyList<SyntaxToken> tokens, string text, string snippet, int occurrence = 0)
    {
        var index = -1;
        for (var i = 0; i <= occurrence; i++)
        {
            index = text.IndexOf(snippet, index + 1, StringComparison.Ordinal);
            Assert.True(index >= 0, $"Snippet '{snippet}' not found.");
        }

        return TokenAt(tokens, index).Kind;
    }

    private static void AssertKind(
        IReadOnlyList<SyntaxToken> tokens,
        string text,
        string snippet,
        SyntaxTokenKind expected,
        int occurrence = 0)
    {
        Assert.Equal(expected, KindAt(tokens, text, snippet, occurrence));
    }

    private static void AssertSpanKind(
        IReadOnlyList<SyntaxToken> tokens,
        string text,
        string snippet,
        SyntaxTokenKind expected,
        int occurrence = 0)
    {
        var index = -1;
        for (var i = 0; i <= occurrence; i++)
        {
            index = text.IndexOf(snippet, index + 1, StringComparison.Ordinal);
            Assert.True(index >= 0, $"Snippet '{snippet}' not found.");
        }

        var token = TokenAt(tokens, index);
        Assert.Equal(expected, token.Kind);
        Assert.Equal(snippet, text.Substring(token.Start, token.Length));
    }

    [Fact]
    public void PlainTextUnknownLanguagesAndEmptyInputReturnPlainTokens()
    {
        Assert.Empty(SyntaxHighlighter.Tokenize(null, "csharp"));
        Assert.Empty(SyntaxHighlighter.Tokenize(string.Empty, "python"));

        string[] plainLanguages = ["", "  ", "text", "plain", "plaintext", "Plain text", "none", "txt", "unknown", "brainfuck"];
        foreach (var language in plainLanguages)
        {
            var text = "var x = 1; // not highlighted";
            var tokens = AssertContract(text, language);
            var token = Assert.Single(tokens);
            Assert.Equal(new SyntaxToken(0, text.Length, SyntaxTokenKind.Plain), token);
        }

        Assert.Null(SyntaxLanguages.GetCanonicalKey(null));
        Assert.Null(SyntaxLanguages.GetCanonicalKey(""));
        Assert.Null(SyntaxLanguages.GetCanonicalKey("text"));
        Assert.Null(SyntaxLanguages.GetCanonicalKey("brainfuck"));
    }

    [Fact]
    public void LanguageCatalogResolvesAliasesDisplaysNamesAndNormalizesStorage()
    {
        Assert.Equal("Plain text", SyntaxLanguages.GetDisplayName(null));
        Assert.Equal("Plain text", SyntaxLanguages.GetDisplayName(""));
        Assert.Equal("Plain text", SyntaxLanguages.GetDisplayName("  "));
        Assert.Equal("Plain text", SyntaxLanguages.GetDisplayName("text"));
        Assert.Equal("C#", SyntaxLanguages.GetDisplayName("csharp"));
        Assert.Equal("C#", SyntaxLanguages.GetDisplayName("cs"));
        Assert.Equal("C#", SyntaxLanguages.GetDisplayName("CS"));
        Assert.Equal("C#", SyntaxLanguages.GetDisplayName("C#"));
        Assert.Equal("JavaScript", SyntaxLanguages.GetDisplayName("js"));
        Assert.Equal("JavaScript", SyntaxLanguages.GetDisplayName("JavaScript"));
        Assert.Equal("TypeScript", SyntaxLanguages.GetDisplayName("ts"));
        Assert.Equal("Bash", SyntaxLanguages.GetDisplayName("shell"));
        Assert.Equal("Plain text", SyntaxLanguages.GetDisplayName("plain"));
        Assert.Equal("brainfuck", SyntaxLanguages.GetDisplayName("brainfuck"));

        Assert.Equal("csharp", SyntaxLanguages.GetCanonicalKey("CS"));
        Assert.Equal("javascript", SyntaxLanguages.GetCanonicalKey("js"));
        Assert.Equal("bash", SyntaxLanguages.GetCanonicalKey("sh"));
        Assert.Equal("yaml", SyntaxLanguages.GetCanonicalKey("yml"));

        Assert.Equal(string.Empty, SyntaxLanguages.NormalizeForStorage(null));
        Assert.Equal(string.Empty, SyntaxLanguages.NormalizeForStorage(" "));
        Assert.Equal(string.Empty, SyntaxLanguages.NormalizeForStorage("text"));
        Assert.Equal(string.Empty, SyntaxLanguages.NormalizeForStorage("plain"));
        Assert.Equal("csharp", SyntaxLanguages.NormalizeForStorage("cs"));
        Assert.Equal("csharp", SyntaxLanguages.NormalizeForStorage("C#"));
        Assert.Equal("javascript", SyntaxLanguages.NormalizeForStorage("JS"));
        Assert.Equal("brainfuck", SyntaxLanguages.NormalizeForStorage("  brainfuck "));
        Assert.Equal("rust", SyntaxLanguages.NormalizeForStorage("rust"));

        Assert.True(SyntaxLanguages.All[0].IsPlain);
        Assert.Equal(SyntaxLanguages.Plain, SyntaxLanguages.All[0]);
        Assert.Equal(SyntaxLanguages.Supported.Count + 1, SyntaxLanguages.All.Count);
        Assert.True(SyntaxLanguages.Supported.Count >= 20);

        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var info in SyntaxLanguages.Supported)
        {
            Assert.False(info.IsPlain);
            Assert.True(keys.Add(info.Key), $"Duplicate language key {info.Key}");
            Assert.False(string.IsNullOrWhiteSpace(info.DisplayName));
            Assert.Same(info, SyntaxLanguages.Resolve(info.Key));
            foreach (var alias in info.Aliases)
            {
                Assert.Same(info, SyntaxLanguages.Resolve(alias));
            }
        }
    }

    [Fact]
    public void CSharpTokenizesCommentsStringsNumbersTypesAndFunctions()
    {
        var text =
            "// leading note\n" +
            "var x = 42;\n" +
            "string s = \"hi\";\n" +
            "Console.WriteLine(s);\n";
        var tokens = AssertContract(text, "csharp");

        AssertSpanKind(tokens, text, "// leading note", SyntaxTokenKind.Comment);
        AssertKind(tokens, text, "var", SyntaxTokenKind.Keyword);
        AssertKind(tokens, text, "42", SyntaxTokenKind.Number);
        AssertKind(tokens, text, "string", SyntaxTokenKind.Type);
        AssertKind(tokens, text, "\"hi\"", SyntaxTokenKind.String);
        AssertKind(tokens, text, "Console", SyntaxTokenKind.Type);
        AssertKind(tokens, text, "WriteLine", SyntaxTokenKind.Function);
        AssertKind(tokens, text, ";", SyntaxTokenKind.Punctuation);

        AssertAliasEquivalent(text, "csharp", "cs", "C#", "c-sharp");
    }

    [Fact]
    public void CSharpHandlesVerbatimInterpolatedRawPreprocessorAndMalformedInput()
    {
        var rich =
            "#if DEBUG\n" +
            "var path = @\"C:\\temp\\file.txt\";\n" +
            "var message = $\"value {x}\";\n" +
            "var verbatimInterpolated = $@\"line1\nline2\";\n" +
            "var raw = \"\"\"\nraw text\n\"\"\";\n" +
            "#endif\n";
        var tokens = AssertContract(rich, "csharp");
        AssertKind(tokens, rich, "#if", SyntaxTokenKind.Keyword);
        AssertKind(tokens, rich, "@\"C:\\temp\\file.txt\"", SyntaxTokenKind.String);
        AssertKind(tokens, rich, "$\"value {x}\"", SyntaxTokenKind.String);
        AssertKind(tokens, rich, "$@\"line1", SyntaxTokenKind.String);
        AssertKind(tokens, rich, "\"\"\"\nraw text", SyntaxTokenKind.String);
        AssertKind(tokens, rich, "#endif", SyntaxTokenKind.Keyword);

        var unterminatedComment = "int x = 1; /* never closed\nint y = 2;";
        var commentTokens = AssertContract(unterminatedComment, "csharp");
        var comment = TokenAt(commentTokens, unterminatedComment.IndexOf("/*", StringComparison.Ordinal));
        Assert.Equal(SyntaxTokenKind.Comment, comment.Kind);
        Assert.Equal(unterminatedComment.Length, comment.End);

        var unterminatedString = "var a = \"oops\nvar b = 7;";
        var stringTokens = AssertContract(unterminatedString, "csharp");
        Assert.Equal(SyntaxTokenKind.String, TokenAt(stringTokens, unterminatedString.IndexOf('"')).Kind);
        AssertKind(stringTokens, unterminatedString, "var", SyntaxTokenKind.Keyword, 1);
        AssertKind(stringTokens, unterminatedString, "7", SyntaxTokenKind.Number);

        var malformed = "class { ( [ \"\"\" /* @ $ '";
        AssertContract(malformed, "csharp");
    }

    [Fact]
    public void JavaScriptAndTypeScriptHighlightKeywordsTemplatesTypesAndComments()
    {
        var js =
            "// header\n" +
            "function greet(name) {\n" +
            "  return `hi ${name}`;\n" +
            "}\n" +
            "const answer = 42;\n";
        var jsTokens = AssertContract(js, "javascript");
        AssertSpanKind(jsTokens, js, "// header", SyntaxTokenKind.Comment);
        AssertKind(jsTokens, js, "function", SyntaxTokenKind.Keyword);
        AssertKind(jsTokens, js, "greet", SyntaxTokenKind.Function);
        AssertKind(jsTokens, js, "return", SyntaxTokenKind.Keyword);
        AssertKind(jsTokens, js, "`hi ${name}`", SyntaxTokenKind.String);
        AssertKind(jsTokens, js, "const", SyntaxTokenKind.Keyword);
        AssertKind(jsTokens, js, "42", SyntaxTokenKind.Number);
        AssertAliasEquivalent(js, "js", "JavaScript", "node");

        var ts =
            "interface User {\n" +
            "  name: string;\n" +
            "  age?: number;\n" +
            "}\n" +
            "const user: User = { name: \"Ada\" };\n" +
            "console.log(user.name);\n";
        var tsTokens = AssertContract(ts, "typescript");
        AssertKind(tsTokens, ts, "interface", SyntaxTokenKind.Keyword);
        AssertKind(tsTokens, ts, "User", SyntaxTokenKind.Type);
        AssertKind(tsTokens, ts, "string", SyntaxTokenKind.Type);
        AssertKind(tsTokens, ts, "number", SyntaxTokenKind.Type);
        AssertKind(tsTokens, ts, "\"Ada\"", SyntaxTokenKind.String);
        AssertKind(tsTokens, ts, "log", SyntaxTokenKind.Function);
        AssertKind(tsTokens, ts, "name", SyntaxTokenKind.Property, 2);
        AssertAliasEquivalent(ts, "ts", "TypeScript");
    }

    private static void AssertAliasEquivalent(string text, params string[] languages)
    {
        var expected = AssertContract(text, languages[0]);
        for (var i = 1; i < languages.Length; i++)
        {
            Assert.Equal(expected, AssertContract(text, languages[i]));
        }
    }

    [Fact]
    public void PythonHighlightsDecoratorsDefinitionsTypesStringsAndNumbers()
    {
        var text =
            "@dataclass\n" +
            "class User:\n" +
            "    def greet(self, name: str) -> str:\n" +
            "        # say hi\n" +
            "        return f\"Hello {name}\"\n" +
            "\n" +
            "value = 42\n" +
            "FLAG = True\n";
        var tokens = AssertContract(text, "python");
        AssertKind(tokens, text, "@dataclass", SyntaxTokenKind.Function);
        AssertKind(tokens, text, "class User", SyntaxTokenKind.Keyword);
        AssertKind(tokens, text, "User", SyntaxTokenKind.Type);
        AssertKind(tokens, text, "def", SyntaxTokenKind.Keyword);
        AssertKind(tokens, text, "greet", SyntaxTokenKind.Function);
        AssertKind(tokens, text, "str", SyntaxTokenKind.Type);
        AssertSpanKind(tokens, text, "# say hi", SyntaxTokenKind.Comment);
        AssertKind(tokens, text, "return", SyntaxTokenKind.Keyword);
        AssertKind(tokens, text, "f\"Hello {name}\"", SyntaxTokenKind.String);
        AssertKind(tokens, text, "42", SyntaxTokenKind.Number);
        AssertKind(tokens, text, "FLAG", SyntaxTokenKind.Constant);
        AssertKind(tokens, text, "True", SyntaxTokenKind.Constant);
        AssertAliasEquivalent(text, "py", "python3", "Python");

        var triple = "text = \"\"\"line one\nline two\nline three\"\"\"\nvalue = 1\n";
        var tripleTokens = AssertContract(triple, "python");
        AssertKind(tripleTokens, triple, "\"\"\"line one", SyntaxTokenKind.String);
        AssertKind(tripleTokens, triple, "1", SyntaxTokenKind.Number);
        var raw = "path = r\"C:\\tmp\"\nbyte = b'x'\n";
        AssertContract(raw, "python");
        AssertContract("def broken(:\n    \"unterminated", "python");
    }

    [Fact]
    public void JsonHighlightsKeysStringsNumbersAndConstants()
    {
        var text =
            "{\n" +
            "  \"name\": \"Ada\",\n" +
            "  \"age\": 36,\n" +
            "  \"ratio\": -1.5e2,\n" +
            "  \"active\": true,\n" +
            "  \"missing\": null,\n" +
            "  \"tags\": [\"a\", 1, false],\n" +
            "  \"nested\": {\"x\": 0}\n" +
            "}";
        var tokens = AssertContract(text, "json");
        AssertKind(tokens, text, "\"name\"", SyntaxTokenKind.Property);
        AssertKind(tokens, text, "\"Ada\"", SyntaxTokenKind.String);
        AssertKind(tokens, text, "\"age\"", SyntaxTokenKind.Property);
        AssertKind(tokens, text, "36", SyntaxTokenKind.Number);
        AssertKind(tokens, text, "-1.5e2", SyntaxTokenKind.Number);
        AssertKind(tokens, text, "\"active\"", SyntaxTokenKind.Property);
        AssertKind(tokens, text, "true", SyntaxTokenKind.Constant);
        AssertKind(tokens, text, "null", SyntaxTokenKind.Constant);
        AssertKind(tokens, text, "\"tags\"", SyntaxTokenKind.Property);
        AssertKind(tokens, text, "\"a\"", SyntaxTokenKind.String);
        AssertKind(tokens, text, "1", SyntaxTokenKind.Number);
        AssertKind(tokens, text, "false", SyntaxTokenKind.Constant);
        AssertKind(tokens, text, "\"nested\"", SyntaxTokenKind.Property);
        AssertKind(tokens, text, "\"x\"", SyntaxTokenKind.Property);
        AssertKind(tokens, text, "0", SyntaxTokenKind.Number);
        AssertKind(tokens, text, "{", SyntaxTokenKind.Punctuation);
        AssertAliasEquivalent(text, "jsonc", "JSON");

        AssertContract("{bad json,,, \"unterminated", "json");
        AssertContract("{\"key\" : 12, // note\n /* block */ \"v\": \"x\"}", "json");
    }

    [Fact]
    public void HtmlAndXmlHighlightTagsAttributesCommentsAndEntities()
    {
        var html =
            "<!-- note -->\n" +
            "<div class=\"card\" data-id='1'>Hello &amp; <span>world</span></div>\n";
        var htmlTokens = AssertContract(html, "html");
        AssertSpanKind(htmlTokens, html, "<!-- note -->", SyntaxTokenKind.Comment);
        AssertKind(htmlTokens, html, "div", SyntaxTokenKind.Tag);
        AssertKind(htmlTokens, html, "class", SyntaxTokenKind.Attribute);
        AssertKind(htmlTokens, html, "\"card\"", SyntaxTokenKind.String);
        AssertKind(htmlTokens, html, "data-id", SyntaxTokenKind.Attribute);
        AssertKind(htmlTokens, html, "'1'", SyntaxTokenKind.String);
        AssertKind(htmlTokens, html, "&amp;", SyntaxTokenKind.Constant);
        AssertKind(htmlTokens, html, "span", SyntaxTokenKind.Tag);
        AssertAliasEquivalent(html, "htm", "HTML", "xhtml");

        var xml =
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
            "<note id=\"1\"><child>Hi</child></note>\n" +
            "<!-- xml comment -->\n";
        var xmlTokens = AssertContract(xml, "xml");
        AssertKind(xmlTokens, xml, "xml", SyntaxTokenKind.Tag);
        AssertKind(xmlTokens, xml, "version", SyntaxTokenKind.Attribute);
        AssertKind(xmlTokens, xml, "\"1.0\"", SyntaxTokenKind.String);
        AssertKind(xmlTokens, xml, "note", SyntaxTokenKind.Tag);
        AssertKind(xmlTokens, xml, "id", SyntaxTokenKind.Attribute);
        AssertKind(xmlTokens, xml, "child", SyntaxTokenKind.Tag);
        AssertSpanKind(xmlTokens, xml, "<!-- xml comment -->", SyntaxTokenKind.Comment);
        AssertAliasEquivalent(xml, "XML", "svg");

        AssertContract("<div class=\"unterminated", "html");
        AssertContract("<!-- unterminated", "html");
        var boolAttr = "<input disabled checked />";
        var boolTokens = AssertContract(boolAttr, "html");
        AssertKind(boolTokens, boolAttr, "disabled", SyntaxTokenKind.Attribute);
        AssertKind(boolTokens, boolAttr, "checked", SyntaxTokenKind.Attribute);
    }

    [Fact]
    public void CssHighlightsSelectorsPropertiesValuesAndComments()
    {
        var text =
            "/* theme */\n" +
            ".card, #main {\n" +
            "  color: #ff0000;\n" +
            "  padding: 12px;\n" +
            "  margin: -4.5em 0 10%;\n" +
            "  font-family: \"Inter\", sans-serif;\n" +
            "  display: flex;\n" +
            "  background: rgb(255, 0, 0);\n" +
            "}\n" +
            "@media (min-width: 600px) {\n" +
            "  .card:hover { opacity: 0.5; }\n" +
            "}\n";
        var tokens = AssertContract(text, "css");
        AssertSpanKind(tokens, text, "/* theme */", SyntaxTokenKind.Comment);
        AssertKind(tokens, text, "card", SyntaxTokenKind.Tag);
        AssertKind(tokens, text, "main", SyntaxTokenKind.Tag);
        AssertKind(tokens, text, "color", SyntaxTokenKind.Property);
        AssertKind(tokens, text, "#ff0000", SyntaxTokenKind.Constant);
        AssertKind(tokens, text, "padding", SyntaxTokenKind.Property);
        AssertKind(tokens, text, "12px", SyntaxTokenKind.Number);
        AssertKind(tokens, text, "margin", SyntaxTokenKind.Property);
        AssertKind(tokens, text, "-4.5em", SyntaxTokenKind.Number);
        AssertKind(tokens, text, "10%", SyntaxTokenKind.Number);
        AssertKind(tokens, text, "font-family", SyntaxTokenKind.Property);
        AssertKind(tokens, text, "\"Inter\"", SyntaxTokenKind.String);
        AssertKind(tokens, text, "display", SyntaxTokenKind.Property);
        AssertKind(tokens, text, "flex", SyntaxTokenKind.Constant);
        AssertKind(tokens, text, "background", SyntaxTokenKind.Property);
        AssertKind(tokens, text, "rgb", SyntaxTokenKind.Function);
        AssertKind(tokens, text, "255", SyntaxTokenKind.Number);
        AssertKind(tokens, text, "@media", SyntaxTokenKind.Keyword);
        AssertKind(tokens, text, "min-width", SyntaxTokenKind.Property);
        AssertKind(tokens, text, "600px", SyntaxTokenKind.Number);
        AssertKind(tokens, text, "hover", SyntaxTokenKind.Tag);
        AssertKind(tokens, text, "opacity", SyntaxTokenKind.Property);
        AssertKind(tokens, text, "0.5", SyntaxTokenKind.Number);

        AssertContract(".broken { color: \"oops", "css");
        AssertContract("/* unterminated", "css");
    }

    [Fact]
    public void SqlIsCaseInsensitiveAndHandlesStringsCommentsAndFunctions()
    {
        var text =
            "select id, name from users where active = true and name like 'A%'; -- note\n" +
            "SELECT count(*) FROM \"users\" /* block */ WHERE id = 42;\n";
        var tokens = AssertContract(text, "sql");
        AssertKind(tokens, text, "select", SyntaxTokenKind.Keyword);
        AssertKind(tokens, text, "from", SyntaxTokenKind.Keyword);
        AssertKind(tokens, text, "where", SyntaxTokenKind.Keyword);
        AssertKind(tokens, text, "true", SyntaxTokenKind.Constant);
        AssertKind(tokens, text, "and", SyntaxTokenKind.Keyword);
        AssertKind(tokens, text, "like", SyntaxTokenKind.Keyword);
        AssertKind(tokens, text, "'A%'", SyntaxTokenKind.String);
        AssertSpanKind(tokens, text, "-- note", SyntaxTokenKind.Comment);
        AssertKind(tokens, text, "SELECT", SyntaxTokenKind.Keyword);
        AssertKind(tokens, text, "count", SyntaxTokenKind.Function);
        AssertKind(tokens, text, "\"users\"", SyntaxTokenKind.Property);
        AssertSpanKind(tokens, text, "/* block */", SyntaxTokenKind.Comment);
        AssertKind(tokens, text, "42", SyntaxTokenKind.Number);
        AssertAliasEquivalent(text, "mysql", "postgresql", "SQL");

        var types = "CREATE TABLE t (id INT, name VARCHAR(20), ok BOOLEAN);";
        var typeTokens = AssertContract(types, "sql");
        AssertKind(typeTokens, types, "INT", SyntaxTokenKind.Type);
        AssertKind(typeTokens, types, "VARCHAR", SyntaxTokenKind.Type);
        AssertKind(typeTokens, types, "20", SyntaxTokenKind.Number);

        AssertContract("SELECT 'unterminated", "sql");
        AssertContract("SELECT /* unterminated", "sql");
    }

    [Fact]
    public void BashHighlightsShebangCommentsVariablesStringsAndKeywords()
    {
        var text =
            "#!/bin/bash\n" +
            "name=\"world\"\n" +
            "echo \"hello $name\" # greet\n" +
            "if [ -f file ]; then cat \"$file\"; fi\n" +
            "export PATH=$PATH:/opt/bin\n";
        var tokens = AssertContract(text, "bash");
        AssertSpanKind(tokens, text, "#!/bin/bash", SyntaxTokenKind.Comment);
        AssertKind(tokens, text, "name", SyntaxTokenKind.Property);
        AssertKind(tokens, text, "\"world\"", SyntaxTokenKind.String);
        AssertKind(tokens, text, "echo", SyntaxTokenKind.Function);
        AssertKind(tokens, text, "\"hello ", SyntaxTokenKind.String);
        AssertKind(tokens, text, "$name", SyntaxTokenKind.Property);
        AssertSpanKind(tokens, text, "# greet", SyntaxTokenKind.Comment);
        AssertKind(tokens, text, "if", SyntaxTokenKind.Keyword);
        AssertKind(tokens, text, "-f", SyntaxTokenKind.Attribute);
        AssertKind(tokens, text, "then", SyntaxTokenKind.Keyword);
        AssertKind(tokens, text, "cat", SyntaxTokenKind.Function);
        AssertKind(tokens, text, "\"$file\"", SyntaxTokenKind.String);
        AssertKind(tokens, text, "fi\n", SyntaxTokenKind.Keyword);
        AssertKind(tokens, text, "export", SyntaxTokenKind.Function);
        AssertKind(tokens, text, "PATH", SyntaxTokenKind.Property, 1);
        AssertKind(tokens, text, "$PATH", SyntaxTokenKind.Property);
        AssertAliasEquivalent(text, "sh", "shell", "zsh");

        var operators = "cat file | grep foo && echo done > out.txt\n";
        var opTokens = AssertContract(operators, "bash");
        AssertKind(opTokens, operators, "|", SyntaxTokenKind.Operator);
        AssertKind(opTokens, operators, "&&", SyntaxTokenKind.Operator);
        AssertKind(opTokens, operators, ">", SyntaxTokenKind.Operator);

        AssertContract("echo \"unterminated $HOME", "bash");
        AssertContract("if true; then\n  echo 'unterminated", "bash");
    }

    [Fact]
    public void JavaCTypesGoRustKotlinSwiftRubyPhpYamlAndMarkdownTokenizeRepresentativeSnippets()
    {
        var java =
            "@Override\n" +
            "public class Main {\n" +
            "  public static void main(String[] args) {\n" +
            "    int x = 1;\n" +
            "    System.out.println(\"hi\");\n" +
            "  }\n" +
            "}\n";
        var javaTokens = AssertContract(java, "java");
        AssertKind(javaTokens, java, "Override", SyntaxTokenKind.Function);
        AssertKind(javaTokens, java, "class", SyntaxTokenKind.Keyword);
        AssertKind(javaTokens, java, "Main", SyntaxTokenKind.Type);
        AssertKind(javaTokens, java, "int", SyntaxTokenKind.Type);
        AssertKind(javaTokens, java, "1", SyntaxTokenKind.Number);
        AssertKind(javaTokens, java, "System", SyntaxTokenKind.Type);
        AssertKind(javaTokens, java, "println", SyntaxTokenKind.Function);
        AssertKind(javaTokens, java, "\"hi\"", SyntaxTokenKind.String);

        var c = "#include <stdio.h>\nint main(void) { /* init */ return 0; }\n";
        var cTokens = AssertContract(c, "c");
        AssertKind(cTokens, c, "#include", SyntaxTokenKind.Keyword);
        AssertKind(cTokens, c, "int", SyntaxTokenKind.Type);
        AssertKind(cTokens, c, "main", SyntaxTokenKind.Function);
        AssertKind(cTokens, c, "/* init */", SyntaxTokenKind.Comment);
        AssertKind(cTokens, c, "return", SyntaxTokenKind.Keyword);
        AssertKind(cTokens, c, "0", SyntaxTokenKind.Number);
        AssertAliasEquivalent(c, "h", "C");

        var cpp =
            "#include <vector>\n" +
            "template <typename T>\n" +
            "class Box { public: T value; };\n" +
            "// boxed\n";
        var cppTokens = AssertContract(cpp, "cpp");
        AssertKind(cppTokens, cpp, "#include", SyntaxTokenKind.Keyword);
        AssertKind(cppTokens, cpp, "typename", SyntaxTokenKind.Keyword);
        AssertKind(cppTokens, cpp, "T", SyntaxTokenKind.Type);
        AssertKind(cppTokens, cpp, "Box", SyntaxTokenKind.Type);
        AssertKind(cppTokens, cpp, "public", SyntaxTokenKind.Keyword);
        AssertKind(cppTokens, cpp, "value", SyntaxTokenKind.Plain);
        AssertKind(cppTokens, cpp, "// boxed", SyntaxTokenKind.Comment);
        AssertAliasEquivalent(cpp, "c++", "cc", "cxx");

        var go =
            "package main\n" +
            "func add(a int, b int) int { return a + b }\n" +
            "type Point struct { X int }\n" +
            "var raw = `multi\nline`\n";
        var goTokens = AssertContract(go, "go");
        AssertKind(goTokens, go, "package", SyntaxTokenKind.Keyword);
        AssertKind(goTokens, go, "func", SyntaxTokenKind.Keyword);
        AssertKind(goTokens, go, "add", SyntaxTokenKind.Function);
        AssertKind(goTokens, go, "int", SyntaxTokenKind.Type);
        AssertKind(goTokens, go, "return", SyntaxTokenKind.Keyword);
        AssertKind(goTokens, go, "type", SyntaxTokenKind.Keyword);
        AssertKind(goTokens, go, "Point", SyntaxTokenKind.Type);
        AssertKind(goTokens, go, "struct", SyntaxTokenKind.Keyword);
        AssertKind(goTokens, go, "`multi\nline`", SyntaxTokenKind.String);
        AssertAliasEquivalent(go, "golang", "Go");

        var rust =
            "fn main() {\n" +
            "    let x: i32 = 42;\n" +
            "    let s = \"hi\";\n" +
            "    println!(\"{}\", x);\n" +
            "}\n" +
            "fn borrow<'a>(x: &'a str) -> &'a str { x }\n";
        var rustTokens = AssertContract(rust, "rust");
        AssertKind(rustTokens, rust, "fn", SyntaxTokenKind.Keyword);
        AssertKind(rustTokens, rust, "main", SyntaxTokenKind.Function);
        AssertKind(rustTokens, rust, "let", SyntaxTokenKind.Keyword);
        AssertKind(rustTokens, rust, "i32", SyntaxTokenKind.Type);
        AssertKind(rustTokens, rust, "42", SyntaxTokenKind.Number);
        AssertKind(rustTokens, rust, "\"hi\"", SyntaxTokenKind.String);
        AssertKind(rustTokens, rust, "println", SyntaxTokenKind.Function);
        AssertKind(rustTokens, rust, "str", SyntaxTokenKind.Type);
        Assert.DoesNotContain(
            rustTokens,
            token => token.Kind == SyntaxTokenKind.String && token.Length > 5 && rust.AsSpan(token.Start, 2).SequenceEqual("'a"));
        AssertAliasEquivalent(rust, "rs", "Rust");

        var kotlin =
            "fun main() {\n" +
            "    val name: String = \"Ada\"\n" +
            "    println(name) // hi\n" +
            "}\n";
        var kotlinTokens = AssertContract(kotlin, "kotlin");
        AssertKind(kotlinTokens, kotlin, "fun", SyntaxTokenKind.Keyword);
        AssertKind(kotlinTokens, kotlin, "main", SyntaxTokenKind.Function);
        AssertKind(kotlinTokens, kotlin, "val", SyntaxTokenKind.Keyword);
        AssertKind(kotlinTokens, kotlin, "String", SyntaxTokenKind.Type);
        AssertKind(kotlinTokens, kotlin, "\"Ada\"", SyntaxTokenKind.String);
        AssertKind(kotlinTokens, kotlin, "println", SyntaxTokenKind.Function);
        AssertKind(kotlinTokens, kotlin, "// hi", SyntaxTokenKind.Comment);

        var swift =
            "func greet(name: String) -> String {\n" +
            "    return \"Hi \\(name)\"\n" +
            "}\n" +
            "@main struct App {}\n";
        var swiftTokens = AssertContract(swift, "swift");
        AssertKind(swiftTokens, swift, "func", SyntaxTokenKind.Keyword);
        AssertKind(swiftTokens, swift, "greet", SyntaxTokenKind.Function);
        AssertKind(swiftTokens, swift, "String", SyntaxTokenKind.Type);
        AssertKind(swiftTokens, swift, "return", SyntaxTokenKind.Keyword);
        AssertKind(swiftTokens, swift, "App", SyntaxTokenKind.Type);

        var ruby =
            "def greet(name)\n" +
            "  puts \"Hi #{name}\"\n" +
            "  @count = 1\n" +
            "end\n" +
            "# note\n";
        var rubyTokens = AssertContract(ruby, "ruby");
        AssertKind(rubyTokens, ruby, "def", SyntaxTokenKind.Keyword);
        AssertKind(rubyTokens, ruby, "greet", SyntaxTokenKind.Function);
        AssertKind(rubyTokens, ruby, "\"Hi #{name}\"", SyntaxTokenKind.String);
        AssertKind(rubyTokens, ruby, "@count", SyntaxTokenKind.Property);
        AssertKind(rubyTokens, ruby, "1", SyntaxTokenKind.Number);
        AssertKind(rubyTokens, ruby, "# note", SyntaxTokenKind.Comment);
        AssertAliasEquivalent(ruby, "rb", "Ruby");

        var php =
            "<?php\n" +
            "function greet($name) {\n" +
            "    return \"Hi $name\";\n" +
            "}\n" +
            "// note\n";
        var phpTokens = AssertContract(php, "php");
        AssertKind(phpTokens, php, "function", SyntaxTokenKind.Keyword);
        AssertKind(phpTokens, php, "greet", SyntaxTokenKind.Function);
        AssertKind(phpTokens, php, "$name", SyntaxTokenKind.Property);
        AssertKind(phpTokens, php, "return", SyntaxTokenKind.Keyword);
        AssertKind(phpTokens, php, "\"Hi $name\"", SyntaxTokenKind.String);
        AssertKind(phpTokens, php, "// note", SyntaxTokenKind.Comment);

        var yaml =
            "name: \"Ada\"\n" +
            "age: 36\n" +
            "active: true\n" +
            "items:\n" +
            "  - one\n" +
            "  - 2\n" +
            "anchored: &base\n" +
            "# note\n";
        var yamlTokens = AssertContract(yaml, "yaml");
        AssertKind(yamlTokens, yaml, "name", SyntaxTokenKind.Property);
        AssertKind(yamlTokens, yaml, "\"Ada\"", SyntaxTokenKind.String);
        AssertKind(yamlTokens, yaml, "age", SyntaxTokenKind.Property);
        AssertKind(yamlTokens, yaml, "36", SyntaxTokenKind.Number);
        AssertKind(yamlTokens, yaml, "active", SyntaxTokenKind.Property);
        AssertKind(yamlTokens, yaml, "true", SyntaxTokenKind.Constant);
        AssertKind(yamlTokens, yaml, "items", SyntaxTokenKind.Property);
        AssertKind(yamlTokens, yaml, "2", SyntaxTokenKind.Number);
        AssertKind(yamlTokens, yaml, "anchored", SyntaxTokenKind.Property);
        AssertKind(yamlTokens, yaml, "&base", SyntaxTokenKind.Property);
        AssertKind(yamlTokens, yaml, "# note", SyntaxTokenKind.Comment);
        AssertAliasEquivalent(yaml, "yml", "YAML");

        var markdown =
            "# Title\n" +
            "\n" +
            "Some *bold* and `code` and [link](https://example.com).\n" +
            "\n" +
            "```csharp\n" +
            "var x = 1;\n" +
            "```\n" +
            "\n" +
            "- item\n" +
            "> quote\n";
        var mdTokens = AssertContract(markdown, "markdown");
        AssertKind(mdTokens, markdown, "#", SyntaxTokenKind.Keyword);
        AssertKind(mdTokens, markdown, "`code`", SyntaxTokenKind.String);
        AssertKind(mdTokens, markdown, "https://example.com", SyntaxTokenKind.String);
        AssertKind(mdTokens, markdown, "```csharp", SyntaxTokenKind.String);
        AssertKind(mdTokens, markdown, "var x = 1;", SyntaxTokenKind.String);
        AssertKind(mdTokens, markdown, "-", SyntaxTokenKind.Punctuation);
        AssertKind(mdTokens, markdown, ">", SyntaxTokenKind.Punctuation);
        AssertKind(mdTokens, markdown, "*", SyntaxTokenKind.Operator);
        AssertAliasEquivalent(markdown, "md", "Markdown");

        AssertContract("```\nunterminated fence", "markdown");
        AssertContract("`unterminated code", "markdown");
        AssertContract("[broken](link", "markdown");
    }

    [Fact]
    public void UnicodeSurrogatePairsAndMalformedInputsNeverThrowAndStayInBounds()
    {
        var unicode =
            "var café = \"héllo 😀 世界\"; // 注释\n" +
            "let μ = 0x1F600; // 𝄞\n";
        var tokens = AssertContract(unicode, "csharp");
        AssertKind(tokens, unicode, "\"héllo 😀 世界\"", SyntaxTokenKind.String);
        AssertKind(tokens, unicode, "// 注释", SyntaxTokenKind.Comment);
        AssertKind(tokens, unicode, "0x1F600", SyntaxTokenKind.Number);

        var emojiString = "const emoji = \"😀😀\"; const after = 1;";
        var emojiTokens = AssertContract(emojiString, "javascript");
        Assert.Equal(SyntaxTokenKind.String, TokenAt(emojiTokens, emojiString.IndexOf('"')).Kind);
        AssertKind(emojiTokens, emojiString, "after", SyntaxTokenKind.Plain);
        AssertKind(emojiTokens, emojiString, "1", SyntaxTokenKind.Number);

        string[] malformed =
        [
            "\"",
            "'",
            "`",
            "/*",
            "//",
            "<!--",
            "<div",
            "{\"a\": \"b",
            "def f(:\n  \"",
            "fn x<'a>(",
            "if $`; then",
            "\"\"\"",
            "'''",
            "#!/bin/sh\n\"${",
            "a\\",
            "😀var😀",
            "\u0000\u0001var x=1;\u0000",
            "```\ncode",
        ];

        foreach (var info in SyntaxLanguages.All)
        {
            var language = info.IsPlain ? "text" : info.Key;
            foreach (var sample in malformed)
            {
                AssertContract(sample, language);
            }

            AssertContract(unicode, language);
        }
    }

    [Fact]
    public void MultilineCommentsAndStringsCoverExactSpans()
    {
        var csharp = "int x; /* line one\nline two */ int y;";
        var csTokens = AssertContract(csharp, "csharp");
        var block = csharp.IndexOf("/*", StringComparison.Ordinal);
        var comment = TokenAt(csTokens, block);
        Assert.Equal(SyntaxTokenKind.Comment, comment.Kind);
        Assert.Equal(block, comment.Start);
        Assert.Equal("/* line one\nline two */".Length, comment.Length);
        Assert.Equal(SyntaxTokenKind.Type, TokenAt(csTokens, csharp.LastIndexOf("int", StringComparison.Ordinal)).Kind);

        var python = "x = 1 # one\ny = '''three\nlines'''\nz = 2";
        var pyTokens = AssertContract(python, "python");
        Assert.Equal(SyntaxTokenKind.Comment, TokenAt(pyTokens, python.IndexOf('#')).Kind);
        var tripleStart = python.IndexOf("'''", StringComparison.Ordinal);
        var triple = TokenAt(pyTokens, tripleStart);
        Assert.Equal(SyntaxTokenKind.String, triple.Kind);
        Assert.Equal("'''three\nlines'''", python.Substring(triple.Start, triple.Length));
        Assert.Equal(SyntaxTokenKind.Number, TokenAt(pyTokens, python.IndexOf('2')).Kind);

        var html = "<p>one</p>\n<!-- multi\nline -->\n<span>two</span>";
        var htmlTokens = AssertContract(html, "html");
        var commentStart = html.IndexOf("<!--", StringComparison.Ordinal);
        var htmlComment = TokenAt(htmlTokens, commentStart);
        Assert.Equal(SyntaxTokenKind.Comment, htmlComment.Kind);
        Assert.Equal("<!-- multi\nline -->", html.Substring(htmlComment.Start, htmlComment.Length));
        Assert.Equal(SyntaxTokenKind.Tag, TokenAt(htmlTokens, html.IndexOf("span", StringComparison.Ordinal)).Kind);
    }

    [Fact]
    public void TokenizationIsDeterministicAndAliasesResolveToSameTokens()
    {
        AssertAliasEquivalent("var x = 1; // note", "csharp", "cs", "C#", "CSHARP");
        AssertAliasEquivalent("const x = 1; // note", "javascript", "js", "JS");
        AssertAliasEquivalent("interface A { x: number }", "typescript", "ts", "TS");
        AssertAliasEquivalent("def f():\n  return 1", "python", "py", "PY");
        AssertAliasEquivalent("echo \"$HOME\" # hi", "bash", "sh", "shell");
        AssertAliasEquivalent("# title\n`code`", "markdown", "md");
        AssertAliasEquivalent("key: 1", "yaml", "yml");
        AssertAliasEquivalent(".a { color: red; }", "css", "CSS");
        AssertAliasEquivalent("select 1", "sql", "SQL");

        var first = SyntaxHighlighter.Tokenize("var x = 42;", "csharp");
        var second = SyntaxHighlighter.Tokenize("var x = 42;", "csharp");
        Assert.Equal(first, second);
    }
}

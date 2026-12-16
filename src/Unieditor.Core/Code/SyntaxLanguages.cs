using System.Collections.Frozen;
using System.Collections.ObjectModel;

namespace Unieditor.Core.Code;

/// <summary>
/// A supported code block language. <see cref="Key"/> is the canonical value stored in the
/// node's <c>language</c> attribute; <see cref="DisplayName"/> is the human label shown by
/// editor chrome and the language picker.
/// </summary>
public sealed class SyntaxLanguageInfo
{
    internal SyntaxLanguageInfo(string key, string displayName, params string[] aliases)
    {
        Key = key;
        DisplayName = displayName;
        Aliases = Array.AsReadOnly(aliases);
    }

    /// <summary>Canonical stored key, or the empty string for Plain text.</summary>
    public string Key { get; }

    public string DisplayName { get; }

    public IReadOnlyList<string> Aliases { get; }

    public bool IsPlain => Key.Length == 0;
}

/// <summary>
/// Central catalog mapping stored code block language values (canonical keys or aliases,
/// matched case-insensitively) to display labels and tokenizer keys. Unknown stored values are
/// preserved verbatim and rendered as Plain text without highlighting.
/// </summary>
public static class SyntaxLanguages
{
    public const string PlainKey = "";
    public const string PlainDisplayName = "Plain text";

    private const string CSharpKey = "csharp";
    private const string CssKey = "css";
    private const string HtmlKey = "html";
    private const string JavaKey = "java";
    private const string JavaScriptKey = "javascript";
    private const string JsonKey = "json";
    private const string MarkdownKey = "markdown";
    private const string PythonKey = "python";
    private const string RubyKey = "ruby";
    private const string SqlKey = "sql";
    private const string TypeScriptKey = "typescript";
    private const string BashKey = "bash";
    private const string CKey = "c";
    private const string CppKey = "cpp";
    private const string GoKey = "go";
    private const string KotlinKey = "kotlin";
    private const string PhpKey = "php";
    private const string RustKey = "rust";
    private const string SwiftKey = "swift";
    private const string XmlKey = "xml";
    private const string YamlKey = "yaml";

    public static SyntaxLanguageInfo Plain { get; } = new(
        PlainKey,
        PlainDisplayName,
        "plain",
        "plaintext",
        "plain text",
        "text",
        "txt",
        "none");

    /// <summary>
    /// Languages offered by the picker in menu order. Plain text is listed separately as
    /// <see cref="All"/>'s first entry.
    /// </summary>
    public static IReadOnlyList<SyntaxLanguageInfo> Supported { get; } = new ReadOnlyCollection<SyntaxLanguageInfo>(
        new[]
        {
            new SyntaxLanguageInfo(CSharpKey, "C#", "cs", "c#", "c-sharp"),
            new SyntaxLanguageInfo(CssKey, "CSS", "css"),
            new SyntaxLanguageInfo(HtmlKey, "HTML", "html", "htm", "xhtml"),
            new SyntaxLanguageInfo(JavaKey, "Java", "java"),
            new SyntaxLanguageInfo(JavaScriptKey, "JavaScript", "js", "jsx", "node"),
            new SyntaxLanguageInfo(JsonKey, "JSON", "json", "jsonc"),
            new SyntaxLanguageInfo(MarkdownKey, "Markdown", "md"),
            new SyntaxLanguageInfo(PythonKey, "Python", "py", "python3"),
            new SyntaxLanguageInfo(RubyKey, "Ruby", "rb"),
            new SyntaxLanguageInfo(SqlKey, "SQL", "sql", "mysql", "postgres", "postgresql"),
            new SyntaxLanguageInfo(TypeScriptKey, "TypeScript", "ts", "tsx"),
            new SyntaxLanguageInfo(BashKey, "Bash", "sh", "shell", "zsh", "console"),
            new SyntaxLanguageInfo(CKey, "C", "c", "h"),
            new SyntaxLanguageInfo(CppKey, "C++", "cpp", "c++", "cc", "cxx", "hpp"),
            new SyntaxLanguageInfo(GoKey, "Go", "go", "golang"),
            new SyntaxLanguageInfo(KotlinKey, "Kotlin", "kt", "kts"),
            new SyntaxLanguageInfo(PhpKey, "PHP", "php"),
            new SyntaxLanguageInfo(RustKey, "Rust", "rs"),
            new SyntaxLanguageInfo(SwiftKey, "Swift", "swift"),
            new SyntaxLanguageInfo(XmlKey, "XML", "xml", "svg", "xaml"),
            new SyntaxLanguageInfo(YamlKey, "YAML", "yml"),
        });

    /// <summary>Plain text followed by every supported language in picker order.</summary>
    public static IReadOnlyList<SyntaxLanguageInfo> All { get; } = new ReadOnlyCollection<SyntaxLanguageInfo>(
        new[] { Plain }.Concat(Supported).ToArray());

    private static readonly FrozenDictionary<string, SyntaxLanguageInfo> Lookup = CreateLookup();

    /// <summary>
    /// Resolves a stored language value or alias to its catalog entry. Null, empty and
    /// whitespace values resolve to <see cref="Plain"/>; unknown values return null.
    /// </summary>
    public static SyntaxLanguageInfo? Resolve(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return Plain;
        }

        return Lookup.TryGetValue(raw.Trim(), out var info) ? info : null;
    }

    /// <summary>
    /// Canonical tokenizer key for a known language, or null for Plain text, unknown values
    /// and whitespace.
    /// </summary>
    public static string? GetCanonicalKey(string? raw)
    {
        var info = Resolve(raw);
        return info is { IsPlain: false } ? info.Key : null;
    }

    /// <summary>
    /// Human-readable label for a stored value: the catalog display name when known, the
    /// trimmed raw value when unknown, or "Plain text" for empty values.
    /// </summary>
    public static string GetDisplayName(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return PlainDisplayName;
        }

        var info = Resolve(raw);
        return info is not null ? info.DisplayName : raw.Trim();
    }

    /// <summary>
    /// Converts a requested language value into what should be stored on the node. Plain
    /// aliases and blanks return the empty string (meaning the attribute should be removed),
    /// known languages return their canonical key, and unknown values are preserved trimmed
    /// so extension languages roundtrip unchanged.
    /// </summary>
    public static string NormalizeForStorage(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var info = Resolve(raw);
        if (info is null)
        {
            return raw.Trim();
        }

        return info.IsPlain ? string.Empty : info.Key;
    }

    private static FrozenDictionary<string, SyntaxLanguageInfo> CreateLookup()
    {
        var entries = new Dictionary<string, SyntaxLanguageInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var info in All)
        {
            entries[info.Key] = info;
            entries[info.DisplayName] = info;
            foreach (var alias in info.Aliases)
            {
                entries[alias] = info;
            }
        }

        return entries.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }
}

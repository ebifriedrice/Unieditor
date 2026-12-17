using System.Text.Json.Nodes;
using CommunityToolkit.Mvvm.ComponentModel;
using Unieditor.Core.Code;
using Unieditor.Core.Commands;
using Unieditor.Core.Documents;

namespace Unieditor.ViewModels.Blocks;

/// <summary>
/// View model for a code block. Language mirrors the node's language attribute and is empty
/// when missing; LanguageDisplayName and LanguageOptions expose the shared catalog for the
/// selector chrome while the text content stays on the shared text block projection.
/// </summary>
public sealed partial class CodeBlockViewModel : TextBlockViewModel
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLanguage))]
    [NotifyPropertyChangedFor(nameof(LanguageDisplayName))]
    [NotifyPropertyChangedFor(nameof(LanguageButtonName))]
    private string _language = string.Empty;

    public CodeBlockViewModel(EditorViewModel editor, Node node, NodePath path, int depth)
        : base(editor, node, path, depth)
    {
        LanguageOptions = CreateLanguageOptions();
        Language = ReadLanguage(node);
        UpdateLanguageOptions();
    }

    public bool HasLanguage => !string.IsNullOrEmpty(Language);

    /// <summary>Human-readable language label, falling back to the raw value when unknown.</summary>
    public string LanguageDisplayName => SyntaxLanguages.GetDisplayName(Language);

    /// <summary>Accessible name for the language selector button.</summary>
    public string LanguageButtonName => $"Code language: {LanguageDisplayName}";

    /// <summary>Plain text followed by every supported language in catalog order.</summary>
    public IReadOnlyList<CodeLanguageOption> LanguageOptions { get; }

    /// <summary>
    /// Sets or clears the code block's <c>language</c> attribute. Null, empty and Plain text
    /// aliases remove the attribute; known aliases store their canonical key; unknown values
    /// are preserved trimmed so extension languages roundtrip unchanged. Selection, caret,
    /// text, children and unrelated attributes are preserved and the update is one
    /// structural undo step. Returns false when the editor is read-only or the stored value
    /// is already equivalent.
    /// </summary>
    public bool SetCodeLanguage(string? language)
    {
        if (!Editor.IsEditable || !IsContentEditable)
        {
            return false;
        }

        var stored = SyntaxLanguages.NormalizeForStorage(language);
        JsonNode? value = stored.Length == 0 ? null : JsonValue.Create(stored);
        var patch = Attributes.Empty.Set(AttributeKeys.Language, value);
        return BlockCommands.SetBlockAttributes(Editor.State, Path, patch);
    }

    protected override void OnNodeUpdated(Node node)
    {
        base.OnNodeUpdated(node);
        Language = ReadLanguage(node);
    }

    partial void OnLanguageChanged(string value)
    {
        UpdateLanguageOptions();
    }

    private void UpdateLanguageOptions()
    {
        var resolved = SyntaxLanguages.Resolve(Language);
        var selectedValue = resolved is null
            ? null
            : resolved.IsPlain
                ? string.Empty
                : resolved.Key;

        foreach (var option in LanguageOptions)
        {
            option.IsSelected = selectedValue is not null &&
                string.Equals(option.Value, selectedValue, StringComparison.Ordinal);
        }
    }

    private static IReadOnlyList<CodeLanguageOption> CreateLanguageOptions()
    {
        var options = new List<CodeLanguageOption>(SyntaxLanguages.All.Count);
        foreach (var info in SyntaxLanguages.All)
        {
            options.Add(new CodeLanguageOption(info.Key, info.DisplayName));
        }

        return options.AsReadOnly();
    }

    private static string ReadLanguage(Node node)
    {
        return node.Attributes.GetString(AttributeKeys.Language) ?? string.Empty;
    }
}

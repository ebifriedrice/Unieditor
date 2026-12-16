using System.Text.Json.Nodes;
using Unieditor.Core.Code;
using Unieditor.Core.Editing;
using Unieditor.Core.Documents;
using Unieditor.ViewModels.Blocks;
using Xunit;

namespace Unieditor.ViewModels.Tests;

public sealed class CodeBlockLanguageTests
{
    private static EditorViewModel EditorAt(Document document, NodePath path, int offset)
    {
        return new EditorViewModel(new EditorState(
            document,
            DocumentSelection.Collapsed(new DocumentPosition(path, offset))));
    }

    private static Document CodeDocument(string language = "csharp", string text = "var x = 1;")
    {
        return TestHelpers.Page(
            TestHelpers.TextBlock(
                BlockTypes.Code,
                text,
                TestHelpers.Attrs(
                    (AttributeKeys.Language, language),
                    (AttributeKeys.BgColor, "#FDE68A")),
                children: [TestHelpers.Paragraph("nested")],
                id: "code-1"));
    }

    [Fact]
    public void CodeBlockViewModelExposesLanguageDisplayAndOptions()
    {
        var editor = EditorAt(CodeDocument(), new NodePath(0), 4);
        var block = Assert.IsType<CodeBlockViewModel>(Assert.Single(editor.Blocks));

        Assert.Equal("csharp", block.Language);
        Assert.True(block.HasLanguage);
        Assert.Equal("C#", block.LanguageDisplayName);
        Assert.Equal("Code language: C#", block.LanguageButtonName);
        Assert.Equal(SyntaxLanguages.All.Count, block.LanguageOptions.Count);

        var plain = Assert.Single(block.LanguageOptions, option => option.IsPlain);
        Assert.Equal(string.Empty, plain.Value);
        Assert.Equal(SyntaxLanguages.PlainDisplayName, plain.DisplayName);
        Assert.False(plain.IsSelected);

        var csharp = Assert.Single(block.LanguageOptions, option => option.Value == "csharp");
        Assert.Equal("C#", csharp.DisplayName);
        Assert.True(csharp.IsSelected);
        Assert.Equal(1, block.LanguageOptions.Count(option => option.IsSelected));

        var expected = SyntaxLanguages.All.Select(info => (info.Key, info.DisplayName)).ToArray();
        Assert.Equal(
            expected,
            block.LanguageOptions.Select(option => (option.Value, option.DisplayName)).ToArray());
    }

    [Fact]
    public void SetCodeLanguageStoresCanonicalKeyPreservesDocumentAndUndoes()
    {
        var document = CodeDocument();
        var editor = EditorAt(document, new NodePath(0), 5);
        var block = Assert.IsType<CodeBlockViewModel>(Assert.Single(editor.Blocks));
        var selection = editor.Selection;
        var changed = new List<string?>();
        block.PropertyChanged += (_, args) => changed.Add(args.PropertyName);
        var options = block.LanguageOptions;

        Assert.True(block.SetCodeLanguage("js"));

        var node = editor.State.Document.Root.Children[0];
        Assert.Equal("javascript", block.Language);
        Assert.Equal("JavaScript", block.LanguageDisplayName);
        Assert.Equal("Code language: JavaScript", block.LanguageButtonName);
        Assert.Equal("javascript", node.Attributes.GetString(AttributeKeys.Language));
        Assert.Equal("#FDE68A", node.Attributes.GetString(AttributeKeys.BgColor));
        Assert.Equal("var x = 1;", node.Delta!.PlainText);
        Assert.Equal("code-1", node.Id);
        Assert.Equal("nested", Assert.Single(node.Children).Delta!.PlainText);
        Assert.Equal(selection, editor.Selection);
        Assert.True(block.HasCaret);
        Assert.Equal(5, block.CaretOffset);
        Assert.Equal(1, editor.State.History.UndoCount);
        Assert.Same(options, block.LanguageOptions);
        Assert.True(Assert.Single(block.LanguageOptions, option => option.Value == "javascript").IsSelected);
        Assert.False(Assert.Single(block.LanguageOptions, option => option.Value == "csharp").IsSelected);
        Assert.Contains(nameof(CodeBlockViewModel.Language), changed);
        Assert.Contains(nameof(CodeBlockViewModel.LanguageDisplayName), changed);
        Assert.Contains(nameof(CodeBlockViewModel.LanguageButtonName), changed);

        Assert.False(block.SetCodeLanguage("javascript"));
        Assert.False(block.SetCodeLanguage("JS"));
        Assert.Equal(1, editor.State.History.UndoCount);

        editor.UndoCommand.Execute(null);
        Assert.Equal("csharp", block.Language);
        Assert.Equal("C#", block.LanguageDisplayName);
        Assert.Equal("csharp", editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Language));
        Assert.Equal(selection, editor.Selection);

        editor.RedoCommand.Execute(null);
        Assert.Equal("javascript", block.Language);
        Assert.Equal("javascript", editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Language));
        Assert.Equal(selection, editor.Selection);
    }

    [Fact]
    public void SetCodeLanguagePlainRemovesAttributeAsOneUndoStep()
    {
        var document = CodeDocument();
        var editor = EditorAt(document, new NodePath(0), 2);
        var block = Assert.IsType<CodeBlockViewModel>(Assert.Single(editor.Blocks));
        var selection = editor.Selection;
        var changed = new List<string?>();
        block.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        Assert.True(block.SetCodeLanguage("text"));
        var node = editor.State.Document.Root.Children[0];
        Assert.Equal(string.Empty, block.Language);
        Assert.False(block.HasLanguage);
        Assert.Equal("Plain text", block.LanguageDisplayName);
        Assert.False(node.Attributes.ContainsKey(AttributeKeys.Language));
        Assert.Equal("var x = 1;", node.Delta!.PlainText);
        Assert.Equal("#FDE68A", node.Attributes.GetString(AttributeKeys.BgColor));
        Assert.Equal(selection, editor.Selection);
        Assert.Equal(1, editor.State.History.UndoCount);
        Assert.Contains(nameof(CodeBlockViewModel.HasLanguage), changed);
        Assert.Contains(nameof(CodeBlockViewModel.LanguageDisplayName), changed);
        var plain = Assert.Single(block.LanguageOptions, option => option.IsPlain);
        Assert.True(plain.IsSelected);
        Assert.Equal(1, block.LanguageOptions.Count(option => option.IsSelected));

        Assert.False(block.SetCodeLanguage(null));
        Assert.False(block.SetCodeLanguage(string.Empty));
        Assert.False(block.SetCodeLanguage("plain"));
        Assert.False(block.SetCodeLanguage("   "));
        Assert.Equal(1, editor.State.History.UndoCount);

        editor.UndoCommand.Execute(null);
        Assert.Equal("csharp", block.Language);
        Assert.True(block.HasLanguage);
        Assert.Equal("C#", block.LanguageDisplayName);
        Assert.Equal("csharp", editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Language));
        Assert.Equal(selection, editor.Selection);

        editor.RedoCommand.Execute(null);
        Assert.Equal(string.Empty, block.Language);
        Assert.False(editor.State.Document.Root.Children[0].Attributes.ContainsKey(AttributeKeys.Language));
    }

    [Fact]
    public void SetCodeLanguagePreservesUnknownLanguagesVerbatimWithoutSelectingAnOption()
    {
        var document = TestHelpers.Page(
            TestHelpers.TextBlock(
                BlockTypes.Code,
                "let x = 1",
                TestHelpers.Attrs((AttributeKeys.Language, "custom-lang"))));
        var editor = EditorAt(document, new NodePath(0), 1);
        var block = Assert.IsType<CodeBlockViewModel>(Assert.Single(editor.Blocks));

        Assert.Equal("custom-lang", block.Language);
        Assert.True(block.HasLanguage);
        Assert.Equal("custom-lang", block.LanguageDisplayName);
        Assert.Equal("Code language: custom-lang", block.LanguageButtonName);
        Assert.DoesNotContain(block.LanguageOptions, option => option.IsSelected);
        Assert.False(block.SetCodeLanguage("custom-lang"));
        Assert.Equal(0, editor.State.History.UndoCount);

        Assert.True(block.SetCodeLanguage("  custom-lang-2  "));
        Assert.Equal("custom-lang-2", block.Language);
        Assert.Equal("custom-lang-2", editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Language));
        Assert.DoesNotContain(block.LanguageOptions, option => option.IsSelected);
        Assert.Equal(1, editor.State.History.UndoCount);

        Assert.True(block.SetCodeLanguage("python"));
        Assert.Equal("python", block.Language);
        Assert.Equal("Python", block.LanguageDisplayName);
        Assert.True(Assert.Single(block.LanguageOptions, option => option.Value == "python").IsSelected);

        Assert.True(block.SetCodeLanguage("brainfuck"));
        Assert.Equal("brainfuck", block.Language);
        Assert.Equal("brainfuck", block.LanguageDisplayName);
        Assert.DoesNotContain(block.LanguageOptions, option => option.IsSelected);
    }

    [Fact]
    public void SetCodeLanguageRespectsIsEditable()
    {
        var document = CodeDocument();
        var editor = EditorAt(document, new NodePath(0), 2);
        var block = Assert.IsType<CodeBlockViewModel>(Assert.Single(editor.Blocks));
        var selection = editor.Selection;

        editor.IsEditable = false;

        Assert.False(block.SetCodeLanguage("python"));
        Assert.False(block.SetCodeLanguage(null));
        Assert.Equal("csharp", block.Language);
        Assert.Equal("csharp", editor.State.Document.Root.Children[0].Attributes.GetString(AttributeKeys.Language));
        Assert.Equal(0, editor.State.History.UndoCount);
        Assert.Equal(selection, editor.Selection);

        editor.IsEditable = true;

        Assert.True(block.SetCodeLanguage("python"));
        Assert.Equal("python", block.Language);
        Assert.Equal(1, editor.State.History.UndoCount);
    }

    [Fact]
    public void LanguageChangesSurviveSaveLoadAndPlainRemovalPersists()
    {
        var editor = EditorAt(CodeDocument(), new NodePath(0), 0);
        var block = Assert.IsType<CodeBlockViewModel>(Assert.Single(editor.Blocks));
        Assert.True(block.SetCodeLanguage("ts"));
        var json = editor.SaveDocumentJson();
        Assert.Equal(
            "typescript",
            JsonNode.Parse(json)!["document"]!["children"]![0]!["data"]!["language"]!.GetValue<string>());

        var loaded = new EditorViewModel(Document.Blank(withInitialText: false));
        loaded.LoadDocumentJson(json);
        var loadedBlock = Assert.IsType<CodeBlockViewModel>(Assert.Single(loaded.Blocks));
        Assert.Equal("typescript", loadedBlock.Language);
        Assert.Equal("TypeScript", loadedBlock.LanguageDisplayName);

        Assert.True(loadedBlock.SetCodeLanguage(null));
        var cleared = loaded.SaveDocumentJson();
        Assert.False(JsonNode.Parse(cleared)!["document"]!["children"]![0]!["data"]!.AsObject().ContainsKey("language"));
        var reloaded = new EditorViewModel(Document.Blank(withInitialText: false));
        reloaded.LoadDocumentJson(cleared);
        var reloadedBlock = Assert.IsType<CodeBlockViewModel>(Assert.Single(reloaded.Blocks));
        Assert.Equal(string.Empty, reloadedBlock.Language);
        Assert.Equal("Plain text", reloadedBlock.LanguageDisplayName);
    }
}

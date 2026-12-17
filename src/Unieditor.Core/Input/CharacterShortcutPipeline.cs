using Unieditor.Core.Editing;

namespace Unieditor.Core.Input;

/// <summary>
/// An ordered set of <see cref="ICharacterShortcutRule"/> instances. Rules are attempted in
/// registration order and the first rule returning true consumes the input; when no rule
/// handles it the caller falls back to ordinary text insertion. The default pipeline holds
/// the built-in inline delimiter, inline math, block prefix and horizontal rule shortcuts,
/// while extensions can create a custom pipeline or register additional rules on their own.
/// </summary>
public sealed class CharacterShortcutPipeline
{
    private readonly List<ICharacterShortcutRule> _rules;
    private readonly HashSet<string> _ids = new(StringComparer.Ordinal);

    public CharacterShortcutPipeline()
        : this(Array.Empty<ICharacterShortcutRule>())
    {
    }

    public CharacterShortcutPipeline(IEnumerable<ICharacterShortcutRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        _rules = new List<ICharacterShortcutRule>();
        foreach (var rule in rules)
        {
            Register(rule);
        }
    }

    public static CharacterShortcutPipeline Default { get; } = CreateDefault();

    public IReadOnlyList<ICharacterShortcutRule> Rules => _rules.AsReadOnly();

    public static CharacterShortcutPipeline CreateDefault()
    {
        var pipeline = new CharacterShortcutPipeline();
        pipeline.Register(new InlineDelimiterShortcutRule());
        pipeline.Register(new BlockPrefixShortcutRule());
        pipeline.Register(new HorizontalRuleShortcutRule());
        pipeline.Register(new InlineMathShortcutRule());
        return pipeline;
    }

    /// <summary>
    /// Appends a rule to the pipeline. Rule identifiers must be unique within the pipeline.
    /// </summary>
    public void Register(ICharacterShortcutRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        if (string.IsNullOrWhiteSpace(rule.Id))
        {
            throw new ArgumentException("Shortcut rule id must be a non-empty string.", nameof(rule));
        }

        if (!_ids.Add(rule.Id))
        {
            throw new ArgumentException(
                $"A shortcut rule with id '{rule.Id}' is already registered.",
                nameof(rule));
        }

        _rules.Add(rule);
    }

    /// <summary>
    /// Runs the registered rules in order until one handles <paramref name="input"/>.
    /// Returns false when no rule consumes the input.
    /// </summary>
    public bool TryHandle(EditorState state, string input)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(input);
        if (input.Length == 0)
        {
            return false;
        }

        if (!ContentEditablePolicy.IsSelectionContentEditable(state.Document, state.Selection))
        {
            return false;
        }

        var context = new CharacterShortcutContext(state, input);
        foreach (var rule in _rules)
        {
            if (rule.TryHandle(context))
            {
                return true;
            }
        }

        return false;
    }
}

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using Avalonia.Styling;
using Avalonia.Utilities;
using Unieditor.Core.Code;
using Unieditor.ViewModels.Presentation;

namespace Unieditor.Avalonia.Controls;

/// <summary>
/// A non-focusable visual that renders one block's inline runs with Avalonia text shaping and
/// owns the resulting caret, selection and hit-test geometry. Presentation styling is supplied
/// by styled properties and themes; the control itself only keeps neutral defaults.
/// </summary>
public class RichTextLine : Control
{
    private static readonly FontFamily DefaultFontFamily = FontFamily.Default;
    private static readonly IBrush DefaultForeground = Brushes.Black;
    private static readonly TextDecorationCollection DefaultUnderlineDecorations = CreateDecorations(TextDecorationLocation.Underline);
    private static readonly TextDecorationCollection DefaultStrikethroughDecorations = CreateDecorations(TextDecorationLocation.Strikethrough);
    private static readonly TextDecorationCollection DefaultLinkDecorations = CreateDecorations(TextDecorationLocation.Underline);

    private const char InlineMathPlaceholder = '\uFFFC';
    private const char ReservedSpace = '\u00A0';

    // Inline math atoms reserve their measured width in the display text with invisible
    // non-breaking spaces; the atom list and offset maps bridge logical text offsets and
    // the display offsets used by TextLayout hit testing and selection geometry.

    private readonly InlineMathCache _mathCache = new();
    private TextLayout? _layout;
    private double _layoutMaxWidth = double.PositiveInfinity;
    private List<InlineMathAtom> _mathAtoms = new();
    private int[]? _logicalToDisplay;
    private int[]? _displayToLogical;
    private int _displayLength;
    private string? _syntaxText;
    private string? _syntaxLanguage;
    private IReadOnlyList<SyntaxToken>? _syntaxTokens;
    private SyntaxTokenKind[]? _syntaxKinds;
    private IReadOnlyList<SyntaxToken>? _syntaxKindsSource;

    private sealed record InlineMathAtom(
        int LogicalIndex,
        int DisplayStart,
        int DisplayLength,
        InlineMathKey Key,
        InlineMathMetrics Metrics);

    public RichTextLine()
    {
        ActualThemeVariantChanged += (_, _) => OnLayoutPropertyChanged();
    }

    static RichTextLine()
    {
        FocusableProperty.OverrideDefaultValue<RichTextLine>(false);

        AffectsMeasure<RichTextLine>(
            ContentProperty,
            FontFamilyProperty,
            FontSizeProperty,
            FontWeightProperty,
            FontStyleProperty,
            ForegroundProperty,
            TextAlignmentProperty,
            TextWrappingProperty,
            LineHeightProperty,
            LetterSpacingProperty,
            BoldFontWeightProperty,
            ItalicFontStyleProperty,
            UnderlineDecorationsProperty,
            StrikethroughDecorationsProperty,
            LinkBrushProperty,
            LinkDecorationsProperty,
            CodeFontFamilyProperty,
            CodeFontSizeProperty,
            CodeBackgroundBrushProperty,
            CodeForegroundBrushProperty,
            LightBackgroundForegroundBrushProperty,
            SyntaxLanguageProperty,
            SyntaxKeywordBrushProperty,
            SyntaxTypeBrushProperty,
            SyntaxStringBrushProperty,
            SyntaxNumberBrushProperty,
            SyntaxCommentBrushProperty,
            SyntaxFunctionBrushProperty,
            SyntaxPropertyBrushProperty,
            SyntaxOperatorBrushProperty,
            SyntaxPunctuationBrushProperty,
            SyntaxTagBrushProperty,
            SyntaxAttributeBrushProperty,
            SyntaxConstantBrushProperty);

        AffectsRender<RichTextLine>(
            SelectionStartProperty,
            SelectionEndProperty,
            HasCaretProperty,
            CaretOffsetProperty,
            CompositionStartProperty,
            CompositionLengthProperty,
            SelectionBrushProperty,
            CaretBrushProperty,
            CompositionBrushProperty,
            CaretWidthProperty,
            SelectionCornerRadiusProperty,
            PlaceholderTextProperty,
            PlaceholderBrushProperty,
            ShowPlaceholderProperty);

        ContentProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        FontFamilyProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        FontSizeProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        FontWeightProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        FontStyleProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        ForegroundProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        TextAlignmentProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        TextWrappingProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        LineHeightProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        LetterSpacingProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        BoldFontWeightProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        ItalicFontStyleProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        UnderlineDecorationsProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        StrikethroughDecorationsProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        LinkBrushProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        LinkDecorationsProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        CodeFontFamilyProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        CodeFontSizeProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        CodeBackgroundBrushProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        CodeForegroundBrushProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        SyntaxLanguageProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        SyntaxKeywordBrushProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        SyntaxTypeBrushProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        SyntaxStringBrushProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        SyntaxNumberBrushProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        SyntaxCommentBrushProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        SyntaxFunctionBrushProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        SyntaxPropertyBrushProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        SyntaxOperatorBrushProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        SyntaxPunctuationBrushProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        SyntaxTagBrushProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        SyntaxAttributeBrushProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        SyntaxConstantBrushProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnLayoutPropertyChanged());
        IsCaretVisibleProperty.Changed.AddClassHandler<RichTextLine>((line, _) => line.OnCaretVisibilityChanged());
    }

    /// <summary>Content to render. Null is treated as empty content.</summary>
    public static readonly StyledProperty<RichTextContent?> ContentProperty =
        AvaloniaProperty.Register<RichTextLine, RichTextContent?>(nameof(Content), defaultValue: null);

    /// <summary>Base font family for unmarked runs.</summary>
    public static readonly StyledProperty<FontFamily> FontFamilyProperty =
        AvaloniaProperty.Register<RichTextLine, FontFamily>(nameof(FontFamily), defaultValue: DefaultFontFamily);

    /// <summary>Base font size in device-independent pixels.</summary>
    public static readonly StyledProperty<double> FontSizeProperty =
        AvaloniaProperty.Register<RichTextLine, double>(nameof(FontSize), defaultValue: 16d);

    /// <summary>Base font weight for unmarked runs.</summary>
    public static readonly StyledProperty<FontWeight> FontWeightProperty =
        AvaloniaProperty.Register<RichTextLine, FontWeight>(nameof(FontWeight), defaultValue: FontWeight.Normal);

    /// <summary>Base font style for unmarked runs.</summary>
    public static readonly StyledProperty<FontStyle> FontStyleProperty =
        AvaloniaProperty.Register<RichTextLine, FontStyle>(nameof(FontStyle), defaultValue: FontStyle.Normal);

    /// <summary>Base foreground brush for unmarked runs.</summary>
    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        AvaloniaProperty.Register<RichTextLine, IBrush?>(nameof(Foreground), defaultValue: DefaultForeground);

    /// <summary>Horizontal alignment of the text within the arranged width.</summary>
    public static readonly StyledProperty<TextAlignment> TextAlignmentProperty =
        AvaloniaProperty.Register<RichTextLine, TextAlignment>(nameof(TextAlignment), defaultValue: TextAlignment.Left);

    /// <summary>Whether text wraps at the arranged width.</summary>
    public static readonly StyledProperty<TextWrapping> TextWrappingProperty =
        AvaloniaProperty.Register<RichTextLine, TextWrapping>(nameof(TextWrapping), defaultValue: TextWrapping.Wrap);

    /// <summary>Optional fixed line height. NaN selects the font's natural line height.</summary>
    public static readonly StyledProperty<double> LineHeightProperty =
        AvaloniaProperty.Register<RichTextLine, double>(nameof(LineHeight), defaultValue: double.NaN);

    /// <summary>Additional spacing between shaped characters in device-independent pixels.</summary>
    public static readonly StyledProperty<double> LetterSpacingProperty =
        AvaloniaProperty.Register<RichTextLine, double>(nameof(LetterSpacing), defaultValue: 0d);

    /// <summary>Font weight used for bold runs.</summary>
    public static readonly StyledProperty<FontWeight> BoldFontWeightProperty =
        AvaloniaProperty.Register<RichTextLine, FontWeight>(nameof(BoldFontWeight), defaultValue: FontWeight.Bold);

    /// <summary>Font style used for italic runs.</summary>
    public static readonly StyledProperty<FontStyle> ItalicFontStyleProperty =
        AvaloniaProperty.Register<RichTextLine, FontStyle>(nameof(ItalicFontStyle), defaultValue: FontStyle.Italic);

    /// <summary>Decorations applied to underlined runs.</summary>
    public static readonly StyledProperty<TextDecorationCollection?> UnderlineDecorationsProperty =
        AvaloniaProperty.Register<RichTextLine, TextDecorationCollection?>(nameof(UnderlineDecorations), defaultValue: DefaultUnderlineDecorations);

    /// <summary>Decorations applied to strikethrough runs.</summary>
    public static readonly StyledProperty<TextDecorationCollection?> StrikethroughDecorationsProperty =
        AvaloniaProperty.Register<RichTextLine, TextDecorationCollection?>(nameof(StrikethroughDecorations), defaultValue: DefaultStrikethroughDecorations);

    /// <summary>Brush used for runs with a link href. Null keeps the regular foreground.</summary>
    public static readonly StyledProperty<IBrush?> LinkBrushProperty =
        AvaloniaProperty.Register<RichTextLine, IBrush?>(nameof(LinkBrush), defaultValue: null);

    /// <summary>Decorations applied to link runs.</summary>
    public static readonly StyledProperty<TextDecorationCollection?> LinkDecorationsProperty =
        AvaloniaProperty.Register<RichTextLine, TextDecorationCollection?>(nameof(LinkDecorations), defaultValue: DefaultLinkDecorations);

    /// <summary>Font family for inline code runs. Null inherits <see cref="FontFamily"/>.</summary>
    public static readonly StyledProperty<FontFamily?> CodeFontFamilyProperty =
        AvaloniaProperty.Register<RichTextLine, FontFamily?>(nameof(CodeFontFamily), defaultValue: null);

    /// <summary>Font size for inline code runs. NaN inherits <see cref="FontSize"/>.</summary>
    public static readonly StyledProperty<double> CodeFontSizeProperty =
        AvaloniaProperty.Register<RichTextLine, double>(nameof(CodeFontSize), defaultValue: double.NaN);

    /// <summary>Background brush for inline code runs.</summary>
    public static readonly StyledProperty<IBrush?> CodeBackgroundBrushProperty =
        AvaloniaProperty.Register<RichTextLine, IBrush?>(nameof(CodeBackgroundBrush), defaultValue: null);

    /// <summary>Foreground brush for inline code runs. Null inherits the resolved run foreground.</summary>
    public static readonly StyledProperty<IBrush?> CodeForegroundBrushProperty =
        AvaloniaProperty.Register<RichTextLine, IBrush?>(nameof(CodeForegroundBrush), defaultValue: null);

    /// <summary>
    /// Optional code language key or alias used to syntax-highlight the line. Null, Plain text
    /// and unknown values leave every run with its normal foreground.
    /// </summary>
    public static readonly StyledProperty<string?> SyntaxLanguageProperty =
        AvaloniaProperty.Register<RichTextLine, string?>(nameof(SyntaxLanguage), defaultValue: null);

    public static readonly StyledProperty<IBrush?> SyntaxKeywordBrushProperty =
        AvaloniaProperty.Register<RichTextLine, IBrush?>(nameof(SyntaxKeywordBrush), defaultValue: null);

    public static readonly StyledProperty<IBrush?> SyntaxTypeBrushProperty =
        AvaloniaProperty.Register<RichTextLine, IBrush?>(nameof(SyntaxTypeBrush), defaultValue: null);

    public static readonly StyledProperty<IBrush?> SyntaxStringBrushProperty =
        AvaloniaProperty.Register<RichTextLine, IBrush?>(nameof(SyntaxStringBrush), defaultValue: null);

    public static readonly StyledProperty<IBrush?> SyntaxNumberBrushProperty =
        AvaloniaProperty.Register<RichTextLine, IBrush?>(nameof(SyntaxNumberBrush), defaultValue: null);

    public static readonly StyledProperty<IBrush?> SyntaxCommentBrushProperty =
        AvaloniaProperty.Register<RichTextLine, IBrush?>(nameof(SyntaxCommentBrush), defaultValue: null);

    public static readonly StyledProperty<IBrush?> SyntaxFunctionBrushProperty =
        AvaloniaProperty.Register<RichTextLine, IBrush?>(nameof(SyntaxFunctionBrush), defaultValue: null);

    public static readonly StyledProperty<IBrush?> SyntaxPropertyBrushProperty =
        AvaloniaProperty.Register<RichTextLine, IBrush?>(nameof(SyntaxPropertyBrush), defaultValue: null);

    public static readonly StyledProperty<IBrush?> SyntaxOperatorBrushProperty =
        AvaloniaProperty.Register<RichTextLine, IBrush?>(nameof(SyntaxOperatorBrush), defaultValue: null);

    public static readonly StyledProperty<IBrush?> SyntaxPunctuationBrushProperty =
        AvaloniaProperty.Register<RichTextLine, IBrush?>(nameof(SyntaxPunctuationBrush), defaultValue: null);

    public static readonly StyledProperty<IBrush?> SyntaxTagBrushProperty =
        AvaloniaProperty.Register<RichTextLine, IBrush?>(nameof(SyntaxTagBrush), defaultValue: null);

    public static readonly StyledProperty<IBrush?> SyntaxAttributeBrushProperty =
        AvaloniaProperty.Register<RichTextLine, IBrush?>(nameof(SyntaxAttributeBrush), defaultValue: null);

    public static readonly StyledProperty<IBrush?> SyntaxConstantBrushProperty =
        AvaloniaProperty.Register<RichTextLine, IBrush?>(nameof(SyntaxConstantBrush), defaultValue: null);

    /// <summary>Foreground used for inline runs with a light highlight in dark themes.</summary>
    public static readonly StyledProperty<IBrush?> LightBackgroundForegroundBrushProperty =
        AvaloniaProperty.Register<RichTextLine, IBrush?>(nameof(LightBackgroundForegroundBrush), defaultValue: null);

    /// <summary>Text drawn behind empty content when <see cref="ShowPlaceholder"/> is true.</summary>
    public static readonly StyledProperty<string?> PlaceholderTextProperty =
        AvaloniaProperty.Register<RichTextLine, string?>(nameof(PlaceholderText), defaultValue: null);

    /// <summary>Brush for the placeholder text. Null falls back to <see cref="Foreground"/>.</summary>
    public static readonly StyledProperty<IBrush?> PlaceholderBrushProperty =
        AvaloniaProperty.Register<RichTextLine, IBrush?>(nameof(PlaceholderBrush), defaultValue: null);

    /// <summary>Whether the placeholder may render while the content is empty.</summary>
    public static readonly StyledProperty<bool> ShowPlaceholderProperty =
        AvaloniaProperty.Register<RichTextLine, bool>(nameof(ShowPlaceholder), defaultValue: false);

    /// <summary>Start offset of the active selection, or -1 when the block has no selection.</summary>
    public static readonly StyledProperty<int> SelectionStartProperty =
        AvaloniaProperty.Register<RichTextLine, int>(nameof(SelectionStart), defaultValue: -1);

    /// <summary>End offset of the active selection, or -1 when the block has no selection.</summary>
    public static readonly StyledProperty<int> SelectionEndProperty =
        AvaloniaProperty.Register<RichTextLine, int>(nameof(SelectionEnd), defaultValue: -1);

    /// <summary>Whether the caret should be drawn.</summary>
    public static readonly StyledProperty<bool> HasCaretProperty =
        AvaloniaProperty.Register<RichTextLine, bool>(nameof(HasCaret), defaultValue: false);

    /// <summary>
    /// Whether an active caret may draw. Defaults to true so standalone lines render their
    /// caret whenever <see cref="HasCaret"/> is set. An <c>EditorSurface</c> sets this
    /// inherited attached property on itself to gate and blink all hosted carets at once.
    /// </summary>
    public static readonly AttachedProperty<bool> IsCaretVisibleProperty =
        AvaloniaProperty.RegisterAttached<RichTextLine, Control, bool>(
            "IsCaretVisible",
            defaultValue: true,
            inherits: true);

    /// <summary>Caret offset in block-local UTF-16 units, or -1 when no caret is active.</summary>
    public static readonly StyledProperty<int> CaretOffsetProperty =
        AvaloniaProperty.Register<RichTextLine, int>(nameof(CaretOffset), defaultValue: -1);

    /// <summary>Start offset of an active input-method composition, or -1 when absent.</summary>
    public static readonly StyledProperty<int> CompositionStartProperty =
        AvaloniaProperty.Register<RichTextLine, int>(nameof(CompositionStart), defaultValue: -1);

    /// <summary>Length of the active input-method composition.</summary>
    public static readonly StyledProperty<int> CompositionLengthProperty =
        AvaloniaProperty.Register<RichTextLine, int>(nameof(CompositionLength), defaultValue: 0);

    /// <summary>Brush used for selection backgrounds. Null disables selection rendering.</summary>
    public static readonly StyledProperty<IBrush?> SelectionBrushProperty =
        AvaloniaProperty.Register<RichTextLine, IBrush?>(nameof(SelectionBrush), defaultValue: null);

    /// <summary>Brush used for the caret. Null disables caret rendering.</summary>
    public static readonly StyledProperty<IBrush?> CaretBrushProperty =
        AvaloniaProperty.Register<RichTextLine, IBrush?>(nameof(CaretBrush), defaultValue: null);

    /// <summary>Brush used for composition backgrounds and underlines. Null disables composition rendering.</summary>
    public static readonly StyledProperty<IBrush?> CompositionBrushProperty =
        AvaloniaProperty.Register<RichTextLine, IBrush?>(nameof(CompositionBrush), defaultValue: null);

    /// <summary>Visual width of the caret in device-independent pixels.</summary>
    public static readonly StyledProperty<double> CaretWidthProperty =
        AvaloniaProperty.Register<RichTextLine, double>(nameof(CaretWidth), defaultValue: 1.5d);

    /// <summary>Corner radius applied to selection background rectangles.</summary>
    public static readonly StyledProperty<CornerRadius> SelectionCornerRadiusProperty =
        AvaloniaProperty.Register<RichTextLine, CornerRadius>(nameof(SelectionCornerRadius), defaultValue: default);

    /// <summary>Gets or sets the content to render.</summary>
    public RichTextContent? Content
    {
        get => GetValue(ContentProperty);
        set => SetValue(ContentProperty, value);
    }

    /// <summary>Gets or sets the base font family.</summary>
    public FontFamily FontFamily
    {
        get => GetValue(FontFamilyProperty);
        set => SetValue(FontFamilyProperty, value);
    }

    /// <summary>Gets or sets the base font size.</summary>
    public double FontSize
    {
        get => GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    /// <summary>Gets or sets the base font weight.</summary>
    public FontWeight FontWeight
    {
        get => GetValue(FontWeightProperty);
        set => SetValue(FontWeightProperty, value);
    }

    /// <summary>Gets or sets the base font style.</summary>
    public FontStyle FontStyle
    {
        get => GetValue(FontStyleProperty);
        set => SetValue(FontStyleProperty, value);
    }

    /// <summary>Gets or sets the base foreground brush.</summary>
    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// <summary>Gets or sets the horizontal text alignment.</summary>
    public TextAlignment TextAlignment
    {
        get => GetValue(TextAlignmentProperty);
        set => SetValue(TextAlignmentProperty, value);
    }

    /// <summary>Gets or sets the text wrapping mode.</summary>
    public TextWrapping TextWrapping
    {
        get => GetValue(TextWrappingProperty);
        set => SetValue(TextWrappingProperty, value);
    }

    /// <summary>Gets or sets the fixed line height, or NaN for natural height.</summary>
    public double LineHeight
    {
        get => GetValue(LineHeightProperty);
        set => SetValue(LineHeightProperty, value);
    }

    /// <summary>Gets or sets the letter spacing.</summary>
    public double LetterSpacing
    {
        get => GetValue(LetterSpacingProperty);
        set => SetValue(LetterSpacingProperty, value);
    }

    /// <summary>Gets or sets the font weight for bold runs.</summary>
    public FontWeight BoldFontWeight
    {
        get => GetValue(BoldFontWeightProperty);
        set => SetValue(BoldFontWeightProperty, value);
    }

    /// <summary>Gets or sets the font style for italic runs.</summary>
    public FontStyle ItalicFontStyle
    {
        get => GetValue(ItalicFontStyleProperty);
        set => SetValue(ItalicFontStyleProperty, value);
    }

    /// <summary>Gets or sets the decorations for underlined runs.</summary>
    public TextDecorationCollection? UnderlineDecorations
    {
        get => GetValue(UnderlineDecorationsProperty);
        set => SetValue(UnderlineDecorationsProperty, value);
    }

    /// <summary>Gets or sets the decorations for strikethrough runs.</summary>
    public TextDecorationCollection? StrikethroughDecorations
    {
        get => GetValue(StrikethroughDecorationsProperty);
        set => SetValue(StrikethroughDecorationsProperty, value);
    }

    /// <summary>Gets or sets the brush for link runs.</summary>
    public IBrush? LinkBrush
    {
        get => GetValue(LinkBrushProperty);
        set => SetValue(LinkBrushProperty, value);
    }

    /// <summary>Gets or sets the decorations for link runs.</summary>
    public TextDecorationCollection? LinkDecorations
    {
        get => GetValue(LinkDecorationsProperty);
        set => SetValue(LinkDecorationsProperty, value);
    }

    /// <summary>Gets or sets the inline code font family.</summary>
    public FontFamily? CodeFontFamily
    {
        get => GetValue(CodeFontFamilyProperty);
        set => SetValue(CodeFontFamilyProperty, value);
    }

    /// <summary>Gets or sets the inline code font size, or NaN to inherit.</summary>
    public double CodeFontSize
    {
        get => GetValue(CodeFontSizeProperty);
        set => SetValue(CodeFontSizeProperty, value);
    }

    /// <summary>Gets or sets the inline code background brush.</summary>
    public IBrush? CodeBackgroundBrush
    {
        get => GetValue(CodeBackgroundBrushProperty);
        set => SetValue(CodeBackgroundBrushProperty, value);
    }

    /// <summary>Gets or sets the inline code foreground brush.</summary>
    public IBrush? CodeForegroundBrush
    {
        get => GetValue(CodeForegroundBrushProperty);
        set => SetValue(CodeForegroundBrushProperty, value);
    }


    /// <summary>Gets or sets the code language used for syntax highlighting.</summary>
    public string? SyntaxLanguage
    {
        get => GetValue(SyntaxLanguageProperty);
        set => SetValue(SyntaxLanguageProperty, value);
    }

    public IBrush? SyntaxKeywordBrush
    {
        get => GetValue(SyntaxKeywordBrushProperty);
        set => SetValue(SyntaxKeywordBrushProperty, value);
    }

    public IBrush? SyntaxTypeBrush
    {
        get => GetValue(SyntaxTypeBrushProperty);
        set => SetValue(SyntaxTypeBrushProperty, value);
    }

    public IBrush? SyntaxStringBrush
    {
        get => GetValue(SyntaxStringBrushProperty);
        set => SetValue(SyntaxStringBrushProperty, value);
    }

    public IBrush? SyntaxNumberBrush
    {
        get => GetValue(SyntaxNumberBrushProperty);
        set => SetValue(SyntaxNumberBrushProperty, value);
    }

    public IBrush? SyntaxCommentBrush
    {
        get => GetValue(SyntaxCommentBrushProperty);
        set => SetValue(SyntaxCommentBrushProperty, value);
    }

    public IBrush? SyntaxFunctionBrush
    {
        get => GetValue(SyntaxFunctionBrushProperty);
        set => SetValue(SyntaxFunctionBrushProperty, value);
    }

    public IBrush? SyntaxPropertyBrush
    {
        get => GetValue(SyntaxPropertyBrushProperty);
        set => SetValue(SyntaxPropertyBrushProperty, value);
    }

    public IBrush? SyntaxOperatorBrush
    {
        get => GetValue(SyntaxOperatorBrushProperty);
        set => SetValue(SyntaxOperatorBrushProperty, value);
    }

    public IBrush? SyntaxPunctuationBrush
    {
        get => GetValue(SyntaxPunctuationBrushProperty);
        set => SetValue(SyntaxPunctuationBrushProperty, value);
    }

    public IBrush? SyntaxTagBrush
    {
        get => GetValue(SyntaxTagBrushProperty);
        set => SetValue(SyntaxTagBrushProperty, value);
    }

    public IBrush? SyntaxAttributeBrush
    {
        get => GetValue(SyntaxAttributeBrushProperty);
        set => SetValue(SyntaxAttributeBrushProperty, value);
    }

    public IBrush? SyntaxConstantBrush
    {
        get => GetValue(SyntaxConstantBrushProperty);
        set => SetValue(SyntaxConstantBrushProperty, value);
    }
    public IBrush? LightBackgroundForegroundBrush
    {
        get => GetValue(LightBackgroundForegroundBrushProperty);
        set => SetValue(LightBackgroundForegroundBrushProperty, value);
    }

    /// <summary>Gets or sets the placeholder text rendered for empty content.</summary>
    public string? PlaceholderText
    {
        get => GetValue(PlaceholderTextProperty);
        set => SetValue(PlaceholderTextProperty, value);
    }

    /// <summary>Gets or sets the placeholder brush, falling back to the foreground when null.</summary>
    public IBrush? PlaceholderBrush
    {
        get => GetValue(PlaceholderBrushProperty);
        set => SetValue(PlaceholderBrushProperty, value);
    }

    /// <summary>Gets or sets whether empty content renders its placeholder.</summary>
    public bool ShowPlaceholder
    {
        get => GetValue(ShowPlaceholderProperty);
        set => SetValue(ShowPlaceholderProperty, value);
    }

    /// <summary>Gets or sets the selection start offset.</summary>
    public int SelectionStart
    {
        get => GetValue(SelectionStartProperty);
        set => SetValue(SelectionStartProperty, value);
    }

    /// <summary>Gets or sets the selection end offset.</summary>
    public int SelectionEnd
    {
        get => GetValue(SelectionEndProperty);
        set => SetValue(SelectionEndProperty, value);
    }

    /// <summary>Gets or sets whether the caret is visible.</summary>
    public bool HasCaret
    {
        get => GetValue(HasCaretProperty);
        set => SetValue(HasCaretProperty, value);
    }

    /// <summary>
    /// Gets or sets whether the visual caret may draw when <see cref="HasCaret"/> is true.
    /// The value inherits from an ancestor <c>EditorSurface</c> so newly realized lines pick
    /// up the surface's focus and blink state automatically.
    /// </summary>
    public bool IsCaretVisible
    {
        get => GetValue(IsCaretVisibleProperty);
        set => SetValue(IsCaretVisibleProperty, value);
    }

    /// <summary>Gets the inherited caret visibility for an arbitrary control.</summary>
    public static bool GetIsCaretVisible(Control control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.GetValue(IsCaretVisibleProperty);
    }

    /// <summary>Sets the inherited caret visibility on a control, typically an EditorSurface.</summary>
    public static void SetIsCaretVisible(Control control, bool value)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.SetValue(IsCaretVisibleProperty, value);
    }

    /// <summary>Gets or sets the caret offset.</summary>
    public int CaretOffset
    {
        get => GetValue(CaretOffsetProperty);
        set => SetValue(CaretOffsetProperty, value);
    }

    /// <summary>Gets or sets the composition start offset.</summary>
    public int CompositionStart
    {
        get => GetValue(CompositionStartProperty);
        set => SetValue(CompositionStartProperty, value);
    }

    /// <summary>Gets or sets the composition length.</summary>
    public int CompositionLength
    {
        get => GetValue(CompositionLengthProperty);
        set => SetValue(CompositionLengthProperty, value);
    }

    /// <summary>Gets or sets the selection background brush.</summary>
    public IBrush? SelectionBrush
    {
        get => GetValue(SelectionBrushProperty);
        set => SetValue(SelectionBrushProperty, value);
    }

    /// <summary>Gets or sets the caret brush.</summary>
    public IBrush? CaretBrush
    {
        get => GetValue(CaretBrushProperty);
        set => SetValue(CaretBrushProperty, value);
    }

    /// <summary>Gets or sets the composition brush.</summary>
    public IBrush? CompositionBrush
    {
        get => GetValue(CompositionBrushProperty);
        set => SetValue(CompositionBrushProperty, value);
    }

    /// <summary>Gets or sets the caret width.</summary>
    public double CaretWidth
    {
        get => GetValue(CaretWidthProperty);
        set => SetValue(CaretWidthProperty, value);
    }

    /// <summary>Gets or sets the selection corner radius.</summary>
    public CornerRadius SelectionCornerRadius
    {
        get => GetValue(SelectionCornerRadiusProperty);
        set => SetValue(SelectionCornerRadiusProperty, value);
    }

    /// <summary>Logical UTF-16 length of the content, excluding the invisible empty-content placeholder.</summary>
    public int LogicalLength => Content?.Length ?? 0;

    /// <summary>
    /// Highlighted syntax tokens for the current content and <see cref="SyntaxLanguage"/>.
    /// Returns an empty list for empty content, Plain text and unknown languages. Tokens are
    /// cached and only recomputed when the content text or language changes.
    /// </summary>
    public IReadOnlyList<SyntaxToken> SyntaxTokens
    {
        get
        {
            var text = Content?.Text;
            if (string.IsNullOrEmpty(text) || SyntaxLanguages.GetCanonicalKey(SyntaxLanguage) is null)
            {
                return Array.Empty<SyntaxToken>();
            }

            return GetSyntaxTokens(text, SyntaxLanguage);
        }
    }

    /// <summary>Whether a shaped text layout currently exists.</summary>
    public bool HasLayout => _layout is not null;

    /// <summary>Number of lines in the current layout, building the layout lazily if needed.</summary>
    public int LineCount
    {
        get
        {
            var layout = EnsureLayout();
            return layout?.TextLines.Count ?? 0;
        }
    }

    /// <summary>
    /// Maps a point in control coordinates to the nearest logical text offset. Points outside
    /// the text are clamped to the nearest line and to the valid offset range.
    /// </summary>
    public int GetOffsetFromPoint(Point point)
    {
        int length = LogicalLength;
        if (length == 0)
        {
            return 0;
        }

        var layout = EnsureLayout();
        if (layout is null)
        {
            return 0;
        }

        int displayPosition = layout.HitTestPoint(point).TextPosition;
        return Math.Clamp(MapDisplayOffsetToLogical(displayPosition, point), 0, length);
    }

    /// <summary>
    /// Returns the link target of the character cell under <paramref name="point"/> in control
    /// coordinates, or false when the point falls outside text or on a run without an href.
    /// The check uses the shaped character cell geometry rather than the nearest caret offset,
    /// so clicks just before or after a link run and points on adjacent formatting do not
    /// falsely claim the link. Wrapped lines, inline math placeholders and UTF-16 surrogate
    /// pairs are resolved through the same display-to-logical mapping used for hit testing.
    /// </summary>
    public bool TryGetLinkAt(Point point, [NotNullWhen(true)] out string? href)
    {
        href = null;
        var content = Content;
        if (content is null || content.Length == 0 || LogicalLength == 0)
        {
            return false;
        }

        EnsureLayout();
        int hitOffset = GetOffsetFromPoint(point);
        for (int delta = 0; delta <= 1; delta++)
        {
            int candidate = hitOffset - delta;
            if (candidate < 0 || candidate >= LogicalLength)
            {
                continue;
            }

            if (!IsCharacterCellAt(point, content.Text, candidate))
            {
                continue;
            }

            return TryGetHrefAt(content, candidate, out href);
        }

        return false;
    }

    private bool IsCharacterCellAt(Point point, string logicalText, int logicalIndex)
    {
        int start = logicalIndex;
        if (start > 0 &&
            char.IsLowSurrogate(logicalText[start]) &&
            char.IsHighSurrogate(logicalText[start - 1]))
        {
            start--;
        }

        int length = 1;
        if (start + 1 < logicalText.Length &&
            char.IsHighSurrogate(logicalText[start]) &&
            char.IsLowSurrogate(logicalText[start + 1]))
        {
            length = 2;
        }

        foreach (var rect in GetSelectionRects(start, length))
        {
            if (rect.Width > 0d && rect.Height > 0d && rect.Contains(point))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryGetHrefAt(
        RichTextContent content,
        int logicalIndex,
        [NotNullWhen(true)] out string? href)
    {
        href = null;
        int start = 0;
        foreach (var run in content.Runs)
        {
            int length = run.Text.Length;
            if (logicalIndex >= start && logicalIndex < start + length)
            {
                if (string.IsNullOrWhiteSpace(run.Href))
                {
                    return false;
                }

                href = run.Href;
                return true;
            }

            start += length;
        }

        return false;
    }

    /// <summary>
    /// Returns the caret rectangle for an offset in control coordinates. Out-of-range offsets
    /// are clamped. The rectangle has <see cref="CaretWidth"/> width and the full line height;
    /// empty content reports an origin-anchored rectangle with the first line's height.
    /// </summary>
    public Rect GetCaretRect(int offset)
    {
        var layout = EnsureLayout();
        int clamped = ClampOffset(offset);
        if (layout is null)
        {
            return default;
        }

        double width = GetEffectiveCaretWidth();
        if (LogicalLength == 0)
        {
            var emptyHit = layout.HitTestTextPosition(0);
            double emptyHeight = emptyHit.Height > 0 ? emptyHit.Height : layout.Height;
            return new Rect(0, 0, width, emptyHeight);
        }

        int displayOffset = GetDisplayOffset(clamped);
        var hit = layout.HitTestTextPosition(displayOffset);
        double height = hit.Height > 0 ? hit.Height : layout.Height;
        return new Rect(hit.X, hit.Y, width, height);
    }

    /// <summary>
    /// Returns the background rectangles covering a logical range. Offsets and length are
    /// clamped; collapsed or empty ranges return an empty list.
    /// </summary>
    public IReadOnlyList<Rect> GetSelectionRects(int start, int length)
    {
        var layout = EnsureLayout();
        int logicalLength = LogicalLength;
        if (layout is null || logicalLength == 0)
        {
            return Array.Empty<Rect>();
        }

        int clampedStart = Math.Clamp(start, 0, logicalLength);
        int clampedEnd = (int)Math.Clamp((long)start + length, 0L, logicalLength);
        if (clampedEnd <= clampedStart)
        {
            return Array.Empty<Rect>();
        }

        int displayStart = GetDisplayOffset(clampedStart);
        int displayEnd = GetDisplayOffset(clampedEnd);
        if (displayEnd <= displayStart)
        {
            return Array.Empty<Rect>();
        }

        var rects = layout.HitTestTextRange(displayStart, displayEnd - displayStart);
        var result = new List<Rect>();
        foreach (var rect in rects)
        {
            result.Add(rect);
        }

        return result;
    }

    /// <summary>
    /// Returns the union bounding rectangle for a logical range, or the caret rectangle at the
    /// clamped start when the range is collapsed or empty.
    /// </summary>
    public Rect GetRangeBounds(int start, int length)
    {
        var rects = GetSelectionRects(start, length);
        if (rects.Count == 0)
        {
            return GetCaretRect(start);
        }

        var bounds = rects[0];
        for (int i = 1; i < rects.Count; i++)
        {
            bounds = bounds.Union(rects[i]);
        }

        return bounds;
    }

    /// <summary>Returns the horizontal caret position for an offset, clamped to the content.</summary>
    public double GetCaretX(int offset) => GetCaretRect(offset).X;

    /// <summary>
    /// Moves an offset to the adjacent visual line in the given direction (-1 up, +1 down).
    /// <paramref name="goalX"/> overrides the horizontal target and defaults to the current
    /// caret x when null. <paramref name="resultX"/> receives the actual caret x of the
    /// returned offset. When no line exists in that direction the clamped offset is returned
    /// unchanged and <paramref name="resultX"/> receives its caret x.
    /// </summary>
    public int GetOffsetForVerticalMove(int offset, int direction, out double resultX)
    {
        return GetOffsetForVerticalMove(offset, direction, goalX: null, out resultX);
    }

    /// <summary>
    /// Moves an offset to the adjacent visual line in the given direction (-1 up, +1 down)
    /// using an explicit horizontal goal column. <paramref name="resultX"/> receives the
    /// actual caret x of the returned offset. When no line exists in that direction the
    /// clamped offset is returned unchanged.
    /// </summary>
    public int GetOffsetForVerticalMove(int offset, int direction, double? goalX, out double resultX)
    {
        int clamped = ClampOffset(offset);
        double currentX = GetCaretX(clamped);
        if (direction != -1 && direction != 1)
        {
            resultX = currentX;
            return clamped;
        }

        double targetX = goalX ?? currentX;
        if (!TryMoveVerticallyCore(clamped, direction, targetX, out int newOffset))
        {
            resultX = currentX;
            return clamped;
        }

        resultX = GetCaretX(newOffset);
        return newOffset;
    }

    /// <summary>
    /// Moves an offset to the adjacent visual line in the given direction (-1 up, +1 down)
    /// while keeping the horizontal goal column. <paramref name="goalX"/> is preserved as the
    /// column to aim for across short lines; a NaN goal initializes it from the current caret.
    /// Returns false and leaves <paramref name="newOffset"/> at the clamped offset when no
    /// line exists in that direction.
    /// </summary>
    public bool TryMoveVertically(int offset, int direction, ref double goalX, out int newOffset)
    {
        int clamped = ClampOffset(offset);
        if (direction != -1 && direction != 1)
        {
            newOffset = clamped;
            return false;
        }

        if (double.IsNaN(goalX))
        {
            goalX = GetCaretX(clamped);
        }

        return TryMoveVerticallyCore(clamped, direction, goalX, out newOffset);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double widthConstraint = NormalizeConstraint(availableSize.Width);
        if (_layout is null || !WidthsEqual(_layoutMaxWidth, widthConstraint))
        {
            BuildLayout(widthConstraint);
        }

        var layout = _layout!;
        double layoutWidth = layout.Width;
        if (_mathAtoms.Count > 0)
        {
            double inclusiveWidth = layout.WidthIncludingTrailingWhitespace;
            if (double.IsFinite(inclusiveWidth) && (!double.IsFinite(layoutWidth) || inclusiveWidth > layoutWidth))
            {
                layoutWidth = inclusiveWidth;
            }
        }

        double desiredWidth = LogicalLength == 0 ? 0d : layoutWidth;
        if (double.IsFinite(widthConstraint))
        {
            desiredWidth = Math.Min(desiredWidth, widthConstraint);
        }

        return new Size(Math.Max(0d, desiredWidth), Math.Max(0d, layout.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double width = NormalizeConstraint(finalSize.Width);
        if (_layout is null || !WidthsEqual(_layoutMaxWidth, width))
        {
            BuildLayout(width);
        }

        return finalSize;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var layout = EnsureLayout();
        if (layout is null)
        {
            return;
        }

        var clip = new Rect(0, 0, Math.Max(0d, Bounds.Width), Math.Max(0d, Bounds.Height));
        using (context.PushClip(clip))
        {
            DrawPlaceholder(context);
            DrawSelection(context, layout);
            DrawComposition(context, layout);
            layout.Draw(context, default);
            DrawInlineMath(context, layout);
            DrawCaret(context);
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        DisposeLayout();
        _mathCache.Clear();
        _syntaxText = null;
        _syntaxLanguage = null;
        _syntaxTokens = null;
        _syntaxKinds = null;
        _syntaxKindsSource = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnLayoutPropertyChanged()
    {
        DisposeLayout();
        _mathCache.Clear();
        InvalidateMeasure();
        InvalidateVisual();
    }

    private void OnCaretVisibilityChanged()
    {
        if (HasCaret)
        {
            InvalidateVisual();
        }
    }

    private static TextDecorationCollection CreateDecorations(TextDecorationLocation location)
    {
        return new TextDecorationCollection(new[] { new TextDecoration { Location = location } });
    }

    private static double NormalizeConstraint(double width)
    {
        if (double.IsNaN(width) || double.IsInfinity(width))
        {
            return double.PositiveInfinity;
        }

        return Math.Max(0d, width);
    }

    private static bool WidthsEqual(double left, double right)
    {
        if (double.IsPositiveInfinity(left) && double.IsPositiveInfinity(right))
        {
            return true;
        }

        return double.IsFinite(left) && double.IsFinite(right) && Math.Abs(left - right) < 1e-6;
    }

    private void DisposeLayout()
    {
        _layout?.Dispose();
        _layout = null;
        _mathAtoms = new List<InlineMathAtom>();
        _logicalToDisplay = null;
        _displayToLogical = null;
        _displayLength = 0;
    }

    private TextLayout? EnsureLayout()
    {
        if (_layout is null)
        {
            BuildLayout(_layoutMaxWidth);
        }

        return _layout;
    }

    private void BuildLayout(double maxWidth)
    {
        double normalizedWidth = NormalizeConstraint(maxWidth);
        var layout = CreateLayout(
            normalizedWidth,
            out var atoms,
            out var logicalToDisplay,
            out var displayToLogical,
            out int displayLength);
        _layout?.Dispose();
        _layout = layout;
        _layoutMaxWidth = normalizedWidth;
        _mathAtoms = atoms;
        _logicalToDisplay = logicalToDisplay;
        _displayToLogical = displayToLogical;
        _displayLength = displayLength;
    }

    private TextLayout CreateLayout(
        double maxWidth,
        out List<InlineMathAtom> atoms,
        out int[] logicalToDisplay,
        out int[] displayToLogical,
        out int displayLength)
    {
        var content = Content ?? RichTextContent.Empty;
        string logicalText = content.Text;
        var baseFontFamily = FontFamily ?? DefaultFontFamily;
        var baseForeground = Foreground ?? DefaultForeground;
        var baseTypeface = new Typeface(baseFontFamily, FontStyle, FontWeight, FontStretch.Normal);
        var syntaxKinds = BuildSyntaxKinds(logicalText);

        var displayToLogicalBuilder = new List<int>(Math.Max(1, logicalText.Length + 1));

        if (logicalText.Length == 0)
        {
            atoms = new List<InlineMathAtom>();
            logicalToDisplay = new[] { 0 };
            displayToLogical = new[] { 0, 0 };
            displayLength = 1;
            return new TextLayout(
                " ",
                baseTypeface,
                FontSize,
                baseForeground,
                TextAlignment,
                TextWrapping,
                TextTrimming.None,
                textDecorations: null,
                FlowDirection.LeftToRight,
                maxWidth,
                double.PositiveInfinity,
                LineHeight,
                LetterSpacing,
                int.MaxValue,
                fontFeatures: null,
                textStyleOverrides: null,
                textRunCache: null);
        }

        var placeholderProperties = new GenericTextRunProperties(
            baseTypeface,
            FontSize,
            textDecorations: null,
            foregroundBrush: baseForeground,
            backgroundBrush: null,
            BaselineAlignment.Baseline,
            CultureInfo.CurrentCulture,
            fontFeatures: null);
        var displayText = new StringBuilder(logicalText.Length);
        var overrides = new List<ValueSpan<TextRunProperties>>(content.Runs.Count);
        atoms = new List<InlineMathAtom>();
        var logicalToDisplayMap = new int[logicalText.Length + 1];
        logicalToDisplay = logicalToDisplayMap;
        displayToLogicalBuilder.Add(0);
        int logicalOffset = 0;
        int displayOffset = 0;
        double reservedSpaceWidth = double.NaN;

        void AppendNormalSegment(string segment, TextRunProperties properties)
        {
            if (segment.Length == 0)
            {
                return;
            }

            int startDisplay = displayOffset;
            displayText.Append(segment);
            for (int i = 0; i < segment.Length; i++)
            {
                logicalOffset++;
                displayOffset++;
                logicalToDisplayMap[logicalOffset] = displayOffset;
                displayToLogicalBuilder.Add(logicalOffset);
            }

            overrides.Add(new ValueSpan<TextRunProperties>(startDisplay, segment.Length, properties));
        }

        void AppendRunSegment(string segment, InlineRun run)
        {
            if (segment.Length == 0)
            {
                return;
            }

            if (syntaxKinds is null)
            {
                AppendNormalSegment(segment, BuildRunProperties(run, baseFontFamily, baseForeground));
                return;
            }

            var baseLogical = logicalOffset;
            var position = 0;
            while (position < segment.Length)
            {
                var kind = syntaxKinds[baseLogical + position];
                var next = position + 1;
                while (next < segment.Length && syntaxKinds[baseLogical + next] == kind)
                {
                    next++;
                }

                var properties = BuildRunProperties(
                    run,
                    baseFontFamily,
                    baseForeground,
                    ResolveSyntaxBrush(kind));
                AppendNormalSegment(segment[position..next], properties);
                position = next;
            }
        }

        foreach (var run in content.Runs)
        {
            if (run.Text.Length == 0)
            {
                continue;
            }

            if (run.InlineMath is null || !run.Text.Contains(InlineMathPlaceholder))
            {
                AppendRunSegment(run.Text, run);
                continue;
            }

            string latexSource = run.InlineMath;
            var placeholderRunProperties = BuildRunProperties(run, baseFontFamily, baseForeground);
            var mathForeground = ResolveRunForeground(run, baseForeground);
            var mathColor = ResolveBrushColor(mathForeground, baseForeground);
            uint packedColor = InlineMathCache.PackColor(mathColor);
            string typefaceKey = InlineMathCache.GetTypefaceKey(baseTypeface);
            int segmentStart = 0;
            for (int i = 0; i < run.Text.Length; i++)
            {
                if (run.Text[i] != InlineMathPlaceholder)
                {
                    continue;
                }

                if (i > segmentStart)
                {
                    AppendRunSegment(run.Text[segmentStart..i], run);
                }

                var metrics = _mathCache.GetMetrics(
                    latexSource,
                    FontSize,
                    packedColor,
                    baseTypeface);
                if (double.IsNaN(reservedSpaceWidth))
                {
                    reservedSpaceWidth = MeasureReservedSpaceWidth(baseTypeface, FontSize);
                }

                // Non-breaking spaces stay invisible while reserving the measured math
                // width for line wrapping, selection geometry and caret positions.
                int reservedCount = ComputeReservedSpaceCount(metrics.Width, reservedSpaceWidth);
                int startDisplay = displayOffset;
                logicalToDisplayMap[logicalOffset] = displayOffset;
                displayText.Append(ReservedSpace, reservedCount);
                for (int k = 0; k < reservedCount; k++)
                {
                    displayOffset++;
                    displayToLogicalBuilder.Add(k == reservedCount - 1 ? logicalOffset + 1 : -1);
                }

                overrides.Add(new ValueSpan<TextRunProperties>(startDisplay, reservedCount, placeholderProperties));
                atoms.Add(new InlineMathAtom(
                    logicalOffset,
                    startDisplay,
                    reservedCount,
                    new InlineMathKey(latexSource, FontSize, packedColor, typefaceKey),
                    metrics));
                logicalOffset++;
                logicalToDisplayMap[logicalOffset] = displayOffset;
                segmentStart = i + 1;
            }

            if (segmentStart < run.Text.Length)
            {
                AppendRunSegment(run.Text[segmentStart..], run);
            }
        }

        if (logicalOffset < logicalText.Length)
        {
            AppendNormalSegment(logicalText[logicalOffset..], placeholderProperties);
        }

        logicalToDisplayMap[logicalOffset] = displayOffset;
        displayToLogical = displayToLogicalBuilder.ToArray();
        displayLength = displayOffset;

        IReadOnlyList<ValueSpan<TextRunProperties>>? overridesList = overrides.Count > 0 ? overrides : null;
        return new TextLayout(
            displayText.ToString(),
            baseTypeface,
            FontSize,
            baseForeground,
            TextAlignment,
            TextWrapping,
            TextTrimming.None,
            textDecorations: null,
            FlowDirection.LeftToRight,
            maxWidth,
            double.PositiveInfinity,
            LineHeight,
            LetterSpacing,
            int.MaxValue,
            fontFeatures: null,
            textStyleOverrides: overridesList,
            textRunCache: null);
    }

    private double MeasureReservedSpaceWidth(Typeface typeface, double fontSize)
    {
        try
        {
            using var layout = new TextLayout(
                ReservedSpace.ToString(),
                typeface,
                fontSize,
                Brushes.Black,
                TextAlignment.Left,
                TextWrapping.NoWrap,
                TextTrimming.None,
                textDecorations: null,
                FlowDirection.LeftToRight,
                double.PositiveInfinity,
                double.PositiveInfinity,
                lineHeight: double.NaN,
                LetterSpacing,
                int.MaxValue,
                fontFeatures: null,
                textStyleOverrides: null,
                textRunCache: null);
            double width = layout.WidthIncludingTrailingWhitespace;
            if (!double.IsFinite(width) || width <= 0d)
            {
                width = layout.Width;
            }

            if (double.IsFinite(width) && width > 0d)
            {
                return width;
            }
        }
        catch
        {
            // Fall through to a font-size based approximation.
        }

        double fallback = double.IsFinite(fontSize) && fontSize > 0d ? fontSize * 0.25d : 4d;
        return Math.Max(1d, fallback);
    }

    private static int ComputeReservedSpaceCount(double mathWidth, double spaceWidth)
    {
        if (!double.IsFinite(mathWidth) || mathWidth <= 0d ||
            !double.IsFinite(spaceWidth) || spaceWidth <= 0d)
        {
            return 1;
        }

        double count = Math.Ceiling(mathWidth / spaceWidth);
        if (!double.IsFinite(count) || count < 1d)
        {
            return 1;
        }

        return count >= int.MaxValue ? int.MaxValue : (int)count;
    }

    private IReadOnlyList<SyntaxToken> GetSyntaxTokens(string text, string? language)
    {
        if (_syntaxTokens is not null &&
            string.Equals(text, _syntaxText, StringComparison.Ordinal) &&
            string.Equals(language, _syntaxLanguage, StringComparison.Ordinal))
        {
            return _syntaxTokens;
        }

        var tokens = SyntaxHighlighter.Tokenize(text, language);
        _syntaxText = text;
        _syntaxLanguage = language;
        _syntaxTokens = tokens;
        _syntaxKinds = null;
        _syntaxKindsSource = null;
        return tokens;
    }

    private SyntaxTokenKind[]? BuildSyntaxKinds(string text)
    {
        if (text.Length == 0 || SyntaxLanguages.GetCanonicalKey(SyntaxLanguage) is null)
        {
            return null;
        }

        var tokens = GetSyntaxTokens(text, SyntaxLanguage);
        if (tokens.Count == 0 || (tokens.Count == 1 && tokens[0].Kind == SyntaxTokenKind.Plain))
        {
            return null;
        }

        if (_syntaxKinds is not null && ReferenceEquals(_syntaxKindsSource, tokens))
        {
            return _syntaxKinds;
        }

        var kinds = new SyntaxTokenKind[text.Length];
        foreach (var token in tokens)
        {
            if (token.Kind == SyntaxTokenKind.Plain)
            {
                continue;
            }

            var start = Math.Clamp(token.Start, 0, text.Length);
            var end = Math.Clamp(token.End, start, text.Length);
            if (end > start)
            {
                Array.Fill(kinds, token.Kind, start, end - start);
            }
        }

        _syntaxKinds = kinds;
        _syntaxKindsSource = tokens;
        return kinds;
    }

    private IBrush? ResolveSyntaxBrush(SyntaxTokenKind kind)
    {
        return kind switch
        {
            SyntaxTokenKind.Keyword => SyntaxKeywordBrush,
            SyntaxTokenKind.Type => SyntaxTypeBrush,
            SyntaxTokenKind.String => SyntaxStringBrush,
            SyntaxTokenKind.Number => SyntaxNumberBrush,
            SyntaxTokenKind.Comment => SyntaxCommentBrush,
            SyntaxTokenKind.Function => SyntaxFunctionBrush,
            SyntaxTokenKind.Property => SyntaxPropertyBrush,
            SyntaxTokenKind.Operator => SyntaxOperatorBrush,
            SyntaxTokenKind.Punctuation => SyntaxPunctuationBrush,
            SyntaxTokenKind.Tag => SyntaxTagBrush,
            SyntaxTokenKind.Attribute => SyntaxAttributeBrush,
            SyntaxTokenKind.Constant => SyntaxConstantBrush,
            _ => null,
        };
    }

    private IBrush ResolveRunForeground(InlineRun run, IBrush baseForeground, IBrush? syntaxForeground = null)
    {
        IBrush? foreground = null;
        if (run.FontColor is not null)
        {
            foreground = TryParseBrush(run.FontColor);
        }

        if (foreground is not null)
        {
            return foreground;
        }

        if (syntaxForeground is not null)
        {
            return syntaxForeground;
        }

        if (run.Code && CodeForegroundBrush is not null)
        {
            foreground = CodeForegroundBrush;
        }

        if (foreground is null && run.Href is not null && LinkBrush is not null)
        {
            foreground = LinkBrush;
        }

        return foreground ?? baseForeground;
    }

    private static Color ResolveBrushColor(IBrush? brush, IBrush? fallback)
    {
        if (brush is ISolidColorBrush solid)
        {
            return solid.Color;
        }

        if (fallback is ISolidColorBrush fallbackSolid)
        {
            return fallbackSolid.Color;
        }

        return Colors.Black;
    }

    private TextRunProperties BuildRunProperties(
        InlineRun run,
        FontFamily baseFontFamily,
        IBrush baseForeground,
        IBrush? syntaxForeground = null)
    {
        var fontFamily = run.Code && CodeFontFamily is not null ? CodeFontFamily : baseFontFamily;
        double fontSize = run.Code && !double.IsNaN(CodeFontSize) && CodeFontSize > 0 ? CodeFontSize : FontSize;
        var fontWeight = run.Bold ? BoldFontWeight : FontWeight;
        var fontStyle = run.Italic ? ItalicFontStyle : FontStyle;
        var typeface = new Typeface(fontFamily, fontStyle, fontWeight, FontStretch.Normal);

        var foreground = ResolveRunForeground(run, baseForeground, syntaxForeground);

        IBrush? background = null;
        if (run.BackgroundColor is not null)
        {
            background = TryParseBrush(run.BackgroundColor);
        }

        if (background is null && run.Code && CodeBackgroundBrush is not null)
        {
            background = CodeBackgroundBrush;
        }

        if (ActualThemeVariant == ThemeVariant.Dark)
        {
            if (run.FontColor is not null &&
                foreground is ISolidColorBrush explicitForeground &&
                baseForeground is ISolidColorBrush baseSolid)
            {
                foreground = new ImmutableSolidColorBrush(
                    EnsureDarkThemeContrast(explicitForeground.Color, baseSolid.Color));
            }

            if (run.BackgroundColor is not null &&
                background is ISolidColorBrush highlight &&
                IsLightColor(highlight.Color) &&
                LightBackgroundForegroundBrush is { } contrastForeground)
            {
                foreground = contrastForeground;
            }
        }

        var decorations = BuildDecorations(run);
        return new GenericTextRunProperties(
            typeface,
            fontSize,
            decorations,
            foreground,
            background,
            BaselineAlignment.Baseline,
            CultureInfo.CurrentCulture,
            fontFeatures: null);
    }

    private TextDecorationCollection? BuildDecorations(InlineRun run)
    {
        List<TextDecoration>? decorations = null;
        if (run.Underline)
        {
            AddDecorations(ref decorations, UnderlineDecorations);
        }

        if (run.Strikethrough)
        {
            AddDecorations(ref decorations, StrikethroughDecorations);
        }

        if (run.Href is not null)
        {
            AddDecorations(ref decorations, LinkDecorations);
        }

        return decorations is null ? null : new TextDecorationCollection(decorations);
    }

    private static void AddDecorations(ref List<TextDecoration>? decorations, TextDecorationCollection? source)
    {
        if (source is null)
        {
            return;
        }

        foreach (var decoration in source)
        {
            decorations ??= new List<TextDecoration>();
            bool exists = false;
            foreach (var existing in decorations)
            {
                if (existing.Location == decoration.Location)
                {
                    exists = true;
                    break;
                }
            }

            if (!exists)
            {
                decorations.Add(decoration);
            }
        }
    }

    internal static Color EnsureDarkThemeContrast(Color color, Color fallback)
    {
        const double minimumLuminance = 0.38d;
        if (RelativeLuminance(color) >= minimumLuminance)
        {
            return color;
        }

        for (double amount = 0.3d; amount <= 0.91d; amount += 0.1d)
        {
            var blended = Blend(color, fallback, amount);
            if (RelativeLuminance(blended) >= minimumLuminance)
            {
                return blended;
            }
        }

        return fallback;
    }

    internal static bool IsLightColor(Color color)
    {
        return RelativeLuminance(color) >= 0.5d;
    }

    private static Color Blend(Color from, Color to, double amount)
    {
        static byte Lerp(byte start, byte end, double t)
        {
            return (byte)Math.Clamp(Math.Round(start + (end - start) * t), 0d, 255d);
        }

        return Color.FromArgb(
            from.A,
            Lerp(from.R, to.R, amount),
            Lerp(from.G, to.G, amount),
            Lerp(from.B, to.B, amount));
    }

    private static double RelativeLuminance(Color color)
    {
        static double Linearize(byte channel)
        {
            var value = channel / 255d;
            return value <= 0.03928d
                ? value / 12.92d
                : Math.Pow((value + 0.055d) / 1.055d, 2.4d);
        }

        return 0.2126d * Linearize(color.R) +
            0.7152d * Linearize(color.G) +
            0.0722d * Linearize(color.B);
    }

    private static IBrush? TryParseBrush(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return Color.TryParse(value, out var color) ? new ImmutableSolidColorBrush(color) : null;
    }

    private int ClampOffset(int offset)
    {
        int length = LogicalLength;
        if (offset <= 0)
        {
            return 0;
        }

        return offset >= length ? length : offset;
    }

    private int GetDisplayOffset(int logicalOffset)
    {
        int clamped = ClampOffset(logicalOffset);
        var map = _logicalToDisplay;
        if (map is null || map.Length == 0)
        {
            return clamped;
        }

        if (clamped >= map.Length)
        {
            return _displayLength;
        }

        return Math.Clamp(map[clamped], 0, _displayLength);
    }

    private int MapDisplayOffsetToLogical(int displayOffset, Point? point, bool preferBeforeInterior = false)
    {
        int length = LogicalLength;
        if (length == 0)
        {
            return 0;
        }

        var map = _displayToLogical;
        if (map is null || map.Length == 0)
        {
            return Math.Clamp(displayOffset, 0, length);
        }

        int clamped = Math.Clamp(displayOffset, 0, map.Length - 1);
        int mapped = map[clamped];
        if (mapped >= 0)
        {
            return Math.Clamp(mapped, 0, length);
        }

        var atom = FindAtomAtDisplayOffset(clamped);
        if (atom is null)
        {
            return Math.Clamp(clamped, 0, length);
        }

        bool after = !preferBeforeInterior && ResolveAtomSide(atom, point, clamped);
        return Math.Clamp(after ? atom.LogicalIndex + 1 : atom.LogicalIndex, 0, length);
    }

    private InlineMathAtom? FindAtomAtDisplayOffset(int displayOffset)
    {
        InlineMathAtom? candidate = null;
        int low = 0;
        int high = _mathAtoms.Count - 1;
        while (low <= high)
        {
            int mid = low + ((high - low) / 2);
            var atom = _mathAtoms[mid];
            if (atom.DisplayStart <= displayOffset)
            {
                candidate = atom;
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }

        if (candidate is { } found &&
            displayOffset >= found.DisplayStart &&
            displayOffset < found.DisplayStart + found.DisplayLength)
        {
            return found;
        }

        return null;
    }

    private bool ResolveAtomSide(InlineMathAtom atom, Point? point, int displayOffset)
    {
        var layout = _layout;
        if (point is { } position && layout is not null)
        {
            Rect? best = null;
            double bestDistance = double.PositiveInfinity;
            foreach (var rect in layout.HitTestTextRange(atom.DisplayStart, atom.DisplayLength))
            {
                if (rect.Width <= 0 || rect.Height <= 0)
                {
                    continue;
                }

                double distance = position.Y < rect.Top
                    ? rect.Top - position.Y
                    : position.Y > rect.Bottom
                        ? position.Y - rect.Bottom
                        : 0d;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = rect;
                    if (distance <= 0d)
                    {
                        break;
                    }
                }
            }

            if (best is { } bounds)
            {
                return position.X >= bounds.X + bounds.Width / 2d;
            }
        }

        int relative = displayOffset - atom.DisplayStart;
        int remaining = atom.DisplayStart + atom.DisplayLength - displayOffset;
        return remaining <= relative;
    }

    private double GetEffectiveCaretWidth()
    {
        return double.IsFinite(CaretWidth) && CaretWidth > 0 ? CaretWidth : 0d;
    }

    private void DrawPlaceholder(DrawingContext context)
    {
        if (!ShowPlaceholder || LogicalLength != 0)
        {
            return;
        }

        var text = PlaceholderText;
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        var brush = PlaceholderBrush ?? Foreground ?? DefaultForeground;
        if (brush is null)
        {
            return;
        }

        var typeface = new Typeface(FontFamily ?? DefaultFontFamily, FontStyle, FontWeight, FontStretch.Normal);
        double maxWidth = double.IsFinite(Bounds.Width) && Bounds.Width > 0d
            ? Bounds.Width
            : double.PositiveInfinity;
        using var placeholder = new TextLayout(
            text,
            typeface,
            FontSize,
            brush,
            TextAlignment,
            TextWrapping,
            TextTrimming.None,
            textDecorations: null,
            FlowDirection.LeftToRight,
            maxWidth,
            double.PositiveInfinity,
            LineHeight,
            LetterSpacing,
            int.MaxValue,
            fontFeatures: null,
            textStyleOverrides: null,
            textRunCache: null);
        using (context.PushClip(new Rect(0, 0, Math.Max(0d, Bounds.Width), Math.Max(0d, Bounds.Height))))
        {
            placeholder.Draw(context, default);
        }
    }

    private void DrawSelection(DrawingContext context, TextLayout layout)
    {
        if (SelectionBrush is null)
        {
            return;
        }

        int length = LogicalLength;
        if (length == 0 || SelectionEnd <= SelectionStart || SelectionEnd <= 0 || SelectionStart >= length)
        {
            return;
        }

        int start = Math.Clamp(SelectionStart, 0, length);
        int end = Math.Clamp(SelectionEnd, 0, length);
        if (end <= start)
        {
            return;
        }

        int displayStart = GetDisplayOffset(start);
        int displayEnd = GetDisplayOffset(end);
        if (displayEnd <= displayStart)
        {
            return;
        }

        var brush = SelectionBrush;
        var radius = SelectionCornerRadius;
        foreach (var rect in layout.HitTestTextRange(displayStart, displayEnd - displayStart))
        {
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                continue;
            }

            FillRoundedRect(context, rect, brush, radius);
        }
    }

    private void DrawComposition(DrawingContext context, TextLayout layout)
    {
        if (CompositionBrush is null)
        {
            return;
        }

        int length = LogicalLength;
        if (length == 0)
        {
            return;
        }

        int start = Math.Clamp(CompositionStart, 0, length);
        int end = (int)Math.Clamp((long)CompositionStart + CompositionLength, 0L, length);
        if (end <= start)
        {
            return;
        }

        int displayStart = GetDisplayOffset(start);
        int displayEnd = GetDisplayOffset(end);
        if (displayEnd <= displayStart)
        {
            return;
        }

        var brush = CompositionBrush;
        double thickness = Math.Max(1d, GetEffectiveCaretWidth());
        var pen = new Pen(brush, thickness);
        foreach (var rect in layout.HitTestTextRange(displayStart, displayEnd - displayStart))
        {
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                continue;
            }

            context.FillRectangle(brush, rect);
            double underlineY = rect.Bottom - thickness / 2d;
            context.DrawLine(pen, new Point(rect.Left, underlineY), new Point(rect.Right, underlineY));
        }
    }

    private void DrawInlineMath(DrawingContext context, TextLayout layout)
    {
        if (_mathAtoms.Count == 0)
        {
            return;
        }

        var baseTypeface = new Typeface(FontFamily ?? DefaultFontFamily, FontStyle, FontWeight, FontStretch.Normal);
        var lines = layout.TextLines;
        foreach (var atom in _mathAtoms)
        {
            Rect? atomRect = null;
            foreach (var candidate in layout.HitTestTextRange(atom.DisplayStart, atom.DisplayLength))
            {
                if (candidate.Width <= 0 || candidate.Height <= 0)
                {
                    continue;
                }

                atomRect = candidate;
                break;
            }

            if (atomRect is not { } rect)
            {
                continue;
            }

            // CSharpMath measures relative to the math baseline; aligning that baseline with
            // the Avalonia line baseline keeps inline formulas on the surrounding text line.
            double baselineY;
            int lineIndex = FindLineIndex(lines, rect.Y + rect.Height / 2d);
            if (lineIndex >= 0 && lineIndex < lines.Count)
            {
                var line = lines[lineIndex];
                double lineTop = GetLineTop(lines, lineIndex);
                double lineBaseline = line.Baseline;
                if (!double.IsFinite(lineBaseline) || lineBaseline <= 0d || lineBaseline > Math.Max(line.Height, 1d) * 1.5d)
                {
                    lineBaseline = Math.Max(0d, line.Height * 0.8d);
                }

                baselineY = lineTop + lineBaseline;
            }
            else
            {
                baselineY = rect.Y + rect.Height * 0.8d;
            }

            var metrics = atom.Metrics;
            double width = metrics.Width;
            double height = metrics.Height;
            if (!double.IsFinite(width) || width <= 0d)
            {
                width = Math.Max(1d, rect.Width);
            }

            if (!double.IsFinite(height) || height <= 0d)
            {
                height = Math.Max(1d, rect.Height);
            }

            double left = rect.X + (rect.Width - width) / 2d;
            double top = baselineY - metrics.Ascent;
            _mathCache.Draw(
                context,
                atom.Key,
                metrics,
                baseTypeface,
                new Rect(left, top, width, height));
        }
    }

    private void DrawCaret(DrawingContext context)
    {
        if (!HasCaret || !IsCaretVisible || CaretBrush is null)
        {
            return;
        }

        var rect = GetCaretRect(CaretOffset);
        if (rect.Width <= 0 || rect.Height <= 0)
        {
            return;
        }

        context.FillRectangle(CaretBrush, rect);
    }

    private static void FillRoundedRect(DrawingContext context, Rect rect, IBrush brush, CornerRadius radius)
    {
        if (radius == default)
        {
            context.FillRectangle(brush, rect);
            return;
        }

        context.DrawRectangle(brush, null, new RoundedRect(rect, radius), default);
    }

    private bool TryMoveVerticallyCore(int offset, int direction, double goalX, out int newOffset)
    {
        newOffset = offset;
        var layout = EnsureLayout();
        if (layout is null)
        {
            return false;
        }

        var lines = layout.TextLines;
        if (lines.Count <= 1)
        {
            return false;
        }

        var caret = layout.HitTestTextPosition(GetDisplayOffset(offset));
        int lineIndex = FindLineIndex(lines, caret.Y);
        if (lineIndex < 0)
        {
            return false;
        }

        int targetIndex = lineIndex + direction;
        if (targetIndex < 0 || targetIndex >= lines.Count)
        {
            return false;
        }

        double targetTop = GetLineTop(lines, targetIndex);
        var targetLine = lines[targetIndex];
        double targetHeight = targetLine.Height > 0 ? targetLine.Height : 1d;
        double targetLineWidth = targetLine.Width;
        if (_mathAtoms.Count > 0)
        {
            double inclusiveWidth = targetLine.WidthIncludingTrailingWhitespace;
            if (double.IsFinite(inclusiveWidth) && inclusiveWidth > targetLineWidth)
            {
                targetLineWidth = inclusiveWidth;
            }
        }

        double lineStartX = targetLine.Start;
        double lineEndX = targetLine.Start + Math.Max(0d, targetLineWidth);
        if (!double.IsFinite(lineStartX))
        {
            lineStartX = 0d;
        }

        if (!double.IsFinite(lineEndX) || lineEndX < lineStartX)
        {
            lineEndX = lineStartX;
        }

        double clampedX = Math.Clamp(goalX, lineStartX, lineEndX);
        var targetPoint = new Point(clampedX, targetTop + targetHeight / 2d);
        var hit = layout.HitTestPoint(targetPoint);
        int lineStart = Math.Clamp(targetLine.FirstTextSourceIndex, 0, _displayLength);
        int lineEnd = Math.Clamp(lineStart + targetLine.Length, 0, _displayLength);
        int displayCandidate = Math.Clamp(hit.TextPosition, 0, _displayLength);
        if (targetIndex < lines.Count - 1 && displayCandidate >= lineEnd && lineEnd > lineStart)
        {
            displayCandidate = lineEnd - 1;
        }

        if (displayCandidate < lineStart)
        {
            displayCandidate = lineStart;
        }

        int candidate = MapDisplayOffsetToLogical(displayCandidate, targetPoint);
        if (targetIndex < lines.Count - 1 &&
            lineEnd > lineStart &&
            GetDisplayOffset(candidate) >= lineEnd)
        {
            int fallbackDisplay = Math.Clamp(lineEnd - 1, lineStart, Math.Max(lineStart, _displayLength - 1));
            candidate = MapDisplayOffsetToLogical(fallbackDisplay, targetPoint, preferBeforeInterior: true);
        }

        newOffset = Math.Clamp(candidate, 0, LogicalLength);
        return true;
    }

    private static int FindLineIndex(IReadOnlyList<TextLine> lines, double y)
    {
        double top = 0d;
        for (int i = 0; i < lines.Count; i++)
        {
            double height = lines[i].Height;
            if (y < top + height || i == lines.Count - 1)
            {
                return i;
            }

            top += height;
        }

        return lines.Count - 1;
    }

    private static double GetLineTop(IReadOnlyList<TextLine> lines, int index)
    {
        double top = 0d;
        for (int i = 0; i < index; i++)
        {
            top += lines[i].Height;
        }

        return top;
    }
}

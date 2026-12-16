using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;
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

    private TextLayout? _layout;
    private double _layoutMaxWidth = double.PositiveInfinity;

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
            CodeForegroundBrushProperty);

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
            SelectionCornerRadiusProperty);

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

    /// <summary>Start offset of the active selection, or -1 when the block has no selection.</summary>
    public static readonly StyledProperty<int> SelectionStartProperty =
        AvaloniaProperty.Register<RichTextLine, int>(nameof(SelectionStart), defaultValue: -1);

    /// <summary>End offset of the active selection, or -1 when the block has no selection.</summary>
    public static readonly StyledProperty<int> SelectionEndProperty =
        AvaloniaProperty.Register<RichTextLine, int>(nameof(SelectionEnd), defaultValue: -1);

    /// <summary>Whether the caret should be drawn.</summary>
    public static readonly StyledProperty<bool> HasCaretProperty =
        AvaloniaProperty.Register<RichTextLine, bool>(nameof(HasCaret), defaultValue: false);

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

        return Math.Clamp(layout.HitTestPoint(point).TextPosition, 0, length);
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

        var hit = layout.HitTestTextPosition(clamped);
        double height = hit.Height > 0 ? hit.Height : layout.Height;
        double width = GetEffectiveCaretWidth();
        if (LogicalLength == 0)
        {
            return new Rect(0, 0, width, height);
        }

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

        var rects = layout.HitTestTextRange(clampedStart, clampedEnd - clampedStart);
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
        double desiredWidth = LogicalLength == 0 ? 0d : layout.Width;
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
            DrawSelection(context, layout);
            DrawComposition(context, layout);
            layout.Draw(context, default);
            DrawCaret(context);
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        DisposeLayout();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnLayoutPropertyChanged()
    {
        DisposeLayout();
        InvalidateMeasure();
        InvalidateVisual();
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
        var layout = CreateLayout(normalizedWidth);
        _layout?.Dispose();
        _layout = layout;
        _layoutMaxWidth = normalizedWidth;
    }

    private TextLayout CreateLayout(double maxWidth)
    {
        var content = Content ?? RichTextContent.Empty;
        string text = content.Text;
        bool isEmpty = text.Length == 0;
        if (isEmpty)
        {
            text = " ";
        }

        var baseFontFamily = FontFamily ?? DefaultFontFamily;
        var baseForeground = Foreground ?? DefaultForeground;
        var baseTypeface = new Typeface(baseFontFamily, FontStyle, FontWeight, FontStretch.Normal);

        IReadOnlyList<ValueSpan<TextRunProperties>>? overrides = null;
        if (!isEmpty && content.Runs.Count > 0)
        {
            var list = new List<ValueSpan<TextRunProperties>>(content.Runs.Count);
            int offset = 0;
            foreach (var run in content.Runs)
            {
                int runLength = run.Text.Length;
                if (runLength == 0)
                {
                    continue;
                }

                int spanLength = Math.Min(runLength, Math.Max(0, text.Length - offset));
                if (spanLength > 0)
                {
                    var runProperties = BuildRunProperties(run, baseFontFamily, baseForeground);
                    list.Add(new ValueSpan<TextRunProperties>(offset, spanLength, runProperties));
                    offset += spanLength;
                }
            }

            if (list.Count > 0)
            {
                overrides = list;
            }
        }

        return new TextLayout(
            text,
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
            overrides,
            textRunCache: null);
    }

    private TextRunProperties BuildRunProperties(InlineRun run, FontFamily baseFontFamily, IBrush baseForeground)
    {
        var fontFamily = run.Code && CodeFontFamily is not null ? CodeFontFamily : baseFontFamily;
        double fontSize = run.Code && !double.IsNaN(CodeFontSize) && CodeFontSize > 0 ? CodeFontSize : FontSize;
        var fontWeight = run.Bold ? BoldFontWeight : FontWeight;
        var fontStyle = run.Italic ? ItalicFontStyle : FontStyle;
        var typeface = new Typeface(fontFamily, fontStyle, fontWeight, FontStretch.Normal);

        IBrush? foreground = null;
        if (run.FontColor is not null)
        {
            foreground = TryParseBrush(run.FontColor);
        }

        if (foreground is null && run.Code && CodeForegroundBrush is not null)
        {
            foreground = CodeForegroundBrush;
        }

        if (foreground is null && run.Href is not null && LinkBrush is not null)
        {
            foreground = LinkBrush;
        }

        foreground ??= baseForeground;

        IBrush? background = null;
        if (run.BackgroundColor is not null)
        {
            background = TryParseBrush(run.BackgroundColor);
        }

        if (background is null && run.Code && CodeBackgroundBrush is not null)
        {
            background = CodeBackgroundBrush;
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

    private double GetEffectiveCaretWidth()
    {
        return double.IsFinite(CaretWidth) && CaretWidth > 0 ? CaretWidth : 0d;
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

        var brush = SelectionBrush;
        var radius = SelectionCornerRadius;
        foreach (var rect in layout.HitTestTextRange(start, end - start))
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

        var brush = CompositionBrush;
        double thickness = Math.Max(1d, GetEffectiveCaretWidth());
        var pen = new Pen(brush, thickness);
        foreach (var rect in layout.HitTestTextRange(start, end - start))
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

    private void DrawCaret(DrawingContext context)
    {
        if (!HasCaret || CaretBrush is null)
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

        var caret = layout.HitTestTextPosition(offset);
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
        double lineStartX = targetLine.Start;
        double lineEndX = targetLine.Start + Math.Max(0d, targetLine.Width);
        if (!double.IsFinite(lineStartX))
        {
            lineStartX = 0d;
        }

        if (!double.IsFinite(lineEndX) || lineEndX < lineStartX)
        {
            lineEndX = lineStartX;
        }

        double clampedX = Math.Clamp(goalX, lineStartX, lineEndX);
        var hit = layout.HitTestPoint(new Point(clampedX, targetTop + targetHeight / 2d));
        int candidate = Math.Clamp(hit.TextPosition, 0, LogicalLength);

        int lineStart = targetLine.FirstTextSourceIndex;
        int lineEnd = lineStart + targetLine.Length;
        if (targetIndex < lines.Count - 1 && candidate >= lineEnd && lineEnd > lineStart)
        {
            candidate = lineEnd - 1;
        }

        if (candidate < lineStart)
        {
            candidate = lineStart;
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

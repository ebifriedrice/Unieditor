using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace Unieditor.Avalonia.Controls;

/// <summary>Token-aware responsive breakpoint resolved by a <see cref="TwelveColumnGrid"/>.</summary>
public enum TwelveColumnBreakpoint
{
    /// <summary>Wide layout: width at or above the wide breakpoint token.</summary>
    Wide,

    /// <summary>Compact layout: width between the compact and wide breakpoint tokens.</summary>
    Compact,

    /// <summary>Narrow layout: width below the compact breakpoint token.</summary>
    Narrow,
}

/// <summary>
/// A built-in <see cref="Grid"/> preconfigured with twelve equal star columns and attached
/// responsive span/offset properties. The grid itself performs no custom measure or arrange:
/// all layout stays in Avalonia's <see cref="Grid"/> while attached properties map to
/// <see cref="Grid.ColumnSpanProperty"/> and <see cref="Grid.ColumnProperty"/> according to the
/// current breakpoint. Breakpoints and gaps are read from theme tokens and refresh when
/// resources change, so runtime token overrides update existing grids.
/// </summary>
public class TwelveColumnGrid : Grid
{
    /// <summary>Number of equal columns owned by the grid.</summary>
    public const int ColumnCount = 12;

    private const string WideClass = "layout-wide";
    private const string CompactClass = "layout-compact";
    private const string NarrowClass = "layout-narrow";
    private const double FallbackGap = 16d;
    private const double FallbackWideBreakpoint = 960d;
    private const double FallbackCompactBreakpoint = 640d;

    public static readonly AttachedProperty<int> SpanProperty =
        AvaloniaProperty.RegisterAttached<TwelveColumnGrid, Control, int>(
            "Span",
            defaultValue: ColumnCount);

    public static readonly AttachedProperty<int> SpanCompactProperty =
        AvaloniaProperty.RegisterAttached<TwelveColumnGrid, Control, int>(
            "SpanCompact",
            defaultValue: -1);

    public static readonly AttachedProperty<int> SpanNarrowProperty =
        AvaloniaProperty.RegisterAttached<TwelveColumnGrid, Control, int>(
            "SpanNarrow",
            defaultValue: -1);

    public static readonly AttachedProperty<int> OffsetProperty =
        AvaloniaProperty.RegisterAttached<TwelveColumnGrid, Control, int>(
            "Offset",
            defaultValue: 0);

    public static readonly AttachedProperty<int> OffsetCompactProperty =
        AvaloniaProperty.RegisterAttached<TwelveColumnGrid, Control, int>(
            "OffsetCompact",
            defaultValue: -1);

    public static readonly AttachedProperty<int> OffsetNarrowProperty =
        AvaloniaProperty.RegisterAttached<TwelveColumnGrid, Control, int>(
            "OffsetNarrow",
            defaultValue: -1);

    private TwelveColumnBreakpoint _breakpoint = TwelveColumnBreakpoint.Wide;

    static TwelveColumnGrid()
    {
        SpanProperty.Changed.AddClassHandler<Control>(OnAttachedLayoutPropertyChanged);
        SpanCompactProperty.Changed.AddClassHandler<Control>(OnAttachedLayoutPropertyChanged);
        SpanNarrowProperty.Changed.AddClassHandler<Control>(OnAttachedLayoutPropertyChanged);
        OffsetProperty.Changed.AddClassHandler<Control>(OnAttachedLayoutPropertyChanged);
        OffsetCompactProperty.Changed.AddClassHandler<Control>(OnAttachedLayoutPropertyChanged);
        OffsetNarrowProperty.Changed.AddClassHandler<Control>(OnAttachedLayoutPropertyChanged);
    }

    public TwelveColumnGrid()
    {
        for (var index = 0; index < ColumnCount; index++)
        {
            ColumnDefinitions.Add(new ColumnDefinition(new GridLength(1, GridUnitType.Star)));
        }

        SizeChanged += (_, _) => UpdateBreakpoint(Bounds.Width);
        ResourcesChanged += (_, _) => RefreshFromResources();
        ActualThemeVariantChanged += (_, _) => RefreshFromResources();
    }

    /// <summary>Current responsive breakpoint derived from the grid width and tokens.</summary>
    public TwelveColumnBreakpoint Breakpoint => _breakpoint;

    public static int GetSpan(Control control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.GetValue(SpanProperty);
    }

    public static void SetSpan(Control control, int value)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.SetValue(SpanProperty, value);
    }

    public static int GetSpanCompact(Control control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.GetValue(SpanCompactProperty);
    }

    public static void SetSpanCompact(Control control, int value)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.SetValue(SpanCompactProperty, value);
    }

    public static int GetSpanNarrow(Control control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.GetValue(SpanNarrowProperty);
    }

    public static void SetSpanNarrow(Control control, int value)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.SetValue(SpanNarrowProperty, value);
    }

    public static int GetOffset(Control control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.GetValue(OffsetProperty);
    }

    public static void SetOffset(Control control, int value)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.SetValue(OffsetProperty, value);
    }

    public static int GetOffsetCompact(Control control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.GetValue(OffsetCompactProperty);
    }

    public static void SetOffsetCompact(Control control, int value)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.SetValue(OffsetCompactProperty, value);
    }

    public static int GetOffsetNarrow(Control control)
    {
        ArgumentNullException.ThrowIfNull(control);
        return control.GetValue(OffsetNarrowProperty);
    }

    public static void SetOffsetNarrow(Control control, int value)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.SetValue(OffsetNarrowProperty, value);
    }

    /// <summary>Resolves the effective column span for <paramref name="child"/> at the current breakpoint.</summary>
    public int ResolveSpan(Control child)
    {
        ArgumentNullException.ThrowIfNull(child);
        var span = GetSpan(child);
        var compact = GetSpanCompact(child);
        var narrow = GetSpanNarrow(child);
        var resolved = _breakpoint switch
        {
            TwelveColumnBreakpoint.Wide => span,
            TwelveColumnBreakpoint.Compact => compact >= 0 ? compact : span,
            _ => narrow >= 0 ? narrow : compact >= 0 ? compact : span,
        };
        return ClampSpan(resolved);
    }

    /// <summary>Resolves the effective zero-based column offset for <paramref name="child"/>.</summary>
    public int ResolveOffset(Control child)
    {
        ArgumentNullException.ThrowIfNull(child);
        var offset = GetOffset(child);
        var compact = GetOffsetCompact(child);
        var narrow = GetOffsetNarrow(child);
        var resolved = _breakpoint switch
        {
            TwelveColumnBreakpoint.Wide => offset,
            TwelveColumnBreakpoint.Compact => compact >= 0 ? compact : offset,
            _ => narrow >= 0 ? narrow : compact >= 0 ? compact : offset,
        };
        return Math.Clamp(resolved, 0, ColumnCount - 1);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        UpdateBreakpoint(ResolveMeasureWidth(availableSize));
        ApplySpans();
        return base.MeasureOverride(availableSize);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        UpdateBreakpoint(finalSize.Width);
        ApplySpans();
        return base.ArrangeOverride(finalSize);
    }

    private double ResolveMeasureWidth(Size availableSize)
    {
        if (double.IsFinite(availableSize.Width) && availableSize.Width > 0d)
        {
            return availableSize.Width;
        }

        return double.IsFinite(Bounds.Width) && Bounds.Width > 0d ? Bounds.Width : 0d;
    }

    private void RefreshFromResources()
    {
        var width = double.IsFinite(Bounds.Width) && Bounds.Width > 0d ? Bounds.Width : 0d;
        UpdateBreakpoint(width);
        ApplySpans();
        InvalidateMeasure();
    }

    private void UpdateBreakpoint(double width)
    {
        var wide = ResolveDouble("UnieditorGridWideBreakpoint", FallbackWideBreakpoint);
        var compact = ResolveDouble("UnieditorGridCompactBreakpoint", FallbackCompactBreakpoint);
        var breakpoint = width >= wide
            ? TwelveColumnBreakpoint.Wide
            : width >= compact
                ? TwelveColumnBreakpoint.Compact
                : TwelveColumnBreakpoint.Narrow;
        if (_breakpoint == breakpoint &&
            (Classes.Contains(WideClass) || Classes.Contains(CompactClass) || Classes.Contains(NarrowClass)))
        {
            return;
        }

        _breakpoint = breakpoint;
        SetClass(WideClass, breakpoint == TwelveColumnBreakpoint.Wide);
        SetClass(CompactClass, breakpoint == TwelveColumnBreakpoint.Compact);
        SetClass(NarrowClass, breakpoint == TwelveColumnBreakpoint.Narrow);
    }

    private void SetClass(string className, bool enabled)
    {
        if (enabled)
        {
            if (!Classes.Contains(className))
            {
                Classes.Add(className);
            }
        }
        else
        {
            Classes.Remove(className);
        }
    }

    private void ApplySpans()
    {
        foreach (var child in Children)
        {
            ApplySpanTo(child);
        }
    }

    private void ApplySpanTo(Control child)
    {
        var offset = ResolveOffset(child);
        var span = Math.Min(ResolveSpan(child), ColumnCount - offset);
        span = Math.Max(1, span);
        if (Grid.GetColumn(child) != offset)
        {
            Grid.SetColumn(child, offset);
        }

        if (Grid.GetColumnSpan(child) != span)
        {
            Grid.SetColumnSpan(child, span);
        }
    }

    private double ResolveDouble(string key, double fallback)
    {
        return this.TryFindResource(key, out var value) &&
            value is double number &&
            double.IsFinite(number) &&
            number >= 0d
                ? number
                : fallback;
    }

    private static int ClampSpan(int span)
    {
        return Math.Clamp(span <= 0 ? 1 : span, 1, ColumnCount);
    }

    private static void OnAttachedLayoutPropertyChanged(Control control, AvaloniaPropertyChangedEventArgs e)
    {
        if (FindAncestorGrid(control) is not { } grid)
        {
            return;
        }

        grid.ApplySpanTo(control);
        grid.InvalidateMeasure();
    }

    private static TwelveColumnGrid? FindAncestorGrid(Control control)
    {
        for (Visual? current = control.GetVisualParent(); current is not null; current = current.GetVisualParent())
        {
            if (current is TwelveColumnGrid grid)
            {
                return grid;
            }
        }

        for (var current = control.GetLogicalParent(); current is not null; current = current.GetLogicalParent())
        {
            if (current is TwelveColumnGrid grid)
            {
                return grid;
            }
        }

        return null;
    }
}

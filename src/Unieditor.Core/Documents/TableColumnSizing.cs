namespace Unieditor.Core.Documents;

/// <summary>
/// Intrinsic pixel column sizing for editable tables. Table columns carry their own width in
/// DIP: missing sizes default to <see cref="DefaultColumnWidth"/> per column and are clamped to
/// <see cref="DefaultMinColumnWidth"/> when resolved, so a table grows horizontally as columns
/// are added or widened instead of being squeezed into the page. Stored <c>columnWidths</c>
/// arrays are pixel widths; legacy normalized ratio arrays from earlier documents (positive
/// values summing to one) are converted to pixel widths on read without touching the source
/// node, and malformed lists fall back to equal default widths.
/// </summary>
public static class TableColumnSizing
{
    /// <summary>Default intrinsic width in DIP of one table column.</summary>
    public const double DefaultColumnWidth = 220d;

    /// <summary>Default minimum width in DIP that a table column may be resized to.</summary>
    public const double DefaultMinColumnWidth = 120d;

    private const string LegacyColumnWidthsKey = "column_widths";
    private const double RatioEpsilon = 1e-6;

    /// <summary>
    /// Resolves the effective pixel column widths of <paramref name="table"/> for
    /// <paramref name="columnCount"/> columns. Canonical <c>columnWidths</c> wins over legacy
    /// <c>column_widths</c>; valid stored arrays are read as pixel widths after converting
    /// legacy normalized ratio arrays, and missing, malformed or mismatched arrays fall back to
    /// equal default widths. Every result is clamped to the effective minimum column width.
    /// </summary>
    public static IReadOnlyList<double> ResolveWidths(Node? table, int columnCount)
    {
        if (columnCount <= 0)
        {
            return Array.Empty<double>();
        }

        var defaultWidth = ResolveDefaultWidth(table);
        var minWidth = ResolveMinimumWidth(table);
        var widths = TryGetStoredWidths(table?.Attributes, columnCount, defaultWidth, out var stored)
            ? stored
            : CreateDefaultWidths(columnCount, defaultWidth);
        for (var i = 0; i < widths.Length; i++)
        {
            widths[i] = ClampWidth(widths[i], minWidth);
        }

        return Array.AsReadOnly(widths);
    }

    /// <summary>
    /// Reads stored pixel widths from canonical <c>columnWidths</c> (then legacy
    /// <c>column_widths</c>) when the list matches <paramref name="columnCount"/> and contains
    /// positive finite numbers. Legacy normalized ratio arrays (all values at most one and
    /// summing to one) are converted to pixel widths using the table's default width. Returns
    /// false without throwing when no usable stored list exists.
    /// </summary>
    public static bool TryGetStoredWidths(
        Attributes? attributes,
        int columnCount,
        out double[] widths)
    {
        return TryGetStoredWidths(attributes, columnCount, DefaultColumnWidth, out widths);
    }

    /// <summary>
    /// Overload with an explicit pixel default width used when converting legacy ratio arrays.
    /// </summary>
    public static bool TryGetStoredWidths(
        Attributes? attributes,
        int columnCount,
        double defaultWidth,
        out double[] widths)
    {
        widths = Array.Empty<double>();
        if (attributes is null || columnCount <= 0)
        {
            return false;
        }

        if (TryGetStoredWidths(attributes, AttributeKeys.ColumnWidths, columnCount, defaultWidth, out widths))
        {
            return true;
        }

        return TryGetStoredWidths(attributes, LegacyColumnWidthsKey, columnCount, defaultWidth, out widths);
    }

    /// <summary>Builds <paramref name="count"/> equal default widths.</summary>
    public static double[] CreateDefaultWidths(int count, double defaultWidth = DefaultColumnWidth)
    {
        if (count <= 0)
        {
            return Array.Empty<double>();
        }

        var sanitized = SanitizePositive(defaultWidth, DefaultColumnWidth);
        var widths = new double[count];
        Array.Fill(widths, sanitized);
        return widths;
    }

    /// <summary>Reads the table's valid positive <c>colDefaultWidth</c>, or the default.</summary>
    public static double ResolveDefaultWidth(Node? table)
    {
        if (table is not null &&
            table.Attributes.TryGetValue(AttributeKeys.ColDefaultWidth, out var value) &&
            value is not null &&
            value.TryGetDouble(out var stored) &&
            double.IsFinite(stored) &&
            stored > 0d)
        {
            return stored;
        }

        return DefaultColumnWidth;
    }

    /// <summary>Reads the table's valid positive <c>colMinimumWidth</c>, or the default.</summary>
    public static double ResolveMinimumWidth(Node? table)
    {
        if (table is not null &&
            table.Attributes.TryGetValue(AttributeKeys.ColMinimumWidth, out var value) &&
            value is not null &&
            value.TryGetDouble(out var stored) &&
            double.IsFinite(stored) &&
            stored > 0d)
        {
            return stored;
        }

        return DefaultMinColumnWidth;
    }

    /// <summary>
    /// Validates and clamps requested pixel widths for storage. Returns false when the list is
    /// null, empty or contains a non-finite or non-positive value.
    /// </summary>
    public static bool TryClampForStorage(
        IReadOnlyList<double>? widths,
        double minWidth,
        out double[] clamped)
    {
        clamped = Array.Empty<double>();
        if (widths is null || widths.Count == 0)
        {
            return false;
        }

        var sanitizedMin = SanitizePositive(minWidth, DefaultMinColumnWidth);
        var result = new double[widths.Count];
        for (var i = 0; i < widths.Count; i++)
        {
            var width = widths[i];
            if (!double.IsFinite(width) || width <= 0d)
            {
                return false;
            }

            result[i] = ClampWidth(width, sanitizedMin);
        }

        clamped = result;
        return true;
    }

    /// <summary>Clamps a single width to the minimum column width.</summary>
    public static double ClampWidth(double width, double minWidth)
    {
        var sanitizedMin = SanitizePositive(minWidth, DefaultMinColumnWidth);
        if (!double.IsFinite(width) || width <= 0d)
        {
            return sanitizedMin;
        }

        return Math.Max(width, sanitizedMin);
    }

    /// <summary>
    /// Resolves pixel column widths for rendering from the table's intrinsic desired widths
    /// and the width available to the grid. When the intrinsic total (sum of columns plus
    /// <paramref name="gap"/> between columns) is narrower than
    /// <paramref name="availableWidth"/>, the surplus is distributed proportionally to the
    /// intrinsic widths so the grid fills the available width while every column stays at
    /// least <paramref name="minWidth"/> wide. When the intrinsic total already meets or
    /// exceeds the available width, the intrinsic widths are returned unchanged so the
    /// enclosing horizontal scroller handles overflow. Invalid widths fall back to
    /// <see cref="DefaultColumnWidth"/>; non-finite or non-positive available widths leave
    /// the grid at its intrinsic width and non-positive gaps are treated as zero.
    /// </summary>
    public static double[] ResolveDisplayWidths(
        IReadOnlyList<double>? intrinsicWidths,
        double availableWidth,
        double gap,
        double minWidth = DefaultMinColumnWidth)
    {
        if (intrinsicWidths is null || intrinsicWidths.Count == 0)
        {
            return Array.Empty<double>();
        }

        var sanitizedMin = SanitizePositive(minWidth, DefaultMinColumnWidth);
        var sanitizedGap = double.IsFinite(gap) && gap > 0d ? gap : 0d;
        var count = intrinsicWidths.Count;
        var widths = new double[count];
        var sum = 0d;
        for (var i = 0; i < count; i++)
        {
            var width = intrinsicWidths[i];
            if (!double.IsFinite(width) || width <= 0d)
            {
                width = DefaultColumnWidth;
            }

            width = Math.Max(width, sanitizedMin);
            widths[i] = width;
            sum += width;
        }

        if (!double.IsFinite(availableWidth) || availableWidth <= 0d || sum <= 0d)
        {
            return widths;
        }

        var totalGap = sanitizedGap * Math.Max(0, count - 1);
        var intrinsicTotal = sum + totalGap;
        if (intrinsicTotal >= availableWidth)
        {
            return widths;
        }

        var contentWidth = availableWidth - totalGap;
        if (!double.IsFinite(contentWidth) || contentWidth <= sum)
        {
            return widths;
        }

        for (var i = 0; i < count; i++)
        {
            widths[i] = widths[i] * contentWidth / sum;
        }

        return widths;
    }

    private static bool TryGetStoredWidths(
        Attributes attributes,
        string key,
        int columnCount,
        double defaultWidth,
        out double[] widths)
    {
        widths = Array.Empty<double>();
        if (!attributes.TryGetValue(key, out var node) ||
            node is not { IsList: true } list ||
            list.Count != columnCount)
        {
            return false;
        }

        var raw = new double[columnCount];
        var sum = 0d;
        var isLegacyRatio = true;
        for (var i = 0; i < columnCount; i++)
        {
            if (!TableLayout.TryReadNumber(list[i], out var value) ||
                !double.IsFinite(value) ||
                value <= 0d)
            {
                return false;
            }

            raw[i] = value;
            sum += value;
            if (value > 1d + RatioEpsilon)
            {
                isLegacyRatio = false;
            }
        }

        if (isLegacyRatio && Math.Abs(sum - 1d) <= RatioEpsilon)
        {
            var total = columnCount * SanitizePositive(defaultWidth, DefaultColumnWidth);
            for (var i = 0; i < columnCount; i++)
            {
                var converted = raw[i] * total;
                if (!double.IsFinite(converted) || converted <= 0d)
                {
                    return false;
                }

                raw[i] = converted;
            }
        }

        widths = raw;
        return true;
    }

    private static double SanitizePositive(double value, double fallback)
    {
        return double.IsFinite(value) && value > 0d ? value : fallback;
    }
}

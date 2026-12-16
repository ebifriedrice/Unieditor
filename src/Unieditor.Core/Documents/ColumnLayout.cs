using System.Text.Json.Nodes;

namespace Unieditor.Core.Documents;

/// <summary>
/// Resolves the effective proportional widths of a <c>column_list</c> node. Each
/// <c>column</c> child may carry a positive numeric <c>width</c> attribute; when every child
/// has one and the list holds at least two columns the values are normalized to sum to one.
/// Missing, partial, non-positive, non-numeric or non-finite widths fall back to equal shares.
/// </summary>
public static class ColumnLayout
{
    /// <summary>
    /// Absolute tolerance used when comparing two normalized ratio lists.
    /// </summary>
    public const double RatioTolerance = 1e-9;

    /// <summary>
    /// Returns the effective column ratios for <paramref name="columnList"/>. A valid list of
    /// stored widths on every column child is normalized; otherwise the result is equal shares
    /// (<c>1 / count</c>). An empty or null list yields an empty result and never throws.
    /// </summary>
    public static IReadOnlyList<double> ResolveWidths(Node? columnList)
    {
        if (columnList is null || columnList.Children.Count == 0)
        {
            return Array.Empty<double>();
        }

        var count = columnList.Children.Count;
        if (count >= 2 &&
            string.Equals(columnList.Type, BlockTypes.ColumnList, StringComparison.Ordinal))
        {
            var stored = new double[count];
            var valid = true;
            for (var i = 0; i < count; i++)
            {
                var child = columnList.Children[i];
                if (!string.Equals(child.Type, BlockTypes.Column, StringComparison.Ordinal) ||
                    !TryGetStoredWidth(child, out stored[i]))
                {
                    valid = false;
                    break;
                }
            }

            if (valid && TryNormalizeWidths(stored, out var normalized))
            {
                return normalized;
            }
        }

        return EqualWidths(count);
    }

    /// <summary>
    /// Reads the positive finite numeric <c>width</c> attribute of a column node. Missing,
    /// string, boolean, zero, negative and non-finite values return false.
    /// </summary>
    public static bool TryGetStoredWidth(Node? column, out double width)
    {
        width = 0d;
        if (column is null ||
            !column.Attributes.TryGetValue(AttributeKeys.ColumnWidth, out var value) ||
            !TryReadNumber(value, out var parsed) ||
            !double.IsFinite(parsed) ||
            parsed <= 0d)
        {
            return false;
        }

        width = parsed;
        return true;
    }

    /// <summary>
    /// Validates positive finite width values and normalizes them in place into a new array
    /// summing to approximately one. Returns false without throwing when the list is null,
    /// empty or contains a non-finite or non-positive value.
    /// </summary>
    public static bool TryNormalizeWidths(IReadOnlyList<double>? widths, out double[] normalized)
    {
        normalized = Array.Empty<double>();
        if (widths is null || widths.Count == 0)
        {
            return false;
        }

        var sum = 0d;
        for (var i = 0; i < widths.Count; i++)
        {
            var width = widths[i];
            if (!double.IsFinite(width) || width <= 0d)
            {
                return false;
            }

            sum += width;
        }

        if (double.IsFinite(sum) && sum > 0d)
        {
            return Divide(widths, sum, out normalized);
        }

        var max = 0d;
        for (var i = 0; i < widths.Count; i++)
        {
            max = Math.Max(max, widths[i]);
        }

        if (!double.IsFinite(max) || max <= 0d)
        {
            return false;
        }

        var scaled = new double[widths.Count];
        var scaledSum = 0d;
        for (var i = 0; i < widths.Count; i++)
        {
            var value = widths[i] / max;
            if (!double.IsFinite(value) || value <= 0d)
            {
                return false;
            }

            scaled[i] = value;
            scaledSum += value;
        }

        if (!double.IsFinite(scaledSum) || scaledSum <= 0d)
        {
            return false;
        }

        return Divide(scaled, scaledSum, out normalized);
    }

    /// <summary>
    /// Returns whether two ratio lists have the same length and agree element by element
    /// within <paramref name="tolerance"/>.
    /// </summary>
    public static bool WidthsAreEquivalent(
        IReadOnlyList<double>? left,
        IReadOnlyList<double>? right,
        double tolerance = RatioTolerance)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is null || right is null || left.Count != right.Count)
        {
            return false;
        }

        for (var i = 0; i < left.Count; i++)
        {
            if (!double.IsFinite(left[i]) ||
                !double.IsFinite(right[i]) ||
                Math.Abs(left[i] - right[i]) > tolerance)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Builds an array of <paramref name="count"/> equal shares summing to one.
    /// </summary>
    public static double[] EqualWidths(int count)
    {
        if (count <= 0)
        {
            return Array.Empty<double>();
        }

        var result = new double[count];
        var share = 1d / count;
        for (var i = 0; i < count; i++)
        {
            result[i] = share;
        }

        return result;
    }

    private static bool Divide(IReadOnlyList<double> widths, double divisor, out double[] normalized)
    {
        normalized = new double[widths.Count];
        for (var i = 0; i < widths.Count; i++)
        {
            var ratio = widths[i] / divisor;
            if (!double.IsFinite(ratio) || ratio <= 0d)
            {
                normalized = Array.Empty<double>();
                return false;
            }

            normalized[i] = ratio;
        }

        return true;
    }

    private static bool TryReadNumber(JsonNode? node, out double value)
    {
        value = 0d;
        if (node is not JsonValue jsonValue)
        {
            return false;
        }

        if (jsonValue.TryGetValue<double>(out var doubleValue))
        {
            value = doubleValue;
            return true;
        }

        if (jsonValue.TryGetValue<float>(out var floatValue))
        {
            value = floatValue;
            return true;
        }

        if (jsonValue.TryGetValue<int>(out var intValue))
        {
            value = intValue;
            return true;
        }

        if (jsonValue.TryGetValue<long>(out var longValue))
        {
            value = longValue;
            return true;
        }

        if (jsonValue.TryGetValue<decimal>(out var decimalValue))
        {
            value = (double)decimalValue;
            return true;
        }

        if (jsonValue.TryGetValue<short>(out var shortValue))
        {
            value = shortValue;
            return true;
        }

        if (jsonValue.TryGetValue<byte>(out var byteValue))
        {
            value = byteValue;
            return true;
        }

        return false;
    }
}

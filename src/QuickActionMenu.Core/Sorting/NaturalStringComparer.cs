namespace QuickActionMenu.Core.Sorting;

/// <summary>
/// Case-insensitive, culture-invariant natural ordering: runs of ASCII digits compare by numeric value and
/// sort before non-digit characters, so <c>1, 2, 10, A, B</c> (spec QAM-009).
/// </summary>
/// <remarks>
/// Text compares by upper-invariant UTF-16 code unit rather than by locale collation, so results are identical
/// on every machine sharing a configuration. Accented letters therefore sort after unaccented ones; locale-aware
/// sorting is a possible future option. Equal strings that differ only by leading zeros or case are ordered
/// deterministically (fewer leading zeros first, then ordinal).
/// </remarks>
public sealed class NaturalStringComparer : IComparer<string?>
{
    public static NaturalStringComparer Instance { get; } = new();

    private NaturalStringComparer()
    {
    }

    public int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y))
        {
            return 0;
        }

        if (x is null)
        {
            return -1;
        }

        if (y is null)
        {
            return 1;
        }

        var leadingZeroTieBreak = 0;
        int i = 0, j = 0;

        while (i < x.Length && j < y.Length)
        {
            var xIsDigit = char.IsAsciiDigit(x[i]);
            var yIsDigit = char.IsAsciiDigit(y[j]);

            if (xIsDigit && yIsDigit)
            {
                var result = CompareDigitRuns(x, ref i, y, ref j, ref leadingZeroTieBreak);
                if (result != 0)
                {
                    return result;
                }

                continue;
            }

            if (xIsDigit != yIsDigit)
            {
                return xIsDigit ? -1 : 1;
            }

            var cx = char.ToUpperInvariant(x[i]);
            var cy = char.ToUpperInvariant(y[j]);
            if (cx != cy)
            {
                return cx.CompareTo(cy);
            }

            i++;
            j++;
        }

        var remaining = (x.Length - i).CompareTo(y.Length - j);
        if (remaining != 0)
        {
            return remaining;
        }

        return leadingZeroTieBreak != 0 ? leadingZeroTieBreak : string.CompareOrdinal(x, y);
    }

    private static int CompareDigitRuns(string x, ref int i, string y, ref int j, ref int leadingZeroTieBreak)
    {
        var xStart = i;
        var yStart = j;

        while (i < x.Length && x[i] == '0')
        {
            i++;
        }

        while (j < y.Length && y[j] == '0')
        {
            j++;
        }

        var xZeros = i - xStart;
        var yZeros = j - yStart;

        var xSignificantStart = i;
        var ySignificantStart = j;

        while (i < x.Length && char.IsAsciiDigit(x[i]))
        {
            i++;
        }

        while (j < y.Length && char.IsAsciiDigit(y[j]))
        {
            j++;
        }

        var xSignificant = x.AsSpan(xSignificantStart, i - xSignificantStart);
        var ySignificant = y.AsSpan(ySignificantStart, j - ySignificantStart);

        // More significant digits means a larger number; equal length compares digit by digit.
        var result = xSignificant.Length.CompareTo(ySignificant.Length);
        if (result == 0)
        {
            result = xSignificant.SequenceCompareTo(ySignificant);
        }

        if (result == 0 && leadingZeroTieBreak == 0)
        {
            leadingZeroTieBreak = xZeros.CompareTo(yZeros);
        }

        return result;
    }
}

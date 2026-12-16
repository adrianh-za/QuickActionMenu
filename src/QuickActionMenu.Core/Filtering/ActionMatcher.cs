using QuickActionMenu.Core.Actions;

namespace QuickActionMenu.Core.Filtering;

/// <summary>
/// Match categories, from best to worst (spec QAM-010).
/// </summary>
public enum MatchKind
{
    Exact = 0,
    Prefix = 1,
    Substring = 2,
    Fuzzy = 3,
}

/// <summary>
/// The result of matching a query against a name.
/// </summary>
/// <param name="Kind">Match category.</param>
/// <param name="Score">Fuzzy quality score (higher is better); zero for non-fuzzy kinds.</param>
public readonly record struct MatchResult(MatchKind Kind, int Score) : IComparable<MatchResult>
{
    /// <summary>Orders better matches first: by kind, then by descending score.</summary>
    public int CompareTo(MatchResult other)
    {
        var result = Kind.CompareTo(other.Kind);
        return result != 0 ? result : other.Score.CompareTo(Score);
    }

    public static bool operator <(MatchResult left, MatchResult right) => left.CompareTo(right) < 0;

    public static bool operator >(MatchResult left, MatchResult right) => left.CompareTo(right) > 0;

    public static bool operator <=(MatchResult left, MatchResult right) => left.CompareTo(right) <= 0;

    public static bool operator >=(MatchResult left, MatchResult right) => left.CompareTo(right) >= 0;
}

/// <summary>
/// Case-insensitive matching of a filter query against action names (spec QAM-010).
/// </summary>
/// <remarks>
/// Fuzzy matching is an ordered subsequence search with bonuses for word-boundary and contiguous characters
/// and a capped penalty for gaps. A minimum score rejects scattered, unrelated subsequences.
/// </remarks>
public static class ActionMatcher
{
    private const int CharacterScore = 1;
    private const int ContiguousBonus = 5;
    private const int BoundaryBonus = 8;
    private const int MaxGapPenalty = 3;
    private const int MinimumScorePerQueryCharacter = 2;

    /// <summary>
    /// Matches an action's original name, effective name and aliases, returning the best result, or
    /// <see langword="null"/> when none matches. The query is trimmed; an empty query matches nothing.
    /// </summary>
    public static MatchResult? Match(ActionDefinition action, string query, bool fuzzyEnabled = true)
    {
        ArgumentNullException.ThrowIfNull(action);

        var best = Match(action.OriginalName, query, fuzzyEnabled);
        if (!ReferenceEquals(action.EffectiveName, action.OriginalName))
        {
            best = Better(best, Match(action.EffectiveName, query, fuzzyEnabled));
        }

        if (!action.Aliases.IsDefault)
        {
            foreach (var alias in action.Aliases)
            {
                best = Better(best, Match(alias, query, fuzzyEnabled));
            }
        }

        return best;

        static MatchResult? Better(MatchResult? x, MatchResult? y) => (x, y) switch
        {
            (null, _) => y,
            (_, null) => x,
            ({ } a, { } b) => a <= b ? a : b,
        };
    }

    /// <summary>
    /// Matches a single name. Returns <see langword="null"/> when there is no acceptable match.
    /// </summary>
    public static MatchResult? Match(string name, string query, bool fuzzyEnabled = true)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(query);

        var needle = query.AsSpan().Trim();
        var haystack = name.AsSpan().Trim();
        if (needle.IsEmpty || haystack.IsEmpty)
        {
            return null;
        }

        if (haystack.Equals(needle, StringComparison.OrdinalIgnoreCase))
        {
            return new MatchResult(MatchKind.Exact, 0);
        }

        if (haystack.StartsWith(needle, StringComparison.OrdinalIgnoreCase))
        {
            return new MatchResult(MatchKind.Prefix, 0);
        }

        if (haystack.Contains(needle, StringComparison.OrdinalIgnoreCase))
        {
            return new MatchResult(MatchKind.Substring, 0);
        }

        if (!fuzzyEnabled)
        {
            return null;
        }

        var score = FuzzyScore(haystack, needle);
        return score >= needle.Length * MinimumScorePerQueryCharacter ? new MatchResult(MatchKind.Fuzzy, score) : null;
    }

    /// <summary>
    /// Best-scoring alignment of the query as an ordered subsequence of the name, or <see cref="int.MinValue"/>
    /// when the query is not a subsequence.
    /// </summary>
    /// <remarks>
    /// Dynamic programme over (query character, name position). Because the gap penalty is capped, every gap of
    /// <see cref="MaxGapPenalty"/> or more costs the same, so a running maximum keeps this O(query × name).
    /// </remarks>
    private static int FuzzyScore(ReadOnlySpan<char> haystack, ReadOnlySpan<char> needle)
    {
        const int none = int.MinValue;
        var previous = new int[haystack.Length];
        var current = new int[haystack.Length];

        for (var pos = 0; pos < haystack.Length; pos++)
        {
            previous[pos] = CharEquals(haystack[pos], needle[0]) ? PositionScore(haystack, pos) : none;
        }

        for (var n = 1; n < needle.Length; n++)
        {
            var bestDistant = none; // Best previous score at least MaxGapPenalty + 1 positions back.

            for (var pos = 0; pos < haystack.Length; pos++)
            {
                var distant = pos - MaxGapPenalty - 1;
                if (distant >= 0)
                {
                    bestDistant = Math.Max(bestDistant, previous[distant]);
                }

                current[pos] = none;
                if (!CharEquals(haystack[pos], needle[n]))
                {
                    continue;
                }

                var best = Add(bestDistant, -MaxGapPenalty);
                for (var gap = 0; gap < MaxGapPenalty && pos - gap - 1 >= 0; gap++)
                {
                    var adjustment = gap == 0 ? ContiguousBonus : -gap;
                    best = Math.Max(best, Add(previous[pos - gap - 1], adjustment));
                }

                current[pos] = Add(best, PositionScore(haystack, pos));
            }

            (previous, current) = (current, previous);
        }

        var result = none;
        foreach (var score in previous)
        {
            result = Math.Max(result, score);
        }

        return result;

        static int Add(int score, int delta) => score == none ? none : score + delta;
    }

    private static bool CharEquals(char a, char b) => char.ToUpperInvariant(a) == char.ToUpperInvariant(b);

    private static int PositionScore(ReadOnlySpan<char> text, int index) =>
        CharacterScore + (IsBoundary(text, index) ? BoundaryBonus : 0);

    /// <summary>
    /// Start of the name, after a separator, a lower-to-upper case change or a letter/digit transition.
    /// </summary>
    private static bool IsBoundary(ReadOnlySpan<char> text, int index)
    {
        if (index == 0)
        {
            return true;
        }

        var previous = text[index - 1];
        var current = text[index];

        if (!char.IsLetterOrDigit(previous))
        {
            return char.IsLetterOrDigit(current);
        }

        return (char.IsLower(previous) && char.IsUpper(current))
            || (char.IsLetter(previous) && char.IsDigit(current))
            || (char.IsDigit(previous) && char.IsLetter(current));
    }
}

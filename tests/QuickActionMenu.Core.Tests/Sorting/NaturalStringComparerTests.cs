using QuickActionMenu.Core.Sorting;

namespace QuickActionMenu.Core.Tests.Sorting;

public sealed class NaturalStringComparerTests
{
    private static string[] Sorted(params string[] values) => [.. values.Order(NaturalStringComparer.Instance)];

    [Fact]
    public void Compare_NumbersAndLetters_NumbersFirstInNumericOrder()
    {
        Assert.Equal(["1", "2", "10", "A", "B"], Sorted("B", "10", "A", "2", "1"));
    }

    [Fact]
    public void Compare_EmbeddedNumbers_ComparedNumerically()
    {
        Assert.Equal(["Item 2", "Item 9", "Item 10", "Item 100"], Sorted("Item 100", "Item 10", "Item 9", "Item 2"));
    }

    [Fact]
    public void Compare_MixedCase_IgnoresCase()
    {
        Assert.Equal(["apple", "Banana", "cherry"], Sorted("cherry", "Banana", "apple"));
    }

    [Fact]
    public void Compare_LeadingZeros_EqualValueOrdersByZeroCountDeterministically()
    {
        Assert.Equal(["1", "01", "001", "2"], Sorted("001", "2", "01", "1"));
    }

    [Fact]
    public void Compare_LeadingZerosPrefixedNames_SortByValue()
    {
        Assert.Equal(["01 - Rider", "02 - Docker", "10 - GitHub"], Sorted("10 - GitHub", "02 - Docker", "01 - Rider"));
    }

    [Fact]
    public void Compare_DigitVersusPunctuation_DigitFirst()
    {
        Assert.True(NaturalStringComparer.Instance.Compare("a1", "a-") < 0);
    }

    [Fact]
    public void Compare_PrefixOfOther_ShorterFirst()
    {
        Assert.True(NaturalStringComparer.Instance.Compare("Rider", "Rider 2") < 0);
    }

    [Fact]
    public void Compare_DifferOnlyByCase_DeterministicOrdinalTieBreak()
    {
        var comparer = NaturalStringComparer.Instance;
        Assert.True(comparer.Compare("ABC", "abc") < 0);
        Assert.True(comparer.Compare("abc", "ABC") > 0);
    }

    [Fact]
    public void Compare_VeryLongNumbers_DoNotOverflow()
    {
        Assert.True(NaturalStringComparer.Instance.Compare("99999999999999999999", "100000000000000000000") < 0);
    }

    [Theory]
    [InlineData(null, null, 0)]
    [InlineData(null, "a", -1)]
    [InlineData("a", null, 1)]
    [InlineData("", "a", -1)]
    [InlineData("same", "same", 0)]
    public void Compare_EdgeCases_ExpectedSign(string? x, string? y, int expectedSign)
    {
        Assert.Equal(expectedSign, Math.Sign(NaturalStringComparer.Instance.Compare(x, y)));
    }
}

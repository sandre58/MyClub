// -----------------------------------------------------------------------
// <copyright file="BracketPairKeyComparerTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

public sealed class BracketPairKeyComparerTests
{
    [Theory]
    [InlineData("P2", "P10", -1)]
    [InlineData("P10", "P2", 1)]
    [InlineData("P9", "P10", -1)]
    [InlineData("P10", "P11", -1)]
    [InlineData("P10", "P10", 0)]
    public void Compare_orders_numeric_suffix_segments(string left, string right, int expectedSign)
    {
        Math.Sign(BracketPairKeyComparer.Compare(left, right)).Should().Be(expectedSign);
        Math.Sign(BracketPairKeyComparer.Comparer.Compare(left, right)).Should().Be(expectedSign);
    }

    [Fact]
    public void Compare_orders_P1_through_P128()
    {
        var keys = Enumerable.Range(1, 128).Select(i => $"P{i}").ToArray();
        var shuffled = keys.OrderBy(_ => Guid.NewGuid()).ToArray();

        var sorted = shuffled.OrderBy(key => key, BracketPairKeyComparer.Comparer).ToArray();

        sorted.Should().Equal(keys);
    }

    [Fact]
    public void Compare_treats_keys_without_digits_as_ordinal_segments()
    {
        BracketPairKeyComparer.Compare("ALPHA", "BETA").Should().BeNegative();
        BracketPairKeyComparer.Compare("BETA", "ALPHA").Should().BePositive();
        BracketPairKeyComparer.Compare("SAME", "SAME").Should().Be(0);
    }

    [Fact]
    public void Compare_distinguishes_different_prefixes_before_numeric_runs()
    {
        BracketPairKeyComparer.Compare("PF-P1", "PF-P2").Should().BeNegative();
        BracketPairKeyComparer.Compare("PF-P2", "PF-P10").Should().BeNegative();
        BracketPairKeyComparer.Compare("T2-P1", "PF-P1").Should().NotBe(0);
    }

    [Fact]
    public void Compare_uses_ordinal_tiebreak_inside_non_digit_segments()
    {
        BracketPairKeyComparer.Compare("P-A", "P-B").Should().BeNegative();
    }

    [Fact]
    public void Compare_distinguishes_equal_numeric_runs_with_different_leading_zeros()
    {
        BracketPairKeyComparer.Compare("A01B", "A1B0").Should().NotBe(0);
        BracketPairKeyComparer.Compare("P0001", "P1").Should().NotBe(0);
    }

    [Fact]
    public void Compare_returns_zero_only_for_identical_strings()
    {
        BracketPairKeyComparer.Compare("P10", "P10").Should().Be(0);
        BracketPairKeyComparer.Compare("P010", "P10").Should().NotBe(0);
    }

    [Fact]
    public void Compare_orders_large_digit_runs_without_overflow()
    {
        var fiftyNines = new string('9', 50);
        var oneAndFortyNineZeros = "1" + new string('0', 49);
        BracketPairKeyComparer.Compare($"N{fiftyNines}", $"N{oneAndFortyNineZeros}").Should().BePositive();
    }

    [Fact]
    public void Compare_is_case_sensitive_for_letter_segments()
    {
        BracketPairKeyComparer.Compare("p1", "P1").Should().NotBe(0);
    }

    [Fact]
    public void Compare_treats_only_ascii_digits_as_numeric_runs()
    {
        const string fullwidthDigitOne = "P\uFF11";
        BracketPairKeyComparer.Compare("P1", fullwidthDigitOne).Should().NotBe(0);
        BracketPairKeyComparer.Compare("P2", fullwidthDigitOne).Should().NotBe(0);
        BracketPairKeyComparer.Compare("P9", "P10").Should().BeNegative();
        BracketPairKeyComparer.Compare("P10", "P\u0662").Should().BeNegative();
        BracketPairKeyComparer.Compare("P\uFF12", "P10").Should().BePositive();
    }

    [Fact]
    public void Compare_handles_null_pair_keys()
    {
        BracketPairKeyComparer.Compare(null, "P1").Should().BeNegative();
        BracketPairKeyComparer.Compare("P1", null).Should().BePositive();
        BracketPairKeyComparer.Compare(null, null).Should().Be(0);
    }
}

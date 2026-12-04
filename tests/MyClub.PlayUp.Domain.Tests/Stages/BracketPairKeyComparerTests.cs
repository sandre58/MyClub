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
}

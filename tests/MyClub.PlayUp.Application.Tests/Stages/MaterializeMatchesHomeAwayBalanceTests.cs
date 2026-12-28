// -----------------------------------------------------------------------
// <copyright file="MaterializeMatchesHomeAwayBalanceTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

/// <summary>
/// Fresh single round-robin packing balances home and away and stays independent of entry order.
/// </summary>
public sealed class MaterializeMatchesHomeAwayBalanceTests
{
    public static TheoryData<int, int[]> ExpectedHomeCounts =>
        new()
        {
            { 2, [1, 0] },
            { 3, [1, 1, 1] },
            { 4, [2, 1, 2, 1] },
            { 5, [2, 2, 2, 2, 2] },
            { 6, [3, 2, 3, 2, 3, 2] },
            { 7, [3, 3, 3, 3, 3, 3, 3] },
            { 8, [4, 3, 4, 3, 4, 3, 4, 3] },
            { 9, [4, 4, 4, 4, 4, 4, 4, 4, 4] },
            { 10, [5, 4, 5, 4, 5, 4, 5, 4, 5, 4] },
            { 11, [5, 5, 5, 5, 5, 5, 5, 5, 5, 5, 5] },
            { 12, [6, 5, 6, 5, 6, 5, 6, 5, 6, 5, 6, 5] }
        };

    [Theory]
    [MemberData(nameof(ExpectedHomeCounts))]
    public void Single_round_robin_home_counts_match_the_circle_orientation(int teamCount, int[] expectedHome)
    {
        var entries = FixedIds(teamCount);
        var rounds = MaterializeMatches.BuildRoundRobinRounds(entries, MatchGenerationFormat.SingleRoundRobin);

        AssertPackedOnce(rounds, entries);
        var home = entries.Select(id => rounds.SelectMany(round => round).Count(pair => pair.Home.Equals(id))).ToArray();
        home.Should().Equal(expectedHome);
        (home.Max() - home.Min()).Should().BeLessThanOrEqualTo(1);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    public void Single_round_robin_is_deterministic_and_invariant_to_entry_order(int teamCount)
    {
        var entries = FixedIds(teamCount);
        var canonical = Signature(
            MaterializeMatches.BuildRoundRobinRounds(entries, MatchGenerationFormat.SingleRoundRobin));
        var reversed = Signature(
            MaterializeMatches.BuildRoundRobinRounds([.. entries.Reverse()], MatchGenerationFormat.SingleRoundRobin));
        var again = Signature(
            MaterializeMatches.BuildRoundRobinRounds(entries, MatchGenerationFormat.SingleRoundRobin));

        reversed.Should().Equal(canonical);
        again.Should().Equal(canonical);
    }

    [Fact]
    public void Groups_single_round_robin_balances_home_and_away_inside_each_group()
    {
        var group = FixedIds(5);
        var rounds = MaterializeMatches.BuildRoundRobinRounds(group, MatchGenerationFormat.SingleRoundRobin);
        AssertPackedOnce(rounds, group);
        var home = group.Select(id => rounds.SelectMany(round => round).Count(pair => pair.Home.Equals(id))).ToArray();
        (home.Max() - home.Min()).Should().BeLessThanOrEqualTo(1);
    }

    private static EntryId[] FixedIds(int teamCount) =>
    [
        .. Enumerable.Range(1, teamCount)
            .Select(index => new EntryId(Guid.Parse($"00000000-0000-0000-0000-{index:D12}")))
    ];

    private static void AssertPackedOnce(
        IReadOnlyList<IReadOnlyList<(EntryId Home, EntryId Away)>> rounds,
        EntryId[] entries)
    {
        var pairs = rounds.SelectMany(round => round).ToList();
        pairs.Should().HaveCount(entries.Length * (entries.Length - 1) / 2);
        pairs
            .Select(pair => pair.Home.Value.CompareTo(pair.Away.Value) <= 0
                ? (pair.Home, pair.Away)
                : (pair.Away, pair.Home))
            .Should()
            .OnlyHaveUniqueItems();

        foreach (var round in rounds)
        {
            var seen = new HashSet<EntryId>();
            foreach (var (home, away) in round)
            {
                seen.Add(home).Should().BeTrue();
                seen.Add(away).Should().BeTrue();
            }
        }
    }

    private static List<string> Signature(
        IReadOnlyList<IReadOnlyList<(EntryId Home, EntryId Away)>> rounds) =>
    [
        .. rounds.SelectMany((round, roundIndex) =>
            round.Select(pair => $"{roundIndex}:{pair.Home.Value:N}>{pair.Away.Value:N}"))
    ];
}

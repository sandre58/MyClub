// -----------------------------------------------------------------------
// <copyright file="SwissDrawGoldenPairingTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class SwissDrawGoldenPairingTests
{
    [Fact]
    public void Golden_seed_produces_documented_pairings_and_home_first_rule()
    {
        var pairing = SwissDrawGoldenPairingFixture.GenerateGoldenPairing();
        pairing.IsSuccess.Should().BeTrue();
        pairing.Pairings.Should().HaveCount(2);

        // Seed 424242 on entries aa01–aa04 (photographed order). Shuffled order and pairs are fixed by the algorithm.
        pairing.Pairings[0].HomeEntryId.Should().Be(SwissDrawGoldenPairingFixture.Entry3);
        pairing.Pairings[0].AwayEntryId.Should().Be(SwissDrawGoldenPairingFixture.Entry4);
        pairing.Pairings[1].HomeEntryId.Should().Be(SwissDrawGoldenPairingFixture.Entry1);
        pairing.Pairings[1].AwayEntryId.Should().Be(SwissDrawGoldenPairingFixture.Entry2);
    }

    [Fact]
    public void Random_seeds_spread_home_and_bye_without_systematic_first_entry_bias()
    {
        var entries = new[]
        {
            SwissDrawGoldenPairingFixture.Entry1,
            SwissDrawGoldenPairingFixture.Entry2,
            SwissDrawGoldenPairingFixture.Entry3,
            SwissDrawGoldenPairingFixture.Entry4,
            new EntryId(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa05")),
        };
        var homeCounts = new Dictionary<Guid, int>();
        var byeCounts = new Dictionary<Guid, int>();
        const int seedCount = 500;

        for (var seed = 1; seed <= seedCount; seed++)
        {
            var (cases, _) = SwissDrawGenerator.GenerateRandom(
                entries,
                new SeededRandomSource(seed),
                seed,
                SwissDrawGoldenPairingFixture.GeneratedAt);
            var pairing = SwissDrawGenerator.ToPairingResult(cases);
            pairing.IsSuccess.Should().BeTrue();
            foreach (var match in pairing.Pairings)
            {
                homeCounts[match.HomeEntryId.Value] = homeCounts.GetValueOrDefault(match.HomeEntryId.Value) + 1;
            }

            pairing.ByeEntryId.Should().NotBeNull();
            var bye = pairing.ByeEntryId!.Value.Value;
            byeCounts[bye] = byeCounts.GetValueOrDefault(bye) + 1;
        }

        // No entry is home in every draw; no entry is bye in every draw (5 teams, odd).
        homeCounts.Values.Max().Should().BeLessThan(seedCount * 2);
        homeCounts.Values.Min().Should().BeGreaterThan(0);
        byeCounts.Values.Max().Should().BeLessThan(seedCount);
        byeCounts.Values.Min().Should().BeGreaterThan(0);
    }
}

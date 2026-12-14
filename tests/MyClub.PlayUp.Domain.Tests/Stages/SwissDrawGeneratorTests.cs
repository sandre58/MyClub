// -----------------------------------------------------------------------
// <copyright file="SwissDrawGeneratorTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

public sealed class SwissDrawGeneratorTests
{
    private static readonly DateTimeOffset GeneratedAt = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly EntryId EntryA = new(Guid.Parse("11111111-1111-1111-1111-111111111101"));
    private static readonly EntryId EntryB = new(Guid.Parse("11111111-1111-1111-1111-111111111102"));
    private static readonly EntryId EntryC = new(Guid.Parse("11111111-1111-1111-1111-111111111103"));
    private static readonly EntryId EntryD = new(Guid.Parse("11111111-1111-1111-1111-111111111104"));

    [Fact]
    public void GenerateRandom_with_golden_seed_is_reproducible()
    {
        const int seed = 42;
        var entries = new[] { EntryA, EntryB, EntryC, EntryD };
        var first = SwissDrawGenerator.GenerateRandom(
            entries,
            new TestSeededRandom(seed),
            seed,
            GeneratedAt);
        var second = SwissDrawGenerator.GenerateRandom(
            entries,
            new TestSeededRandom(seed),
            seed,
            GeneratedAt);

        first.Metadata.Origin.Should().Be(SwissDrawOrigin.Random);
        first.Metadata.RandomSeed.Should().Be(seed);
        second.Cases.Select(assignment => assignment.EntryId)
            .Should()
            .Equal(first.Cases.Select(assignment => assignment.EntryId));
        SwissDrawGenerator.ToPairingResult(first.Cases).Pairings.Should().HaveCount(2);
    }

    [Fact]
    public void CreateEmptyManualShell_exposes_all_cases_unassigned()
    {
        var (cases, metadata) = SwissDrawGenerator.CreateEmptyManualShell(4, GeneratedAt);
        metadata.Origin.Should().Be(SwissDrawOrigin.Manual);
        metadata.RandomSeed.Should().BeNull();
        cases.Should().HaveCount(4);
        cases.Should().OnlyContain(assignment => assignment.EntryId == null);
    }

    [SuppressMessage("Security", "CA5394", Justification = "Test-only reproducible shuffle.")]
    private sealed class TestSeededRandom(int seed) : IRandomSource
    {
        private readonly Random _random = new(seed);

        public int NextInt32(int minInclusive, int maxExclusive) => _random.Next(minInclusive, maxExclusive);

        public double NextDouble() => _random.NextDouble();

        public void NextBytes(byte[] buffer) => _random.NextBytes(buffer);
    }
}

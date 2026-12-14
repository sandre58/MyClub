// -----------------------------------------------------------------------
// <copyright file="SwissDrawGoldenPairingFixture.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Tests.Stages;

/// <summary>
/// Fixed seed and entries for Swiss draw golden pairing tests (D9).
/// </summary>
internal static class SwissDrawGoldenPairingFixture
{
    internal const int Seed = 424242;

    internal static readonly DateTimeOffset GeneratedAt =
        new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    internal static readonly EntryId Entry1 =
        new(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa01"));

    internal static readonly EntryId Entry2 =
        new(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa02"));

    internal static readonly EntryId Entry3 =
        new(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa03"));

    internal static readonly EntryId Entry4 =
        new(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa04"));

    internal static SwissPairingResult GenerateGoldenPairing()
    {
        var entries = new[] { Entry1, Entry2, Entry3, Entry4 };
        var (cases, _) = SwissDrawGenerator.GenerateRandom(
            entries,
            new SeededRandomSource(Seed),
            Seed,
            GeneratedAt);
        return SwissDrawGenerator.ToPairingResult(cases);
    }
}

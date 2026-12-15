// -----------------------------------------------------------------------
// <copyright file="SwissEntryRound.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Swiss entry-round cases stored on the stage: slots S1–SN and pairs P1–Pk.
/// </summary>
public static class SwissEntryRound
{
    /// <summary>Minimum team count stored on a Swiss stage.</summary>
    public const int MinimumTeamCount = 2;

    /// <summary>Slot key for a 1-based case number.</summary>
    /// <param name="number">Case number from 1 to N.</param>
    /// <returns>The slot key.</returns>
    public static string SlotKey(int number)
    {
        if (number < 1)
        {
            throw new DomainException(
                "Swiss case numbers start at 1.",
                StageErrorCodes.SlotKeyInvalid);
        }

        return $"S{number}";
    }

    /// <summary>Pair key for a 1-based confrontation number.</summary>
    /// <param name="number">Confrontation number from 1 to floor(N / 2).</param>
    /// <returns>The pair key.</returns>
    public static string PairKey(int number)
    {
        if (number < 1)
        {
            throw new DomainException(
                "Swiss pair numbers start at 1.",
                StageErrorCodes.InvalidConfiguration);
        }

        return $"P{number}";
    }

    /// <summary>Number of confrontations for a team count (floor division).</summary>
    /// <param name="teamCount">Team count N.</param>
    /// <returns>Pair count. The last case is the bye when N is odd.</returns>
    public static int PairCount(int teamCount) => teamCount / 2;
}

/// <summary>
/// Binds one existing fixture to a Swiss entry-round pair.
/// </summary>
/// <param name="FixtureId">Fixture already on the stage.</param>
/// <param name="PairKey">Pair key (P1, P2, …).</param>
public sealed record SwissEntryRoundFixtureLink(FixtureId FixtureId, string PairKey);

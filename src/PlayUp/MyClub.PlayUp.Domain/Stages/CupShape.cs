// -----------------------------------------------------------------------
// <copyright file="CupShape.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Persisted multi-round cup tree definition on a single phase (distinct from mono-round cups without shape).
/// </summary>
public sealed record CupShape(int FirstRoundConfrontations, int RoundCount, bool ThirdPlaceEnabled)
{
    /// <summary>
    /// Gets the sentinel round number used for third-place confrontations (not counted in <see cref="RoundCount"/>).
    /// </summary>
    public const int ThirdPlaceRoundNumber = 0;

    /// <summary>Gets the minimum confrontations at tour 1.</summary>
    public const int MinFirstRoundConfrontations = 1;

    /// <summary>Gets the maximum confrontations at tour 1.</summary>
    public const int MaxFirstRoundConfrontations = 32;

    /// <summary>
    /// Builds a validated cup shape.
    /// </summary>
    public static CupShape Create(int firstRoundConfrontations, int roundCount, bool thirdPlaceEnabled)
    {
        if (firstRoundConfrontations is < MinFirstRoundConfrontations or > MaxFirstRoundConfrontations)
        {
            throw new DomainException(
                $"Cup first-round confrontations must be between {MinFirstRoundConfrontations} and {MaxFirstRoundConfrontations}.",
                StageErrorCodes.InvalidConfiguration);
        }

        var maxRounds = ComputeMaxCompetitiveRoundCount(firstRoundConfrontations);
        if (roundCount < 1 || roundCount > maxRounds)
        {
            throw new DomainException(
                $"Cup round count must be between 1 and {maxRounds} for {firstRoundConfrontations} first-round confrontations.",
                StageErrorCodes.InvalidConfiguration);
        }

        if (thirdPlaceEnabled && !ThirdPlaceIsAvailable(firstRoundConfrontations, roundCount))
        {
            throw new DomainException(
                "Third-place match requires a final round with one confrontation fed by two semi-finals.",
                StageErrorCodes.InvalidConfiguration);
        }

        return new CupShape(firstRoundConfrontations, roundCount, thirdPlaceEnabled);
    }

    /// <summary>
    /// Returns the maximum competitive round count starting from <paramref name="firstRoundConfrontations"/>.
    /// </summary>
    public static int ComputeMaxCompetitiveRoundCount(int firstRoundConfrontations)
    {
        var count = 0;
        var confrontations = firstRoundConfrontations;
        while (confrontations >= 1)
        {
            count++;
            if (confrontations == 1)
            {
                break;
            }

            if (confrontations % 2 != 0)
            {
                break;
            }

            confrontations /= 2;
        }

        return count;
    }

    /// <summary>
    /// Returns confrontations count at competitive round <paramref name="roundNumber"/> (1-based).
    /// </summary>
    public int ConfrontationsAtCompetitiveRound(int roundNumber)
    {
        if (roundNumber < 1 || roundNumber > RoundCount)
        {
            throw new DomainException(
                $"Round number {roundNumber} is outside the cup shape ({RoundCount} competitive rounds).",
                StageErrorCodes.InvalidConfiguration);
        }

        var confrontations = FirstRoundConfrontations;
        for (var index = 2; index <= roundNumber; index++)
        {
            confrontations /= 2;
        }

        return confrontations;
    }

    /// <summary>
    /// Returns whether the petite finale option is structurally allowed for this shape.
    /// </summary>
    public static bool ThirdPlaceIsAvailable(int firstRoundConfrontations, int roundCount)
    {
        if (roundCount < 2)
        {
            return false;
        }

        var shape = new CupShape(firstRoundConfrontations, roundCount, false);
        return shape.ConfrontationsAtCompetitiveRound(roundCount) == 1
               && shape.ConfrontationsAtCompetitiveRound(roundCount - 1) == 2;
    }

    /// <summary>Gets entry-round slot count (two places per first-round confrontation).</summary>
    public int EntrySlotCount => FirstRoundConfrontations * 2;
}
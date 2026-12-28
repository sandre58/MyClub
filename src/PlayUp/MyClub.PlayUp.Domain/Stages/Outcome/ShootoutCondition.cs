// -----------------------------------------------------------------------
// <copyright file="ShootoutCondition.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Play score of the deciding leg that leaves a confrontation level, so that a penalty shootout decides it.
/// </summary>
/// <param name="GoalDifference">Home goals minus away goals of the deciding leg.</param>
/// <param name="ExactScore">
/// Only score that leaves the confrontation level when away goals break ties; otherwise <see langword="null" />.
/// </param>
public readonly record struct ShootoutCondition(int GoalDifference, Score? ExactScore)
{
    /// <summary>
    /// Gets the condition of a single-leg confrontation: the leg is drawn.
    /// </summary>
    public static ShootoutCondition SingleLeg { get; } = new(0, null);

    /// <summary>
    /// Returns the condition of the return leg of a two-leg confrontation.
    /// </summary>
    /// <param name="tieFormat">Two-leg tie format.</param>
    /// <param name="firstLeg">Recorded first leg.</param>
    /// <param name="returnHomeEntryId">Home entry of the return leg.</param>
    /// <param name="returnAwayEntryId">Away entry of the return leg.</param>
    /// <returns>
    /// The condition, or <see langword="null" /> when the first leg is not a played result between the same two
    /// entries with sides swapped.
    /// </returns>
    public static ShootoutCondition? ForReturnLeg(
        TieFormat tieFormat,
        FirstLegPlayResult firstLeg,
        EntryId returnHomeEntryId,
        EntryId returnAwayEntryId)
    {
        ArgumentNullException.ThrowIfNull(tieFormat);

        var comparable = firstLeg.Status == MatchStatus.Finished
                         && firstLeg.ResultType is not (ResultType.Forfeit or ResultType.WalkOver)
                         && returnHomeEntryId.Equals(firstLeg.AwayEntryId)
                         && returnAwayEntryId.Equals(firstLeg.HomeEntryId);
        if (!comparable)
        {
            return null;
        }

        Score? exactScore = tieFormat.AwayGoalsRule is null ? null : firstLeg.Score;
        return new ShootoutCondition(firstLeg.Score.HomeGoals - firstLeg.Score.AwayGoals, exactScore);
    }
}

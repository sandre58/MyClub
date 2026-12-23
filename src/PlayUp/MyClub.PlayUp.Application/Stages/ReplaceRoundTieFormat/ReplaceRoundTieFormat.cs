// -----------------------------------------------------------------------
// <copyright file="ReplaceRoundTieFormat.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: replace or clear a Round's TieFormat.
/// </summary>
public static class ReplaceRoundTieFormat
{
    /// <summary>
    /// Replaces the round tie format (<see langword="null" /> clears → inherit stage default).
    /// </summary>
    public static void Execute(
        Stage stage,
        Competition competition,
        RoundId roundId,
        TieFormat? tieFormat,
        IReadOnlyList<Match> stageMatches,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stageMatches);
        ArgumentNullException.ThrowIfNull(clock);

        StageTieFormatMatchGuard.EnsureReadyWithoutAttachedMatches(stage, stageMatches);
        if (stage.HasRound(roundId))
        {
            stage.EnsureTieFormatMutationAllowed(
                false,
                null,
                new Dictionary<RoundId, TieFormat?> { [roundId] = tieFormat });
        }

        StageStructureEditGuard.EnsureDraftHeavyStructureAllowed(stage, competition, stageAccepts: true);
        stage.ReplaceRoundTieFormat(roundId, tieFormat, clock);
    }
}

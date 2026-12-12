// -----------------------------------------------------------------------
// <copyright file="SwissReadyRoundParticipation.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Detects entries tied to a Swiss Ready stage round (fixture or bye).
/// </summary>
internal static class SwissReadyRoundParticipation
{
    internal static bool EntryAppearsOnReadySwissRound(EntryId entryId, Stage stage, IReadOnlyList<Match> matches)
    {
        if (!stage.IsSwiss || stage.Status is not StageStatus.Ready || stage.Matchdays.Count == 0)
        {
            return false;
        }

        var attachedIds = stage.Matchdays
            .SelectMany(matchday => matchday.Fixtures)
            .SelectMany(fixture => fixture.MatchIds)
            .ToHashSet();

        foreach (var match in matches)
        {
            if (!attachedIds.Contains(match.Id) || !match.Involves(entryId))
            {
                continue;
            }

            if (match.StageId.Equals(stage.Id))
            {
                return true;
            }
        }

        return stage.SwissByeHistory.Any(bye => bye.EntryId.Equals(entryId));
    }
}

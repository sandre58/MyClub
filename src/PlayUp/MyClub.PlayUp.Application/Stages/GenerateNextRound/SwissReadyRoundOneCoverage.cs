// -----------------------------------------------------------------------
// <copyright file="SwissReadyRoundOneCoverage.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Swiss Ready start gate: round 1 must cover every active composition entry (B2).
/// </summary>
internal static class SwissReadyRoundOneCoverage
{
    internal static bool RoundOneCoversActiveRoster(
        Stage stage,
        Competition competition,
        IReadOnlyList<MatchSummaryRow> matchSummaries)
    {
        if (StructureSkeleton.InferFormat(stage) != StructureFormatKind.Swiss
            || stage.Status is not StageStatus.Ready)
        {
            return true;
        }

        var roundOne = stage.Matchdays.FirstOrDefault(matchday => matchday.Number == 1);
        if (roundOne is null)
        {
            return false;
        }

        var activeIds = ChampionshipSwissPhasePlaces.ResolveCompositionRoster(competition, stage)
            .Select(id => id.Value)
            .ToHashSet();
        if (activeIds.Count == 0)
        {
            return false;
        }

        var covered = new HashSet<Guid>();
        var stageMatches = matchSummaries.Where(row => row.StageId.Equals(stage.Id)).ToArray();
        foreach (var fixture in roundOne.Fixtures)
        {
            foreach (var matchId in fixture.MatchIds)
            {
                var row = stageMatches.FirstOrDefault(candidate => candidate.Id.Equals(matchId));
                if (row?.HomeEntryId is { } home)
                {
                    covered.Add(home.Value);
                }

                if (row?.AwayEntryId is { } away)
                {
                    covered.Add(away.Value);
                }
            }
        }

        if (stage.SwissByeHistory.FirstOrDefault(candidate => candidate.RoundIndex == 1) is { } bye)
        {
            covered.Add(bye.EntryId.Value);
        }

        return covered.SetEquals(activeIds);
    }
}

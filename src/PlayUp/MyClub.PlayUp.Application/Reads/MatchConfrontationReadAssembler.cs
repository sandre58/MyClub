// -----------------------------------------------------------------------
// <copyright file="MatchConfrontationReadAssembler.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Builds the optional two-leg confrontation block for match detail reads.
/// </summary>
internal static class MatchConfrontationReadAssembler
{
    public static MatchConfrontationDto? TryAssemble(
        Stage stage,
        Fixture fixture,
        Match viewingMatch,
        IReadOnlyList<Match> fixtureMatches,
        TieFormat tieFormat,
        IReadOnlyDictionary<EntryId, CompetitionEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(viewingMatch);
        ArgumentNullException.ThrowIfNull(fixtureMatches);
        ArgumentNullException.ThrowIfNull(tieFormat);
        ArgumentNullException.ThrowIfNull(entries);

        if (CupConfrontationMaterializer.ExpectedLegsForFixture(stage, fixture) != TieFormat.TwoLegs
            || fixture.Attachments.Count != TieFormat.TwoLegs)
        {
            return null;
        }

        var viewingAttachment = fixture.Attachments.FirstOrDefault(a => a.MatchId.Equals(viewingMatch.Id));
        if (viewingAttachment is null)
        {
            return null;
        }

        var loadedMatchIds = fixtureMatches.Select(match => match.Id).ToHashSet();
        if (fixture.Attachments.Any(attachment => !loadedMatchIds.Contains(attachment.MatchId)))
        {
            return null;
        }

        var snapshot = FixtureConfrontationSnapshotAssembler.Assemble(fixture, fixtureMatches);
        var legDtos = MapLegRows(snapshot.Legs, fixtureMatches);
        if (!TryResolveEntryPair(snapshot.Legs, out var entryA, out var entryB))
        {
            return new MatchConfrontationDto(viewingAttachment.LegIndex, legDtos, Aggregate: null);
        }

        var finishedLegs = snapshot.Legs
            .Where(leg => leg.Status == MatchStatus.Finished && leg.Score is not null)
            .OrderBy(leg => leg.LegIndex)
            .ToArray();

        if (finishedLegs.Length == 0)
        {
            return new MatchConfrontationDto(viewingAttachment.LegIndex, legDtos, Aggregate: null);
        }

        var totals = TwoLegAggregatePlayTotals.Compute(entryA, entryB, snapshot.Legs);
        if (totals.FinishedLegsCounted == 0)
        {
            return new MatchConfrontationDto(viewingAttachment.LegIndex, legDtos, Aggregate: null);
        }

        var awayGoalsActive = tieFormat.AwayGoalsRule is not null;
        int? awayA = awayGoalsActive ? totals.AwayA : null;
        int? awayB = awayGoalsActive ? totals.AwayB : null;

        MatchConfrontationAggregateTieDto? tie = null;
        if (finishedLegs.Length == TieFormat.TwoLegs && totals.TotalA == totals.TotalB)
        {
            var lastLeg = finishedLegs[^1];
            Guid? awayGoalsFavors = null;
            if (awayGoalsActive && totals.AwayA != totals.AwayB)
            {
                awayGoalsFavors = totals.AwayA > totals.AwayB ? entryA.Value : entryB.Value;
            }

            tie = new MatchConfrontationAggregateTieDto(
                LevelAtAggregate: true,
                AwayGoalsRuleActive: awayGoalsActive,
                AwayGoalsFavorsEntryId: awayGoalsFavors,
                DecisiveLegExtraTimePlayed: lastLeg.ExtraTimePlayed,
                DecisiveLegShootout: MapShootout(lastLeg.PenaltyShootoutScore));
        }

        var aggregate = new MatchConfrontationAggregateDto(
            entryA.Value,
            entryB.Value,
            entries.TryGetValue(entryA, out var entryAPresentation) ? entryAPresentation.DisplayName : null,
            entries.TryGetValue(entryB, out var entryBPresentation) ? entryBPresentation.DisplayName : null,
            totals.TotalA,
            totals.TotalB,
            totals.FinishedLegsCounted,
            awayA,
            awayB,
            tie);

        return new MatchConfrontationDto(viewingAttachment.LegIndex, legDtos, aggregate);
    }

    private static IReadOnlyList<MatchConfrontationLegDto> MapLegRows(
        IReadOnlyList<FixtureLegSnapshot> legs,
        IReadOnlyList<Match> fixtureMatches)
    {
        var byId = fixtureMatches.ToDictionary(match => match.Id);
        return
        [
            .. legs
                .OrderBy(leg => leg.LegIndex)
                .Select(leg =>
                {
                    byId.TryGetValue(leg.MatchId, out var match);
                    var result = match?.Result;
                    MatchScoreDto? score = leg.Status == MatchStatus.Finished && leg.Score is { } playScore
                        ? new MatchScoreDto(playScore.HomeGoals, playScore.AwayGoals)
                        : null;

                    return new MatchConfrontationLegDto(
                        leg.LegIndex,
                        leg.MatchId.Value,
                        score,
                        result?.Type,
                        result?.ExtraTimePlayed ?? false,
                        MapShootout(result?.PenaltyShootoutScore));
                })
        ];
    }

    private static MatchScoreDto? MapShootout(PenaltyShootoutScore? shootout) =>
        shootout is { } tab ? new MatchScoreDto(tab.HomeGoals, tab.AwayGoals) : null;

    private static bool TryResolveEntryPair(
        IReadOnlyList<FixtureLegSnapshot> legs,
        out EntryId entryA,
        out EntryId entryB)
    {
        entryA = default;
        entryB = default;

        var entries = legs
            .SelectMany(leg => new[] { leg.HomeEntryId, leg.AwayEntryId })
            .Where(id => id is not null)
            .Select(id => id!.Value)
            .Distinct()
            .ToArray();

        if (entries.Length != 2)
        {
            return false;
        }

        foreach (var leg in legs)
        {
            if (leg.HomeEntryId is null || leg.AwayEntryId is null)
            {
                return false;
            }

            var pair = new HashSet<EntryId> { leg.HomeEntryId.Value, leg.AwayEntryId.Value };
            if (!pair.SetEquals(entries))
            {
                return false;
            }
        }

        entryA = entries[0];
        entryB = entries[1];
        return true;
    }
}

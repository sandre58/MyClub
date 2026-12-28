// -----------------------------------------------------------------------
// <copyright file="OverviewAssembler.SportUnits.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

public static partial class OverviewAssembler
{
    /// <summary>
    /// Recent / Upcoming on ReferenceStage only — full Matchday or Round units (no caps).
    /// </summary>
    internal static (OverviewSportUnitDto? Recent, OverviewSportUnitDto? Next) BuildTemporalSportUnits(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        IReadOnlyDictionary<StageId, StageSchedule> schedulesByStage,
        IReadOnlyDictionary<EntryId, string>? names = null)
    {
        var reference = ResolveReferenceStage(competition, stages);
        if (reference is null)
        {
            return (null, null);
        }

        names ??= EntryDisplayNames.ToMap(competition);
        var matches = matchesByStage.TryGetValue(reference.Id, out var list) ? list : [];
        var byId = matches.ToDictionary(match => match.Id);
        var units = EnumerateSportUnits(reference, byId);
        if (units.Count == 0)
        {
            return (null, null);
        }

        SportUnitSlice? recentSlice = null;
        for (var i = units.Count - 1; i >= 0; i--)
        {
            var slice = units[i];
            if (!slice.Matches.Exists(match => match.Status is MatchStatus.Live or MatchStatus.Finished)) continue;
            recentSlice = slice;
            break;
        }

        var nextSlice = recentSlice is null
            ? units.FirstOrDefault(slice => slice.Matches.Count > 0)
            : units.FirstOrDefault(slice =>
                slice.Order > recentSlice.Order && slice.Matches.Count > 0);

        return (
            recentSlice is null ? null : ProjectSportUnit(reference, recentSlice, names, schedulesByStage),
            nextSlice is null ? null : ProjectSportUnit(reference, nextSlice, names, schedulesByStage));
    }

    private static List<SportUnitSlice> EnumerateSportUnits(
        Stage stage,
        IReadOnlyDictionary<MatchId, MatchSummaryRow> matchesById)
    {
        if (stage.Matchdays.Count > 0)
        {
            return
            [
                .. stage.Matchdays
                    .OrderBy(matchday => matchday.Number)
                    .Select(matchday => new SportUnitSlice(
                        matchday.Number,
                        UnitKindMatchday,
                        matchday.Number.ToString(CultureInfo.InvariantCulture),
                        matchday.Number,
                        null,
                        CollectUnitMatches(matchday.Fixtures, matchesById)))
            ];
        }

        if (stage.Rounds.Count == 0) return [];

        var rounds = CupTreeReadSupport.RoundsInFormOrder(stage);
        List<SportUnitSlice> slices =
        [
            with(rounds.Count),
            .. rounds.Select((round, index) => new SportUnitSlice(
                index + 1,
                UnitKindRound,
                round.Id.Value.ToString(),
                null,
                round.Name,
                CollectUnitMatches(round.Fixtures, matchesById)))
        ];
        return slices;
    }

    private static List<MatchSummaryRow> CollectUnitMatches(
        IReadOnlyList<Fixture> fixtures,
        IReadOnlyDictionary<MatchId, MatchSummaryRow> matchesById)
    {
        var collected = new List<MatchSummaryRow>();
        foreach (var fixture in fixtures)
        {
            foreach (var matchId in fixture.MatchIds)
            {
                if (matchesById.TryGetValue(matchId, out var match))
                {
                    collected.Add(match);
                }
            }
        }

        return collected;
    }

    private static OverviewSportUnitDto ProjectSportUnit(
        Stage stage,
        SportUnitSlice slice,
        IReadOnlyDictionary<EntryId, string> names,
        IReadOnlyDictionary<StageId, StageSchedule> schedulesByStage)
    {
        var lines = slice.Matches
            .Select(match =>
            {
                DateTimeOffset? scheduledAt = null;
                if (FindPlacement(schedulesByStage, stage.Id, match.Id) is { } placement)
                {
                    scheduledAt = placement.Start;
                }

                MatchScoreDto? score = null;
                if (match is { Status: MatchStatus.Finished, Result: not null })
                {
                    score = new MatchScoreDto(
                        match.Result.Score.HomeGoals,
                        match.Result.Score.AwayGoals);
                }

                return new OverviewMatchLineDto(
                    match.Id.Value,
                    stage.Id.Value,
                    match.Status,
                    scheduledAt,
                    EntryDisplayNames.Resolve(names, match.HomeEntryId),
                    EntryDisplayNames.Resolve(names, match.AwayEntryId),
                    score);
            })
            .OrderBy(line => line.Status == MatchStatus.Live ? 0 : 1)
            .ThenBy(line => line.ScheduledAt ?? DateTimeOffset.MaxValue)
            .ThenBy(line => line.MatchId)
            .ToArray();

        return new OverviewSportUnitDto(
            stage.Id.Value,
            stage.Name.Value,
            slice.UnitKind,
            slice.UnitKey,
            slice.MatchdayNumber,
            slice.RoundName,
            lines.Length,
            lines);
    }

    private sealed record SportUnitSlice(
        int Order,
        string UnitKind,
        string UnitKey,
        int? MatchdayNumber,
        string? RoundName,
        List<MatchSummaryRow> Matches);
}

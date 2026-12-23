// -----------------------------------------------------------------------
// <copyright file="ConsultationAssembler.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Assembles the Consultation product destination (Results / Standings / Structure).
/// </summary>
/// <remarks>
/// Derived only — never persists Standing or mutates aggregates.
/// Standing uses <see cref="CalculateStanding"/> / Domain <see cref="StandingCalculator"/>.
/// </remarks>
public static class ConsultationAssembler
{
    /// <summary>Standings not applicable: cup / knockout format.</summary>
    public const string NotApplicableCupFormat = "CupFormat";

    /// <summary>Standings not applicable: no sporting structure yet.</summary>
    public const string NotApplicableNoStructure = "NoStructure";

    /// <summary>Standing table scope: overall ranking.</summary>
    public const string ScopeOverall = "Overall";

    /// <summary>Standing table scope: group ranking.</summary>
    public const string ScopeGroup = "Group";

    /// <summary>
    /// Builds Consultation from loaded competition graph.
    /// </summary>
    /// <param name="competition">Loaded competition.</param>
    /// <param name="stages">Competition stages (canonical order preferred).</param>
    /// <param name="matchesByStage">Matches keyed by stage.</param>
    /// <param name="schedulesByStage">Calendar schedules keyed by stage identity (placements source).</param>
    /// <param name="penaltiesByStage">Standing penalties keyed by stage id (stages without penalties are absent).</param>
    /// <returns>Consultation view DTO.</returns>
    public static ConsultationViewDto Assemble(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<Match>> matchesByStage,
        IReadOnlyDictionary<StageId, StageSchedule> schedulesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(matchesByStage);

        var primary = ResolvePrimaryStage(competition, stages);
        var formatKind = primary is null ? null : StructureSkeleton.InferFormat(primary);
        var formatLabel = FormatLabel(formatKind, primary);
        var names = EntryDisplayNames.ToMap(competition);
        var entries = EntryDisplayNames.ToEntries(competition);

        var results = AssembleResults(competition, stages, matchesByStage, schedulesByStage);
        var standings = AssembleStandings(competition, stages, matchesByStage, names, formatKind, penaltiesByStage);
        var structure = AssembleStructure(stages, entries, formatKind);

        return new ConsultationViewDto(
            competition.Id.Value,
            competition.Name.Value,
            competition.Status,
            competition.CompletionMode,
            formatKind,
            formatLabel,
            results,
            standings,
            structure);
    }

    /// <summary>
    /// Builds Consultation from loaded competition graph with projected match rows.
    /// </summary>
    /// <param name="competition">Loaded competition.</param>
    /// <param name="stages">Competition stages (canonical order preferred).</param>
    /// <param name="matchesByStage">Summary rows keyed by stage.</param>
    /// <param name="schedulesByStage">Calendar schedules keyed by stage identity (placements source).</param>
    /// <param name="penaltiesByStage">Standing penalties keyed by stage id (stages without penalties are absent).</param>
    /// <returns>Consultation view DTO.</returns>
    public static ConsultationViewDto Assemble(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        IReadOnlyDictionary<StageId, StageSchedule> schedulesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(matchesByStage);

        var primary = ResolvePrimaryStage(competition, stages);
        var formatKind = primary is null ? null : StructureSkeleton.InferFormat(primary);
        var formatLabel = FormatLabel(formatKind, primary);
        var names = EntryDisplayNames.ToMap(competition);
        var entries = EntryDisplayNames.ToEntries(competition);

        var results = AssembleResults(competition, stages, matchesByStage, schedulesByStage);
        var standings = AssembleStandings(competition, stages, matchesByStage, names, formatKind, penaltiesByStage);
        var structure = AssembleStructure(stages, entries, formatKind);

        return new ConsultationViewDto(
            competition.Id.Value,
            competition.Name.Value,
            competition.Status,
            competition.CompletionMode,
            formatKind,
            formatLabel,
            results,
            standings,
            structure);
    }

    /// <summary>
    /// Projects standings tables using the same CalculateStanding path as Consultation.
    /// Reused by Overview compact standing — does not invent a second ranking algorithm.
    /// </summary>
    public static ConsultationStandingsSectionDto ProjectStandings(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<Match>> matchesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(matchesByStage);

        var primary = ResolvePrimaryStage(competition, stages);
        var formatKind = primary is null ? null : StructureSkeleton.InferFormat(primary);
        var names = EntryDisplayNames.ToMap(competition);
        return AssembleStandings(competition, stages, matchesByStage, names, formatKind, penaltiesByStage);
    }

    /// <summary>
    /// Projects standing tables for a single stage (Championship / Groups / Swiss).
    /// Cup or unstructured stages return not-applicable — used by Overview ReferenceStage standing.
    /// </summary>
    public static ConsultationStandingsSectionDto ProjectStandingsForStage(
        Competition competition,
        Stage stage,
        IReadOnlyList<Match> matches,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(matches);
        return ProjectStandingsForStage(competition, stage, StageStartReadinessGuard.ToSummaryRows(matches), penaltiesByStage);
    }

    /// <summary>
    /// Projects standing tables for a single stage from projected match rows.
    /// </summary>
    public static ConsultationStandingsSectionDto ProjectStandingsForStage(
        Competition competition,
        Stage stage,
        IReadOnlyList<MatchSummaryRow> matches,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(matches);

        // Canonical runtime signal: materialized StandingRules, not a second classifying predicate.
        var rules = stage.Regulation.StandingRules;
        if (rules is null)
        {
            var formatHint = StructureSkeleton.InferFormat(stage);
            var reason = formatHint is StructureFormatKind.Cup
                ? NotApplicableCupFormat
                : NotApplicableNoStructure;
            return new ConsultationStandingsSectionDto(false, reason, []);
        }

        var format = StructureSkeleton.InferFormat(stage);
        if (format is not (StructureFormatKind.Championship or StructureFormatKind.Groups or StructureFormatKind.Swiss))
        {
            return new ConsultationStandingsSectionDto(false, NotApplicableNoStructure, []);
        }

        var names = EntryDisplayNames.ToMap(competition);
        var penalties = CalculateStanding.ToStandingPenalties(penaltiesByStage, stage.Id);
        var tables = new List<ConsultationStandingTableDto>();

        if (format is StructureFormatKind.Championship or StructureFormatKind.Swiss)
        {
            var participants = ResolveOverallParticipants(competition, matches);
            if (participants.Length == 0)
            {
                return new ConsultationStandingsSectionDto(false, NotApplicableNoStructure, []);
            }

            var standing = CalculateStanding.Execute(participants, matches, rules, penalties, StandingVenueFilter.All);
            tables.Add(new ConsultationStandingTableDto(
                ScopeOverall,
                stage.Id.Value,
                stage.Name.Value,
                null,
                null,
                MapRows(standing, names)));
        }
        else
        {
            tables.AddRange(from @group in stage.Groups
                where @group.EntryIds.Count > 0
                let standing = CalculateStanding.Execute(@group.EntryIds, matches, rules, penalties, StandingVenueFilter.All)
                select new ConsultationStandingTableDto(
                    ScopeGroup,
                    stage.Id.Value,
                    stage.Name.Value,
                    @group.Id.Value,
                    @group.Name,
                    MapRows(standing, names)));
        }

        return tables.Count == 0
            ? new ConsultationStandingsSectionDto(false, NotApplicableNoStructure, [])
            : new ConsultationStandingsSectionDto(true, null, tables);
    }

    private static Stage? ResolvePrimaryStage(Competition competition, IReadOnlyList<Stage> stages)
    {
        if (competition.StageIds.Count == 0)
        {
            return null;
        }

        var primaryId = competition.StageIds[0];
        return stages.FirstOrDefault(stage => stage.Id.Equals(primaryId));
    }

    private static string FormatLabel(StructureFormatKind? kind, Stage? primary) =>
        kind switch
        {
            StructureFormatKind.Championship => "Championnat",
            StructureFormatKind.Groups => "Groupes",
            StructureFormatKind.Cup => "Coupe",
            StructureFormatKind.Swiss => "Swiss",
            null when primary is null => "Non configuré",
            _ => "Structure partielle"
        };

    private static List<ConsultationResultDto> AssembleResults(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<Match>> matchesByStage,
        IReadOnlyDictionary<StageId, StageSchedule> schedulesByStage)
    {
        var results = new List<ConsultationResultDto>();
        foreach (var stage in stages)
        {
            var matches = matchesByStage.TryGetValue(stage.Id, out var list) ? list : [];
            var summaries = MatchReadAssembler.AssembleSummaries(
                stage,
                schedulesByStage.TryGetValue(stage.Id, out var stageSchedule) ? stageSchedule : null,
                competition,
                matches);

            foreach (var summary in summaries)
            {
                if (summary.Status is not (MatchStatus.Finished or MatchStatus.Cancelled))
                {
                    continue;
                }

                results.Add(new ConsultationResultDto(
                    summary.MatchId,
                    summary.StageId,
                    summary.FixtureId,
                    summary.RoundId,
                    summary.MatchdayNumber,
                    MatchReadAssembler.ConsultationContextLabel(summary),
                    summary.Status,
                    summary.Home,
                    summary.Away,
                    summary.Score,
                    summary.ResultType,
                    summary.ScheduledAt));
            }
        }

        return results;
    }

    private static List<ConsultationResultDto> AssembleResults(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        IReadOnlyDictionary<StageId, StageSchedule> schedulesByStage)
    {
        var results = new List<ConsultationResultDto>();
        foreach (var stage in stages)
        {
            var rows = matchesByStage.TryGetValue(stage.Id, out var list) ? list : [];
            var summaries = MatchReadAssembler.AssembleSummaries(
                stage,
                schedulesByStage.TryGetValue(stage.Id, out var stageSchedule) ? stageSchedule : null,
                competition,
                rows);

            foreach (var summary in summaries)
            {
                if (summary.Status is not (MatchStatus.Finished or MatchStatus.Cancelled))
                {
                    continue;
                }

                results.Add(new ConsultationResultDto(
                    summary.MatchId,
                    summary.StageId,
                    summary.FixtureId,
                    summary.RoundId,
                    summary.MatchdayNumber,
                    MatchReadAssembler.ConsultationContextLabel(summary),
                    summary.Status,
                    summary.Home,
                    summary.Away,
                    summary.Score,
                    summary.ResultType,
                    summary.ScheduledAt));
            }
        }

        return results;
    }

    private static ConsultationStandingsSectionDto AssembleStandings(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> matchesByStage,
        IReadOnlyDictionary<EntryId, string> names,
        StructureFormatKind? primaryFormat,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        switch (primaryFormat)
        {
            case StructureFormatKind.Cup:
                return new ConsultationStandingsSectionDto(false, NotApplicableCupFormat, []);
            case StructureFormatKind.Swiss:
            case StructureFormatKind.Championship:
            case StructureFormatKind.Groups:
                break;
            case null when stages.All(stage => stage.Regulation.StandingRules is null):
                {
                    var onlyCup = stages.Count > 0 &&
                                  stages.All(stage => StructureSkeleton.InferFormat(stage) == StructureFormatKind.Cup);
                    return new ConsultationStandingsSectionDto(
                        false,
                        onlyCup ? NotApplicableCupFormat : NotApplicableNoStructure,
                        []);
                }

            default:
                throw new ArgumentOutOfRangeException(nameof(primaryFormat), primaryFormat, null);
        }

        var tables = new List<ConsultationStandingTableDto>();
        foreach (var stage in stages)
        {
            var rules = stage.Regulation.StandingRules;
            if (rules is null)
            {
                continue;
            }

            var format = StructureSkeleton.InferFormat(stage);
            if (format is not (StructureFormatKind.Championship or StructureFormatKind.Groups
                or StructureFormatKind.Swiss))
            {
                continue;
            }

            var rows = matchesByStage.TryGetValue(stage.Id, out var list) ? list : [];
            var penalties = CalculateStanding.ToStandingPenalties(penaltiesByStage, stage.Id);

            if (format is StructureFormatKind.Championship or StructureFormatKind.Swiss)
            {
                var participants = ResolveOverallParticipants(competition, rows);
                var standing = CalculateStanding.Execute(participants, rows, rules, penalties, StandingVenueFilter.All);
                tables.Add(new ConsultationStandingTableDto(
                    ScopeOverall,
                    stage.Id.Value,
                    stage.Name.Value,
                    null,
                    null,
                    MapRows(standing, names)));
            }
            else
            {
                tables.AddRange(from @group in stage.Groups
                    where @group.EntryIds.Count > 0
                    let standing = CalculateStanding.Execute(@group.EntryIds, rows, rules, penalties, StandingVenueFilter.All)
                    select new ConsultationStandingTableDto(
                        ScopeGroup,
                        stage.Id.Value,
                        stage.Name.Value,
                        @group.Id.Value,
                        @group.Name,
                        MapRows(standing, names)));
            }
        }

        return tables.Count == 0
            ? new ConsultationStandingsSectionDto(false, NotApplicableNoStructure, [])
            : new ConsultationStandingsSectionDto(true, null, tables);
    }

    private static ConsultationStandingsSectionDto AssembleStandings(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<Match>> matchesByStage,
        IReadOnlyDictionary<EntryId, string> names,
        StructureFormatKind? primaryFormat,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        switch (primaryFormat)
        {
            case StructureFormatKind.Cup:
                return new ConsultationStandingsSectionDto(false, NotApplicableCupFormat, []);
            case StructureFormatKind.Swiss:
            case StructureFormatKind.Championship:
            case StructureFormatKind.Groups:
                break;
            case null when stages.All(stage => stage.Regulation.StandingRules is null):
                {
                    var onlyCup = stages.Count > 0 &&
                                  stages.All(stage => StructureSkeleton.InferFormat(stage) == StructureFormatKind.Cup);
                    return new ConsultationStandingsSectionDto(
                        false,
                        onlyCup ? NotApplicableCupFormat : NotApplicableNoStructure,
                        []);
                }

            default:
                throw new ArgumentOutOfRangeException(nameof(primaryFormat), primaryFormat, null);
        }

        var tables = new List<ConsultationStandingTableDto>();
        foreach (var stage in stages)
        {
            var rules = stage.Regulation.StandingRules;
            if (rules is null)
            {
                continue;
            }

            var format = StructureSkeleton.InferFormat(stage);
            if (format is not (StructureFormatKind.Championship or StructureFormatKind.Groups
                or StructureFormatKind.Swiss))
            {
                continue;
            }

            var matches = matchesByStage.TryGetValue(stage.Id, out var list) ? list : [];
            var penalties = CalculateStanding.ToStandingPenalties(penaltiesByStage, stage.Id);

            if (format is StructureFormatKind.Championship or StructureFormatKind.Swiss)
            {
                var participants = ResolveOverallParticipants(competition, matches);
                var standing = CalculateStanding.Execute(participants, matches, rules, penalties, StandingVenueFilter.All);
                tables.Add(new ConsultationStandingTableDto(
                    ScopeOverall,
                    stage.Id.Value,
                    stage.Name.Value,
                    null,
                    null,
                    MapRows(standing, names)));
            }
            else
            {
                tables.AddRange(from @group in stage.Groups
                    where @group.EntryIds.Count > 0
                    let standing =
                        CalculateStanding.Execute(@group.EntryIds, matches, rules, penalties, StandingVenueFilter.All)
                    select new ConsultationStandingTableDto(
                        ScopeGroup,
                        stage.Id.Value,
                        stage.Name.Value,
                        @group.Id.Value,
                        @group.Name,
                        MapRows(standing, names)));
            }
        }

        return tables.Count == 0
            ? new ConsultationStandingsSectionDto(false, NotApplicableNoStructure, [])
            : new ConsultationStandingsSectionDto(true, null, tables);
    }

    private static EntryId[] ResolveOverallParticipants(
        Competition competition,
        IReadOnlyList<MatchSummaryRow> matches)
    {
        var active = competition.Entries
            .Where(entry => entry.Status == EntryStatus.Active)
            .Select(entry => entry.Id)
            .ToArray();
        return active.Length > 0 ? active : [.. matches.Where(match => match is { Status: MatchStatus.Finished, Result: not null }).SelectMany(match => StandingMatchAssembler.StandingParticipantIds(match.HomeEntryId, match.AwayEntryId)).Distinct()];
    }

    private static EntryId[] ResolveOverallParticipants(
        Competition competition,
        IReadOnlyList<Match> matches)
    {
        var active = competition.Entries
            .Where(entry => entry.Status == EntryStatus.Active)
            .Select(entry => entry.Id)
            .ToArray();
        return active.Length > 0 ? active : [.. matches.Where(match => match is { Status: MatchStatus.Finished, Result: not null }).SelectMany(match => StandingMatchAssembler.StandingParticipantIds(match.HomeEntryId, match.AwayEntryId)).Distinct()];
    }

    private static IReadOnlyList<ConsultationStandingRowDto> MapRows(
        Standing standing,
        IReadOnlyDictionary<EntryId, string> names) =>
    [
        .. standing.Rows.Select(row => new ConsultationStandingRowDto(
            row.Position,
            row.EntryId.Value,
            EntryDisplayNames.Resolve(names, row.EntryId) ?? row.EntryId.Value.ToString(),
            row.Played,
            row.Wins,
            row.Draws,
            row.Losses,
            row.GoalsFor,
            row.GoalsAgainst,
            row.GoalDifference,
            row.Points))
    ];

    private static ConsultationStructureDto AssembleStructure(
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<EntryId, CompetitionEntry> entries,
        StructureFormatKind? primaryFormat)
    {
        var stageDtos = stages.Select(stage =>
        {
            var format = StructureSkeleton.InferFormat(stage);
            var groups = stage.Groups
                .Select(group => new ConsultationGroupStructureDto(
                    group.Id.Value,
                    group.Name,
                    [
                        .. group.EntryIds.Select(entryId => EntryDisplayNames.ToSide(entries, entryId))
                    ]))
                .ToArray();

            var matchdays = stage.Matchdays
                .Select(matchday => new ConsultationMatchdayStructureDto(
                    matchday.Id.Value,
                    matchday.Number,
                    [.. matchday.Fixtures.Select(MapFixture)]))
                .ToArray();

            var rounds = stage.Rounds
                .Select(round => new ConsultationRoundStructureDto(
                    round.Id.Value,
                    round.Name,
                    [.. round.Fixtures.Select(MapFixture)]))
                .ToArray();

            var slots = (stage.IsSwiss ? [] : stage.Slots)
                .Select(slot => new ConsultationSlotStructureDto(
                    slot.SlotKey,
                    slot.EntryId?.Value,
                    slot.EntryId is { } entryId ? EntryDisplayNames.ToSide(entries, entryId).DisplayName : null))
                .ToArray();

            return new ConsultationStageStructureDto(
                stage.Id.Value,
                stage.Name.Value,
                stage.Status,
                format,
                stage.MatchGenerationFormat,
                groups,
                matchdays,
                rounds,
                slots);
        }).ToArray();

        return new ConsultationStructureDto(primaryFormat, stageDtos);
    }

    private static ConsultationFixtureStructureDto MapFixture(Fixture fixture) =>
        new(
            fixture.Id.Value,
            fixture.SlotAKey,
            fixture.SlotBKey,
            [
                .. fixture.Attachments
                    .OrderBy(attachment => attachment.LegIndex)
                    .Select(attachment => new ConsultationFixtureMatchRefDto(
                        attachment.MatchId.Value,
                        attachment.LegIndex))
            ]);
}

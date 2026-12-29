// -----------------------------------------------------------------------
// <copyright file="OverviewAssembler.Situations.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

public static partial class OverviewAssembler
{
    /// <summary>
    /// AttentionSummary = Blocking situations only — subset of GET /attention.
    /// </summary>
    private static OverviewAttentionSummaryDto BuildAttentionSummary(
        IReadOnlyList<OverviewSituationDto> situations)
    {
        var blocking = situations.Where(situation => situation.Nature == NatureBlocking).ToArray();
        return new OverviewAttentionSummaryDto(blocking.Length, blocking);
    }

    /// <summary>
    /// Builds operational situations from Needs Attention (+ Suspended informational).
    /// </summary>
    /// <remarks>
    /// AttentionSummary = Blocking subset of Situations — blocking items from GET /attention only.
    /// Structure readiness / construction blockers stay on Structure readiness surfaces — never merged here (D-Align).
    /// <c>InsufficientParticipants</c> is projected only from Needs Attention (single SoT).
    /// Completion blockers stay on ClosureHint — never merged here.
    /// Identity = Source + TargetType + TargetId; duplicates collapsed.
    /// </remarks>
    private static List<OverviewSituationDto> BuildSituations(
        Competition competition,
        StructureViewDto structureView,
        NeedsAttentionDto attention,
        IReadOnlyList<Stage> stages,
        Dictionary<Guid, Guid> fixtureToMatch)
    {
        var items = attention.Items
            .Select(item =>
            {
                var actionCode = MapAttentionAction(item.Source);
                var parameters = BuildSituationParams(item, structureView);
                return CreateSituation(
                    item.Source,
                    MapAttentionNature(item.Severity),
                    item.TargetType,
                    item.TargetId,
                    ResolveMatchIdForAttentionItem(item, stages, fixtureToMatch),
                    actionCode,
                    MapAttentionImpact(item.Source),
                    parameters);
            })
            .ToList();

        if (competition.Status == CompetitionStatus.Suspended)
        {
            // Informational, not Needs Attention. Actionable via ResumeCompetition.
            items.Add(CreateSituation(
                SourceCompetitionSuspended,
                NatureInformational,
                "Competition",
                competition.Id.Value.ToString(),
                null,
                ActionResumeCompetition,
                null,
                new Dictionary<string, string>()));
        }

        return DeduplicateSituations(items);
    }

    private static OverviewSituationDto CreateSituation(
        string source,
        string nature,
        string? targetType,
        string? targetId,
        Guid? matchId,
        string? actionCode,
        string? impactCode,
        IReadOnlyDictionary<string, string> parameters) =>
        new(
            source,
            nature,
            targetType,
            targetId,
            matchId,
            actionCode is not null,
            actionCode,
            impactCode,
            parameters);

    private static string MapAttentionNature(string severity) =>
        string.Equals(severity, NeedsAttentionAssembler.SeverityWarning, StringComparison.Ordinal)
            ? NatureWarning
            : NatureBlocking;

    private static string? MapAttentionAction(string source) =>
        source switch
        {
            NeedsAttentionAssembler.SourceProgressionPending
                or NeedsAttentionAssembler.SourceProgressionConflict => ActionApplyProgression,
            NeedsAttentionAssembler.SourceQualificationPending
                or NeedsAttentionAssembler.SourceQualificationConflict => ActionApplyQualification,
            NeedsAttentionAssembler.SourceInsufficientParticipants =>
                StructureViewAssembler.ActionAddEntry,

            // DrawNoSolution: regenerate/reconfigure lives on Stage — no Host action projected here.
            _ => null
        };

    private static string? MapAttentionImpact(string source) =>
        source switch
        {
            NeedsAttentionAssembler.SourceDrawNoSolution => ImpactBlocksDraw,
            NeedsAttentionAssembler.SourceProgressionPending
                or NeedsAttentionAssembler.SourceProgressionConflict
                or NeedsAttentionAssembler.SourceQualificationPending
                or NeedsAttentionAssembler.SourceQualificationConflict => ImpactBlocksProgression,
            NeedsAttentionAssembler.SourceInsufficientParticipants => ImpactBlocksConstruction,
            _ => null
        };

    private static List<OverviewSituationDto> DeduplicateSituations(List<OverviewSituationDto> items) =>
    [
        .. items
            .GroupBy(situation => (
                situation.Source,
                situation.TargetType ?? string.Empty,
                situation.TargetId ?? string.Empty))
            .Select(group => group.First())
    ];

    private static Dictionary<string, string> BuildSituationParams(
        NeedsAttentionItemDto item,
        StructureViewDto structureView)
    {
        if (item.Source == NeedsAttentionAssembler.SourceInsufficientParticipants)
        {
            // Prefer wire params from Needs Attention when present; else Structure facts.
            return item.Params is { Count: > 0 }
                ? item.Params.ToDictionary(
                    pair => pair.Key,
                    pair => pair.Value,
                    StringComparer.Ordinal)
                : new Dictionary<string, string>
                {
                    ["minimumTeams"] = structureView.Regulation.MinimumTeams.ToString(CultureInfo.InvariantCulture),
                    ["activeCount"] = structureView.Participants.ActiveCount.ToString(CultureInfo.InvariantCulture),
                    ["missingCount"] = Math.Max(
                            0,
                            structureView.Regulation.MinimumTeams - structureView.Participants.ActiveCount)
                        .ToString(CultureInfo.InvariantCulture)
                };
        }

        var parameters = item.Params is { Count: > 0 }
            ? item.Params.ToDictionary(
                pair => pair.Key,
                pair => pair.Value,
                StringComparer.Ordinal)
            : [];

        if (item is { TargetType: "Stage", TargetId: not null }
            && !parameters.ContainsKey("stageId"))
        {
            parameters["stageId"] = item.TargetId;
        }

        if (item is not { TargetType: "Slot", TargetId: not null })
        {
            return parameters;
        }

        var parts = item.TargetId.Split(':', 2);
        if (parts.Length != 2)
        {
            return parameters;
        }

        parameters["slotKey"] = parts[1];
        parameters["destinationStageId"] = parts[0];

        return parameters;
    }

    private static Guid? ResolveMatchIdForAttentionItem(
        NeedsAttentionItemDto item,
        IReadOnlyList<Stage> stages,
        Dictionary<Guid, Guid> fixtureToMatch)
    {
        var fixtureId = ResolveMaterializedFixtureIdForAttentionItem(item, stages);
        return fixtureId is not null && fixtureToMatch.TryGetValue(fixtureId.Value, out var matchId) ? matchId : null;
    }

    /// <summary>
    /// UI overlay only: resolves a materialized fixture Guid for a Needs Attention item.
    /// Path identity remains <c>SourcePairKey</c>; FixtureId is never the structural source.
    /// </summary>
    private static Guid? ResolveMaterializedFixtureIdForAttentionItem(
        NeedsAttentionItemDto item,
        IReadOnlyList<Stage> stages)
    {
        if (item is { TargetType: "Fixture", TargetId: not null }
            && Guid.TryParse(item.TargetId, out var fixtureId))
        {
            return fixtureId;
        }

        if (item.Params is not null
            && item.Params.TryGetValue("fixtureId", out var fromParams)
            && Guid.TryParse(fromParams, out var paramFixtureId))
        {
            return paramFixtureId;
        }

        if (item is not
            {
                TargetType: "Slot", TargetId: not null, Source: NeedsAttentionAssembler.SourceProgressionPending
                or NeedsAttentionAssembler.SourceProgressionConflict
            })
        {
            return null;
        }

        var parts = item.TargetId.Split(':', 2);
        if (parts.Length != 2 || !Guid.TryParse(parts[0], out var destinationStageId)) return null;
        var slotKey = parts[1];
        foreach (var stage in stages)
        {
            var rules = stage.Regulation.ProgressionRules;
            if (rules is null)
            {
                continue;
            }

            foreach (var path in rules.Paths)
            {
                if (path.Destination.StageId.Value == destinationStageId
                    && string.Equals(path.Destination.SlotKey, slotKey, StringComparison.Ordinal))
                {
                    return FindMaterializedFixtureIdByPairKey(stage, path.SourcePairKey);
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Post-materialize overlay: PairKey → bound Fixture Guid when present.
    /// </summary>
    private static Guid? FindMaterializedFixtureIdByPairKey(Stage stage, PairKey sourcePairKey) =>
        stage.FindFixtureByBracketPairKey(sourcePairKey)?.Id.Value;

    private static Dictionary<Guid, Guid> BuildFixtureToMatchMap(IReadOnlyList<Stage> stages)
    {
        var map = new Dictionary<Guid, Guid>();
        foreach (var stage in stages)
        {
            var fixtures = stage.Rounds.SelectMany(round => round.Fixtures)
                .Concat(stage.Matchdays.SelectMany(matchday => matchday.Fixtures));
            foreach (var fixture in fixtures)
            {
                var attachment = fixture.Attachments.OrderBy(item => item.LegIndex).FirstOrDefault();
                if (attachment is not null)
                {
                    map[fixture.Id.Value] = attachment.MatchId.Value;
                }
            }
        }

        return map;
    }
}

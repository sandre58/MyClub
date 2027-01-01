// -----------------------------------------------------------------------
// <copyright file="StructureInboundCompositionAssembler.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Hub projection for Composition Qualifiés — inbound feed resolution and placement (not SPA schematic matching).
/// </summary>
public static class StructureInboundCompositionAssembler
{
    /// <summary>
    /// Builds inbound composition for a destination stage.
    /// </summary>
    public static StructureInboundCompositionDto? Assemble(
        Competition competition,
        Stage destination,
        StageDraws draws,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage = null)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(competitionStages);

        if (StructureStageInboundTopology.IsRootComposition(destination, competitionStages))
        {
            return null;
        }

        IReadOnlyList<MatchSummaryRow> destinationMatchRows = [];
        if (matchSummariesByStage?.TryGetValue(destination.Id, out var rows) == true)
        {
            destinationMatchRows = rows;
        }

        var schematic = StageSchematicAssembler.Assemble(
            destination,
            draws,
            competition,
            competitionStages,
            penaltiesByStage,
            destinationMatchRows,
            matchSummariesByStage);
        var entriesById = competition.Entries.ToDictionary(entry => entry.Id);

        var rules = new List<StructureInboundFeedRuleDto>();
        foreach (var source in competitionStages)
        {
            if (source.Regulation.QualificationRules is { } qualification)
            {
                rules.AddRange(from path in qualification.Paths
                               where path.Destination.StageId.Equals(destination.Id)
                               let feedKey = StructureInboundFeedKey.Qualification(source.Id, path)
                               let volume = StructurePopulationVolume.QualificationPathVolume(path)
                               select BuildRule(
                                   feedKey,
                                   source.Id.Value,
                                   volume,
                                   path,
                                   null,
                                   destination,
                                   draws,
                                   source,
                                   entriesById,
                                   matchSummariesByStage,
                                   schematic,
                                   competitionStages,
                                   penaltiesByStage));
            }

            if (source.Regulation.ProgressionRules is not { } progression)
            {
                continue;
            }

            rules.AddRange(from path in progression.Paths
                           where path.Destination.StageId.Equals(destination.Id)
                           let feedKey = StructureInboundFeedKey.Progression(source.Id, path)
                           select BuildRule(
                               feedKey,
                               source.Id.Value,
                               1,
                               null,
                               path,
                               destination,
                               draws,
                               source,
                               entriesById,
                               matchSummariesByStage,
                               schematic,
                               competitionStages,
                               penaltiesByStage));
        }

        rules.Sort(static (a, b) => string.CompareOrdinal(a.FeedKey, b.FeedKey));
        var configuredVolume = rules.Sum(rule => rule.Seats.Count);
        var resolvedCount = rules.Sum(rule => rule.Seats.Count(seat => seat.EntryId is not null));
        return new StructureInboundCompositionDto(
            configuredVolume,
            resolvedCount,
            rules);
    }

    private static StructureInboundFeedRuleDto BuildRule(
        string feedKey,
        Guid sourceStageId,
        int volume,
        QualificationPath? qualPath,
        ProgressionPath? progPath,
        Stage destination,
        StageDraws draws,
        Stage sourceStage,
        IReadOnlyDictionary<EntryId, CompetitionEntry> entriesById,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
        StageSchematicDto schematic,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var seats = new List<StructureInboundFeedSeatDto>(volume);
        var usedSchematicCases = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < volume; i++)
        {
            seats.Add(ResolveSeat(
                qualPath,
                progPath,
                destination,
                draws,
                sourceStage,
                entriesById,
                matchSummariesByStage,
                schematic,
                usedSchematicCases,
                competitionStages,
                penaltiesByStage));
        }

        var qualificationPath = qualPath is not null
            ? StructureInboundFeedPathProjection.MapQualificationPath(qualPath, sourceStage)
            : null;
        var progressionPath = progPath is not null
            ? StructureInboundFeedPathProjection.MapProgressionPath(progPath, sourceStage)
            : null;

        return new StructureInboundFeedRuleDto(
            feedKey,
            sourceStageId,
            seats,
            qualificationPath,
            progressionPath);
    }

    private static StructureInboundFeedSeatDto ResolveSeat(
        QualificationPath? qualPath,
        ProgressionPath? progPath,
        Stage destination,
        StageDraws draws,
        Stage sourceStage,
        IReadOnlyDictionary<EntryId, CompetitionEntry> entriesById,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
        StageSchematicDto schematic,
        HashSet<string> usedSchematicCases,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        EntryId? entryId = null;

        if (qualPath is not null)
        {
            entryId = InboundFeedSeatResolver.ResolveQualificationEntry(
                qualPath,
                destination,
                sourceStage,
                matchSummariesByStage,
                penaltiesByStage);
        }
        else if (progPath is not null)
        {
            entryId = InboundFeedSeatResolver.ResolveProgressionEntry(
                progPath,
                destination,
                sourceStage,
                matchSummariesByStage);
        }

        entryId ??= ResolveFromSchematicInboundCase(
            qualPath,
            progPath,
            sourceStage,
            schematic,
            usedSchematicCases);

        var placed = InboundFeedSeatResolver.IsInboundSeatPlaced(
            destination,
            draws,
            sourceStage,
            qualPath,
            progPath,
            entryId,
            competitionStages);

        if (entryId is null)
        {
            return new StructureInboundFeedSeatDto(null, null, placed);
        }

        var resolvedId = entryId.Value;
        entriesById.TryGetValue(resolvedId, out var entry);
        var displayName = entry?.DisplayName;
        return new StructureInboundFeedSeatDto(resolvedId.Value, displayName, placed);
    }

    private static EntryId? ResolveFromSchematicInboundCase(
        QualificationPath? qualPath,
        ProgressionPath? progPath,
        Stage sourceStage,
        StageSchematicDto schematic,
        HashSet<string> usedSchematicCases)
    {
        foreach (var place in schematic.Cases)
        {
            var caseKey = CaseKey(place);
            if (usedSchematicCases.Contains(caseKey))
            {
                continue;
            }

            var origin = place.FeedOrigin;
            if (origin is null)
            {
                continue;
            }

            if (qualPath is not null)
            {
                if (origin.Kind != FeedKind.Qualification
                    || origin.SourceStageId != sourceStage.Id.Value)
                {
                    continue;
                }

                if (origin.PathOrder is { } order && order != qualPath.Order)
                {
                    continue;
                }

                usedSchematicCases.Add(caseKey);
                return EntryIdFromCase(place);
            }

            if (progPath is null) continue;
            if (origin.Kind != FeedKind.Progression
                || origin.SourceStageId != sourceStage.Id.Value)
            {
                continue;
            }

            if (!string.Equals(origin.SourcePairKey, progPath.SourcePairKey, StringComparison.Ordinal)
                || origin.Outcome != progPath.Outcome)
            {
                continue;
            }

            usedSchematicCases.Add(caseKey);
            return EntryIdFromCase(place);
        }

        return null;
    }

    private static string CaseKey(SchematicCaseDto place) =>
        $"{place.FormPosition.Kind}|{place.FormPosition.SlotKey}|{place.FormPosition.GroupId}|{place.FormPosition.Index}";

    private static EntryId? EntryIdFromCase(SchematicCaseDto place) =>
        place.Assignment is not null
            ? new EntryId(place.Assignment.EntryId)
            : place.Entry is not null
                ? new EntryId(place.Entry.EntryId)
                : null;
}

/// <summary>Inbound Qual/Prog composition projection for the Structure hub.</summary>
/// <param name="ConfiguredVolume">Total inbound seats configured toward this phase.</param>
/// <param name="ResolvedCount">Seats with a resolved entry identity.</param>
/// <param name="Rules">One row per inbound feed rule (aligned with SPA feed keys).</param>
/// <param name="Sources">Match progress of the qualification sources, when their planned matches are known.</param>
public sealed record StructureInboundCompositionDto(
    int ConfiguredVolume,
    int ResolvedCount,
    IReadOnlyList<StructureInboundFeedRuleDto> Rules,
    IReadOnlyList<StructureInboundSourceProgressDto>? Sources = null);

/// <summary>Match progress of one qualification source.</summary>
/// <param name="StageId">Source phase identity.</param>
/// <param name="FinishedMatches">Finished or cancelled matches.</param>
/// <param name="PlannedMatches">Created matches plus the planned matches that are not created yet.</param>
public sealed record StructureInboundSourceProgressDto(
    Guid StageId,
    int FinishedMatches,
    int PlannedMatches);

/// <summary>Team a feed rule will bring in, before the organizer applies it.</summary>
/// <param name="EntryId">Expected entry.</param>
/// <param name="DisplayName">Expected entry name.</param>
/// <param name="State">Whether the source can be applied now.</param>
public sealed record StructureInboundArrivalDto(
    Guid EntryId,
    string? DisplayName,
    StructureInboundArrivalState State);

/// <summary>Apply state of an expected team.</summary>
public enum StructureInboundArrivalState
{
    /// <summary>The source can be applied now.</summary>
    ToApply = 0,

    /// <summary>The source cannot be applied; the blocked sources explain why.</summary>
    Blocked = 1
}

/// <summary>Hub read projection of one qualification path (Composition Qualifiés labels).</summary>
public sealed record StructureInboundQualificationPathDto(
    int Order,
    SelectionMode SelectionMode,
    int SelectionValue,
    Guid DestinationStageId,
    int? SelectionEndValue = null,
    string? DestinationSlotKey = null,
    Guid? DestinationGroupId = null,
    bool DestinationForm = false,
    RankingScope? RankingScope = null,
    Guid? GroupId = null,
    string? GroupName = null,
    int? AcrossGroupsPosition = null,
    int? MinimumPoints = null);

/// <summary>Hub read projection of one progression path (Composition Qualifiés labels).</summary>
public sealed record StructureInboundProgressionPathDto(
    string SourcePairKey,
    ProgressionOutcome Outcome,
    Guid DestinationStageId,
    string? DestinationSlotKey = null,
    Guid? DestinationGroupId = null,
    bool DestinationForm = false,
    string? SourceLabel = null,
    int? MatchNumberInContainer = null);

/// <summary>One inbound feed rule and its seat resolutions.</summary>
/// <param name="FeedKey">Stable key of the rule.</param>
/// <param name="SourceStageId">Source phase identity.</param>
/// <param name="Seats">Seat resolutions. An expected team that is not applied yet never counts here.</param>
/// <param name="QualificationPath">Qualification path, for a qualification rule.</param>
/// <param name="ProgressionPath">Progression path, for a progression rule.</param>
/// <param name="Arrival">Expected team when the source result is final and the rule is not applied yet.</param>
public sealed record StructureInboundFeedRuleDto(
    string FeedKey,
    Guid SourceStageId,
    IReadOnlyList<StructureInboundFeedSeatDto> Seats,
    StructureInboundQualificationPathDto? QualificationPath = null,
    StructureInboundProgressionPathDto? ProgressionPath = null,
    StructureInboundArrivalDto? Arrival = null);

/// <summary>One seat within an inbound feed rule.</summary>
public sealed record StructureInboundFeedSeatDto(
    Guid? EntryId,
    string? DisplayName,
    bool Placed);

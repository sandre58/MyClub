// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutor.Reads.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Pipeline;

/// <content>
/// Named read methods (assemble DTOs; never SaveChanges).
/// </content>
public sealed partial class UseCaseExecutor
{
    private static readonly StageReadCapabilities StructureAndSlotsCapabilities = new(
        StageLoadProfile.Structure,
        true);

    /// <summary>
    /// Assembles <see cref="StructureViewDto"/> for the Structure hub.
    /// </summary>
    public async Task<StructureViewDto> GetStructureViewAsync(
        CompetitionId competitionId,
        CancellationToken cancellationToken = default)
    {
        var competition =
            await competitions.GetByIdReadOnlyAsync(competitionId, cancellationToken).ConfigureAwait(false)
            ?? throw new ApplicationFailureException(
                $"Competition '{competitionId}' was not found.",
                ApplicationErrorCodes.CompetitionNotFound);
        return await AssembleStructureViewAsync(competition, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Lists competitions for the organizer Competition List.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List item DTOs (possibly empty).</returns>
    public async Task<IReadOnlyList<CompetitionListItemDto>> ListCompetitionsAsync(
        CancellationToken cancellationToken = default)
    {
        var list = await competitions.ListRowsAsync(cancellationToken).ConfigureAwait(false);
        return CompetitionListAssembler.Assemble(list);
    }

    /// <summary>
    /// Loads a competition and assembles the minimal Home <see cref="WorkspaceSummaryDto"/>.
    /// </summary>
    /// <param name="competitionId">Competition identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Workspace summary.</returns>
    /// <exception cref="ApplicationFailureException">Thrown when the competition is missing.</exception>
    public async Task<WorkspaceSummaryDto> GetWorkspaceSummaryAsync(
        CompetitionId competitionId,
        CancellationToken cancellationToken = default)
    {
        var bundle = await LoadAttentionReadBundleAsync(competitionId, cancellationToken).ConfigureAwait(false);
        var penaltiesByStage = await LoadStandingPenaltiesAsync(bundle.Competition, cancellationToken).ConfigureAwait(false);
        var attention = NeedsAttentionAssembler.Assemble(
            bundle.Competition,
            bundle.Stages,
            bundle.DrawsByStage,
            bundle.MatchesByStage,
            penaltiesByStage);
        var analysis = bundle.Competition.Status is CompetitionStatus.Running or CompetitionStatus.Suspended
            ? CompletionAnalyzer.Analyze(bundle.Competition, bundle.Stages, bundle.DrawsByStage, bundle.MatchesByStage, penaltiesByStage)
            : null;

        return WorkspaceSummaryAssembler.Assemble(bundle.Competition, attention.Count, analysis);
    }

    /// <summary>
    /// Assembles Needs Attention for a competition (derived Read).
    /// </summary>
    /// <param name="competitionId">Competition identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Needs Attention DTO.</returns>
    public async Task<NeedsAttentionDto> GetNeedsAttentionAsync(
        CompetitionId competitionId,
        CancellationToken cancellationToken = default)
    {
        var bundle = await LoadAttentionReadBundleAsync(competitionId, cancellationToken).ConfigureAwait(false);
        var penaltiesByStage = await LoadStandingPenaltiesAsync(bundle.Competition, cancellationToken).ConfigureAwait(false);
        return NeedsAttentionAssembler.Assemble(bundle.Competition, bundle.Stages, bundle.DrawsByStage, bundle.MatchesByStage, penaltiesByStage);
    }

    /// <summary>
    /// Assembles the Overview Read projection for a competition.
    /// </summary>
    /// <param name="competitionId">Competition identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Overview view DTO.</returns>
    public async Task<OverviewViewDto> GetOverviewViewAsync(
        CompetitionId competitionId,
        CancellationToken cancellationToken = default)
    {
        var bundle = await LoadCompetitionReadBundleAsync(
            competitionId,
            CompetitionReadBundleSpec.Overview,
            cancellationToken).ConfigureAwait(false);
        var schedulesByStage = await stages
            .GetSchedulesReadOnlyAsync(bundle.Competition.StageIds, cancellationToken)
            .ConfigureAwait(false);
        var penaltiesByStage = await LoadStandingPenaltiesAsync(bundle.Competition, cancellationToken).ConfigureAwait(false);
        return OverviewAssembler.Assemble(bundle.Competition, bundle.Stages, bundle.DrawsByStage, bundle.MatchesByStage, schedulesByStage, penaltiesByStage);
    }

    /// <summary>
    /// Assembles Consultation (Results / Standings / Structure) for a competition.
    /// </summary>
    /// <param name="competitionId">Competition identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Consultation view DTO.</returns>
    public async Task<ConsultationViewDto> GetConsultationAsync(
        CompetitionId competitionId,
        CancellationToken cancellationToken = default)
    {
        var bundle = await LoadConsultationReadBundleAsync(competitionId, cancellationToken).ConfigureAwait(false);
        var schedulesByStage = await stages
            .GetSchedulesReadOnlyAsync(bundle.Competition.StageIds, cancellationToken)
            .ConfigureAwait(false);
        var penaltiesByStage = await LoadStandingPenaltiesAsync(bundle.Competition, cancellationToken).ConfigureAwait(false);
        return ConsultationAssembler.Assemble(bundle.Competition, bundle.Stages, bundle.MatchesByStage, schedulesByStage, penaltiesByStage);
    }

    /// <summary>
    /// Match Hub read surface — competition detail and all stage match lists in one load.
    /// </summary>
    /// <param name="competitionId">Competition identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Match Hub view.</returns>
    public async Task<MatchHubViewDto> GetMatchHubViewAsync(
        CompetitionId competitionId,
        CancellationToken cancellationToken = default)
    {
        var competition =
            await competitions.GetByIdReadOnlyAsync(competitionId, cancellationToken).ConfigureAwait(false)
            ?? throw new ApplicationFailureException(
                $"Competition '{competitionId}' was not found.",
                ApplicationErrorCodes.CompetitionNotFound);

        if (competition.StageIds.Count == 0)
        {
            var emptyDetail = CompetitionDetailAssembler.Assemble(competition, Array.Empty<StageSummaryRow>());
            return new MatchHubViewDto(emptyDetail, []);
        }

        var stageSummaries = await stages.ListSummariesReadOnlyAsync(competition.StageIds, cancellationToken)
            .ConfigureAwait(false);
        if (stageSummaries.Count != competition.StageIds.Count)
        {
            throw new ApplicationFailureException(
                "One or more competition stages were not found.",
                ApplicationErrorCodes.StageNotFound);
        }

        var detail = CompetitionDetailAssembler.Assemble(competition, stageSummaries);
        var structureStages = await stages
            .GetByIdsReadOnlyAsync(competition.StageIds, StageLoadProfile.Structure, cancellationToken)
            .ConfigureAwait(false);
        var rowsByStage = await matches
            .ListSummaryRowsByStageIdsReadOnlyAsync(competition.StageIds, cancellationToken)
            .ConfigureAwait(false);

        var schedulesByStage = await stages
            .GetSchedulesReadOnlyAsync(competition.StageIds, cancellationToken)
            .ConfigureAwait(false);

        var hubStages = new List<MatchHubStageMatchesDto>(structureStages.Count);
        foreach (var stage in structureStages)
        {
            var rows = rowsByStage.TryGetValue(stage.Id, out var list) ? list : [];
            var schedule = schedulesByStage.GetValueOrDefault(stage.Id);
            var summaries = MatchReadAssembler.AssembleSummaries(stage, schedule, competition, rows);
            hubStages.Add(new MatchHubStageMatchesDto(
                stage.Id.Value,
                stage.Name.Value,
                stage.Status,
                summaries));
        }

        return new MatchHubViewDto(detail, hubStages);
    }

    /// <summary>
    /// Loads a competition and its stages, then assembles <see cref="CompetitionDetailDto"/>.
    /// </summary>
    /// <param name="competitionId">Competition identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The competition overview.</returns>
    /// <exception cref="ApplicationFailureException">Thrown when the competition or a referenced stage is missing.</exception>
    public async Task<CompetitionDetailDto> GetCompetitionDetailAsync(
        CompetitionId competitionId,
        CancellationToken cancellationToken = default)
    {
        var competition =
            await competitions.GetByIdReadOnlyAsync(competitionId, cancellationToken).ConfigureAwait(false)
            ?? throw new ApplicationFailureException(
                $"Competition '{competitionId}' was not found.",
                ApplicationErrorCodes.CompetitionNotFound);

        var stageSummaries = await stages.ListSummariesReadOnlyAsync(competition.StageIds, cancellationToken)
            .ConfigureAwait(false);
        return stageSummaries.Count != competition.StageIds.Count
            ? throw new ApplicationFailureException(
                "One or more competition stages were not found.",
                ApplicationErrorCodes.StageNotFound)
            : CompetitionDetailAssembler.Assemble(competition, stageSummaries);
    }

    /// <summary>
    /// Loads a stage and its competition, then assembles <see cref="StageOverviewDto"/>.
    /// </summary>
    /// <param name="stageId">Stage identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The stage overview.</returns>
    /// <exception cref="ApplicationFailureException">Thrown when the stage or competition is missing.</exception>
    public async Task<StageOverviewDto> GetStageOverviewAsync(
        StageId stageId,
        CancellationToken cancellationToken = default)
    {
        var competitionId = await stages.GetCompetitionIdReadOnlyAsync(stageId, cancellationToken)
                                .ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Stage '{stageId}' was not found.",
                                ApplicationErrorCodes.StageNotFound);

        var competition = await competitions.GetByIdReadOnlyAsync(competitionId, cancellationToken)
                              .ConfigureAwait(false)
                          ?? throw new ApplicationFailureException(
                              $"Competition '{competitionId}' was not found.",
                              ApplicationErrorCodes.CompetitionNotFound);

        var batchIds = CompetitionStageBatch(stageId, competition.StageIds);
        var loaded = await stages
            .GetByIdsReadOnlyAsync(batchIds, StructureAndSlotsCapabilities, cancellationToken)
            .ConfigureAwait(false);

        var byId = loaded.ToDictionary(candidate => candidate.Id);
        if (!byId.TryGetValue(stageId, out var stage))
        {
            throw new ApplicationFailureException(
                $"Stage '{stageId}' was not found.",
                ApplicationErrorCodes.StageNotFound);
        }

        IReadOnlyList<Stage> competitionStages;
        if (competition.StageIds.Count == 0)
        {
            competitionStages = [stage];
        }
        else
        {
            if (competition.StageIds.Any(id => !byId.ContainsKey(id)))
            {
                throw new ApplicationFailureException(
                    "One or more competition stages were not found.",
                    ApplicationErrorCodes.StageNotFound);
            }

            competitionStages = [.. competition.StageIds.Select(id => byId[id])];
        }

        var draws = (await stages.GetDrawsReadOnlyAsync([stage.Id], cancellationToken).ConfigureAwait(false)).For(stage.Id);
        var snapshots = Array.Empty<MatchParticipantSnapshot>();
        if (!DrawActionEvaluator.NeedsGroupDraftParticipantRows(stage, draws))
        {
            return StageOverviewAssembler.Assemble(
                stage,
                draws,
                competition,
                competitionStages,
                snapshots,
                StructureSkeleton.CountAttachedMatches(stage) > 0);
        }

        var rows = await matches.ListSummaryRowsByStageReadOnlyAsync(stage.Id, cancellationToken)
            .ConfigureAwait(false);
        snapshots = [.. MaterializedParticipantSnapshots.FromSummaryRows(rows)];

        return StageOverviewAssembler.Assemble(
            stage,
            draws,
            competition,
            competitionStages,
            snapshots,
            StructureSkeleton.CountAttachedMatches(stage) > 0);
    }

    private static IReadOnlyList<StageId> CompetitionStageBatch(
        StageId stageId,
        IReadOnlyList<StageId> competitionStageIds) =>
        competitionStageIds.Count == 0
            ? [stageId]
            : competitionStageIds.Any(id => id.Equals(stageId))
                ? competitionStageIds
                : [stageId, .. competitionStageIds];

    /// <summary>
    /// Loads a stage schematic read model (form units + placed entries).
    /// </summary>
    /// <param name="stageId">Stage identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The stage schematic.</returns>
    /// <exception cref="ApplicationFailureException">Thrown when the stage or competition is missing.</exception>
    public async Task<StageSchematicDto> GetStageSchematicAsync(
        StageId stageId,
        CancellationToken cancellationToken = default)
    {
        var competitionId = await stages.GetCompetitionIdReadOnlyAsync(stageId, cancellationToken)
                                .ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Stage '{stageId}' was not found.",
                                ApplicationErrorCodes.StageNotFound);

        var competition = await competitions.GetByIdReadOnlyAsync(competitionId, cancellationToken)
                              .ConfigureAwait(false)
                          ?? throw new ApplicationFailureException(
                              $"Competition '{competitionId}' was not found.",
                              ApplicationErrorCodes.CompetitionNotFound);

        var batchIds = CompetitionStageBatch(stageId, competition.StageIds);
        var loaded = await stages
            .GetByIdsReadOnlyAsync(batchIds, StructureAndSlotsCapabilities, cancellationToken)
            .ConfigureAwait(false);

        var byId = loaded.ToDictionary(candidate => candidate.Id);
        if (!byId.TryGetValue(stageId, out var stage))
        {
            throw new ApplicationFailureException(
                $"Stage '{stageId}' was not found.",
                ApplicationErrorCodes.StageNotFound);
        }

        IReadOnlyList<Stage> competitionStages;
        if (competition.StageIds.Count == 0)
        {
            competitionStages = [stage];
        }
        else
        {
            if (competition.StageIds.Any(id => !byId.ContainsKey(id)))
            {
                throw new ApplicationFailureException(
                    "One or more competition stages were not found.",
                    ApplicationErrorCodes.StageNotFound);
            }

            competitionStages = [.. competition.StageIds.Select(id => byId[id])];
        }

        var matchSummariesByStage = competition.StageIds.Count == 0
            ? new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>> { [stageId] = [] }
            : await matches
                .ListSummaryRowsByStageIdsReadOnlyAsync(competition.StageIds, cancellationToken)
                .ConfigureAwait(false);

        matchSummariesByStage.TryGetValue(stageId, out var matchRows);
        var penaltiesByStage = await LoadStandingPenaltiesAsync(competition, cancellationToken).ConfigureAwait(false);
        var stageDraws = (await stages.GetDrawsReadOnlyAsync([stage.Id], cancellationToken).ConfigureAwait(false)).For(stage.Id);
        return StageSchematicAssembler.Assemble(
            stage,
            stageDraws,
            competition,
            competitionStages,
            penaltiesByStage,
            matchRows ?? [],
            matchSummariesByStage);
    }

    /// <summary>
    /// Lists matches for a stage as <see cref="MatchSummaryDto"/> rows (stable fixture/round order).
    /// </summary>
    /// <param name="stageId">Stage identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Match summaries (possibly empty).</returns>
    /// <exception cref="ApplicationFailureException">Thrown when the stage or competition is missing.</exception>
    public async Task<IReadOnlyList<MatchSummaryDto>> ListMatchesByStageAsync(
        StageId stageId,
        CancellationToken cancellationToken = default)
    {
        var stage = await stages.GetByIdReadOnlyAsync(stageId, StageLoadProfile.Structure, cancellationToken)
                        .ConfigureAwait(false)
                    ?? throw new ApplicationFailureException(
                        $"Stage '{stageId}' was not found.",
                        ApplicationErrorCodes.StageNotFound);

        var competition = await competitions.GetByIdReadOnlyAsync(stage.CompetitionId, cancellationToken)
                              .ConfigureAwait(false)
                          ?? throw new ApplicationFailureException(
                              $"Competition '{stage.CompetitionId}' was not found.",
                              ApplicationErrorCodes.CompetitionNotFound);

        var matchRows = await matches.ListSummaryRowsByStageReadOnlyAsync(stageId, cancellationToken)
            .ConfigureAwait(false);
        var schedule = await LoadStageScheduleReadOnlyAsync(stageId, cancellationToken).ConfigureAwait(false);
        return MatchReadAssembler.AssembleSummaries(stage, schedule, competition, matchRows);
    }

    /// <summary>
    /// Loads a match and assembles <see cref="MatchDetailDto"/> (no Winner).
    /// </summary>
    /// <param name="matchId">Match identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The match detail.</returns>
    /// <exception cref="ApplicationFailureException">Thrown when the match or competition is missing.</exception>
    public async Task<MatchDetailDto> GetMatchDetailAsync(
        MatchId matchId,
        CancellationToken cancellationToken = default)
    {
        var match = await matches.GetByIdReadOnlyAsync(matchId, cancellationToken).ConfigureAwait(false)
                    ?? throw new ApplicationFailureException(
                        $"Match '{matchId}' was not found.",
                        ApplicationErrorCodes.MatchNotFound);

        var competition = await competitions.GetByIdReadOnlyAsync(match.CompetitionId, cancellationToken)
                              .ConfigureAwait(false)
                          ?? throw new ApplicationFailureException(
                              $"Competition '{match.CompetitionId}' was not found.",
                              ApplicationErrorCodes.CompetitionNotFound);

        var stage = await stages.GetByIdReadOnlyAsync(match.StageId, StageLoadProfile.Structure, cancellationToken)
            .ConfigureAwait(false);
        var schedule = await LoadStageScheduleReadOnlyAsync(match.StageId, cancellationToken).ConfigureAwait(false);

        IReadOnlyList<Match>? fixtureMatches = null;
        if (stage is null) return MatchReadAssembler.AssembleDetail(match, competition, stage, schedule, fixtureMatches);
        var fixtureId = stage.FindFixtureIdContainingMatch(match.Id);
        if (fixtureId is not { } fid)
            return MatchReadAssembler.AssembleDetail(match, competition, stage, schedule, fixtureMatches);
        var fixture = stage.FindFixture(fid);
        if (fixture is null)
            return MatchReadAssembler.AssembleDetail(match, competition, stage, schedule, fixtureMatches);
        var loaded = new List<Match> { match };
        foreach (var attachment in fixture.Attachments)
        {
            if (attachment.MatchId.Equals(match.Id))
            {
                continue;
            }

            var sibling = await matches.GetByIdReadOnlyAsync(attachment.MatchId, cancellationToken)
                .ConfigureAwait(false);
            if (sibling is not null)
            {
                loaded.Add(sibling);
            }
        }

        fixtureMatches = loaded;

        return MatchReadAssembler.AssembleDetail(match, competition, stage, schedule, fixtureMatches);
    }
}

// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutor.Helpers.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Scheduling;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Pipeline;

/// <content>
/// Private loaders, guards, and mapping helpers shared by command/read partials.
/// </content>
public sealed partial class UseCaseExecutor
{
    private static DrawSummaryDto ToDrawSummary(StageId stageId, Draw draw) =>
        new(
            draw.Id.Value,
            stageId.Value,
            draw.Kind,
            draw.Status,
            draw.Resolution.State,
            draw.Resolution.State == DrawResolutionState.NoSolution);

    internal static ScheduleProposalDto ToScheduleProposal(SchedulingResult result)
    {
        var assignments = result.Schedule?.Assignments
            .Select(a => new ScheduleAssignmentDto(a.MatchId.Value, a.Start, a.ResourceId.Value)).ToArray() ?? [];
        var errors = result.Errors
            .Select(error => new ScheduleValidationErrorDto(error.Code, error.Message, [.. error.Subjects]))
            .ToArray();
        return new ScheduleProposalDto(
            result.IsSuccess,
            result.IsNoSolution,
            result.IsInvalidRequest,
            assignments,
            result.Outcome,
            errors);
    }

    private static MatchId[] ResolveScheduleTargets(
        Stage stage,
        IReadOnlyList<Match> loadedMatches,
        IReadOnlyList<Guid>? targetMatchIds)
    {
        if (targetMatchIds is { Count: > 0 })
        {
            MatchId[] requested = [.. targetMatchIds.Select(id => new MatchId(id))];
            string[] refused =
            [
                .. loadedMatches
                    .Where(match => requested.Contains(match.Id) && !ScheduleConflicts.IsSchedulable(match))
                    .Select(match => $"Match '{match.Id}' is {match.Status} and cannot be rescheduled.")
            ];
            return refused.Length > 0
                ? throw new ApplicationFailureException(
                    "GenerateSchedule targets matches that cannot be rescheduled.",
                    ApplicationErrorCodes.ScheduleGenerationFailure,
                    refused)
                : requested;
        }

        var attached = loadedMatches.Where(match => stage.HasMatch(match.Id)).ToArray();
        if (attached.Length == 0)
        {
            throw new ApplicationFailureException(
                "GenerateSchedule requires attached matches (materialize first).",
                ApplicationErrorCodes.ScheduleGenerationFailure);
        }

        MatchId[] schedulable = [.. attached.Where(ScheduleConflicts.IsSchedulable).Select(match => match.Id)];
        return schedulable.Length == 0
            ? throw new ApplicationFailureException(
                "GenerateSchedule has no match left to schedule.",
                ApplicationErrorCodes.ScheduleGenerationFailure)
            : schedulable;
    }

    private static void EnsureCompetitionAllowsConsequenceOperation(Competition competition)
    {
        if (competition.Status is CompetitionStatus.Completed or CompetitionStatus.Archived)
        {
            throw new ApplicationFailureException(
                $"Consequence operations are not allowed when competition is '{competition.Status}'.",
                ApplicationErrorCodes.ConsequenceOperationNotAllowed);
        }
    }

    private static void EnsureCompetitionAllowsLifecycleMutation(Competition competition)
    {
        if (competition.Status is CompetitionStatus.Completed or CompetitionStatus.Archived)
        {
            throw new ApplicationFailureException(
                $"Lifecycle mutations are not allowed when competition is '{competition.Status}'.",
                ApplicationErrorCodes.CompetitionClosed);
        }
    }

    private static void EnsureStatusAllowsMatchOperation(CompetitionStatus status)
    {
        if (status is CompetitionStatus.Completed or CompetitionStatus.Archived)
        {
            throw new ApplicationFailureException(
                $"Match operations are not allowed when competition is '{status}'.",
                ApplicationErrorCodes.MatchOperationNotAllowed);
        }
    }

    private static ScheduledParticipantRef ToSchedulingParticipant(EntryId? entryId) =>
        entryId is { } known
            ? ScheduledParticipantRef.Known(known)
            : ScheduledParticipantRef.UnknownStructural();

    private async Task<Stage> RequireStageAsync(StageId stageId, CancellationToken cancellationToken) =>
        await stages.GetByIdForUpdateAsync(stageId, cancellationToken).ConfigureAwait(false)
        ?? throw new ApplicationFailureException(
            $"Stage '{stageId}' was not found.",
            ApplicationErrorCodes.StageNotFound);

    private async Task<Competition> RequireCompetitionAsync(
        CompetitionId competitionId,
        CancellationToken cancellationToken) =>
        await competitions.GetByIdForUpdateAsync(competitionId, cancellationToken).ConfigureAwait(false)
        ?? throw new ApplicationFailureException(
            $"Competition '{competitionId}' was not found.",
            ApplicationErrorCodes.CompetitionNotFound);

    private async Task EnsureLogoMediaExistsAsync(Guid? logoMediaId, CancellationToken cancellationToken)
    {
        if (logoMediaId is null)
        {
            return;
        }

        if (!await mediaReferences.ExistsAsync(logoMediaId.Value, cancellationToken).ConfigureAwait(false))
        {
            throw new ApplicationFailureException(
                $"Media '{logoMediaId}' was not found.",
                ApplicationErrorCodes.MediaNotFound);
        }
    }

    private async Task<StructureViewDto> AssembleStructureViewAsync(
        Competition competition,
        CancellationToken cancellationToken)
    {
        var bundle = await LoadStructureReadBundleAsync(competition, cancellationToken).ConfigureAwait(false);
        var penaltiesByStage = await LoadStandingPenaltiesAsync(competition, cancellationToken).ConfigureAwait(false);
        return StructureViewAssembler.Assemble(
            bundle.Competition,
            bundle.Stages,
            bundle.DrawsByStage,
            penaltiesByStage,
            bundle.SheetMemberRefs,
            bundle.MatchSummariesByStage);
    }

    private async Task EnsureCompetitionAllowsMatchOperationAsync(
        CompetitionId competitionId,
        CancellationToken cancellationToken)
    {
        var competition =
            await competitions.GetByIdForUpdateAsync(competitionId, cancellationToken).ConfigureAwait(false)
            ?? throw new ApplicationFailureException(
                $"Competition '{competitionId}' was not found.",
                ApplicationErrorCodes.CompetitionNotFound);

        EnsureStatusAllowsMatchOperation(competition.Status);
    }

    private async Task<(Match Match, Stage Stage)> RequireMatchAndStageForOperationAsync(
        MatchId matchId,
        CancellationToken cancellationToken)
    {
        var match = await matches.GetByIdForUpdateAsync(matchId, cancellationToken).ConfigureAwait(false)
                    ?? throw new ApplicationFailureException(
                        $"Match '{matchId}' was not found.",
                        ApplicationErrorCodes.MatchNotFound);

        await EnsureCompetitionAllowsMatchOperationAsync(match.CompetitionId, cancellationToken)
            .ConfigureAwait(false);

        var stage = await stages.GetByIdForUpdateAsync(match.StageId, cancellationToken).ConfigureAwait(false)
                    ?? throw new ApplicationFailureException(
                        $"Stage '{match.StageId}' was not found.",
                        ApplicationErrorCodes.StageNotFound);
        StagePhaseExploitationGuard.EnsureSportiveExploitation(stage);
        return (match, stage);
    }

    /// <summary>
    /// Loads a match for a match-sheet command. The competition and the stage are only checked for their status.
    /// </summary>
    private async Task<Match> RequireMatchForSheetOperationAsync(
        MatchId matchId,
        CancellationToken cancellationToken)
    {
        var match = await matches.GetByIdForUpdateAsync(matchId, cancellationToken).ConfigureAwait(false)
                    ?? throw new ApplicationFailureException(
                        $"Match '{matchId}' was not found.",
                        ApplicationErrorCodes.MatchNotFound);

        var competitionStatus = await competitions
                                    .GetStatusReadOnlyAsync(match.CompetitionId, cancellationToken)
                                    .ConfigureAwait(false)
                                ?? throw new ApplicationFailureException(
                                    $"Competition '{match.CompetitionId}' was not found.",
                                    ApplicationErrorCodes.CompetitionNotFound);
        EnsureStatusAllowsMatchOperation(competitionStatus);

        var stageStatus = await stages.GetStatusReadOnlyAsync(match.StageId, cancellationToken).ConfigureAwait(false)
                          ?? throw new ApplicationFailureException(
                              $"Stage '{match.StageId}' was not found.",
                              ApplicationErrorCodes.StageNotFound);
        StagePhaseExploitationGuard.EnsureSportiveExploitation(stageStatus);
        return match;
    }

    private async Task<DisciplinaryRules> RequireDisciplinaryRulesAsync(
        CompetitionId competitionId,
        CancellationToken cancellationToken) =>
        await competitions.GetDisciplinaryRulesReadOnlyAsync(competitionId, cancellationToken).ConfigureAwait(false)
        ?? throw new ApplicationFailureException(
            $"Competition '{competitionId}' was not found.",
            ApplicationErrorCodes.CompetitionNotFound);

    private async Task EnsureCompetitionAllowsLifecycleMutationAsync(
        CompetitionId competitionId,
        CancellationToken cancellationToken)
    {
        var competition =
            await competitions.GetByIdForUpdateAsync(competitionId, cancellationToken).ConfigureAwait(false)
            ?? throw new ApplicationFailureException(
                $"Competition '{competitionId}' was not found.",
                ApplicationErrorCodes.CompetitionNotFound);

        EnsureCompetitionAllowsLifecycleMutation(competition);
    }

    private async Task<Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>> LoadMatchesByStageReadOnlyAsync(
        List<Stage> competitionStages,
        MatchLoadProfile profile,
        CancellationToken cancellationToken) =>
        competitionStages.Count == 0
            ? []
            : profile == MatchLoadProfile.SummaryRow
                ? await LoadSummaryRowsByStageReadOnlyAsync(competitionStages, cancellationToken).ConfigureAwait(false)
                : throw new ArgumentOutOfRangeException(
                    nameof(profile),
                    profile,
                    "CompetitionReadBundle supports SummaryRow match loads only.");

    private async Task<Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>> LoadSummaryRowsByStageReadOnlyAsync(
        List<Stage> competitionStages,
        CancellationToken cancellationToken)
    {
        if (competitionStages.Count == 0)
        {
            return [];
        }

        var stageIds = competitionStages.Select(stage => stage.Id).ToArray();
        var loaded = await matches
            .ListSummaryRowsByStageIdsReadOnlyAsync(stageIds, cancellationToken)
            .ConfigureAwait(false);
        var rowsByStage = new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>(competitionStages.Count);
        foreach (var stage in competitionStages)
        {
            rowsByStage[stage.Id] = loaded.TryGetValue(stage.Id, out var list)
                ? list
                : [];
        }

        return rowsByStage;
    }

    private async Task<Dictionary<StageId, IReadOnlyList<MatchAttentionSlice>>> LoadAttentionSlicesByStageReadOnlyAsync(
        List<Stage> competitionStages,
        CancellationToken cancellationToken)
    {
        if (competitionStages.Count == 0)
        {
            return [];
        }

        var stageIds = competitionStages.Select(stage => stage.Id).ToArray();
        var loaded = await matches
            .ListAttentionSlicesByStageIdsReadOnlyAsync(stageIds, cancellationToken)
            .ConfigureAwait(false);
        var matchesByStage = new Dictionary<StageId, IReadOnlyList<MatchAttentionSlice>>(competitionStages.Count);
        foreach (var stage in competitionStages)
        {
            matchesByStage[stage.Id] = loaded.TryGetValue(stage.Id, out var list)
                ? list
                : [];
        }

        return matchesByStage;
    }

    private async Task<Dictionary<StageId, IReadOnlyList<Match>>> LoadMatchesByStageReadOnlyAsync(
        List<Stage> competitionStages,
        CancellationToken cancellationToken)
    {
        if (competitionStages.Count == 0)
        {
            return [];
        }

        var stageIds = competitionStages.Select(stage => stage.Id).ToArray();
        var loaded = await matches.ListByStageIdsReadOnlyAsync(stageIds, cancellationToken).ConfigureAwait(false);
        var matchesByStage = new Dictionary<StageId, IReadOnlyList<Match>>(competitionStages.Count);
        foreach (var stage in competitionStages)
        {
            matchesByStage[stage.Id] = loaded.TryGetValue(stage.Id, out var list)
                ? list
                : [];
        }

        return matchesByStage;
    }

    private async Task<IReadOnlyList<Match>> LoadCompetitionMatchesAsync(
        Competition competition,
        CancellationToken cancellationToken)
    {
        if (competition.StageIds.Count == 0)
        {
            return [];
        }

        var competitionStages =
            await LoadCompetitionStagesForUpdateAsync(competition, cancellationToken).ConfigureAwait(false);
        var matchesByStage = await LoadMatchesByStageReadOnlyAsync(competitionStages, cancellationToken)
            .ConfigureAwait(false);
        return [.. matchesByStage.Values.SelectMany(stageMatches => stageMatches)];
    }

    private async Task<(List<Stage> Stages, IReadOnlyList<Match> Matches)>
        LoadCompetitionStagesAndMatchesForUpdateAsync(
            Competition competition,
            CancellationToken cancellationToken)
    {
        if (competition.StageIds.Count == 0)
        {
            return ([], []);
        }

        var competitionStages =
            await LoadCompetitionStagesForUpdateAsync(competition, cancellationToken).ConfigureAwait(false);
        var matchesByStage = await matches
            .ListByStageIdsForUpdateAsync(competition.StageIds, cancellationToken)
            .ConfigureAwait(false);
        var allMatches = new List<Match>();
        foreach (var stageId in competition.StageIds)
        {
            if (matchesByStage.TryGetValue(stageId, out var stageMatches))
            {
                allMatches.AddRange(stageMatches);
            }
        }

        return (competitionStages, allMatches);
    }

    private async Task<AttentionReadBundle> LoadAttentionReadBundleAsync(
        CompetitionId competitionId,
        CancellationToken cancellationToken)
    {
        var competition =
            await competitions.GetByIdReadOnlyAsync(competitionId, cancellationToken).ConfigureAwait(false)
            ?? throw new ApplicationFailureException(
                $"Competition '{competitionId}' was not found.",
                ApplicationErrorCodes.CompetitionNotFound);

        return await LoadAttentionReadBundleAsync(competition, cancellationToken).ConfigureAwait(false);
    }

    private async Task<AttentionReadBundle> LoadAttentionReadBundleAsync(
        Competition competition,
        CancellationToken cancellationToken)
    {
        var spec = CompetitionReadBundleSpec.Attention;
        var competitionStages = await LoadCompetitionStagesReadOnlyAsync(
            competition,
            spec.StageCapabilities,
            cancellationToken).ConfigureAwait(false);
        var matchesByStage = await LoadAttentionSlicesByStageReadOnlyAsync(
            competitionStages,
            cancellationToken).ConfigureAwait(false);
        var drawsByStage = await stages.GetDrawsReadOnlyAsync(competition.StageIds, cancellationToken).ConfigureAwait(false);
        return new AttentionReadBundle(competition, competitionStages, matchesByStage, drawsByStage);
    }

    private async Task<ConsultationReadBundle> LoadConsultationReadBundleAsync(
        CompetitionId competitionId,
        CancellationToken cancellationToken)
    {
        var competition =
            await competitions.GetByIdReadOnlyAsync(competitionId, cancellationToken).ConfigureAwait(false)
            ?? throw new ApplicationFailureException(
                $"Competition '{competitionId}' was not found.",
                ApplicationErrorCodes.CompetitionNotFound);

        return await LoadConsultationReadBundleAsync(competition, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ConsultationReadBundle> LoadConsultationReadBundleAsync(
        Competition competition,
        CancellationToken cancellationToken)
    {
        var spec = CompetitionReadBundleSpec.Consultation;
        var competitionStages = await LoadCompetitionStagesReadOnlyAsync(
            competition,
            spec.StageCapabilities,
            cancellationToken).ConfigureAwait(false);
        var matchesByStage = await LoadSummaryRowsByStageReadOnlyAsync(competitionStages, cancellationToken)
            .ConfigureAwait(false);
        return new ConsultationReadBundle(competition, competitionStages, matchesByStage);
    }

    private async Task<StructureReadBundle> LoadStructureReadBundleAsync(
        Competition competition,
        CancellationToken cancellationToken)
    {
        var spec = CompetitionReadBundleSpec.Structure;
        var competitionStagesReadOnly = await LoadCompetitionStagesReadOnlyAsync(
            competition,
            spec.StageCapabilities,
            cancellationToken).ConfigureAwait(false);
        var sheetMemberRefs = spec.MatchProfile == MatchLoadProfile.None
            ? await matches
                .ListSheetMemberRefsByCompetitionReadOnlyAsync(competition.Id, cancellationToken)
                .ConfigureAwait(false)
            : throw new InvalidOperationException("Structure bundle expects no match aggregate load.");
        var matchSummariesByStage = await LoadSummaryRowsByStageReadOnlyAsync(
                competitionStagesReadOnly,
                cancellationToken)
            .ConfigureAwait(false);
        var drawsByStage = await stages.GetDrawsReadOnlyAsync(competition.StageIds, cancellationToken).ConfigureAwait(false);
        return new StructureReadBundle(
            competition,
            competitionStagesReadOnly,
            sheetMemberRefs,
            matchSummariesByStage,
            drawsByStage);
    }

    private async Task<StageDraws> LoadDrawsForUpdateAsync(StageId stageId, CancellationToken cancellationToken) =>
        await stages.FindDrawsForUpdateAsync(stageId, cancellationToken).ConfigureAwait(false)
        ?? new StageDraws(stageId);

    private Task<IReadOnlyDictionary<StageId, StageSchedule>> LoadSchedulesForUpdateAsync(
        IReadOnlyList<StageId> stageIds,
        CancellationToken cancellationToken) =>
        stages.GetSchedulesForUpdateAsync(stageIds, cancellationToken);

    private async Task<IReadOnlyDictionary<StageId, StageStandingPenalties>> LoadStandingPenaltiesAsync(
        Competition competition,
        CancellationToken cancellationToken) =>
        await stages.GetStandingPenaltiesReadOnlyAsync(competition.StageIds, cancellationToken)
            .ConfigureAwait(false);

    private async Task<StageSchedule?> LoadStageScheduleReadOnlyAsync(
        StageId stageId,
        CancellationToken cancellationToken)
    {
        var schedules = await stages.GetSchedulesReadOnlyAsync([stageId], cancellationToken).ConfigureAwait(false);
        return schedules.GetValueOrDefault(stageId);
    }

    private async Task<IReadOnlyList<MatchPlacement>> LoadStagePlacementsReadOnlyAsync(
        StageId stageId,
        CancellationToken cancellationToken)
    {
        var schedule = await LoadStageScheduleReadOnlyAsync(stageId, cancellationToken).ConfigureAwait(false);
        return schedule?.Placements ?? [];
    }

    private async Task<CompetitionReadBundle> LoadCompetitionReadBundleAsync(
        CompetitionId competitionId,
        CompetitionReadBundleSpec spec,
        CancellationToken cancellationToken)
    {
        var competition =
            await competitions.GetByIdReadOnlyAsync(competitionId, cancellationToken).ConfigureAwait(false)
            ?? throw new ApplicationFailureException(
                $"Competition '{competitionId}' was not found.",
                ApplicationErrorCodes.CompetitionNotFound);

        return await LoadCompetitionReadBundleAsync(competition, spec, cancellationToken).ConfigureAwait(false);
    }

    private async Task<CompetitionReadBundle> LoadCompetitionReadBundleAsync(
        Competition competition,
        CompetitionReadBundleSpec spec,
        CancellationToken cancellationToken)
    {
        var competitionStages = await LoadCompetitionStagesReadOnlyAsync(
            competition,
            spec.StageCapabilities,
            cancellationToken).ConfigureAwait(false);
        var matchesByStage =
            await LoadMatchesByStageReadOnlyAsync(competitionStages, spec.MatchProfile, cancellationToken)
                .ConfigureAwait(false);
        var drawsByStage = await stages.GetDrawsReadOnlyAsync(competition.StageIds, cancellationToken).ConfigureAwait(false);
        return new CompetitionReadBundle(competition, competitionStages, matchesByStage, drawsByStage);
    }

    private async Task<List<Stage>> LoadCompetitionStagesForUpdateAsync(
        Competition competition,
        CancellationToken cancellationToken)
    {
        if (competition.StageIds.Count == 0)
        {
            return [];
        }

        var loaded = await stages.GetByIdsForUpdateAsync(competition.StageIds, cancellationToken)
            .ConfigureAwait(false);
        return loaded.Count != competition.StageIds.Count
            ? throw new ApplicationFailureException(
                "One or more competition stages were not found.",
                ApplicationErrorCodes.StageNotFound)
            : [.. loaded];
    }

    private async Task<List<Stage>> LoadCompetitionStagesReadOnlyAsync(
        Competition competition,
        StageReadCapabilities capabilities,
        CancellationToken cancellationToken)
    {
        if (competition.StageIds.Count == 0)
        {
            return [];
        }

        var loaded = await stages.GetByIdsReadOnlyAsync(competition.StageIds, capabilities, cancellationToken)
            .ConfigureAwait(false);
        return loaded.Count != competition.StageIds.Count
            ? throw new ApplicationFailureException(
                "One or more competition stages were not found.",
                ApplicationErrorCodes.StageNotFound)
            : [.. loaded];
    }

    private async Task<Dictionary<StageId, IReadOnlyList<Match>>> LoadDestinationMatchesForProgressionReplaceAsync(
        StageId upstreamStageId,
        IReadOnlyList<Stage> competitionStages,
        CancellationToken cancellationToken)
    {
        var destinationStageIds = competitionStages
            .Where(stage => !stage.Id.Equals(upstreamStageId))
            .Select(stage => stage.Id)
            .ToArray();

        return destinationStageIds.Length == 0
            ? []
            : new Dictionary<StageId, IReadOnlyList<Match>>(
                await matches.ListByStageIdsForUpdateAsync(destinationStageIds, cancellationToken)
                    .ConfigureAwait(false));
    }

    /// <summary>
    /// Resolves the match competition id, then runs <paramref name="write" /> under the competition lock.
    /// The delegate loads match, stage, and competition aggregates it mutates.
    /// </summary>
    private async Task ExecuteOnMatchCompetitionAsync(
        MatchId matchId,
        Func<CancellationToken, Task> write,
        CancellationToken cancellationToken)
    {
        var competitionId = await matches.GetCompetitionIdReadOnlyAsync(matchId, cancellationToken)
                                .ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Match '{matchId}' was not found.",
                                ApplicationErrorCodes.MatchNotFound);
        await unitOfWork.ExecuteExclusiveAsync(competitionId, write, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the competition id, then runs <paramref name="write" /> under the competition lock.
    /// The delegate loads the aggregates it mutates.
    /// </summary>
    private async Task ExecuteOnStageCompetitionAsync(
        StageId stageId,
        Func<CancellationToken, Task> write,
        CancellationToken cancellationToken)
    {
        var competitionId = await stages.GetCompetitionIdReadOnlyAsync(stageId, cancellationToken)
                                .ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Stage '{stageId}' was not found.",
                                ApplicationErrorCodes.StageNotFound);
        await unitOfWork.ExecuteExclusiveAsync(competitionId, write, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Runs <paramref name="write" /> under the competition lock. The delegate loads what it mutates.
    /// </summary>
    private Task ExecuteOnCompetitionAsync(
        CompetitionId competitionId,
        Func<CancellationToken, Task> write,
        CancellationToken cancellationToken) =>
        unitOfWork.ExecuteExclusiveAsync(competitionId, write, cancellationToken);
}

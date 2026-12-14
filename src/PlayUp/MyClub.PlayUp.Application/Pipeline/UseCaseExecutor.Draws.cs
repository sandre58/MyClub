// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutor.Draws.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Stages.ApplyStageTieFormatEdits;
using MyClub.PlayUp.Application.Stages.CascadeReplace;
using MyClub.PlayUp.Application.Stages.ReleaseResolution;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Scheduling;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Pipeline;

public sealed partial class UseCaseExecutor
{
    /// <summary>
    /// Loads a stage, runs <see cref="PublishDraw"/>, and saves changes.
    /// </summary>
    /// <param name="stageId">Stage that owns the draw.</param>
    /// <param name="drawId">Draw identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the draw is published and persisted.</returns>
    /// <exception cref="ApplicationFailureException">Thrown when the stage does not exist.</exception>
    public async Task PublishDrawAsync(
        StageId stageId,
        DrawId drawId,
        CancellationToken cancellationToken = default)
    {
        var competitionId = Guid.Empty;
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await stages.GetByIdForUpdateAsync(stageId, innerToken).ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Stage '{stageId}' was not found.",
                                ApplicationErrorCodes.StageNotFound);

                await EnsureCompetitionAllowsLifecycleMutationAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);

                await PublishDrawOnLoadedStageAsync(stage, drawId, innerToken).ConfigureAwait(false);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                competitionId = stage.CompetitionId.Value;
            },
            cancellationToken).ConfigureAwait(false);
        LogDrawPublished(logger, stageId.Value, drawId.Value, competitionId);
    }

    /// <summary>
    /// Orchestrates Publish then Apply as two durable steps (not one Domain transaction).
    /// Publish runs under the competition lock and is committed before Apply.
    /// Tracked entities are cleared between the commits so Apply loads the stage again under its own lock.
    /// An Apply failure leaves the draw published.
    /// </summary>
    /// <param name="stageId">Stage that owns the draw.</param>
    /// <param name="drawId">Draw identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when both steps succeed, or fails after a durable Publish.</returns>
    /// <exception cref="ApplicationFailureException">Thrown when the stage does not exist or Apply fails.</exception>
    public async Task PublishAndApplyDrawAsync(
        StageId stageId,
        DrawId drawId,
        CancellationToken cancellationToken = default)
    {
        var competitionId = Guid.Empty;
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await stages.GetByIdForUpdateAsync(stageId, innerToken).ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Stage '{stageId}' was not found.",
                                ApplicationErrorCodes.StageNotFound);

                await EnsureCompetitionAllowsLifecycleMutationAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);

                await PublishDrawOnLoadedStageAsync(stage, drawId, innerToken).ConfigureAwait(false);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                competitionId = stage.CompetitionId.Value;
            },
            cancellationToken).ConfigureAwait(false);
        LogDrawPublished(logger, stageId.Value, drawId.Value, competitionId);

        unitOfWork.ClearTrackedChanges();
        await ApplyDrawAsync(stageId, drawId, cancellationToken).ConfigureAwait(false);
    }

    private async Task PublishDrawOnLoadedStageAsync(Stage stage, DrawId drawId, CancellationToken cancellationToken)
    {
        var draw = stage.GetDraw(drawId);
        if (draw.Kind == DrawResolutionKind.Swiss)
        {
            var competition = await RequireCompetitionAsync(stage.CompetitionId, cancellationToken)
                .ConfigureAwait(false);
            var competitionStages = await LoadCompetitionStagesForUpdateAsync(competition, cancellationToken)
                .ConfigureAwait(false);
            PublishDraw.Execute(
                stage,
                drawId,
                clock,
                competition: competition,
                competitionStages: competitionStages);
            return;
        }

        PublishDraw.Execute(stage, drawId, clock);
    }

    /// <summary>
    /// Assigns an entry to a Swiss round 1 case on a draft draw.
    /// </summary>
    public async Task AssignSwissDrawCaseAsync(
        StageId stageId,
        DrawId drawId,
        string caseKey,
        EntryId? entryId,
        EntryId? expectedEntryId,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);
                var competitionStages = await LoadCompetitionStagesForUpdateAsync(competition, innerToken)
                    .ConfigureAwait(false);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                var mutated = AssignSwissDrawCase.Execute(
                    competition,
                    stage,
                    drawId,
                    caseKey,
                    entryId,
                    expectedEntryId,
                    competitionStages,
                    clock,
                    stageMatches);
                if (mutated)
                {
                    await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                }
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Clears a Swiss round 1 case on a draft draw.
    /// </summary>
    public async Task ClearSwissDrawCaseAsync(
        StageId stageId,
        DrawId drawId,
        string caseKey,
        EntryId? expectedEntryId,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);
                var competitionStages = await LoadCompetitionStagesForUpdateAsync(competition, innerToken)
                    .ConfigureAwait(false);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                var mutated = ClearSwissDrawCase.Execute(
                    competition,
                    stage,
                    drawId,
                    caseKey,
                    expectedEntryId,
                    competitionStages,
                    clock,
                    stageMatches);
                if (mutated)
                {
                    await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                }
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Loads a stage, runs <see cref="CancelDraw"/>, and saves changes.
    /// </summary>
    /// <param name="stageId">Stage that owns the draw.</param>
    /// <param name="drawId">Draw identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the draw is cancelled and persisted.</returns>
    /// <exception cref="ApplicationFailureException">Thrown when the stage does not exist.</exception>
    public async Task CancelDrawAsync(
        StageId stageId,
        DrawId drawId,
        CancellationToken cancellationToken = default)
    {
        var competitionId = Guid.Empty;
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await stages.GetByIdForUpdateAsync(stageId, innerToken).ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Stage '{stageId}' was not found.",
                                ApplicationErrorCodes.StageNotFound);

                await EnsureCompetitionAllowsLifecycleMutationAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);

                CancelDraw.Execute(stage, drawId, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                competitionId = stage.CompetitionId.Value;
            },
            cancellationToken).ConfigureAwait(false);
        LogDrawCancelled(logger, stageId.Value, drawId.Value, competitionId);
    }

    /// <summary>
    /// Loads a stage, runs <see cref="ReleaseDrawAlignedPlacements"/>, and saves once.
    /// </summary>
    /// <param name="stageId">Stage that owns the draw.</param>
    /// <param name="drawId">Draw whose resolution defines aligned placements.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Released vs skipped counts.</returns>
    public async Task<ReleaseDrawAlignedPlacementsDto> ReleaseDrawAlignedPlacementsAsync(
        StageId stageId,
        DrawId drawId,
        CancellationToken cancellationToken = default)
    {
        ReleaseDrawAlignedPlacementsDto? dto = null;
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await stages.GetByIdForUpdateAsync(stageId, innerToken).ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Stage '{stageId}' was not found.",
                                ApplicationErrorCodes.StageNotFound);

                await EnsureCompetitionAllowsLifecycleMutationAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);

                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                var result = ReleaseDrawAlignedPlacements.Execute(stage, drawId, clock, stageMatches);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                LogDrawAlignedPlacementsReleased(
                    logger,
                    stageId.Value,
                    drawId.Value,
                    stage.CompetitionId.Value,
                    result.ReleasedCount,
                    result.SkippedCount);
                dto = new ReleaseDrawAlignedPlacementsDto(result.ReleasedCount, result.SkippedCount);
            },
            cancellationToken).ConfigureAwait(false);
        return dto ?? new ReleaseDrawAlignedPlacementsDto(0, 0);
    }

    /// <summary>
    /// Loads a stage, runs <see cref="ApplyDraw"/>, and saves once.
    /// </summary>
    /// <param name="stageId">Stage that owns the draw.</param>
    /// <param name="drawId">Draw identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the draw is applied and persisted.</returns>
    /// <exception cref="ApplicationFailureException">Thrown when the stage cannot be loaded.</exception>
    public async Task ApplyDrawAsync(
        StageId stageId,
        DrawId drawId,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await stages.GetByIdForUpdateAsync(stageId, innerToken).ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Stage '{stageId}' was not found.",
                                ApplicationErrorCodes.StageNotFound);

                await EnsureCompetitionAllowsLifecycleMutationAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);

                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                var result = ApplyDraw.Execute(stage, drawId, clock, stageMatches);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                LogDrawApplied(
                    logger,
                    stageId.Value,
                    drawId.Value,
                    stage.CompetitionId.Value,
                    result.CreatedMatches.Count);
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Loads a stage, runs <see cref="RedoDraw"/> (cancel → release → preview), and saves once.
    /// </summary>
    /// <param name="stageId">Stage that owns the draw.</param>
    /// <param name="drawId">Applied draw to redo.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The new draw's identity and generation outcome.</returns>
    public async Task<DrawGenerationDto> RedoDrawAsync(
        StageId stageId,
        DrawId drawId,
        CancellationToken cancellationToken = default)
    {
        DrawGenerationDto? dto = null;
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await stages.GetByIdForUpdateAsync(stageId, innerToken).ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Stage '{stageId}' was not found.",
                                ApplicationErrorCodes.StageNotFound);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken).ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);

                var competitionStages = await LoadCompetitionStagesForUpdateAsync(competition, innerToken)
                    .ConfigureAwait(false);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                var result = RedoDraw.Execute(
                    stage,
                    drawId,
                    clock,
                    competitionStages,
                    stageMatches,
                    competition);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                var newDraw = stage.GetDraw(result.DrawId);
                LogDrawRedone(logger, stageId.Value, drawId.Value, newDraw.Id.Value, stage.CompetitionId.Value);
                dto = new DrawGenerationDto(
                    newDraw.Id.Value,
                    result.IsResolved,
                    result.IsNoSolution,
                    newDraw.Status,
                    newDraw.Resolution.State);
            },
            cancellationToken).ConfigureAwait(false);
        return dto ?? throw new InvalidOperationException("Draw redo did not run.");
    }

    /// <summary>
    /// Creates a Draft Draw on a stage.
    /// </summary>
    /// <param name="stageId">Stage that owns the draw.</param>
    /// <param name="kind">Resolution kind.</param>
    /// <param name="intent">
    /// Applied on create. Groups <see cref="DrawInputsIntent.Rerun"/> refuses an occupied grid before any draft exists.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task<DrawSummaryDto> CreateDrawAsync(
        StageId stageId,
        DrawResolutionKind kind,
        DrawInputsIntent intent = DrawInputsIntent.Default,
        CancellationToken cancellationToken = default)
    {
        DrawSummaryDto? dto = null;
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);
                var competitionStages = await LoadCompetitionStagesForUpdateAsync(competition, innerToken)
                    .ConfigureAwait(false);
                var draw = CreateDraw.Execute(
                    stage,
                    kind,
                    clock,
                    competitionStages: competitionStages,
                    intent: intent);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                dto = ToDrawSummary(stage.Id, draw);
            },
            cancellationToken).ConfigureAwait(false);
        return dto ?? throw new InvalidOperationException("Draw create did not run.");
    }

    /// <summary>
    /// Configures default draw inputs from phase CompositionEntries.
    /// </summary>
    /// <param name="stageId">Stage that owns the draw.</param>
    /// <param name="drawId">Draw to configure.</param>
    /// <param name="intent">
    /// <see cref="DrawInputsIntent.Default"/> keeps Fixed* from occupancy.
    /// <see cref="DrawInputsIntent.Rerun"/> = full redraw, Fixed* empty.
    /// <see cref="DrawInputsIntent.Partial"/> draws unplaced teams into free slots only.
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task<DrawSummaryDto> ConfigureDrawInputsAsync(
        StageId stageId,
        DrawId drawId,
        DrawInputsIntent intent = DrawInputsIntent.Default,
        CancellationToken cancellationToken = default)
    {
        DrawSummaryDto? dto = null;
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);
                var competitionStages = await LoadCompetitionStagesForUpdateAsync(competition, innerToken)
                    .ConfigureAwait(false);
                var draw = stage.GetDraw(drawId);
                var inputs = draw.Kind == DrawResolutionKind.Swiss
                    ? DrawInputsFactory.CreateSwiss(competition, stage)
                    : intent == DrawInputsIntent.Partial
                        ? DrawInputsFactory.CreatePartial(stage, competitionStages, draw.Kind)
                        : DrawInputsFactory.CreateDefault(stage, draw.Kind, intent);
                ConfigureDrawInputs.Execute(stage, drawId, inputs, competitionStages, intent);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                dto = ToDrawSummary(stage.Id, stage.GetDraw(drawId));
            },
            cancellationToken).ConfigureAwait(false);
        return dto ?? throw new InvalidOperationException("Draw input configuration did not run.");
    }

    /// <summary>
    /// Generates a draw resolution (or NoSolution) for a Draft draw.
    /// </summary>
    public async Task<DrawGenerationDto> GenerateDrawAsync(
        StageId stageId,
        DrawId drawId,
        CancellationToken cancellationToken = default)
    {
        DrawGenerationDto? dto = null;
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);
                var competitionStages = await LoadCompetitionStagesForUpdateAsync(competition, innerToken)
                    .ConfigureAwait(false);
                var draw = stage.GetDraw(drawId);
                DrawGenerationResult result;
                if (draw.Kind == DrawResolutionKind.Swiss)
                {
                    var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                        .ConfigureAwait(false);
                    result = GenerateSwissDrawResolution.Execute(
                        competition,
                        stage,
                        drawId,
                        clock,
                        competitionStages,
                        stageMatches: stageMatches);
                }
                else
                {
                    IReadOnlyList<string>? slotTargets = draw.Kind == DrawResolutionKind.Slot
                        ? stage.PlaceableSlotKeys
                        : null;
                    IReadOnlyList<GroupId>? groupTargets = draw.Kind == DrawResolutionKind.Group
                        ? stage.Groups.Select(group => group.Id).ToArray()
                        : null;
                    result = GenerateDrawResolution.Execute(
                        stage,
                        drawId,
                        clock,
                        competitionStages,
                        slotTargets,
                        groupTargets);
                }

                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                var updated = draw.Kind == DrawResolutionKind.Swiss
                    ? SwissRoundOneDrawSupport.TryGetActiveSwissDraw(stage) ?? stage.GetDraw(drawId)
                    : stage.GetDraw(drawId);
                dto = new DrawGenerationDto(
                    updated.Id.Value,
                    result.IsResolved,
                    result.IsNoSolution,
                    updated.Status,
                    updated.Resolution.State);
            },
            cancellationToken).ConfigureAwait(false);
        return dto ?? throw new InvalidOperationException("Draw generation did not run.");
    }
}

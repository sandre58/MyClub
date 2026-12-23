// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutor.Draws.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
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

                var draws = await LoadDrawsForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                PublishDraw.Execute(stage, draws, drawId, clock, stageMatches);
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

                var draws = await LoadDrawsForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                PublishDraw.Execute(stage, draws, drawId, clock, stageMatches);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                competitionId = stage.CompetitionId.Value;
            },
            cancellationToken).ConfigureAwait(false);
        LogDrawPublished(logger, stageId.Value, drawId.Value, competitionId);

        unitOfWork.ClearTrackedChanges();
        await ApplyDrawAsync(stageId, drawId, cancellationToken).ConfigureAwait(false);
    }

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

                var draws = await LoadDrawsForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                CancelDraw.Execute(stage, draws, drawId, clock);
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
        var competitionId = Guid.Empty;
        var releasedCount = 0;
        var skippedCount = 0;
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

                var draws = await LoadDrawsForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                var result = ReleaseDrawAlignedPlacements.Execute(stage, draws, drawId, clock, stageMatches);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                competitionId = stage.CompetitionId.Value;
                releasedCount = result.ReleasedCount;
                skippedCount = result.SkippedCount;
            },
            cancellationToken).ConfigureAwait(false);
        LogDrawAlignedPlacementsReleased(
            logger,
            stageId.Value,
            drawId.Value,
            competitionId,
            releasedCount,
            skippedCount);
        return new ReleaseDrawAlignedPlacementsDto(releasedCount, skippedCount);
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

                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                EnsureCompetitionAllowsLifecycleMutation(competition);

                var draws = await LoadDrawsForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                ApplyDraw.Execute(stage, draws, drawId, clock, stageMatches);
                WithdrawnEntryForfeit.SettlePlacedMatches(competition, [stage], stageMatches, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                competitionId = stage.CompetitionId.Value;
            },
            cancellationToken).ConfigureAwait(false);
        LogDrawApplied(logger, stageId.Value, drawId.Value, competitionId);
    }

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
        var competitionId = Guid.Empty;
        var newDrawId = Guid.Empty;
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
                var draws = await LoadDrawsForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                var result = RedoDraw.Execute(stage, draws, drawId, clock, competitionStages, stageMatches, randomSource);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                var newDraw = draws.GetDraw(result.DrawId);
                competitionId = stage.CompetitionId.Value;
                newDrawId = newDraw.Id.Value;
                dto = new DrawGenerationDto(
                    newDraw.Id.Value,
                    result.IsResolved,
                    result.IsNoSolution,
                    newDraw.Status,
                    newDraw.Resolution.State);
            },
            cancellationToken).ConfigureAwait(false);
        LogDrawRedone(logger, stageId.Value, drawId.Value, newDrawId, competitionId);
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
                var existingDraws = await stages.FindDrawsForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                var draws = existingDraws ?? new StageDraws(stageId);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                var draw = CreateDraw.Execute(
                    stage,
                    draws,
                    kind,
                    clock,
                    competitionStages,
                    stageMatches,
                    intent);
                if (existingDraws is null)
                {
                    stages.AddDraws(draws);
                }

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
                var draws = await LoadDrawsForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                var draw = draws.GetDraw(drawId);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                var inputs = intent == DrawInputsIntent.Partial
                    ? DrawInputsFactory.CreatePartial(stage, draws, competitionStages, draw.Kind)
                    : DrawInputsFactory.CreateDefault(stage, draw.Kind, intent);
                ConfigureDrawInputs.Execute(stage, draws, drawId, inputs, competitionStages, intent, stageMatches);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                dto = ToDrawSummary(stage.Id, draws.GetDraw(drawId));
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
                var draws = await LoadDrawsForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                var draw = draws.GetDraw(drawId);
                var slotTargets = draw.Kind == DrawResolutionKind.Slot
                    ? stage.PlaceableSlotKeys
                    : null;
                IReadOnlyList<GroupId>? groupTargets = draw.Kind == DrawResolutionKind.Group
                    ? stage.Groups.Select(group => group.Id).ToArray()
                    : null;
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                var result = GenerateDrawResolution.Execute(
                    stage,
                    draws,
                    drawId,
                    clock,
                    competitionStages,
                    slotTargets,
                    groupTargets,
                    randomSource: randomSource,
                    stageMatches: stageMatches);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
                var updated = draws.GetDraw(drawId);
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

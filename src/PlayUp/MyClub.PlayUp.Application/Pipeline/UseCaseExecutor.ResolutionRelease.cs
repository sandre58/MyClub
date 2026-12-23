// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutor.ResolutionRelease.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Stages.CascadeReplace;
using MyClub.PlayUp.Application.Stages.ReleaseResolution;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;

namespace MyClub.PlayUp.Application.Pipeline;

public sealed partial class UseCaseExecutor
{
    /// <summary>
    /// Backfills persisted resolution provenance for all stages of a competition (idempotent rattrapage).
    /// </summary>
    /// <param name="competitionId">Competition identity.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Counter report for the run.</returns>
    public async Task<BackfillResolutionProvenanceReport> BackfillResolutionProvenanceAsync(
        CompetitionId competitionId,
        CancellationToken cancellationToken = default)
    {
        BackfillResolutionProvenanceReport? report = null;
        await ExecuteOnCompetitionAsync(
            competitionId,
            async innerToken =>
            {
                var competition = await RequireCompetitionAsync(competitionId, innerToken).ConfigureAwait(false);
                CompetitionStageGuard.EnsureStagesWritable(competition);
                var competitionStages =
                    await LoadCompetitionStagesForUpdateAsync(competition, innerToken).ConfigureAwait(false);
                var stageIds = competitionStages.Select(stage => stage.Id).ToArray();
                var matchesByStage = stageIds.Length == 0
                    ? new Dictionary<StageId, IReadOnlyList<Match>>()
                    : await matches.ListByStageIdsForUpdateAsync(stageIds, innerToken).ConfigureAwait(false);

                var penaltiesByStage = await LoadStandingPenaltiesAsync(competition, innerToken).ConfigureAwait(false);
                var drawsByStage = await stages.GetDrawsReadOnlyAsync(competition.StageIds, innerToken).ConfigureAwait(false);
                report = BackfillResolutionProvenance.Execute(
                    competition,
                    competitionStages,
                    drawsByStage,
                    penaltiesByStage,
                    matchesByStage);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return report!;
    }

    /// <summary>
    /// Previews a cascade replacement without persisting it.
    /// </summary>
    public async Task<CascadeReplaceResult> PreviewCascadeReplaceAsync(
        StageId stageId,
        CascadeReplaceTarget target,
        CancellationToken cancellationToken = default)
    {
        var (competition, stageList, matchList) =
            await LoadCascadeReadAsync(stageId, cancellationToken).ConfigureAwait(false);
        var penaltiesByStage = await LoadStandingPenaltiesAsync(competition, cancellationToken).ConfigureAwait(false);
        var drawsByStage = await stages.GetDrawsReadOnlyAsync(competition.StageIds, cancellationToken).ConfigureAwait(false);
        return CascadeReplace.Plan(competition, stageId, target, stageList, drawsByStage, matchList, clock, penaltiesByStage);
    }

    /// <summary>
    /// Confirms a cascade replacement when <paramref name="versionToken" /> still matches, then saves once.
    /// </summary>
    public async Task<CascadeReplaceResult> ConfirmCascadeReplaceAsync(
        StageId stageId,
        CascadeReplaceTarget target,
        string versionToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(versionToken))
        {
            throw new ApplicationFailureException(
                "A cascade confirmation requires the preview version token.",
                ApplicationErrorCodes.CascadeReplaceConflict);
        }

        var competitionId = await stages.GetCompetitionIdReadOnlyAsync(stageId, cancellationToken)
                                .ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Stage '{stageId}' was not found.",
                                ApplicationErrorCodes.StageNotFound);
        CascadeReplaceResult? result = null;
        await unitOfWork.ExecuteExclusiveAsync(
            competitionId,
            async innerToken =>
            {
                var (competition, stageList, matchList) =
                    await LoadCascadeForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                var penaltiesByStage = await LoadStandingPenaltiesAsync(competition, innerToken).ConfigureAwait(false);
                var drawsByStage = await stages.GetDrawsReadOnlyAsync(competition.StageIds, innerToken).ConfigureAwait(false);
                var current = CascadeReplaceVersion.Compute(stageList, matchList, drawsByStage, penaltiesByStage);
                if (!string.Equals(current, versionToken, StringComparison.Ordinal))
                {
                    throw new ApplicationFailureException(
                        "The cascade was confirmed against a state that has changed.",
                        ApplicationErrorCodes.CascadeReplaceConflict);
                }

                result = CascadeReplace.Execute(
                    competition,
                    stageId,
                    target,
                    stageList,
                    drawsByStage,
                    matchList,
                    clock,
                    penaltiesByStage);
                WithdrawnEntryForfeit.SettlePlacedMatches(competition, stageList, matchList, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return result ?? throw new InvalidOperationException("Cascade confirmation did not run.");
    }

    /// <summary>
    /// Previews a resolution release without persisting it.
    /// </summary>
    public async Task<ResolutionReleaseResult> PreviewResolutionReleaseAsync(
        StageId stageId,
        ResolutionReleaseTarget target,
        CancellationToken cancellationToken = default)
    {
        var (competition, stageList, matchList) =
            await LoadCascadeReadAsync(stageId, cancellationToken).ConfigureAwait(false);
        var penaltiesByStage = await LoadStandingPenaltiesAsync(competition, cancellationToken).ConfigureAwait(false);
        var drawsByStage = await stages.GetDrawsReadOnlyAsync(competition.StageIds, cancellationToken).ConfigureAwait(false);
        return ReleaseResolution.Plan(competition, stageId, target, stageList, drawsByStage, matchList, clock, penaltiesByStage);
    }

    /// <summary>
    /// Confirms a resolution release when <paramref name="versionToken" /> still matches, then saves once.
    /// </summary>
    public async Task<ResolutionReleaseResult> ConfirmResolutionReleaseAsync(
        StageId stageId,
        ResolutionReleaseTarget target,
        string versionToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(versionToken))
        {
            throw new ApplicationFailureException(
                "A release confirmation requires the preview version token.",
                ApplicationErrorCodes.ResolutionReleaseConflict);
        }

        var competitionId = await stages.GetCompetitionIdReadOnlyAsync(stageId, cancellationToken)
                                .ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Stage '{stageId}' was not found.",
                                ApplicationErrorCodes.StageNotFound);
        ResolutionReleaseResult? result = null;
        await unitOfWork.ExecuteExclusiveAsync(
            competitionId,
            async innerToken =>
            {
                var (competition, stageList, matchList) =
                    await LoadCascadeForUpdateAsync(stageId, innerToken).ConfigureAwait(false);
                var penaltiesByStage = await LoadStandingPenaltiesAsync(competition, innerToken).ConfigureAwait(false);
                var drawsByStage = await stages.GetDrawsReadOnlyAsync(competition.StageIds, innerToken).ConfigureAwait(false);
                var current = CascadeReplaceVersion.Compute(stageList, matchList, drawsByStage, penaltiesByStage);
                if (!string.Equals(current, versionToken, StringComparison.Ordinal))
                {
                    throw new ApplicationFailureException(
                        "The release was confirmed against a state that has changed.",
                        ApplicationErrorCodes.ResolutionReleaseConflict);
                }

                result = ReleaseResolution.Execute(
                    competition,
                    stageId,
                    target,
                    stageList,
                    drawsByStage,
                    matchList,
                    clock,
                    penaltiesByStage);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return result ?? throw new InvalidOperationException("Resolution release did not run.");
    }

    /// <summary>
    /// Previews a grouped release of definitive places fed by <paramref name="sourceId" /> without persisting it.
    /// </summary>
    public async Task<DefinitiveResolutionReleaseResult> PreviewDefinitiveResolutionReleaseAsync(
        StageId sourceId,
        StageId? destinationId,
        CancellationToken cancellationToken = default)
    {
        var (competition, stageList, matchList) =
            await LoadCascadeReadAsync(sourceId, cancellationToken).ConfigureAwait(false);
        var penaltiesByStage = await LoadStandingPenaltiesAsync(competition, cancellationToken).ConfigureAwait(false);
        var drawsByStage = await stages.GetDrawsReadOnlyAsync(competition.StageIds, cancellationToken).ConfigureAwait(false);
        return ReleaseDefinitiveResolutions.Plan(
            competition,
            sourceId,
            destinationId,
            stageList,
            drawsByStage,
            matchList,
            clock,
            penaltiesByStage);
    }

    /// <summary>
    /// Confirms a grouped release when the token and the place list still match, then saves once.
    /// </summary>
    public async Task<DefinitiveResolutionReleaseResult> ConfirmDefinitiveResolutionReleaseAsync(
        StageId sourceId,
        StageId? destinationId,
        string versionToken,
        IReadOnlyList<DefinitiveResolutionReleasePlace> places,
        CancellationToken cancellationToken = default)
    {
        var competitionId = await stages.GetCompetitionIdReadOnlyAsync(sourceId, cancellationToken)
                                .ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Stage '{sourceId}' was not found.",
                                ApplicationErrorCodes.StageNotFound);
        DefinitiveResolutionReleaseResult? result = null;
        await unitOfWork.ExecuteExclusiveAsync(
            competitionId,
            async innerToken =>
            {
                var (competition, stageList, matchList) =
                    await LoadCascadeForUpdateAsync(sourceId, innerToken).ConfigureAwait(false);
                var penaltiesByStage = await LoadStandingPenaltiesAsync(competition, innerToken).ConfigureAwait(false);
                var drawsByStage = await stages.GetDrawsReadOnlyAsync(competition.StageIds, innerToken).ConfigureAwait(false);
                result = ReleaseDefinitiveResolutions.Execute(
                    competition,
                    sourceId,
                    destinationId,
                    versionToken,
                    places,
                    stageList,
                    drawsByStage,
                    matchList,
                    clock,
                    penaltiesByStage);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return result ?? throw new InvalidOperationException("Definitive resolution release did not run.");
    }

    /// <summary>
    /// Previews a grouped release of definitive places whose source phase was deleted.
    /// The route is the surviving destination. A missing destination is not found.
    /// </summary>
    public async Task<DefinitiveResolutionReleaseResult> PreviewDeletedSourceDefinitiveReleaseAsync(
        StageId destinationId,
        CancellationToken cancellationToken = default)
    {
        var (competition, stageList, matchList) =
            await LoadCascadeReadAsync(destinationId, cancellationToken).ConfigureAwait(false);
        var penaltiesByStage = await LoadStandingPenaltiesAsync(competition, cancellationToken).ConfigureAwait(false);
        var drawsByStage = await stages.GetDrawsReadOnlyAsync(competition.StageIds, cancellationToken).ConfigureAwait(false);
        return ReleaseDefinitiveResolutions.Plan(
            competition,
            null,
            destinationId,
            stageList,
            drawsByStage,
            matchList,
            clock,
            penaltiesByStage);
    }

    /// <summary>
    /// Confirms that deleted-source release when the token and the place list still match, then saves once.
    /// </summary>
    public async Task<DefinitiveResolutionReleaseResult> ConfirmDeletedSourceDefinitiveReleaseAsync(
        StageId destinationId,
        string versionToken,
        IReadOnlyList<DefinitiveResolutionReleasePlace> places,
        CancellationToken cancellationToken = default)
    {
        var competitionId = await stages.GetCompetitionIdReadOnlyAsync(destinationId, cancellationToken)
                                .ConfigureAwait(false)
                            ?? throw new ApplicationFailureException(
                                $"Stage '{destinationId}' was not found.",
                                ApplicationErrorCodes.StageNotFound);
        DefinitiveResolutionReleaseResult? result = null;
        await unitOfWork.ExecuteExclusiveAsync(
            competitionId,
            async innerToken =>
            {
                var (competition, stageList, matchList) =
                    await LoadCascadeForUpdateAsync(destinationId, innerToken).ConfigureAwait(false);
                var penaltiesByStage = await LoadStandingPenaltiesAsync(competition, innerToken).ConfigureAwait(false);
                var drawsByStage = await stages.GetDrawsReadOnlyAsync(competition.StageIds, innerToken).ConfigureAwait(false);
                result = ReleaseDefinitiveResolutions.Execute(
                    competition,
                    null,
                    destinationId,
                    versionToken,
                    places,
                    stageList,
                    drawsByStage,
                    matchList,
                    clock,
                    penaltiesByStage);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
        return result ?? throw new InvalidOperationException("Definitive resolution release did not run.");
    }
}

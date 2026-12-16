// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutor.Rules.cs" company="Stéphane ANDRE">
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
    /// Sets Championship / Groups match generation format (locale).
    /// </summary>
    public async Task ReplaceStageMatchGenerationFormatAsync(
        StageId stageId,
        MatchGenerationFormat format,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                ReplaceStageMatchGenerationFormat.Execute(stage, competition, format);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Sets Swiss planned round count K (locale).
    /// </summary>
    public async Task ReplaceStageSwissSettingsAsync(
        StageId stageId,
        int roundCount,
        int? teamCount = null,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                ReplaceStageSwissSettings.Execute(stage, competition, roundCount, teamCount);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Replaces progression rules on a stage (null/empty clears).
    /// </summary>
    public async Task ReplaceStageProgressionRulesAsync(
        StageId stageId,
        IReadOnlyList<ProgressionPathSpec>? paths,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                StructureOperationalExitEditGuard.EnsureStatusAllowsExitEditWithoutMatches(stage, "Progression rules");
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                var competitionStages = await LoadCompetitionStagesForUpdateAsync(competition, innerToken)
                    .ConfigureAwait(false);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                var destinationMatches = await LoadDestinationMatchesForProgressionReplaceAsync(
                        stageId,
                        competitionStages,
                        innerToken)
                    .ConfigureAwait(false);
                ReplaceStageProgressionRules.Execute(
                    stage,
                    paths,
                    clock,
                    competitionStages,
                    stageMatches,
                    destinationMatches);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Replaces progression rules from authoring intents (null/empty clears).
    /// </summary>
    public async Task ReplaceStageProgressionIntentsAsync(
        StageId stageId,
        IReadOnlyList<ProgressionIntentSpec>? intents,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                StructureOperationalExitEditGuard.EnsureStatusAllowsExitEditWithoutMatches(stage, "Progression rules");
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                var competitionStages = await LoadCompetitionStagesForUpdateAsync(competition, innerToken)
                    .ConfigureAwait(false);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                var destinationMatches = await LoadDestinationMatchesForProgressionReplaceAsync(
                        stageId,
                        competitionStages,
                        innerToken)
                    .ConfigureAwait(false);
                ReplaceStageProgressionRules.Execute(
                    stage,
                    intents,
                    clock,
                    competitionStages,
                    stageMatches,
                    destinationMatches);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Replaces qualification rules on a stage from legacy path specs (null/empty clears).
    /// A <see cref="StageStatus.Running"/> stage with no qualification Apply on its own graph
    /// issues <see cref="ICompetitionRepository.CountStagesReadOnlyAsync"/> before the refusal.
    /// That query belongs to this write path, not to Structure reads.
    /// </summary>
    public async Task ReplaceStageQualificationRulesAsync(
        StageId stageId,
        IReadOnlyList<QualificationPathSpec>? paths,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var (competitionStages, stageMatches) =
                    await LoadQualificationReplaceScopeAsync(stage, innerToken).ConfigureAwait(false);
                ReplaceStageQualificationRules.Execute(stage, paths, clock, competitionStages, stageMatches);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Replaces qualification rules from authoring intents (null/empty clears).
    /// A <see cref="StageStatus.Running"/> stage with no qualification Apply on its own graph
    /// issues <see cref="ICompetitionRepository.CountStagesReadOnlyAsync"/> before the refusal.
    /// That query belongs to this write path, not to Structure reads.
    /// </summary>
    public async Task ReplaceStageQualificationIntentsAsync(
        StageId stageId,
        IReadOnlyList<QualificationIntentSpec>? intents,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var (competitionStages, stageMatches) =
                    await LoadQualificationReplaceScopeAsync(stage, innerToken).ConfigureAwait(false);
                ReplaceStageQualificationRules.Execute(stage, intents, clock, competitionStages, stageMatches);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Loads the stages needed to see a qualification Apply. A Running or Completed stage with no Apply
    /// on its own graph refuses before the competition aggregate and the match graph when it is the only stage.
    /// The extra <see cref="ICompetitionRepository.CountStagesReadOnlyAsync"/> query runs on this write path
    /// when the stage is <see cref="StageStatus.Running"/> and stores no qualification Apply.
    /// </summary>
    private async Task<(List<Stage> Stages, IReadOnlyList<Match> Matches)> LoadQualificationReplaceScopeAsync(
        Stage stage,
        CancellationToken cancellationToken)
    {
        if (await RefuseQualificationReplaceBeforeScopeLoadAsync(stage, cancellationToken).ConfigureAwait(false))
        {
            StructureOperationalExitEditGuard.EnsureStatusAllowsExitEditWithoutMatches(stage, "Qualification rules");
        }

        var competition = await RequireCompetitionAsync(stage.CompetitionId, cancellationToken)
            .ConfigureAwait(false);
        var competitionStages = await LoadCompetitionStagesForUpdateAsync(competition, cancellationToken)
            .ConfigureAwait(false);
        if (stage.Status is StageStatus.Completed
            || !QualificationResolutionApplyWitness.Exists(stage, competitionStages))
        {
            StructureOperationalExitEditGuard.EnsureStatusAllowsExitEditWithoutMatches(stage, "Qualification rules");
        }

        var stageMatches = await matches.ListByStageForUpdateAsync(stage.Id, cancellationToken)
            .ConfigureAwait(false);
        return (competitionStages, stageMatches);
    }

    /// <summary>
    /// True when status forbids the edit and no sibling stage can hold the qualification Apply witness.
    /// Calls <see cref="ICompetitionRepository.CountStagesReadOnlyAsync"/> only on this write path,
    /// for a <see cref="StageStatus.Running"/> stage with no qualification Apply on its own graph.
    /// </summary>
    private async Task<bool> RefuseQualificationReplaceBeforeScopeLoadAsync(
        Stage stage,
        CancellationToken cancellationToken)
    {
        if (stage.Status is StageStatus.Completed)
        {
            return true;
        }

        if (stage.Status is StageStatus.Draft or StageStatus.Ready
            || QualificationResolutionApplyWitness.Exists(stage, [stage]))
        {
            return false;
        }

        var stageCount = await competitions
            .CountStagesReadOnlyAsync(stage.CompetitionId, cancellationToken)
            .ConfigureAwait(false);
        return stageCount == 1;
    }

    /// <summary>
    /// Replaces placement award rules on a stage (null/empty clears). Configuration only — no award resolution.
    /// </summary>
    public async Task ReplaceStagePlacementAwardRulesAsync(
        StageId stageId,
        IReadOnlyList<PlacementAwardPathSpec>? paths,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                ReplaceStagePlacementAwardRules.Execute(stage, paths, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Replaces StandingRules on a classifying stage (allowed after Start). No standing recalculation write-side.
    /// </summary>
    public async Task ReplaceStageStandingRulesAsync(
        StageId stageId,
        StandingRules standingRules,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                ReplaceStageStandingRules.Execute(stage, competition, standingRules, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Specializes MatchRules on a stage (unbinds changed heritable parts).
    /// </summary>
    public async Task ReplaceStageMatchRulesAsync(
        StageId stageId,
        MatchRules matchRules,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                ReplaceStageMatchRules.Execute(stage, competition, matchRules, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Rebinds Match or Standing heritable parts to Competition defaults.
    /// </summary>
    public async Task BindStageRegulationAsync(
        StageId stageId,
        string scope,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                BindStageRegulation.Execute(stage, competition, scope, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Replaces or clears DrawRules on a stage.
    /// </summary>
    public async Task ReplaceStageDrawRulesAsync(
        StageId stageId,
        DrawRules? drawRules,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                ReplaceStageDrawRules.Execute(stage, competition, drawRules, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Replaces or clears the stage default TieFormat.
    /// </summary>
    public async Task ReplaceStageDefaultTieFormatAsync(
        StageId stageId,
        TieFormat? tieFormat,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                ReplaceStageDefaultTieFormat.Execute(stage, competition, tieFormat, stageMatches, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Replaces or clears a Round's TieFormat.
    /// </summary>
    public async Task ReplaceRoundTieFormatAsync(
        StageId stageId,
        RoundId roundId,
        TieFormat? tieFormat,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                ReplaceRoundTieFormat.Execute(stage, competition, roundId, tieFormat, stageMatches, clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Atomically applies default and per-round TieFormat edits.
    /// </summary>
    public async Task ApplyStageTieFormatEditsAsync(
        StageId stageId,
        TieFormat? defaultTieFormat,
        bool replaceDefault,
        IReadOnlyList<StageTieFormatRoundEdit> roundEdits,
        CancellationToken cancellationToken = default) =>
        await ExecuteOnStageCompetitionAsync(
            stageId,
            async innerToken =>
            {
                var stage = await RequireStageAsync(stageId, innerToken).ConfigureAwait(false);
                var competition = await RequireCompetitionAsync(stage.CompetitionId, innerToken)
                    .ConfigureAwait(false);
                var stageMatches = await matches.ListByStageForUpdateAsync(stageId, innerToken)
                    .ConfigureAwait(false);
                ApplyStageTieFormatEdits.Execute(
                    stage,
                    competition,
                    defaultTieFormat,
                    replaceDefault,
                    roundEdits,
                    stageMatches,
                    clock);
                await unitOfWork.SaveChangesAsync(innerToken).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
}

// -----------------------------------------------------------------------
// <copyright file="CompleteCompetition.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Competitions;

/// <summary>
/// Application use case: close a competition via <see cref="Competition.Complete"/>.
/// </summary>
/// <remarks>
/// <see cref="CompletionMode.Normal"/> requires sporting completeness (Application gate).
/// Administrative / Abandoned may close an incomplete competition.
/// Running or Suspended stages are completed with the competition.
/// Does not apply Standing, Qualification, Progression, Finish, Draw, or Schedule.
/// </remarks>
public static class CompleteCompetition
{
    /// <summary>
    /// Completes the competition when allowed.
    /// </summary>
    /// <param name="competition">Target competition.</param>
    /// <param name="mode">Completion manner.</param>
    /// <param name="analysis">Derived sporting-completeness analysis.</param>
    /// <param name="clock">Clock for domain events.</param>
    /// <param name="stages">Competition stages. When omitted, stages are left unchanged.</param>
    /// <param name="matchesByStage">Matches keyed by stage, required to cancel unfillable matches on Normal completion.</param>
    /// <param name="penaltiesByStage">Standing penalties keyed by stage id (stages without penalties are absent).</param>
    /// <exception cref="ApplicationFailureException">
    /// Thrown when Normal completion is refused because the competition is incomplete.
    /// </exception>
    public static void Execute(
        Competition competition,
        CompletionMode mode,
        CompletionAnalysis analysis,
        IClock clock,
        IReadOnlyList<Stage>? stages = null,
        IReadOnlyDictionary<StageId, IReadOnlyList<Match>>? matchesByStage = null,
        IReadOnlyDictionary<StageId, StageStandingPenalties>? penaltiesByStage = null)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(clock);

        if (mode == CompletionMode.Normal && !analysis.IsSportivelyComplete)
        {
            var reasonCodes = analysis.Reasons.Select(reason => reason.Code).ToArray();
            var detail = reasonCodes.Length == 0
                ? "Competition is not sportively complete."
                : $"Competition is not sportively complete: {string.Join(", ", reasonCodes)}.";
            throw new ApplicationFailureException(
                detail,
                ApplicationErrorCodes.CompletionNotAllowed,
                reasonCodes);
        }

        if (stages is not null)
        {
            CompleteOpenStages(competition, mode, stages, matchesByStage, penaltiesByStage, clock);
        }

        competition.Complete(mode, clock);
    }

    private static void CompleteOpenStages(
        Competition competition,
        CompletionMode mode,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<Match>>? matchesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties>? penaltiesByStage,
        IClock clock)
    {
        foreach (var stage in stages)
        {
            if (stage.Status is not (StageStatus.Running or StageStatus.Suspended))
            {
                continue;
            }

            if (mode == CompletionMode.Normal)
            {
                var stageMatches = matchesByStage?.GetValueOrDefault(stage.Id) ?? [];
                var otherMatches = matchesByStage is null
                    ? []
                    : matchesByStage
                        .Where(pair => !pair.Key.Equals(stage.Id))
                        .SelectMany(pair => pair.Value)
                        .ToArray();
                CompleteStage.Execute(
                    stage,
                    stageMatches,
                    clock,
                    stages,
                    otherMatches,
                    competition,
                    penaltiesByStage);
                continue;
            }

            stage.Complete(clock);
        }
    }
}

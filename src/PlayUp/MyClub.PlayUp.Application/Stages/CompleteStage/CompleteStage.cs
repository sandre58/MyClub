// -----------------------------------------------------------------------
// <copyright file="CompleteStage.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: complete a Running (or Suspended) stage when every planned match exists
/// and is played or cancelled. Cup matches that can never be played are cancelled first.
/// </summary>
/// <remarks>
/// Domain owns the lifecycle transition (<see cref="Stage.Complete"/>). Caller loads the stage and
/// its matches, invokes this use case, then calls <c>IUnitOfWork.SaveChangesAsync</c> once.
/// </remarks>
public static class CompleteStage
{
    /// <summary>
    /// Machine reason when one or more matches are not <see cref="MatchStatus.Finished"/> or
    /// <see cref="MatchStatus.Cancelled"/> and can still be played.
    /// </summary>
    public const string ReasonOpenMatches = "OpenMatches";

    /// <summary>
    /// Machine reason when a planned confrontation is missing or can still be played.
    /// </summary>
    public const string ReasonMissingPlannedMatches = PlannedMatchCompletion.ReasonMissingPlannedMatches;

    /// <summary>
    /// Completes <paramref name="stage" /> when every planned match exists and is finished,
    /// cancelled, or unfillable. Unfillable matches are cancelled.
    /// </summary>
    /// <param name="stage">Stage aggregate.</param>
    /// <param name="stageMatches">Matches attached to the stage (may be empty).</param>
    /// <param name="clock">Clock for domain events.</param>
    /// <param name="competitionStages">
    /// All competition stages. When omitted, only <paramref name="stage" /> can feed its own places.
    /// </param>
    /// <param name="otherStageMatches">Matches of the other stages that may feed this one.</param>
    /// <param name="competition">
    /// Owning competition. When omitted, no place fed by qualification is considered lost.
    /// </param>
    /// <param name="penaltiesByStage">Standing penalties keyed by stage id (stages without penalties are absent).</param>
    /// <exception cref="ApplicationFailureException">
    /// Thrown when at least one match is still open and can be played, or a planned match is missing.
    /// </exception>
    public static void Execute(
        Stage stage,
        IReadOnlyList<Match> stageMatches,
        IClock clock,
        IReadOnlyList<Stage>? competitionStages = null,
        IReadOnlyList<Match>? otherStageMatches = null,
        Competition? competition = null,
        IReadOnlyDictionary<StageId, StageStandingPenalties>? penaltiesByStage = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(stageMatches);
        ArgumentNullException.ThrowIfNull(clock);

        var stages = competitionStages ?? [stage];
        var penalties = penaltiesByStage ?? new Dictionary<StageId, StageStandingPenalties>();
        var matchesByStage = StageStartReadinessGuard.ToSummaryRows([.. stageMatches, .. otherStageMatches ?? []])
            .GroupBy(row => row.StageId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<MatchSummaryRow>)[.. group]);
        if (!matchesByStage.ContainsKey(stage.Id))
        {
            matchesByStage[stage.Id] = StageStartReadinessGuard.ToSummaryRows(stageMatches);
        }

        var reasons = new List<string>();
        if (competition is not null)
        {
            var planned = PlannedMatchCompletion.Evaluate(
                competition,
                stage,
                stages,
                matchesByStage,
                penalties);
            if (planned.MissingPlannedMatchCount > 0)
            {
                reasons.Add(ReasonMissingPlannedMatches);
            }
        }

        var openMatches = stageMatches
            .Where(match => match.Status is not (MatchStatus.Finished or MatchStatus.Cancelled))
            .ToArray();
        var unfillable = UnfillableCupMatches.Find(
            stage,
            stages,
            matchesByStage,
            competition,
            penalties);
        if (openMatches.Any(match => !unfillable.Contains(match.Id)))
        {
            reasons.Add(ReasonOpenMatches);
        }

        if (reasons.Count > 0)
        {
            throw new ApplicationFailureException(
                "Stage cannot be completed while matches are still open or planned matches are missing.",
                ApplicationErrorCodes.StageCompletionBlocked,
                reasons);
        }

        stage.Complete(clock);
        foreach (var match in openMatches)
        {
            match.Cancel(clock);
        }
    }
}

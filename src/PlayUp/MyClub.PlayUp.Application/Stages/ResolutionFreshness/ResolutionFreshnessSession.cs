// -----------------------------------------------------------------------
// <copyright file="ResolutionFreshnessSession.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// One full resolution-freshness replay, then incremental recomputes on the same loaded graph.
/// </summary>
internal sealed class ResolutionFreshnessSession
{
    private ResolutionFreshnessSession(
        Competition competition,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        Competition = competition;
        DrawsByStage = drawsByStage;
        PenaltiesByStage = penaltiesByStage;
        Stages = [];
        Summaries = new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>();
    }

    public Competition Competition { get; }

    public IReadOnlyDictionary<StageId, StageDraws> DrawsByStage { get; }

    public IReadOnlyDictionary<StageId, StageStandingPenalties> PenaltiesByStage { get; }

    public IReadOnlyList<Stage> Stages { get; private set; }

    public IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>> Summaries { get; private set; }

    public IReadOnlyList<ResolutionOccupantAssessment> Assessments { get; private set; } = [];

    internal static ResolutionFreshnessSession BeginFull(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        var session = new ResolutionFreshnessSession(competition, drawsByStage, penaltiesByStage);
        session.Rebind(stages, matchSummariesByStage);
        return session;
    }

    internal ResolutionFreshnessSession Fork() =>
        new(Competition, DrawsByStage, PenaltiesByStage);

    internal void Rebind(
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage)
    {
        Stages = stages;
        Summaries = matchSummariesByStage ?? new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>();
        Replay();
    }

    internal void Replay() =>
        Assessments =
        [
            .. ResolutionFreshnessDetector.AnalyzeAssessments(
                Competition,
                Stages,
                DrawsByStage,
                Summaries,
                PenaltiesByStage)
        ];
}

// -----------------------------------------------------------------------
// <copyright file="ResolutionFreshnessInspection.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// One full resolution-freshness replay for a loaded competition graph.
/// Recompute with <see cref="Refresh"/> when stages or match rows change during a command.
/// </summary>
public sealed class ResolutionFreshnessInspection
{
    /// <summary>
    /// Gets the number of full analyses since the last <see cref="ResetFullAnalysisCountForTests"/>.
    /// </summary>
    internal static int FullAnalysisCountForTests { get; private set; }

    internal static void ResetFullAnalysisCountForTests() => FullAnalysisCountForTests = 0;

    private ResolutionFreshnessInspection(IReadOnlyList<ResolutionOccupantAssessment> assessments) =>
        Assessments = assessments;

    /// <summary>
    /// Gets occupants assessed on the last replay.
    /// </summary>
    public IReadOnlyList<ResolutionOccupantAssessment> Assessments { get; }

    /// <summary>
    /// Replays every provenance occupant once.
    /// </summary>
    public static ResolutionFreshnessInspection Inspect(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stages);
        FullAnalysisCountForTests++;
        var assessments =
            ResolutionFreshnessDetector.AnalyzeAssessments(
                competition,
                stages,
                drawsByStage,
                matchSummariesByStage,
                penaltiesByStage);
        return new ResolutionFreshnessInspection(assessments);
    }

    /// <summary>
    /// Recomputes assessments from the current loaded graph.
    /// </summary>
    public ResolutionFreshnessInspection Refresh(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        _ = Assessments;
        return Inspect(competition, stages, drawsByStage, matchSummariesByStage, penaltiesByStage);
    }
}

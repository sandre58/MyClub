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

namespace MyClub.PlayUp.Application.Stages;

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

    internal static readonly object FullAnalysisCountGateForTests = new();

    internal static bool IsMeasuringFullAnalysisCountForTests { get; private set; }

    internal static void ResetFullAnalysisCountForTests() => FullAnalysisCountForTests = 0;

    internal static void BeginMeasuringFullAnalysisCountForTests() =>
        IsMeasuringFullAnalysisCountForTests = true;

    internal static void EndMeasuringFullAnalysisCountForTests() =>
        IsMeasuringFullAnalysisCountForTests = false;

    private ResolutionFreshnessInspection(ResolutionFreshnessSession session) => Session = session;

    internal ResolutionFreshnessSession Session { get; }

    /// <summary>
    /// Gets occupants assessed on the last replay.
    /// </summary>
    public IReadOnlyList<ResolutionOccupantAssessment> Assessments => Session.Assessments;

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
        lock (FullAnalysisCountGateForTests)
        {
            if (IsMeasuringFullAnalysisCountForTests)
            {
                FullAnalysisCountForTests++;
            }
        }

        var session = ResolutionFreshnessSession.BeginFull(
            competition,
            stages,
            drawsByStage,
            matchSummariesByStage,
            penaltiesByStage);
        return new ResolutionFreshnessInspection(session);
    }

    /// <summary>
    /// Recomputes assessments from the current loaded graph without counting another full inspection.
    /// </summary>
    public ResolutionFreshnessInspection Refresh(
        Competition competition,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stages);
        if (!ReferenceEquals(competition, Session.Competition))
        {
            throw new ArgumentException("The competition must be the same instance bound to this inspection.");
        }

        Session.Rebind(stages, matchSummariesByStage);
        return this;
    }

    internal ResolutionFreshnessInspection ForkForGraph(
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>? matchSummariesByStage)
    {
        var fork = Session.Fork();
        fork.Rebind(stages, matchSummariesByStage);
        return new ResolutionFreshnessInspection(fork);
    }
}

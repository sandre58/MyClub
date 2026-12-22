// -----------------------------------------------------------------------
// <copyright file="CascadeReplaceDownstreamRelease.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using ReleaseUseCase = MyClub.PlayUp.Application.Stages.ReleaseResolution.ReleaseResolution;

namespace MyClub.PlayUp.Application.Stages.CascadeReplace;

/// <summary>
/// Releases tree places that lost their basis after an upstream match result was removed during a cascade.
/// </summary>
internal static class CascadeReplaceDownstreamRelease
{
    /// <summary>
    /// Clears unconfirmed progression slots on <paramref name="stageIds" /> when freshness is indeterminate.
    /// Detaches scheduled bracket sides the same way as a manual release.
    /// </summary>
    internal static void ReleaseIndeterminateSlots(
        Competition competition,
        IReadOnlyCollection<Guid> stageIds,
        IReadOnlyList<Stage> stages,
        IReadOnlyDictionary<StageId, StageDraws> drawsByStage,
        IReadOnlyList<Match> matches,
        IClock clock,
        IReadOnlyDictionary<StageId, StageStandingPenalties> penaltiesByStage)
    {
        if (stageIds.Count == 0)
        {
            return;
        }

        var assessments = ResolutionFreshnessDetector.Inspect(competition, stages, drawsByStage, Summaries(matches), penaltiesByStage);
        var touched = stageIds.ToHashSet();
        foreach (var assessment in assessments)
        {
            if (!touched.Contains(assessment.StageId))
            {
                continue;
            }

            if (assessment.Kind != ResolutionProvenanceKind.Progression
                || assessment.Target != StructureResolutionOccupantTarget.Slot
                || assessment.SlotKey is null)
            {
                continue;
            }

            if (assessment.State != StructureResolutionFreshness.Indetermine
                || assessment.IndeterminacyCause is not (
                    StructureResolutionIndeterminacyCause.MatchNonJoue
                    or StructureResolutionIndeterminacyCause.Egalite
                    or StructureResolutionIndeterminacyCause.SourceAbsente))
            {
                continue;
            }

            var stage = stages.First(candidate => candidate.Id.Value == assessment.StageId);
            if (!IsIntraPhaseTreePath(assessment.SourcePathId, stage.Id.Value)
                && !TryReadInterPhaseProgression(assessment.SourcePathId))
            {
                continue;
            }

            if (!TryEnsureReleasableOrCascadeCupTreeIndeterminate(stage, drawsByStage.For(stage.Id), assessment, matches))
            {
                continue;
            }

            ReleaseUseCase.Apply(competition, stage, matches, assessment, clock);
        }
    }

    private static bool IsIntraPhaseTreePath(string sourcePathId, Guid stageId) =>
        CupFormFeedPath.TryParse(sourcePathId, out var parsed)
        && parsed.SourceStageId == stageId;

    private static bool TryReadInterPhaseProgression(string sourcePathId)
    {
        if (sourcePathId.Length < 3 || sourcePathId[0] != 'P' || sourcePathId[1] != '|')
        {
            return false;
        }

        var separator = sourcePathId.IndexOf('|', 2, StringComparison.Ordinal);
        return separator >= 0 && Guid.TryParseExact(sourcePathId[2..separator], "N", out _);
    }

    private static bool TryEnsureReleasableOrCascadeCupTreeIndeterminate(
        Stage stage,
        StageDraws draws,
        ResolutionOccupantAssessment assessment,
        IReadOnlyList<Match> matches)
    {
        try
        {
            ReleaseUseCase.EnsureReleasable(stage, draws, assessment, matches);
            return true;
        }
        catch (ApplicationFailureException ex)
            when (ex.Code == ApplicationErrorCodes.ResolutionReleaseBlockedByPlayedMatch
                  && assessment is
                  {
                      State: StructureResolutionFreshness.Indetermine,
                      IndeterminacyCause: StructureResolutionIndeterminacyCause.MatchNonJoue,
                      Kind: ResolutionProvenanceKind.Progression,
                      Target: StructureResolutionOccupantTarget.Slot,
                      SlotKey: not null
                  }
                  && IsIntraPhaseTreePath(assessment.SourcePathId, stage.Id.Value))
        {
            return true;
        }
        catch (ApplicationFailureException)
        {
            return false;
        }
    }

    private static Dictionary<StageId, IReadOnlyList<MatchSummaryRow>> Summaries(IReadOnlyList<Match> matches) =>
        matches
            .GroupBy(match => match.StageId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<MatchSummaryRow>)[
                    .. group.Select(match => new MatchSummaryRow(
                        match.Id,
                        match.StageId,
                        match.Status,
                        match.HomeEntryId,
                        match.AwayEntryId,
                        match.Result,
                        match.HasObservedLive))
                ]);
}

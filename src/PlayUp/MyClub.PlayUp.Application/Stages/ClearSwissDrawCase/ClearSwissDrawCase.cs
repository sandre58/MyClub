// -----------------------------------------------------------------------
// <copyright file="ClearSwissDrawCase.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Clears the entry on one Swiss round 1 case on a draft draw.
/// </summary>
public static class ClearSwissDrawCase
{
    /// <summary>
    /// Clears case <paramref name="caseKey"/> when its occupant still matches
    /// <paramref name="expectedEntryId"/>.
    /// </summary>
    public static bool Execute(
        Competition competition,
        Stage stage,
        DrawId drawId,
        string caseKey,
        EntryId? expectedEntryId,
        IReadOnlyList<Stage> competitionStages,
        IClock clock,
        IReadOnlyList<Match>? stageMatches = null)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(competitionStages);
        StructureOperationalExitEditGuard.Ensure(stage, stageMatches, "Draw");

        if (string.IsNullOrWhiteSpace(caseKey))
        {
            throw new ApplicationFailureException(
                "Swiss case key must be non-empty.",
                ApplicationErrorCodes.InvalidStructureIntent);
        }

        if (SwissRoundOneDrawConsumption.HasRoundOneMaterialization(stage))
        {
            throw new ApplicationFailureException(
                "Swiss round 1 draw cannot change while round 1 exists.",
                ApplicationErrorCodes.SwissRoundOneDrawConsumed);
        }

        var draw = stage.GetDraw(drawId);
        if (draw is not { Kind: DrawResolutionKind.Swiss, Status: DrawStatus.Draft })
        {
            throw new ApplicationFailureException(
                "Swiss case clear requires a draft Swiss draw.",
                ApplicationErrorCodes.DrawGenerationFailure);
        }

        SwissDrawCaseKeyGuard.EnsureKnownForDraw(draw, caseKey);

        if (!SwissRoundOneDrawSupport.DrawEntrySetMatchesActiveRoster(draw, competition, stage, competitionStages))
        {
            throw new ApplicationFailureException(
                "Swiss draw is obsolete for consumption on this stage.",
                ApplicationErrorCodes.DrawObsoleteForConsumption);
        }

        if (draw.Resolution.State == DrawResolutionState.Resolved
            && draw.Resolution.SwissMetadata?.Origin == SwissDrawOrigin.Random)
        {
            var currentOnRandom = draw.TryGetSwissCaseEntry(caseKey);
            if (currentOnRandom != expectedEntryId)
            {
                throw new ApplicationFailureException(
                    "The expected Swiss case occupant is no longer current.",
                    ApplicationErrorCodes.SlotAssignmentStale);
            }

            if (currentOnRandom is null)
            {
                return false;
            }

            draw = SwissDrawLineSupport.ReplaceRandomDraftWithManualLine(
                stage,
                competition,
                competitionStages,
                clock,
                stageMatches);
            drawId = draw.Id;
        }
        else
        {
            if (draw.Resolution.State != DrawResolutionState.Resolved)
            {
                SwissDrawLineSupport.EnsureManualDraftShell(stage, draw, competition, clock);
                draw = stage.GetDraw(drawId);
            }

            var current = draw.TryGetSwissCaseEntry(caseKey);
            if (current != expectedEntryId)
            {
                throw new ApplicationFailureException(
                    "The expected Swiss case occupant is no longer current.",
                    ApplicationErrorCodes.SlotAssignmentStale);
            }

            if (current is null)
            {
                return false;
            }
        }

        var cases = draw.Resolution.SwissCases
            .Select(assignment =>
                string.Equals(assignment.CaseKey, caseKey, StringComparison.OrdinalIgnoreCase)
                    ? new SwissDrawCaseAssignment(caseKey, entryId: null)
                    : assignment)
            .ToList();
        var metadata = SwissDrawResolutionMetadata.WithManualOrigin(clock.UtcNow);
        stage.RecordDrawResolution(draw.Id, DrawResolution.ResolvedSwiss(cases, metadata), clock);
        return true;
    }
}

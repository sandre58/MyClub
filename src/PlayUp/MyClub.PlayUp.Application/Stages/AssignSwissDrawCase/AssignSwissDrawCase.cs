// -----------------------------------------------------------------------
// <copyright file="AssignSwissDrawCase.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Assigns an entry to one Swiss round 1 case on a draft draw.
/// </summary>
public static class AssignSwissDrawCase
{
    /// <summary>
    /// Updates case <paramref name="caseKey"/> when the current occupant still matches
    /// <paramref name="expectedEntryId"/>. Forks a random draft into a manual line first (Q7).
    /// </summary>
    public static bool Execute(
        Competition competition,
        Stage stage,
        DrawId drawId,
        string caseKey,
        EntryId? entryId,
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
                "Swiss case assignment requires a draft Swiss draw.",
                ApplicationErrorCodes.DrawGenerationFailure);
        }

        SwissDrawCaseKeyGuard.EnsureKnownForDraw(draw, caseKey);

        if (!SwissRoundOneDrawSupport.DrawEntrySetMatchesActiveRoster(draw, competition, stage, competitionStages))
        {
            throw new ApplicationFailureException(
                "Swiss draw is obsolete for consumption on this stage.",
                ApplicationErrorCodes.DrawObsoleteForConsumption);
        }

        var forkedToManual = false;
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

            draw = SwissDrawLineSupport.ReplaceRandomDraftWithManualLine(
                stage,
                competition,
                competitionStages,
                clock,
                stageMatches);
            drawId = draw.Id;
            forkedToManual = true;
        }
        else
        {
            SwissDrawLineSupport.EnsureManualDraftShell(stage, draw, competition, clock);
            draw = stage.GetDraw(drawId);
            var current = draw.TryGetSwissCaseEntry(caseKey);
            if (current != expectedEntryId)
            {
                throw new ApplicationFailureException(
                    "The expected Swiss case occupant is no longer current.",
                    ApplicationErrorCodes.SlotAssignmentStale);
            }
        }

        var occupant = draw.TryGetSwissCaseEntry(caseKey);
        if (occupant == entryId)
        {
            return forkedToManual;
        }

        if (entryId is { } assigned && !draw.Inputs!.Entries.Contains(assigned))
        {
            throw new DomainException(
                "Swiss draw case cannot reference an entry outside the photographed roster.",
                StageErrorCodes.SwissDrawPairingInvalid);
        }

        var cases = draw.Resolution.SwissCases
            .Select(assignment =>
                string.Equals(assignment.CaseKey, caseKey, StringComparison.OrdinalIgnoreCase)
                    ? new SwissDrawCaseAssignment(caseKey, entryId)
                    : assignment)
            .ToList();

        if (entryId is not null
            && cases.Any(assignment =>
                assignment.EntryId is not null
                && assignment.EntryId.Equals(entryId)
                && !string.Equals(assignment.CaseKey, caseKey, StringComparison.OrdinalIgnoreCase)))
        {
            throw new DomainException(
                "Swiss draw cannot assign the same entry to multiple cases.",
                StageErrorCodes.SwissDrawPairingInvalid);
        }

        var metadata = SwissDrawResolutionMetadata.WithManualOrigin(clock.UtcNow);
        stage.RecordDrawResolution(draw.Id, DrawResolution.ResolvedSwiss(cases, metadata), clock);
        return true;
    }
}

// -----------------------------------------------------------------------
// <copyright file="RedoDraw.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: redo an applied draw in one transaction — cancel, release the drawn
/// placements, then preview a new resolution. Cup Partial configures Partial inputs; Cup Default
/// with fixes configures Rerun. Groups configures Default on the current composition, after the
/// launch rule has accepted the grid the release
/// will leave. The rule runs before Cancel, so a refusal leaves the applied draw untouched.
/// </summary>
/// <remarks>
/// Reuses <see cref="CancelDraw"/>, <see cref="ReleaseDrawAlignedPlacements"/>, <see cref="CreateDraw"/>,
/// <see cref="ConfigureDrawInputs"/>, and <see cref="GenerateDrawResolution"/> against the same
/// already-loaded Stage. Mirrors the former client orchestration (Cancel → Release → Preview);
/// the caller saves once, so a failure at any step — including one the upfront <see cref="DrawActionEvaluator"/>
/// projection does not see (e.g. a sibling-stage feed claiming a released slot) — leaves nothing persisted.
/// The upfront guard rejects any <c>Redo</c> state other than <c>Available</c>: <c>Blocked</c> throws its own
/// code; <c>Hidden</c> (the draw is not applied — Draft, Published not yet consumed, or already Cancelled)
/// throws <see cref="ApplicationErrorCodes.DrawRedoRequiresApplied"/>.
/// </remarks>
public static class RedoDraw
{
    /// <summary>
    /// Redoes <paramref name="drawId"/> on <paramref name="stage"/>.
    /// </summary>
    /// <param name="stage">Stage that owns the draw.</param>
    /// <param name="drawId">Applied draw to redo.</param>
    /// <param name="clock">Clock for domain events.</param>
    /// <param name="competitionStages">All competition stages (Rerun launch-vacancy guard, feed resolution).</param>
    /// <param name="stageMatches">Matches attached on the stage (opponent coherence); empty when none.</param>
    /// <param name="competition">Owning competition when redoing a Swiss draw.</param>
    /// <returns>The new draw's identity and generation outcome.</returns>
    public static RedoDrawResult Execute(
        Stage stage,
        DrawId drawId,
        IClock clock,
        IReadOnlyList<Stage> competitionStages,
        IReadOnlyList<Match>? stageMatches = null,
        Competition? competition = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(competitionStages);

        var draw = stage.GetDraw(drawId);
        var redo = DrawActionEvaluator.Evaluate(
            DrawActionEvaluator.ForRedo(stage, competitionStages, stageMatches),
            draw).Redo;
        if (redo.State != StageDrawActionState.Available)
        {
            // Hidden (Draft, Published not yet applied, Cancelled) has no BlockCode — the read
            // projection just omits the action — so the command needs its own refusal code.
            var code = redo.BlockCode ?? ApplicationErrorCodes.DrawRedoRequiresApplied;
            DrawActionFailure.Throw(
                code,
                $"Cannot redo draw '{draw.Id}' ({code}).",
                redo.BlockDetail);
        }

        if (draw.Inputs is null)
        {
            throw new ApplicationFailureException(
                $"Draw '{drawId}' has no inputs to redo.",
                ApplicationErrorCodes.DrawGenerationFailure);
        }

        var kind = draw.Kind;
        if (kind == DrawResolutionKind.Swiss)
        {
            if (competition is null)
            {
                throw new ArgumentException(
                    "Swiss draw redo requires the owning competition.",
                    nameof(competition));
            }

            CancelDraw.Execute(stage, drawId, clock);
            var swissDraw = SwissDrawLineSupport.ReplaceWithFreshSwissDraftLine(
                stage,
                competition,
                competitionStages,
                clock,
                stageMatches);
            var swissGeneration = GenerateSwissDrawResolution.Execute(
                competition,
                stage,
                swissDraw.Id,
                clock,
                competitionStages,
                stageMatches: stageMatches);
            return new RedoDrawResult(swissDraw.Id, swissGeneration.IsResolved, swissGeneration.IsNoSolution);
        }

        GroupDrawLaunchDecision? groupDecision = null;
        if (kind == DrawResolutionKind.Group)
        {
            groupDecision = GroupDrawLaunchRules.Evaluate(
                stage,
                competitionStages,
                GroupDrawLaunchRules.DrawnEntries(draw));
            groupDecision.EnsureAllowed();
        }

        var rerunVacantSlotKeys =
            draw.Kind == DrawResolutionKind.Slot
                ? RedoAlignedRelease.AlignedSlotKeys(stage, draw)
                : null;

        CancelDraw.Execute(stage, drawId, clock);
        RedoAlignedRelease.Execute(stage, draw, clock, stageMatches);

        var created = CreateDraw.Execute(stage, kind, clock, competitionStages, stageMatches);
        var usePartialCupRedo = SlotCupRedoPath.UsesPartialVoieP(draw);
        var inputs = groupDecision is not null
            ? DrawInputs.ForGroup(
                [.. stage.CompositionEntries.Select(entry => entry.EntryId)],
                potMembership: new PotMembership(groupDecision.Pots!),
                fixedPlacements: groupDecision.FixedGroups)
            : usePartialCupRedo
                ? DrawInputsFactory.CreatePartial(stage, competitionStages, DrawResolutionKind.Slot)
                : DrawInputsFactory.CreateRerun(stage, draw);
        var inputsIntent = groupDecision is not null
            ? DrawInputsIntent.Default
            : usePartialCupRedo
                ? DrawInputsIntent.Partial
                : DrawInputsIntent.Rerun;
        ConfigureDrawInputs.Execute(
            stage,
            created.Id,
            inputs,
            competitionStages,
            inputsIntent,
            stageMatches,
            rerunVacantSlotKeys);

        IReadOnlyList<string>? slotTargets = kind == DrawResolutionKind.Slot
            ? stage.PlaceableSlotKeys
            : null;
        IReadOnlyList<GroupId>? groupTargets = kind == DrawResolutionKind.Group
            ? stage.Groups.Select(group => group.Id).ToArray()
            : null;

        var generation = GenerateDrawResolution.Execute(
            stage,
            created.Id,
            clock,
            competitionStages,
            slotTargets,
            groupTargets,
            stageMatches: stageMatches);

        return new RedoDrawResult(created.Id, generation.IsResolved, generation.IsNoSolution);
    }
}

/// <summary>
/// Outcome of <see cref="RedoDraw.Execute"/>: the newly created draw and its generation result.
/// </summary>
/// <param name="DrawId">Identity of the new draw (not <c>drawId</c> passed to <see cref="RedoDraw.Execute"/>).</param>
/// <param name="IsResolved">Whether generation produced a resolution.</param>
/// <param name="IsNoSolution">Whether generation recorded NoSolution.</param>
public sealed record RedoDrawResult(DrawId DrawId, bool IsResolved, bool IsNoSolution);

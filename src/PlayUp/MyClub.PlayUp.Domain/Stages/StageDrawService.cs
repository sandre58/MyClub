// -----------------------------------------------------------------------
// <copyright file="StageDrawService.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Rules that span a <see cref="Stage"/> and its <see cref="StageDraws"/>: draw lifecycle gated by the stage,
/// draw rules changes, and the stage writes of an applied draw.
/// </summary>
public static class StageDrawService
{
    /// <summary>
    /// Replaces draw rules. Draft only (structure locked from Ready).
    /// Clear is refused while any non-cancelled draw exists.
    /// Replace (non-null) is refused once a non-cancelled draw has left NotResolved
    /// (Generate consumed the rules for that execution).
    /// </summary>
    /// <param name="stage">The stage.</param>
    /// <param name="draws">The draws of the stage.</param>
    /// <param name="drawRules">The new draw rules, or <see langword="null" />.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public static void ReplaceDrawRules(Stage stage, StageDraws draws, DrawRules? drawRules, IClock clock)
    {
        EnsureSameStage(stage, draws);
        ArgumentNullException.ThrowIfNull(clock);
        stage.EnsureStructureMutable();
        if (drawRules is null && draws.HasActiveDraw())
        {
            throw new DomainException(
                "Cannot clear draw rules while a non-cancelled draw exists.",
                StageErrorCodes.DrawRulesClearBlockedByActiveDraw);
        }

        if (drawRules is not null && draws.HasDrawWithGeneratedResolution())
        {
            throw new DomainException(
                "Cannot replace draw rules after a non-cancelled draw has been generated. Cancel the execution first.",
                StageErrorCodes.DrawRulesReplaceBlockedAfterGenerate);
        }

        stage.SetDrawRules(drawRules, clock);
    }

    /// <summary>
    /// Creates a draft draw with the given resolution kind (inputs configured separately).
    /// </summary>
    /// <param name="stage">The stage.</param>
    /// <param name="draws">The draws of the stage.</param>
    /// <param name="kind">Principal resolution kind (immutable for this draw).</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created draw.</returns>
    public static Draw CreateDraw(Stage stage, StageDraws draws, DrawResolutionKind kind, IClock clock) =>
        CreateDraw(stage, draws, kind, DrawId.New(), clock);

    /// <summary>
    /// Creates a draft draw with an explicit identity.
    /// </summary>
    /// <param name="stage">The stage.</param>
    /// <param name="draws">The draws of the stage.</param>
    /// <param name="kind">Principal resolution kind (immutable for this draw).</param>
    /// <param name="drawId">The draw identity (must not be empty).</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created draw.</returns>
    public static Draw CreateDraw(Stage stage, StageDraws draws, DrawResolutionKind kind, DrawId drawId, IClock clock)
    {
        EnsureSameStage(stage, draws);
        ArgumentNullException.ThrowIfNull(clock);
        stage.EnsureOperationalExitRulesMutable();
        return draws.Create(kind, drawId, clock);
    }

    /// <summary>
    /// Configures draw inputs (Draft draw only). Sole entry point for Entries / SeedMap / Pot / fixed placements.
    /// </summary>
    /// <param name="stage">The stage.</param>
    /// <param name="draws">The draws of the stage.</param>
    /// <param name="drawId">The draw identity.</param>
    /// <param name="inputs">The inputs.</param>
    /// <param name="inputsIntent">The intent of this configuration.</param>
    public static void ConfigureDrawInputs(
        Stage stage,
        StageDraws draws,
        DrawId drawId,
        DrawInputs inputs,
        DrawInputsIntent inputsIntent = DrawInputsIntent.Default)
    {
        EnsureSameStage(stage, draws);
        ArgumentNullException.ThrowIfNull(inputs);
        stage.EnsureOperationalExitRulesMutable();
        draws.GetDraw(drawId).ConfigureInputs(inputs, inputsIntent);
    }

    /// <summary>
    /// Records a typed resolution matching the draw kind (Draft only).
    /// </summary>
    /// <param name="stage">The stage.</param>
    /// <param name="draws">The draws of the stage.</param>
    /// <param name="drawId">The draw identity.</param>
    /// <param name="resolution">The resolution.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public static void RecordDrawResolution(
        Stage stage,
        StageDraws draws,
        DrawId drawId,
        DrawResolution resolution,
        IClock clock)
    {
        EnsureSameStage(stage, draws);
        ArgumentNullException.ThrowIfNull(resolution);
        ArgumentNullException.ThrowIfNull(clock);
        stage.EnsureOperationalExitRulesMutable();
        var draw = draws.GetDraw(drawId);
        if (draw.Kind == DrawResolutionKind.Slot
            && resolution is { State: DrawResolutionState.Resolved, ResolvedKind: DrawResolutionKind.Slot })
        {
            foreach (var placement in resolution.SlotResults)
            {
                var key = SlotKey.Create(placement.SlotKey).Value;
                if (stage.FindSlot(key) is not null)
                {
                    stage.EnsurePlaceableSlotTarget(key);
                }
            }
        }

        draws.RecordResolution(drawId, resolution, clock);
    }

    /// <summary>
    /// Marks that no admissible solution exists (Draft only; ≠ Cancel).
    /// </summary>
    /// <param name="stage">The stage.</param>
    /// <param name="draws">The draws of the stage.</param>
    /// <param name="drawId">The draw identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public static void MarkDrawNoSolution(Stage stage, StageDraws draws, DrawId drawId, IClock clock)
    {
        EnsureSameStage(stage, draws);
        ArgumentNullException.ThrowIfNull(clock);
        stage.EnsureOperationalExitRulesMutable();
        draws.MarkNoSolution(drawId, clock);
    }

    /// <summary>
    /// Publishes a resolved draw (immutable thereafter). Required before WhoFeeds exposes Draw targets.
    /// </summary>
    /// <param name="stage">The stage.</param>
    /// <param name="draws">The draws of the stage.</param>
    /// <param name="drawId">The draw identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public static void PublishDraw(Stage stage, StageDraws draws, DrawId drawId, IClock clock)
    {
        EnsureSameStage(stage, draws);
        ArgumentNullException.ThrowIfNull(clock);
        stage.EnsureOperationalExitRulesMutable();
        draws.Publish(drawId, clock);
    }

    /// <summary>
    /// Cancels a draw. A new draw is required for a rerun.
    /// </summary>
    /// <param name="stage">The stage.</param>
    /// <param name="draws">The draws of the stage.</param>
    /// <param name="drawId">The draw identity.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public static void CancelDraw(Stage stage, StageDraws draws, DrawId drawId, IClock clock)
    {
        EnsureSameStage(stage, draws);
        ArgumentNullException.ThrowIfNull(clock);
        stage.EnsureOperationalExitRulesMutable();
        draws.Cancel(drawId, clock);
    }

    /// <summary>
    /// Writes one drawn slot occupant of a published Slot draw onto the stage, with its draw provenance.
    /// </summary>
    /// <param name="stage">The stage.</param>
    /// <param name="draws">The draws of the stage.</param>
    /// <param name="drawId">The draw identity.</param>
    /// <param name="instruction">One instruction of that draw.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="materializedParticipants">Participants of the matches already materialized on the stage.</param>
    public static void ApplySlotPlacement(
        Stage stage,
        StageDraws draws,
        DrawId drawId,
        SlotAssignmentInstruction instruction,
        IClock clock,
        IReadOnlyList<MatchParticipantSnapshot> materializedParticipants)
    {
        EnsureSameStage(stage, draws);
        ArgumentNullException.ThrowIfNull(instruction);
        EnsurePublished(draws.GetDraw(drawId));
        stage.ApplyResolvedEntry(
            instruction.SlotKey,
            instruction.EntryId,
            clock,
            ResolutionProvenance.Tirage(drawId, instruction.SlotKey, instruction.EntryId),
            materializedParticipants);
    }

    /// <summary>
    /// Assigns one drawn entry of a published Group draw to its group.
    /// </summary>
    /// <param name="stage">The stage.</param>
    /// <param name="draws">The draws of the stage.</param>
    /// <param name="drawId">The draw identity.</param>
    /// <param name="placement">One group placement of that draw.</param>
    public static void ApplyGroupPlacement(
        Stage stage,
        StageDraws draws,
        DrawId drawId,
        GroupDrawPlacement placement)
    {
        EnsureSameStage(stage, draws);
        ArgumentNullException.ThrowIfNull(placement);
        EnsurePublished(draws.GetDraw(drawId));
        stage.AssignEntryToGroup(placement.GroupId, placement.EntryId);
    }

    private static void EnsurePublished(Draw draw)
    {
        if (draw.Status != DrawStatus.Published)
        {
            throw new DomainException(
                "Only a published draw can be applied.",
                StageErrorCodes.DrawInvalidTransition);
        }
    }

    private static void EnsureSameStage(Stage stage, StageDraws draws)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(draws);
        if (!draws.Id.Equals(stage.Id))
        {
            throw new ArgumentException($"Draws of stage '{draws.Id}' cannot be used with stage '{stage.Id}'.", nameof(draws));
        }
    }
}

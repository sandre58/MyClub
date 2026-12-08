// -----------------------------------------------------------------------
// <copyright file="Stage.Draws.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages.Events;

namespace MyClub.PlayUp.Domain.Stages;

public sealed partial class Stage
{
    /// <summary>
    /// Replaces draw rules. Draft only (structure locked from Ready).
    /// Clear is refused while any non-cancelled Draw exists.
    /// Replace (non-null) is refused once a non-cancelled Draw has left NotResolved
    /// (Generate consumed the rules for that execution).
    /// </summary>
    /// <param name="drawRules">The new draw rules, or <see langword="null"/>.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ReplaceDrawRules(DrawRules? drawRules, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();
        if (drawRules is null && _draws.Any(draw => draw.Status != DrawStatus.Cancelled))
        {
            throw new DomainException(
                "Cannot clear draw rules while a non-cancelled draw exists.",
                StageErrorCodes.DrawRulesClearBlockedByActiveDraw);
        }

        if (drawRules is not null && HasDrawWithGeneratedResolution())
        {
            throw new DomainException(
                "Cannot replace draw rules after a non-cancelled draw has been generated. Cancel the execution first.",
                StageErrorCodes.DrawRulesReplaceBlockedAfterGenerate);
        }

        Regulation = Regulation.WithDrawRules(drawRules);
        Raise(new StageRegulationReplaced(Id, clock));
    }

    /// <summary>
    /// True when any non-cancelled Draw has left <see cref="DrawResolutionState.NotResolved"/>
    /// (Resolved or NoSolution) — DrawRules are locked for that execution cycle.
    /// </summary>
    private bool HasDrawWithGeneratedResolution() =>
        _draws.Any(draw =>
            draw.Status != DrawStatus.Cancelled
            && draw.Resolution.State != DrawResolutionState.NotResolved);

    /// <summary>
    /// Creates a draft draw with the given resolution kind (inputs configured separately).
    /// </summary>
    /// <param name="kind">Principal resolution kind (immutable for this draw).</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created draw.</returns>
    public Draw CreateDraw(DrawResolutionKind kind, IClock clock) =>
        CreateDraw(kind, DrawId.New(), clock);

    /// <summary>
    /// Creates a draft draw with an explicit identity.
    /// </summary>
    /// <param name="kind">Principal resolution kind (immutable for this draw).</param>
    /// <param name="id">The draw identity (must not be empty).</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The created draw.</returns>
    public Draw CreateDraw(DrawResolutionKind kind, DrawId id, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureOperationalExitRulesMutable();
        if (_draws.Any(draw => draw.Status != DrawStatus.Cancelled))
        {
            throw new DomainException(
                "A phase cannot have more than one non-cancelled draw.",
                StageErrorCodes.NonCancelledDrawAlreadyExists);
        }

        var draw = new Draw(id, kind);
        _draws.Add(draw);
        Raise(new StageDrawCreated(Id, draw.Id, kind, clock));
        return draw;
    }

    /// <summary>
    /// Configures draw inputs (Draft draw only). Sole entry point for Entries / SeedMap / Pot / fixed placements.
    /// </summary>
    public void ConfigureDrawInputs(
        DrawId drawId,
        DrawInputs inputs,
        DrawInputsIntent inputsIntent = DrawInputsIntent.Default)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        EnsureOperationalExitRulesMutable();
        GetDraw(drawId).ConfigureInputs(inputs, inputsIntent);
    }

    /// <summary>
    /// Records a typed resolution matching the draw kind (Draft only).
    /// </summary>
    public void RecordDrawResolution(DrawId drawId, DrawResolution resolution, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(resolution);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureOperationalExitRulesMutable();
        var draw = GetDraw(drawId);
        if (draw.Kind == DrawResolutionKind.Slot
            && resolution.State == DrawResolutionState.Resolved
            && resolution.ResolvedKind == DrawResolutionKind.Slot)
        {
            foreach (var placement in resolution.SlotResults)
            {
                var key = Slot.NormalizeKey(placement.SlotKey);
                if (FindSlot(key) is not null)
                {
                    EnsurePlaceableSlotTarget(key);
                }
            }
        }

        draw.RecordResolution(resolution);
        Raise(new StageDrawResolutionRecorded(Id, drawId, resolution.State, clock));
    }

    /// <summary>
    /// Marks that no admissible solution exists (Draft only; ≠ Cancel).
    /// </summary>
    public void MarkDrawNoSolution(DrawId drawId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureOperationalExitRulesMutable();
        var draw = GetDraw(drawId);
        draw.MarkNoSolution();
        Raise(new StageDrawResolutionRecorded(Id, drawId, DrawResolutionState.NoSolution, clock));
    }

    /// <summary>
    /// Publishes a resolved draw (immutable thereafter). Required before WhoFeeds exposes Draw targets.
    /// </summary>
    public void PublishDraw(DrawId drawId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureOperationalExitRulesMutable();

        var draw = GetDraw(drawId);
        draw.Publish();
        Raise(new StageDrawPublished(Id, drawId, clock));
    }

    /// <summary>
    /// Cancels a draw. A new draw is required for a rerun.
    /// </summary>
    public void CancelDraw(DrawId drawId, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        EnsureOperationalExitRulesMutable();
        var draw = GetDraw(drawId);
        if (draw.Status == DrawStatus.Cancelled)
        {
            return;
        }

        draw.Cancel();
        Raise(new StageDrawCancelled(Id, drawId, clock));
    }
}

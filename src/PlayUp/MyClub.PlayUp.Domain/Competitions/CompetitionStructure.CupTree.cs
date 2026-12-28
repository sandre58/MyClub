// -----------------------------------------------------------------------
// <copyright file="CompetitionStructure.CupTree.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Domain.Competitions;

public sealed partial class CompetitionStructure
{
    /// <summary>
    /// Rebuilds a multi-round cup tree after clearing inbound progression feeds on current slots.
    /// </summary>
    /// <param name="stage">Cup stage to materialize.</param>
    /// <param name="shape">Validated tree definition.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void MaterializeCupTree(Stage stage, CupShape shape, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(shape);
        ArgumentNullException.ThrowIfNull(clock);
        RequireLoaded(stage);

        var slotKeys = stage.Slots.Select(static slot => slot.SlotKey).ToArray();
        stage.EnsureCanMaterializeCupTreeLocally(shape);
        EnsureInboundProgressionClearsAllowed(stage, slotKeys);
        ApplyInboundProgressionSlotTargetClears(stage, slotKeys, clock);

        var inboundFeeds = GetInboundFeedsFor(stage.Id);
        stage.MaterializeCupTree(shape, clock, inboundFeeds);
    }

    /// <summary>
    /// Updates cup-tree shape after clearing inbound progression feeds on current slots.
    /// </summary>
    /// <param name="stage">Cup stage whose shape is replaced.</param>
    /// <param name="shape">New shape; first-round confrontation count must match the current tree.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <remarks>
    /// An identical shape leaves a tree with progression rules untouched, since rebuilding it would
    /// orphan them.
    /// </remarks>
    public void ReplaceCupTreeShape(Stage stage, CupShape shape, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(shape);
        ArgumentNullException.ThrowIfNull(clock);
        RequireLoaded(stage);

        if (stage.Regulation.ProgressionRules is not null && shape.Equals(stage.CupShape))
        {
            return;
        }

        var currentFeeds = GetInboundFeedsFor(stage.Id);
        stage.EnsureCanReplaceCupTreeShape(shape, currentFeeds);

        var slotKeys = stage.Slots.Select(static slot => slot.SlotKey).ToArray();
        EnsureInboundProgressionClearsAllowed(stage, slotKeys);
        ApplyInboundProgressionSlotTargetClears(stage, slotKeys, clock);

        var inboundFeeds = GetInboundFeedsFor(stage.Id);
        stage.ReplaceCupTreeShape(shape, clock, inboundFeeds);
    }
}

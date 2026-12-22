// -----------------------------------------------------------------------
// <copyright file="CompetitionStructure.Progression.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Domain.Competitions;

public sealed partial class CompetitionStructure
{
    /// <summary>
    /// Replaces progression rules on <paramref name="source"/> after validating cross-stage destinations.
    /// </summary>
    /// <param name="source">Stage whose progression rules are replaced.</param>
    /// <param name="rules">The new progression rules, or <see langword="null"/>.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ReplaceProgressionRules(Stage source, ProgressionRules? rules, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(clock);
        RequireLoaded(source);
        source.EnsureProgressionRulesReplacementAllowed(rules);
        EnsureCrossStageProgressionDestinations(rules);
        source.ReplaceProgressionRules(rules, clock);
    }

    /// <summary>
    /// Clears inbound progression paths that target <paramref name="slotKeys"/> on <paramref name="target"/>.
    /// </summary>
    /// <param name="target">Stage whose slots lose inbound progression feeds.</param>
    /// <param name="slotKeys">Slot keys whose inbound progression paths are removed.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void ClearInboundProgressionSlotTargets(
        Stage target,
        IReadOnlyList<string> slotKeys,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(slotKeys);
        ArgumentNullException.ThrowIfNull(clock);
        RequireLoaded(target);
        EnsureInboundProgressionClearsAllowed(target, slotKeys);
        ApplyInboundProgressionSlotTargetClears(target, slotKeys, clock);
    }

    /// <summary>
    /// Clears inbound progression feeds, then removes <paramref name="slotKey"/> from <paramref name="target"/>.
    /// </summary>
    /// <param name="target">Stage that owns the slot.</param>
    /// <param name="slotKey">Slot to remove.</param>
    /// <param name="clock">The clock used for domain events.</param>
    public void RemoveSlotClearingInboundFeeds(Stage target, SlotKey slotKey, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(clock);
        RequireLoaded(target);

        var key = SlotKey.Create(slotKey).Value;
        target.EnsureSlotCanBeRemovedAfterInboundClear(key);
        EnsureInboundProgressionClearsAllowed(target, [key]);
        ApplyInboundProgressionSlotTargetClears(target, [key], clock);

        var inboundFeeds = GetInboundFeedsFor(target.Id);
        target.RemoveSlot(key, inboundFeeds);
    }

    /// <summary>
    /// Rejects inbound progression clears that would mutate a locked peer or leave invalid remaining paths.
    /// </summary>
    /// <param name="target">Stage whose inbound progression paths would be removed.</param>
    /// <param name="slotKeys">Slot keys whose inbound progression paths would be removed.</param>
    internal void EnsureInboundProgressionClearsAllowed(Stage target, IReadOnlyList<string> slotKeys)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(slotKeys);
        RequireLoaded(target);

        if (slotKeys.Count == 0)
        {
            return;
        }

        foreach (var peer in PeersWhoseProgressionWouldChange(target, slotKeys))
        {
            if (!peer.Stage.Capabilities.CanEditOperationalAuthoring)
            {
                throw new DomainException(
                    $"Operational structure authoring cannot be modified when status is '{peer.Stage.Status}'.",
                    StageErrorCodes.StructureLocked);
            }

            peer.Stage.EnsureProgressionRulesReplacementAllowed(peer.RemainingRules);
            EnsureCrossStageProgressionDestinations(peer.RemainingRules);
        }
    }

    /// <summary>
    /// Validates Place destinations against loaded peer stages.
    /// </summary>
    /// <param name="progressionRules">Rules whose destinations are inspected.</param>
    internal void EnsureCrossStageProgressionDestinations(ProgressionRules? progressionRules)
    {
        if (progressionRules is null)
        {
            return;
        }

        foreach (var path in progressionRules.Paths)
        {
            var destination = path.Destination;
            if (destination.SlotKey is null)
            {
                continue;
            }

            var destinationStage = FindStage(destination.StageId)
                                   ?? throw new DomainException(
                                       $"Stage '{destination.StageId}' was not found in the competition context.",
                                       StageErrorCodes.DestinationStageNotFound);

            var slotKey = SlotKey.Create(destination.SlotKey).Value;
            if (destinationStage.FindSlot(slotKey) is null)
            {
                throw StageErrors.SlotNotFound(slotKey);
            }

            if (destinationStage.DirectAssignments.Any(assignment =>
                    string.Equals(assignment.SlotKey, slotKey, StringComparison.Ordinal)))
            {
                throw new DomainException(
                    $"Slot '{slotKey}' already has a direct assignment.",
                    StageErrorCodes.SlotFeedConflict);
            }

            destinationStage.EnsurePlaceableSlotTarget(slotKey);
        }
    }

    private void ApplyInboundProgressionSlotTargetClears(
        Stage target,
        IReadOnlyList<string> slotKeys,
        IClock clock)
    {
        foreach (var peer in PeersWhoseProgressionWouldChange(target, slotKeys))
        {
            ReplaceProgressionRules(peer.Stage, peer.RemainingRules, clock);
        }
    }

    private List<(Stage Stage, ProgressionRules? RemainingRules)> PeersWhoseProgressionWouldChange(
        Stage target,
        IReadOnlyList<string> slotKeys)
    {
        var removedKeys = slotKeys
            .Select(slotKey => SlotKey.Create(slotKey).Value)
            .ToHashSet(StringComparer.Ordinal);
        var peers = new List<(Stage Stage, ProgressionRules? RemainingRules)>();

        foreach (var peer in _stages)
        {
            if (peer.Regulation.ProgressionRules is not { } rules)
            {
                continue;
            }

            var kept = rules.Paths
                .Where(path =>
                    !(path.Destination.StageId.Equals(target.Id)
                      && path.Destination.SlotKey is not null
                      && removedKeys.Contains(SlotKey.Create(path.Destination.SlotKey).Value)))
                .ToArray();
            if (kept.Length == rules.Paths.Count)
            {
                continue;
            }

            peers.Add((peer, kept.Length == 0 ? null : new ProgressionRules(kept)));
        }

        return peers;
    }

    private void RequireLoaded(Stage stage)
    {
        if (FindStage(stage.Id) is null)
        {
            throw new DomainException(
                "Competition stage context is incomplete.",
                StageErrorCodes.CompetitionContextIncomplete);
        }
    }

    private Stage? FindStage(StageId stageId) =>
        _stages.FirstOrDefault(stage => stage.Id.Equals(stageId));
}

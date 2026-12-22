// -----------------------------------------------------------------------
// <copyright file="Stage.CupTree.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Domain.Stages;

public sealed partial class Stage
{
    /// <summary>
    /// Clears progression paths on peer stages that target <paramref name="slotKey" /> on this stage.
    /// </summary>
    internal void ClearInboundProgressionSlotTargets(
        SlotKey slotKey,
        IReadOnlyList<Stage> competitionStages,
        IClock clock) =>
        ClearInboundProgressionSlotTargets([SlotKey.Create(slotKey).Value], competitionStages, clock);

    internal void ClearInboundProgressionSlotTargets(
        IReadOnlyList<string> slotKeys,
        IReadOnlyList<Stage> competitionStages,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(slotKeys);
        ArgumentNullException.ThrowIfNull(competitionStages);
        ArgumentNullException.ThrowIfNull(clock);

        if (slotKeys.Count == 0)
        {
            return;
        }

        var removedKeys = slotKeys.ToHashSet(StringComparer.Ordinal);
        foreach (var peer in competitionStages)
        {
            if (peer.Regulation.ProgressionRules is not { } rules)
            {
                continue;
            }

            var kept = rules.Paths
                .Where(path =>
                    !(path.Destination.StageId.Equals(Id)
                      && path.Destination.SlotKey is not null
                      && removedKeys.Contains(SlotKey.Create(path.Destination.SlotKey).Value)))
                .ToArray();
            if (kept.Length == rules.Paths.Count)
            {
                continue;
            }

            peer.ReplaceProgressionRules(
                kept.Length == 0 ? null : new ProgressionRules(kept),
                clock,
                competitionStages);
        }
    }

    /// <summary>
    /// Finds a bracket pair by persistent key.
    /// </summary>
    /// <param name="pairKey">The pair key (e.g. P1).</param>
    /// <returns>The pair when found; otherwise <see langword="null" />.</returns>
    public BracketPair? FindBracketPair(PairKey pairKey)
    {
        var key = PairKey.Create(pairKey).Value;
        return _bracketPairs.FirstOrDefault(p => string.Equals(p.PairKey, key, StringComparison.Ordinal));
    }

    /// <summary>
    /// Replaces the stage bracket pairs. Draft only (structure locked from Ready).
    /// Rejects when an existing fixture references a pair key that would be removed.
    /// </summary>
    /// <param name="pairs">The new pair set (may be empty).</param>
    public void ReplaceBracketPairs(IReadOnlyList<BracketPair> pairs)
    {
        ArgumentNullException.ThrowIfNull(pairs);
        EnsureStructureMutable();

        var pairKeys = new HashSet<string>(StringComparer.Ordinal);
        var coveredSlots = new HashSet<string>(StringComparer.Ordinal);
        foreach (var pair in pairs)
        {
            if (!pairKeys.Add(pair.PairKey))
            {
                throw new DomainException(
                    $"Duplicate BracketPair key '{pair.PairKey}'.",
                    StageErrorCodes.CupTreeInvalid);
            }

            EnsureBracketPairSlotExists(pair.SlotAKey);
            EnsureBracketPairSlotExists(pair.SlotBKey);

            if (!coveredSlots.Add(pair.SlotAKey))
            {
                throw new DomainException(
                    $"Slot '{pair.SlotAKey}' is referenced by more than one BracketPair.",
                    StageErrorCodes.CupTreeInvalid);
            }

            if (!coveredSlots.Add(pair.SlotBKey))
            {
                throw new DomainException(
                    $"Slot '{pair.SlotBKey}' is referenced by more than one BracketPair.",
                    StageErrorCodes.CupTreeInvalid);
            }
        }

        EnsureNoReferencedBracketPairRemoved(pairKeys);

        _bracketPairs.Clear();
        _bracketPairs.AddRange(pairs);
        InvalidateLookupCaches();
    }

    /// <summary>
    /// Clears all bracket pairs. Draft only (structure locked from Ready).
    /// </summary>
    public void ClearBracketPairs() => ReplaceBracketPairs([]);

    /// <summary>
    /// Seeds mono-round entry pairs from current slots in structural order.
    /// </summary>
    public void SeedEntryRoundBracketPairs() =>
        ReplaceBracketPairs(BracketPair.CreateEntryRoundPairs([.. _slots.Select(s => s.SlotKey)]));

    /// <summary>
    /// Rebuilds a multi-round cup tree in Draft (no attached matches).
    /// </summary>
    /// <param name="shape">Validated tree definition.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="competitionStages">Competition stages for cross-phase slot removal guards.</param>
    public void MaterializeCupTree(CupShape shape, IClock clock, IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(shape);
        ArgumentNullException.ThrowIfNull(competitionStages);
        EnsureStructureMutable();
        EnsureNoAttachedMatchesForCupShapeEdit();

        var plan = CupTreeMaterializer.Plan(shape);
        var slotsToClear = _slots.Select(static slot => slot.SlotKey).ToArray();
        EnsureCupTreeRebuildCanClearExistingTopology(slotsToClear, competitionStages, clock);
        ApplyCupTreeMaterialization(plan, clock, competitionStages);
    }

    /// <summary>
    /// Updates round count or third-place on an existing tree while preserving entry-round places.
    /// </summary>
    /// <param name="shape">New shape; first-round confrontation count must match the current tree.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <param name="competitionStages">Competition stages for cross-phase slot removal guards.</param>
    public void ReplaceCupTreeShape(
        CupShape shape,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(shape);
        ArgumentNullException.ThrowIfNull(competitionStages);
        EnsureStructureMutable();
        EnsureNoAttachedMatchesForCupShapeEdit();

        if (CupShape is null)
        {
            throw new DomainException(
                "Cup shape edit requires a persisted cup tree.",
                StageErrorCodes.CupTreeInvalid);
        }

        if (CupShape.FirstRoundConfrontations != shape.FirstRoundConfrontations)
        {
            throw new DomainException(
                "Changing first-round confrontations requires a structure rebuild.",
                StageErrorCodes.StructureLocked);
        }

        var preservedAssignments = _directAssignments
            .Where(a => CupShape.IsEntryRoundSlotKey(a.SlotKey, CupShape.EntrySlotCount))
            .ToList();

        EnsurePreservedCupEntryAssignmentsRestorable(preservedAssignments, shape, competitionStages);
        MaterializeCupTree(shape, clock, competitionStages);
        RestorePreservedDirectAssignments(preservedAssignments);
    }

    /// <summary>
    /// Clears persisted cup shape metadata (structure rebuild). Draft only.
    /// </summary>
    public void ClearCupShape()
    {
        EnsureStructureMutable();
        CupShape = null;
    }

    /// <summary>
    /// Appends canonical bracket pairs. Draft or Ready (operational authoring).
    /// Caller must supply pairs validated by <see cref="CupCanonicalBracketPairEnsurer"/>.
    /// </summary>
    /// <param name="pairs">Pairs to append; each key must be absent and slots must not already belong to a pair.</param>
    public void AppendCanonicalBracketPairs(IReadOnlyList<BracketPair> pairs)
    {
        ArgumentNullException.ThrowIfNull(pairs);
        EnsureOperationalExitRulesMutable();
        if (pairs.Count == 0)
        {
            return;
        }

        foreach (var pair in pairs)
        {
            if (FindBracketPair(pair.PairKey) is not null)
            {
                throw new DomainException(
                    $"BracketPair '{pair.PairKey}' already exists.",
                    StageErrorCodes.CupTreeInvalid);
            }

            EnsureBracketPairSlotExists(pair.SlotAKey);
            EnsureBracketPairSlotExists(pair.SlotBKey);

            if (IsSlotReferencedByBracketPair(pair.SlotAKey)
                || IsSlotReferencedByBracketPair(pair.SlotBKey))
            {
                throw new DomainException(
                    $"Cannot append BracketPair '{pair.PairKey}' because a slot is already paired.",
                    StageErrorCodes.CupTreeInvalid);
            }

            _bracketPairs.Add(pair);
        }

        InvalidateLookupCaches();
    }

    private bool IsSlotReferencedByBracketPair(SlotKey slotKey) =>
        _bracketPairs.Any(p =>
            string.Equals(p.SlotAKey, slotKey.Value, StringComparison.Ordinal)
            || string.Equals(p.SlotBKey, slotKey.Value, StringComparison.Ordinal));

    private void EnsureBracketPairSlotExists(SlotKey slotKey)
    {
        if (FindSlot(slotKey.Value) is null)
        {
            throw StageErrors.SlotNotFound(slotKey.Value);
        }
    }

    /// <summary>
    /// Ensures Fixture ↔ BracketPair binding when pairs are defined on the stage.
    /// </summary>
    private void EnsureFixtureBracketPairBinding(string? slotAKey, string? slotBKey, string? bracketPairKey)
    {
        if (string.IsNullOrWhiteSpace(bracketPairKey))
        {
            if (_bracketPairs.Count > 0)
            {
                throw new DomainException(
                    "A BracketPair key is required when the stage defines BracketPairs.",
                    StageErrorCodes.CupTreeInvalid);
            }

            return;
        }

        var pair = FindBracketPair(bracketPairKey)
                   ?? throw new DomainException(
                       $"BracketPair '{PairKey.Create(bracketPairKey).Value}' was not found.",
                       StageErrorCodes.CupTreeInvalid);

        if (!pair.MatchesSlots(slotAKey, slotBKey))
        {
            throw new DomainException(
                $"Fixture slots do not match BracketPair '{pair.PairKey}' ({pair.SlotAKey}/{pair.SlotBKey}).",
                StageErrorCodes.CupTreeInvalid);
        }

        if (FindFixtureByBracketPairKey(pair.PairKey) is not null)
        {
            throw new DomainException(
                $"BracketPair '{pair.PairKey}' already has a Fixture.",
                StageErrorCodes.CupTreeInvalid);
        }
    }

    /// <summary>
    /// Rejects removing any BracketPair still referenced by a Fixture.
    /// </summary>
    private void EnsureNoReferencedBracketPairRemoved(HashSet<string> remainingPairKeys)
    {
        foreach (var fixture in EnumerateFixtures())
        {
            if (fixture.BracketPairKey is null)
            {
                continue;
            }

            if (!remainingPairKeys.Contains(fixture.BracketPairKey))
            {
                throw new DomainException(
                    $"Cannot remove BracketPair '{fixture.BracketPairKey}' while Fixture '{fixture.Id}' references it.",
                    StageErrorCodes.CupTreeInvalid);
            }
        }
    }

    private Round? ResolveRoundForCupConfrontation(BracketPair pair) =>
        CupShape is null
            ? null
            : CupBracketRoundMapping.ResolveRoundOwningPair(_rounds, CupShape, _bracketPairs, pair);

    private void EnsureNoAttachedMatchesForCupShapeEdit()
    {
        if (EnumerateFixtures().Any(fixture => fixture.MatchIds.Count > 0))
        {
            throw new DomainException(
                "Cup tree shape cannot change while matches exist on the stage.",
                StageErrorCodes.StructureLocked);
        }
    }

    private void EnsureCupTreeRebuildCanClearExistingTopology(
        IReadOnlyList<string> slotKeys,
        IReadOnlyList<Stage> competitionStages,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);

        foreach (var slotKey in slotKeys)
        {
            if (IsSlotFedByLocalProgression(slotKey) || IsSlotReferencedByFixture(slotKey))
            {
                throw new DomainException(
                    $"Slot '{slotKey}' is still referenced.",
                    StageErrorCodes.SlotReferenced);
            }
        }

        EnsureInboundProgressionClearsAllowed(slotKeys, competitionStages);
    }

    private void EnsureInboundProgressionClearsAllowed(
        IReadOnlyList<string> slotKeys,
        IReadOnlyList<Stage> competitionStages)
    {
        var removedKeys = slotKeys.ToHashSet(StringComparer.Ordinal);
        foreach (var peer in competitionStages)
        {
            if (peer.Regulation.ProgressionRules is not { } rules)
            {
                continue;
            }

            var kept = rules.Paths
                .Where(path =>
                    !(path.Destination.StageId.Equals(Id)
                      && path.Destination.SlotKey is not null
                      && removedKeys.Contains(SlotKey.Create(path.Destination.SlotKey).Value)))
                .ToArray();
            if (kept.Length == rules.Paths.Count)
            {
                continue;
            }

            peer.EnsureProgressionRulesReplacementAllowed(
                kept.Length == 0 ? null : new ProgressionRules(kept),
                competitionStages);
        }
    }

    private void ApplyCupTreeMaterialization(
        CupTreeTopology plan,
        IClock clock,
        IReadOnlyList<Stage> competitionStages)
    {
        CupShape = null;

        foreach (var round in _rounds.ToList())
        {
            RemoveRound(round.Id, clock);
        }

        ClearBracketPairs();

        var slotsToClear = _slots.Select(static slot => slot.SlotKey).ToArray();
        ClearInboundProgressionSlotTargets(slotsToClear, competitionStages, clock);

        foreach (var slotKey in slotsToClear)
        {
            if (_directAssignments.Any(a => string.Equals(a.SlotKey, slotKey, StringComparison.Ordinal)))
            {
                ClearSlotAssignment(slotKey);
            }

            RemoveSlotAfterInboundTargetsCleared(slotKey, competitionStages);
        }

        foreach (var (roundNumber, roundName) in plan.Rounds.OrderByDescending(static round => round.RoundNumber))
        {
            var round = AddRound(roundName, clock);
            round.AssignCupTreeRoundNumber(roundNumber);
        }

        foreach (var slotKey in plan.SlotKeys)
        {
            var slot = AddSlot(slotKey);
            slot.AssignEntryUniquenessGroup(CupTreeSlotOccupancyRound.ResolveGroup(slotKey));
        }

        ReplaceBracketPairs(plan.BracketPairs);
        CupShape = plan.Shape;
    }

    private void EnsurePreservedCupEntryAssignmentsRestorable(
        List<DirectAssignment> preservedAssignments,
        CupShape shape,
        IReadOnlyList<Stage> competitionStages)
    {
        if (preservedAssignments.Count == 0)
        {
            return;
        }

        var inboundFeeds = CompetitionStructure.ComputeInboundFeeds(competitionStages, Id);
        foreach (var assignment in preservedAssignments)
        {
            EnsureCanAssignEntryToSlot(assignment.SlotKey, assignment.EntryId, inboundFeeds);
        }

        var proposed = MaterializedOpponentCoherence.CopySlotOccupants(this);
        foreach (var assignment in preservedAssignments)
        {
            proposed[assignment.SlotKey] = assignment.EntryId;
        }

        MaterializedOpponentCoherence.EnsureCupPairsCoherent(this, proposed, []);
    }
}

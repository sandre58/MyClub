// -----------------------------------------------------------------------
// <copyright file="DrawResolutionGenerator.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Pure Domain service: proposes one admissible <see cref="DrawResolution"/> under Required constraints,
/// or <see cref="DrawGenerationResult.NoSolution"/>.
/// Does not mutate Draw / Stage. Slot and Group (pots). Invalid request → <see cref="DomainException"/>.
/// Group: per-group capacity, mandatory degressive pots, ≤1 entry per pot per eligible group;
/// optional Required <c>MaxSameAssociationPerGroup</c>. Soft Group constraints are out of scope.
/// Without MaxSameAssociation, pot and capacity constraints alone always resolve; with MaxSameAssociation, NoSolution
/// is a real outcome.
/// </summary>
public static class DrawResolutionGenerator
{
    /// <summary>
    /// Gets or sets the optional group-assignment search node budget override used by domain tests.
    /// </summary>
    internal static long? GroupSearchNodeBudgetOverride { get; set; }

    /// <summary>
    /// Generates a resolution from a flat request (never a Draw aggregate).
    /// </summary>
    /// <param name="request">Generation request assembled by Application.</param>
    /// <returns>Resolved (with optional Preferred violations) or NoSolution.</returns>
    public static DrawGenerationResult Generate(DrawGenerationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateRequest(request);

        return request.Kind switch
        {
            DrawResolutionKind.Slot => GenerateSlot(request),
            DrawResolutionKind.Group => GenerateGroup(request),
            _ => throw Invalid("Draw kind is not supported by the V1 generator.")
        };
    }

    private static void ValidateRequest(DrawGenerationRequest request)
    {
        if (!Enum.IsDefined(request.Kind))
        {
            throw Invalid("Draw resolution kind is unknown.");
        }

        if (request.Kind is not (DrawResolutionKind.Slot or DrawResolutionKind.Group))
        {
            throw Invalid($"Draw kind '{request.Kind}' is not supported by the V1 generator.");
        }

        if (request.Entries.Count == 0)
        {
            throw Invalid("Generation requires at least one entry.");
        }

        if (request.Entries.Distinct().Count() != request.Entries.Count)
        {
            throw Invalid("Entry pool cannot contain duplicates.");
        }

        if (request.Kind != DrawResolutionKind.Group)
        {
            EnsureConstraintMaps(request.Kind, request.Constraints, request.Entries, request.ConstraintContext);
        }

        switch (request.Kind)
        {
            case DrawResolutionKind.Slot:
                ValidateSlotShape(request);
                break;
            case DrawResolutionKind.Group:
                ValidateGroupShape(request);
                ValidateGroupConstraints(request);
                break;
        }
    }

    private static void ValidateSlotShape(DrawGenerationRequest request)
    {
        EnsureNoGroupFields(request, "Slot");

        if (request.Targets is null || request.Targets.Count == 0)
        {
            throw Invalid("Slot generation requires target slot keys.");
        }

        var targets = NormalizeTargets(request.Targets);
        if (targets.Count != request.Targets.Count
            || targets.Distinct(StringComparer.Ordinal).Count() != targets.Count)
        {
            throw Invalid("Slot targets must be unique non-empty keys.");
        }

        if (request.FixedSlots.Select(f => f.EntryId).Distinct().Count() != request.FixedSlots.Count
            || request.FixedSlots.Select(f => f.SlotKey).Distinct(StringComparer.Ordinal).Count() !=
            request.FixedSlots.Count)
        {
            throw Invalid("Fixed slot placements must have unique entries and unique slot keys.");
        }

        foreach (var fixedPlacement in request.FixedSlots)
        {
            if (!request.Entries.Contains(fixedPlacement.EntryId))
            {
                throw Invalid("Fixed slot placement references an entry outside the pool.");
            }

            if (!targets.Contains(fixedPlacement.SlotKey, StringComparer.Ordinal))
            {
                throw Invalid("Fixed slot placement references a slot key outside the targets.");
            }
        }

        var freeEntries = request.Entries.Count - request.FixedSlots.Count;
        var freeTargets = targets.Count - request.FixedSlots.Count;
        if (freeEntries != freeTargets)
        {
            throw Invalid("Slot coverage is inconsistent: free entries must equal free targets.");
        }

        if (targets.Count != request.Entries.Count)
        {
            throw Invalid("Slot targets count must equal the entry pool size.");
        }
    }

    private static void ValidateGroupShape(DrawGenerationRequest request)
    {
        ValidateGroupShapeRejectsSlotInputs(request);
        var groupTargets = ValidateGroupTargets(request);
        var capacities = ResolveGroupCapacities(request);
        var reserved = ResolveReservedSeats(request);
        ValidateGroupDrawablePool(request, groupTargets, capacities, reserved);
        var numberOfPots = ValidateGroupPotRules(request, capacities);
        var pots = ValidatePotMembershipForPool(request, numberOfPots);
        var drawableCapacities = DrawableCapacities(capacities, reserved, groupTargets);
        ValidatePotSizesAgainstDrawableGroups(pots, numberOfPots, drawableCapacities);
        ValidateFixedGroupPlacements(
            request,
            pots,
            groupTargets,
            reserved,
            CapacityByGroup(groupTargets, capacities),
            CapacityByGroup(groupTargets, drawableCapacities));
    }

    private static void ValidateGroupShapeRejectsSlotInputs(DrawGenerationRequest request)
    {
        if (request.Targets is { Count: > 0 })
        {
            throw Invalid("Group generation does not accept slot targets.");
        }

        if (request.FixedSlots.Count > 0)
        {
            throw Invalid("Group generation cannot include fixed slot placements.");
        }
    }

    private static IReadOnlyList<GroupId> ValidateGroupTargets(DrawGenerationRequest request)
    {
        if (request.GroupTargets is null || request.GroupTargets.Count == 0)
        {
            throw Invalid("Group generation requires target group identities.");
        }

        if (request.GroupTargets.Distinct().Count() != request.GroupTargets.Count)
        {
            throw Invalid("Group targets must be unique.");
        }

        return request.GroupTargets;
    }

    private static void ValidateGroupDrawablePool(
        DrawGenerationRequest request,
        IReadOnlyList<GroupId> groupTargets,
        int[] capacities,
        Dictionary<GroupId, int> reserved)
    {
        var drawableTotal = 0;
        for (var index = 0; index < groupTargets.Count; index++)
        {
            var groupId = groupTargets[index];
            var reservedSeats = reserved[groupId];
            if (reservedSeats < 0 || reservedSeats > capacities[index])
            {
                throw Invalid("Reserved inbound seats exceed group capacity.");
            }

            drawableTotal += capacities[index] - reservedSeats;
        }

        if (request.Entries.Count != drawableTotal)
        {
            throw Invalid("Group capacity requires the entry pool to fill every drawable seat.");
        }
    }

    private static int ValidateGroupPotRules(DrawGenerationRequest request, int[] capacities)
    {
        if (request.NumberOfPots is null or < 2)
        {
            throw Invalid("Group generation requires PotRules.NumberOfPots (≥ 2).");
        }

        var numberOfPots = request.NumberOfPots.Value;
        var maxCapacity = capacities.Max();
        if (numberOfPots != maxCapacity)
        {
            throw Invalid(
                "Group generation requires NumberOfPots to equal the largest group capacity.",
                StageErrorCodes.DrawPotCountNotEqualCapacity);
        }

        return numberOfPots;
    }

    private static IReadOnlyDictionary<EntryId, int> ValidatePotMembershipForPool(
        DrawGenerationRequest request,
        int numberOfPots)
    {
        if (request.PotMembership is null)
        {
            throw Invalid("Group generation requires PotMembership.");
        }

        var pots = request.PotMembership.Pots;
        foreach (var entryId in request.Entries)
        {
            if (!pots.TryGetValue(entryId, out var pot))
            {
                throw Invalid("PotMembership is incomplete for the entry pool.");
            }

            if (pot < 1 || pot > numberOfPots)
            {
                throw Invalid("PotMembership contains a pot number outside [1..NumberOfPots].");
            }
        }

        if (pots.Keys.Any(entryId => !request.Entries.Contains(entryId)))
        {
            throw Invalid("PotMembership contains an entry outside the pool.");
        }

        return pots;
    }

    private static void ValidatePotSizesAgainstDrawableGroups(
        IReadOnlyDictionary<EntryId, int> pots,
        int numberOfPots,
        int[] drawableCapacities)
    {
        for (var pot = 1; pot <= numberOfPots; pot++)
        {
            var potSize = pots.Count(pair => pair.Value == pot);
            var eligible = drawableCapacities.Count(capacity => capacity >= pot);
            if (potSize != eligible)
            {
                throw Invalid(
                    "Each pot must contain exactly as many entries as there are drawable eligible groups.",
                    StageErrorCodes.DrawPotSizeMismatch);
            }
        }
    }

    private static void ValidateFixedGroupPlacements(
        DrawGenerationRequest request,
        IReadOnlyDictionary<EntryId, int> pots,
        IReadOnlyList<GroupId> groupTargets,
        Dictionary<GroupId, int> reserved,
        Dictionary<GroupId, int> capacityByGroup,
        Dictionary<GroupId, int> drawableByGroup)
    {
        if (request.FixedGroups.Select(f => f.EntryId).Distinct().Count() != request.FixedGroups.Count)
        {
            throw Invalid("Fixed group placements must have unique entries.");
        }

        var occupiedPotsByGroup = groupTargets.ToDictionary(g => g, _ => new HashSet<int>());
        var countByGroup = groupTargets.ToDictionary(g => g, _ => 0);

        foreach (var fixedPlacement in request.FixedGroups)
        {
            if (!request.Entries.Contains(fixedPlacement.EntryId))
            {
                throw Invalid("Fixed group placement references an entry outside the pool.");
            }

            if (!countByGroup.TryGetValue(fixedPlacement.GroupId, out var groupCount))
            {
                throw Invalid("Fixed group placement references a group outside the targets.");
            }

            var pot = pots[fixedPlacement.EntryId];
            if (drawableByGroup[fixedPlacement.GroupId] < pot)
            {
                throw Invalid(
                    "Fixed group placements assign a pot to a group that cannot hold that rank.",
                    StageErrorCodes.DrawFixedExceedsCapacity);
            }

            if (!occupiedPotsByGroup[fixedPlacement.GroupId].Add(pot))
            {
                throw Invalid(
                    "Fixed group placements put two entries from the same pot into one group.",
                    StageErrorCodes.DrawFixedPotConflict);
            }

            groupCount++;
            countByGroup[fixedPlacement.GroupId] = groupCount;
            if (groupCount + reserved[fixedPlacement.GroupId] > capacityByGroup[fixedPlacement.GroupId])
            {
                throw Invalid(
                    "Fixed group placements exceed group capacity.",
                    StageErrorCodes.DrawFixedExceedsCapacity);
            }
        }
    }

    private static int[] ResolveGroupCapacities(DrawGenerationRequest request)
    {
        if (request.GroupCapacities is { } declared)
        {
            return declared.Count != request.GroupTargets!.Count
                ? throw Invalid("Group capacities must align with group targets.")
                : declared.Any(capacity => capacity < 2)
                    ? throw Invalid("Each group capacity must be at least 2.")
                    : [.. declared];
        }

        if (request.Entries.Count % request.GroupTargets!.Count != 0)
        {
            throw Invalid("Group capacity requires an exact division of entries by group targets.");
        }

        var uniform = request.Entries.Count / request.GroupTargets.Count;
        return [.. Enumerable.Repeat(uniform, request.GroupTargets.Count)];
    }

    private static Dictionary<GroupId, int> ResolveReservedSeats(DrawGenerationRequest request)
    {
        var reserved = request.GroupTargets!.ToDictionary(groupId => groupId, _ => 0);
        if (request.ReservedGroupSeats is null)
        {
            return reserved;
        }

        foreach (var pair in request.ReservedGroupSeats)
        {
            if (!reserved.ContainsKey(pair.Key))
            {
                throw Invalid("Reserved inbound seats reference a group outside the targets.");
            }

            reserved[pair.Key] = pair.Value;
        }

        return reserved;
    }

    private static int[] DrawableCapacities(
        int[] declaredCapacities,
        Dictionary<GroupId, int> reserved,
        IReadOnlyList<GroupId> groupTargets)
    {
        var drawable = new int[groupTargets.Count];
        for (var index = 0; index < groupTargets.Count; index++)
        {
            drawable[index] = declaredCapacities[index] - reserved[groupTargets[index]];
        }

        return drawable;
    }

    private static Dictionary<GroupId, int> CapacityByGroup(
        IReadOnlyList<GroupId> groupTargets,
        int[] capacities)
    {
        var map = new Dictionary<GroupId, int>(groupTargets.Count);
        for (var index = 0; index < groupTargets.Count; index++)
        {
            map[groupTargets[index]] = capacities[index];
        }

        return map;
    }

    private static void EnsureNoGroupFields(DrawGenerationRequest request, string kindLabel)
    {
        if (request.GroupTargets is { Count: > 0 })
        {
            throw Invalid($"{kindLabel} generation does not accept group targets.");
        }

        if (request.FixedGroups.Count > 0)
        {
            throw Invalid($"{kindLabel} generation cannot include fixed group placements.");
        }

        if (request.PotMembership is not null || request.NumberOfPots is not null)
        {
            throw Invalid($"{kindLabel} generation does not accept pot inputs.");
        }
    }

    private static void EnsureConstraintMaps(
        DrawResolutionKind kind,
        IReadOnlyList<DrawConstraint> constraints,
        IReadOnlyList<EntryId> entries,
        DrawConstraintContext context)
    {
        _ = kind;
        _ = entries;
        _ = context;

        foreach (var constraint in constraints)
        {
            throw constraint.ConstraintType switch
            {
                DrawConstraintType.SameAssociationAvoidance => Invalid(
                    "SameAssociationAvoidance is not supported in V1."),
                DrawConstraintType.SameGroupAvoidance => Invalid(
                    "SameGroupAvoidance is not supported for Slot generation in V1."),
                DrawConstraintType.SameTeamAvoidance => Invalid(
                    "SameTeamAvoidance is not supported for Slot generation in V1."),
                DrawConstraintType.MaxSameAssociationPerGroup => Invalid(
                    "MaxSameAssociationPerGroup is only supported for Group generation."),
                _ => Invalid($"Draw constraint type '{constraint.ConstraintType}' is unknown.")
            };
        }
    }

    private static void ValidateGroupConstraints(DrawGenerationRequest request)
    {
        if (request.Constraints.Any(constraint =>
                constraint.ConstraintType != DrawConstraintType.MaxSameAssociationPerGroup))
        {
            throw Invalid("Group generation accepts only MaxSameAssociationPerGroup constraints in V1.");
        }

        var maxConstraints = request.Constraints
            .Where(c => c.ConstraintType == DrawConstraintType.MaxSameAssociationPerGroup)
            .ToArray();
        switch (maxConstraints.Length)
        {
            case > 1:
                throw Invalid("Group generation accepts at most one MaxSameAssociationPerGroup constraint.");
            case 0:
                return;
            default:
                EnsureCompleteMap(
                    request.Entries,
                    request.ConstraintContext.AssociationMap,
                    "MaxSameAssociationPerGroup");
                break;
        }
    }

    private static int? ResolveMaxSameAssociation(IReadOnlyList<DrawConstraint> constraints)
    {
        var values = constraints
            .Where(c => c.ConstraintType == DrawConstraintType.MaxSameAssociationPerGroup)
            .Select(c => c.MaxPerGroup!.Value)
            .ToArray();

        return values.Length == 0 ? null : values[0];
    }

    private static void EnsureCompleteMap<T>(
        IReadOnlyList<EntryId> entries,
        IReadOnlyDictionary<EntryId, T>? map,
        string constraintName)
    {
        if (map is null)
        {
            throw Invalid($"{constraintName} requires a complete constraint map.");
        }

        if (entries.Any(entryId => !map.ContainsKey(entryId)))
        {
            throw Invalid($"{constraintName} map is incomplete for the entry pool.");
        }
    }

    private static DrawGenerationResult GenerateSlot(DrawGenerationRequest request)
    {
        var targets = NormalizeTargets(request.Targets!);
        var fixedBySlot = request.FixedSlots.ToDictionary(f => f.SlotKey, f => f.EntryId, StringComparer.Ordinal);
        var fixedEntries = request.FixedSlots.Select(f => f.EntryId).ToHashSet();
        var freeTargets = targets.Where(t => !fixedBySlot.ContainsKey(t)).ToList();
        var freeEntries = Shuffle([.. request.Entries.Where(e => !fixedEntries.Contains(e))], request.RandomSource);

        var assignment = new Dictionary<string, EntryId>(StringComparer.Ordinal);
        foreach (var fixedPlacement in request.FixedSlots)
        {
            assignment[fixedPlacement.SlotKey] = fixedPlacement.EntryId;
        }

        AssignShuffledSlots(freeTargets, freeEntries, assignment);

        var results = targets.ConvertAll(key => new SlotDrawPlacement(assignment[key], key));
        return DrawGenerationResult.Resolved(DrawResolution.ResolvedSlots(results));
    }

    private static void AssignShuffledSlots(
        List<string> freeTargets,
        List<EntryId> freeEntries,
        Dictionary<string, EntryId> assignment)
    {
        for (var index = 0; index < freeTargets.Count; index++)
        {
            assignment[freeTargets[index]] = freeEntries[index];
        }
    }

    private static DrawGenerationResult GenerateGroup(DrawGenerationRequest request)
    {
        // Without MaxSameAssociationPerGroup (G3–G7 alone): always structurally resolvable.
        // With MaxSameAssociationPerGroup: NoSolution is a real business outcome when Required-feasible
        // placements do not exist (do not pre-classify that case as Invalid).
        var groupTargets = request.GroupTargets!;
        var declaredCapacities = ResolveGroupCapacities(request);
        var capacities = CapacityByGroup(groupTargets, declaredCapacities);
        var reserved = ResolveReservedSeats(request);
        var drawableCapacities = CapacityByGroup(
            groupTargets,
            DrawableCapacities(declaredCapacities, reserved, groupTargets));
        var pots = request.PotMembership!.Pots;
        var maxSameAssociation = ResolveMaxSameAssociation(request.Constraints);
        var associationMap = request.ConstraintContext.AssociationMap;
        var placements = new List<GroupDrawPlacement>();
        var occupiedPots = groupTargets.ToDictionary(g => g, _ => new HashSet<int>());
        var counts = groupTargets.ToDictionary(g => g, _ => 0);
        var associationCounts = groupTargets.ToDictionary(
            g => g,
            _ => new Dictionary<AssociationId, int>());
        var usedEntries = new HashSet<EntryId>();

        foreach (var fixedPlacement in request.FixedGroups)
        {
            placements.Add(fixedPlacement);
            usedEntries.Add(fixedPlacement.EntryId);
            occupiedPots[fixedPlacement.GroupId].Add(pots[fixedPlacement.EntryId]);
            counts[fixedPlacement.GroupId]++;
            if (associationMap is null || maxSameAssociation is null) continue;
            var associationId = associationMap[fixedPlacement.EntryId];
            IncrementAssociation(associationCounts[fixedPlacement.GroupId], associationId);
            if (associationCounts[fixedPlacement.GroupId][associationId] > maxSameAssociation.Value)
            {
                // Fixed are structurally valid but already incompatible with Required Max → NoSolution.
                return DrawGenerationResult.NoSolution();
            }
        }

        var remaining = ShuffleRemainingByDescendingPot(
            [.. request.Entries.Where(e => !usedEntries.Contains(e))],
            pots,
            request.RandomSource);

        var search = new GroupDrawState(
            remaining,
            placements,
            occupiedPots,
            counts,
            associationCounts,
            pots,
            associationMap,
            maxSameAssociation,
            capacities,
            drawableCapacities,
            reserved,
            groupTargets,
            request.RandomSource,
            GroupSearchNodeBudgetOverride ?? ComputeGroupSearchNodeBudget(remaining.Count, groupTargets.Count));

        return !search.TryAssignAll() ? DrawGenerationResult.NoSolution() : DrawGenerationResult.Resolved(DrawResolution.ResolvedGroups(placements));
    }

    private static long ComputeGroupSearchNodeBudget(int drawableEntryCount, int groupCount) =>
        Math.Max(1, (long)drawableEntryCount * drawableEntryCount * groupCount * groupCount * 128);

    private sealed class GroupDrawState
    {
        private readonly List<EntryId> _remaining;
        private readonly List<GroupDrawPlacement> _placements;
        private readonly Dictionary<GroupId, HashSet<int>> _occupiedPots;
        private readonly Dictionary<GroupId, int> _counts;
        private readonly Dictionary<GroupId, Dictionary<AssociationId, int>> _associationCounts;
        private readonly IReadOnlyDictionary<EntryId, int> _pots;
        private readonly IReadOnlyDictionary<EntryId, AssociationId>? _associationMap;
        private readonly int? _maxSameAssociation;
        private readonly IReadOnlyDictionary<GroupId, int> _capacities;
        private readonly IReadOnlyDictionary<GroupId, int> _drawableCapacities;
        private readonly IReadOnlyDictionary<GroupId, int> _reserved;
        private readonly IReadOnlyList<GroupId> _groupTargets;
        private readonly IRandomSource _random;

        private int _remainingIndex;
        private long _nodesRemaining;

        public GroupDrawState(
            List<EntryId> remaining,
            List<GroupDrawPlacement> placements,
            Dictionary<GroupId, HashSet<int>> occupiedPots,
            Dictionary<GroupId, int> counts,
            Dictionary<GroupId, Dictionary<AssociationId, int>> associationCounts,
            IReadOnlyDictionary<EntryId, int> pots,
            IReadOnlyDictionary<EntryId, AssociationId>? associationMap,
            int? maxSameAssociation,
            IReadOnlyDictionary<GroupId, int> capacities,
            IReadOnlyDictionary<GroupId, int> drawableCapacities,
            IReadOnlyDictionary<GroupId, int> reserved,
            IReadOnlyList<GroupId> groupTargets,
            IRandomSource random,
            long nodeBudget)
        {
            _remaining = remaining;
            _placements = placements;
            _occupiedPots = occupiedPots;
            _counts = counts;
            _associationCounts = associationCounts;
            _pots = pots;
            _associationMap = associationMap;
            _maxSameAssociation = maxSameAssociation;
            _capacities = capacities;
            _drawableCapacities = drawableCapacities;
            _reserved = reserved;
            _groupTargets = groupTargets;
            _random = random;
            _nodesRemaining = nodeBudget;
        }

        public bool TryAssignAll() => TryAssignFromIndex();

        private bool TryAssignFromIndex()
        {
            if (_nodesRemaining-- <= 0)
            {
                return false;
            }

            if (_remainingIndex >= _remaining.Count)
            {
                return true;
            }

            var entry = _remaining[_remainingIndex];
            var pot = _pots[entry];
            var associationId = _associationMap?[entry];
            var candidates = Shuffle(
                [
                    .. _groupTargets
                        .Where(g =>
                            _drawableCapacities[g] >= pot
                            && _counts[g] + _reserved[g] < _capacities[g]
                            && !_occupiedPots[g].Contains(pot)
                            && IsAssociationAllowed(_associationCounts[g], associationId, _maxSameAssociation))
                ],
                _random);

            foreach (var groupId in candidates)
            {
                _placements.Add(new GroupDrawPlacement(entry, groupId));
                _occupiedPots[groupId].Add(pot);
                _counts[groupId]++;
                if (associationId is { } assoc)
                {
                    IncrementAssociation(_associationCounts[groupId], assoc);
                }

                _remainingIndex++;
                if (TryAssignFromIndex())
                {
                    return true;
                }

                _remainingIndex--;
                _counts[groupId]--;
                _occupiedPots[groupId].Remove(pot);
                if (associationId is { } assocToRemove)
                {
                    DecrementAssociation(_associationCounts[groupId], assocToRemove);
                }

                _placements.RemoveAt(_placements.Count - 1);
            }

            return false;
        }
    }

    private static bool IsAssociationAllowed(
        Dictionary<AssociationId, int> groupAssociationCounts,
        AssociationId? associationId,
        int? maxSameAssociation)
    {
        if (maxSameAssociation is null || associationId is null)
        {
            return true;
        }

        groupAssociationCounts.TryGetValue(associationId.Value, out var count);
        return count < maxSameAssociation.Value;
    }

    private static void IncrementAssociation(Dictionary<AssociationId, int> counts, AssociationId associationId)
    {
        counts.TryGetValue(associationId, out var count);
        counts[associationId] = count + 1;
    }

    private static void DecrementAssociation(Dictionary<AssociationId, int> counts, AssociationId associationId)
    {
        if (--counts[associationId] == 0)
        {
            counts.Remove(associationId);
        }
    }

    private static List<string> NormalizeTargets(IReadOnlyList<string> targets) =>
        [.. targets.Select(k => SlotKey.Create(k).Value)];

    private static List<T> Shuffle<T>(List<T> items, IRandomSource random)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = random.NextInt32(0, i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }

        return items;
    }

    private static List<EntryId> ShuffleRemainingByDescendingPot(
        List<EntryId> remaining,
        IReadOnlyDictionary<EntryId, int> pots,
        IRandomSource random)
    {
        List<EntryId> ordered = [];
        foreach (var pot in pots.Values.Distinct().OrderByDescending(pot => pot))
        {
            ordered.AddRange(Shuffle([.. remaining.Where(entry => pots[entry] == pot)], random));
        }

        return ordered;
    }

    private static DomainException Invalid(string message, string? code = null) =>
        new(message, code ?? StageErrorCodes.DrawGenerationInvalid);
}

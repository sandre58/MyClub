// -----------------------------------------------------------------------
// <copyright file="QualificationRules.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Rules;

/// <summary>
/// How participants leave a stage via ranking → destination population or Place.
/// Authoring SoT = <see cref="Intents"/>; <see cref="Paths"/> are the atomic Apply model
/// (derived via <see cref="QualificationPathExpander"/>, or path list).
/// </summary>
public sealed record QualificationRules
{
    private readonly QualificationIntent[] _intents;
    private readonly QualificationPath[] _paths;

    /// <summary>
    /// Initializes a new instance of the <see cref="QualificationRules"/> class.
    /// Path-list constructor: ordered atomic paths (authoring SoT is intents).
    /// </summary>
    /// <param name="paths">Ordered qualification paths (non-empty, unique orders; unique slot destinations).</param>
    public QualificationRules(IReadOnlyList<QualificationPath> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);

        if (paths.Count == 0)
        {
            throw new DomainException(
                "Qualification rules require at least one path.",
                RulesErrorCodes.QualificationPathInvalid);
        }

        if (paths.Select(p => p.Order).Distinct().Count() != paths.Count)
        {
            throw new DomainException(
                "Qualification path orders must be unique.",
                RulesErrorCodes.QualificationPathInvalid);
        }

        EnsureUniqueSlotDestinations(paths);
        _paths = [.. paths.OrderBy(p => p.Order)];
        _intents = [];
    }

    private QualificationRules(
        IReadOnlyList<QualificationIntent> intents,
        IReadOnlyList<QualificationPath> paths)
    {
        EnsureUniqueSlotDestinations(paths);
        _intents = [.. intents.OrderBy(i => i.Order)];
        _paths = [.. paths.OrderBy(p => p.Order)];
    }

    /// <summary>
    /// Hydrates from persistence (intents SoT + path projection written at last commit).
    /// </summary>
    public static QualificationRules FromPersisted(
        IReadOnlyList<QualificationIntent> intents,
        IReadOnlyList<QualificationPath> paths)
    {
        ArgumentNullException.ThrowIfNull(intents);
        ArgumentNullException.ThrowIfNull(paths);

        if (intents.Count == 0)
        {
            return new QualificationRules(paths);
        }

        if (paths.Count == 0)
        {
            throw new DomainException(
                "Persisted qualification intents require a path projection.",
                RulesErrorCodes.QualificationIntentInvalid);
        }

        if (intents.Select(i => i.Order).Distinct().Count() != intents.Count)
        {
            throw new DomainException(
                "Qualification intent orders must be unique.",
                RulesErrorCodes.QualificationIntentInvalid);
        }

        return paths.Select(p => p.Order).Distinct().Count() != paths.Count
            ? throw new DomainException(
                "Qualification path orders must be unique.",
                RulesErrorCodes.QualificationPathInvalid)
            : new QualificationRules(intents, paths);
    }

    /// <summary>
    /// Builds rules from authoring intents by Expand (paths derived at commit).
    /// </summary>
    /// <param name="intents">Authoring intents.</param>
    /// <param name="groupOrder">Canonical group order of the source stage.</param>
    /// <returns>Rules with intents + materialized paths.</returns>
    public static QualificationRules FromIntents(
        IReadOnlyList<QualificationIntent> intents,
        IReadOnlyList<GroupId> groupOrder)
    {
        ArgumentNullException.ThrowIfNull(intents);
        var paths = QualificationPathExpander.Materialize(intents, groupOrder);
        return new QualificationRules(intents, paths);
    }

    /// <summary>
    /// Gets authoring intents (empty when rules were built from a path list).
    /// </summary>
    public IReadOnlyList<QualificationIntent> Intents => _intents;

    /// <summary>
    /// Gets atomic paths for Apply (derived when intents are the SoT).
    /// </summary>
    public IReadOnlyList<QualificationPath> Paths => _paths;

    /// <summary>
    /// Aligns these rules with a change of the source stage groups. Intents on a removed group are
    /// removed and the others are expanded again for <paramref name="currentOrder"/>; an intent whose
    /// destinations no longer match its expansion is removed as a whole.
    /// </summary>
    /// <param name="removed">Removed source group identities.</param>
    /// <param name="previousOrder">Group order of the source stage before the change.</param>
    /// <param name="currentOrder">Group order of the source stage after the change.</param>
    /// <returns>Remaining rules (null when nothing remains) and the number of paths removed.</returns>
    public (QualificationRules? Rules, int RemovedPaths) WithSourceGroups(
        IReadOnlySet<GroupId> removed,
        IReadOnlyList<GroupId> previousOrder,
        IReadOnlyList<GroupId> currentOrder)
    {
        ArgumentNullException.ThrowIfNull(removed);
        ArgumentNullException.ThrowIfNull(previousOrder);
        ArgumentNullException.ThrowIfNull(currentOrder);

        if (_intents.Length == 0)
        {
            return KeepPaths([], [.. _paths.Where(path => !IsIn(removed, path.Source.GroupId))]);
        }

        var kept = new List<QualificationIntent>(_intents.Length);
        var removedPaths = 0;
        foreach (var intent in _intents)
        {
            var before = QualificationPathExpander.Expand(intent, previousOrder).Count;
            if (IsIn(removed, intent.GroupId))
            {
                removedPaths += before;
                continue;
            }

            var after = QualificationPathExpander.Expand(intent, currentOrder).Count;
            var destinations = intent.DestinationSlotKeys.Count + intent.DestinationGroupIds.Count;
            if (destinations > 0 && destinations != after)
            {
                removedPaths += before;
                continue;
            }

            removedPaths += Math.Max(0, before - after);
            kept.Add(intent);
        }

        return (kept.Count == 0 ? null : FromIntents(kept, currentOrder), removedPaths);
    }

    /// <summary>
    /// Removes the intents and paths that target a removed group of another stage. The other paths
    /// are kept as stored: nothing is expanded again.
    /// </summary>
    /// <param name="removed">Removed destination group identities.</param>
    /// <returns>Remaining rules (null when nothing remains) and the number of paths removed.</returns>
    public (QualificationRules? Rules, int RemovedPaths) WithoutDestinationGroups(IReadOnlySet<GroupId> removed)
    {
        ArgumentNullException.ThrowIfNull(removed);

        if (_intents.Length == 0)
        {
            return KeepPaths([], [.. _paths.Where(path => !IsIn(removed, path.Destination.GroupId))]);
        }

        QualificationIntent[] kept = [.. _intents.Where(intent => !intent.DestinationGroupIds.Any(removed.Contains))];
        return kept.Length == _intents.Length
            ? (this, 0)
            : KeepPaths(
                kept,
                [.. _paths.Where(path => !IsIn(removed, path.Destination.GroupId) && kept.Any(intent => Produces(intent, path)))]);
    }

    private static bool Produces(QualificationIntent intent, QualificationPath path) =>
        path.Destination.StageId.Equals(intent.DestinationStageId)
        && path.Selection.Value >= intent.PositionFrom
        && path.Selection.Value <= intent.PositionTo
        && intent.SourceKind switch
        {
            QualificationIntentSourceKind.SingleGroup => Nullable.Equals(path.Source.GroupId, intent.GroupId),
            QualificationIntentSourceKind.EachGroup => path.Source.GroupId is not null,
            QualificationIntentSourceKind.Overall => path.Source.Scope == RankingScope.Overall,
            _ => path.Source.Scope == RankingScope.AcrossGroups
                 && path.Source.AcrossGroupsPosition == intent.AcrossGroupsPosition
        }
        && (path.Destination.SlotKey is { } slotKey
            ? intent.DestinationSlotKeys.Contains(slotKey, StringComparer.Ordinal)
            : path.Destination.GroupId is { } groupId
                ? intent.DestinationGroupIds.Contains(groupId)
                : path.Destination.TargetsForm
                    ? intent.TargetsForm
                    : intent.TargetsPopulation);

    private static bool IsIn(IReadOnlySet<GroupId> groups, GroupId? groupId) =>
        groupId is { } id && groups.Contains(id);

    private (QualificationRules? Rules, int RemovedPaths) KeepPaths(
        QualificationIntent[] intents,
        QualificationPath[] paths) =>
        paths.Length == _paths.Length
            ? (this, 0)
            : (paths.Length == 0 ? null : FromPersisted(intents, paths), _paths.Length - paths.Length);

    /// <inheritdoc />
    public bool Equals(QualificationRules? other) =>
        other is not null
        && _intents.SequenceEqual(other._intents)
        && _paths.SequenceEqual(other._paths);

    /// <inheritdoc />
    public override int GetHashCode() =>
        _paths.Aggregate(_intents.Aggregate(0, HashCode.Combine), HashCode.Combine);

    private static void EnsureUniqueSlotDestinations(IReadOnlyList<QualificationPath> paths)
    {
        var slotDestinationKeys = paths
            .Where(p => p.Destination.TargetsSlot)
            .Select(p => (p.Destination.StageId, p.Destination.SlotKey))
            .ToArray();
        if (slotDestinationKeys.Distinct().Count() != slotDestinationKeys.Length)
        {
            throw new DomainException(
                "Qualification paths must target unique slot destinations.",
                RulesErrorCodes.QualificationDestinationInvalid);
        }
    }
}

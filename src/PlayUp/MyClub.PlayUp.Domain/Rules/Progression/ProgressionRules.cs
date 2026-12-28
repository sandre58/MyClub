// -----------------------------------------------------------------------
// <copyright file="ProgressionRules.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Domain.Rules;

/// <summary>
/// How confrontation outcomes route participants to a population or form places.
/// Authoring SoT = <see cref="Intents"/> when present; <see cref="Paths"/> are the atomic Apply model
/// (derived via <see cref="ProgressionPathExpander"/>, or path-list authoring).
/// </summary>
public sealed record ProgressionRules
{
    private readonly ProgressionIntent[] _intents;
    private readonly ProgressionPath[] _paths;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProgressionRules"/> class from atomic paths.
    /// </summary>
    /// <param name="paths">Progression paths (non-empty; unique slot destinations; population may be shared).</param>
    public ProgressionRules(IReadOnlyList<ProgressionPath> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _intents = [];
        _paths = NormalizePaths(paths);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ProgressionRules"/> class from intents and Expand projection.
    /// </summary>
    private ProgressionRules(
        IReadOnlyList<ProgressionIntent> intents,
        IReadOnlyList<ProgressionPath> paths)
    {
        _intents = [.. intents.OrderBy(i => i.Order)];
        _paths = NormalizePaths(paths);
    }

    /// <summary>
    /// Hydrates from persistence (intents SoT + path projection written at last commit).
    /// </summary>
    public static ProgressionRules FromPersisted(
        IReadOnlyList<ProgressionIntent> intents,
        IReadOnlyList<ProgressionPath> paths)
    {
        ArgumentNullException.ThrowIfNull(intents);
        ArgumentNullException.ThrowIfNull(paths);

        return intents.Count == 0 ? new ProgressionRules(paths) : paths.Count == 0 ? throw new DomainException("Persisted progression intents require a path projection.", RulesErrorCodes.ProgressionRulesInvalid) : intents.Select(i => i.Order).Distinct().Count() != intents.Count ? throw new DomainException("Progression intent orders must be unique.", RulesErrorCodes.ProgressionRulesInvalid) : new ProgressionRules(intents, paths);
    }

    /// <summary>
    /// Builds rules from authoring intents by Expand (paths derived at commit / Save).
    /// </summary>
    public static ProgressionRules FromIntents(
        IReadOnlyList<ProgressionIntent> intents,
        IReadOnlyList<Round> rounds,
        IReadOnlyList<BracketPair> bracketPairs,
        CupShape? cupShape = null)
    {
        ArgumentNullException.ThrowIfNull(intents);
        var paths = ProgressionPathExpander.Materialize(intents, rounds, bracketPairs, cupShape);
        return new ProgressionRules(intents, paths);
    }

    /// <summary>Gets authoring intents (empty for path-list-only rules).</summary>
    public IReadOnlyList<ProgressionIntent> Intents => _intents;

    /// <summary>Gets atomic paths for Apply.</summary>
    public IReadOnlyList<ProgressionPath> Paths => _paths;

    /// <summary>
    /// Removes the intents and paths that target a removed group. An intent with at least one removed
    /// destination group is removed as a whole. The other paths are kept as stored: nothing is
    /// expanded again, so rounds that changed since authoring cannot make this fail.
    /// </summary>
    /// <param name="removed">Removed destination group identities.</param>
    /// <returns>Remaining rules (null when nothing remains) and the number of paths removed.</returns>
    public (ProgressionRules? Rules, int RemovedPaths) WithoutDestinationGroups(IReadOnlySet<GroupId> removed)
    {
        ArgumentNullException.ThrowIfNull(removed);

        if (!_paths.Any(targetsRemoved))
        {
            return (this, 0);
        }

        ProgressionIntent[] keptIntents =
            [.. _intents.Where(intent => !intent.DestinationGroupIds.Any(removed.Contains))];
        ProgressionPath[] keptPaths =
        [
            .. _paths.Where(path => !targetsRemoved(path)
                                    && (_intents.Length == 0 || keptIntents.Any(intent => Produces(intent, path))))
        ];

        return (keptPaths.Length == 0 ? null : FromPersisted(keptIntents, keptPaths), _paths.Length - keptPaths.Length);

        bool targetsRemoved(ProgressionPath path) =>
            path.Destination.GroupId is { } groupId && removed.Contains(groupId);
    }

    /// <summary>
    /// Removes the paths matching <paramref name="isRemoved"/>. An intent with at least one removed path
    /// is removed with all its paths; the others are kept. When the stored intents do not account for
    /// every remaining path, the paths are kept without intents so that none is lost.
    /// </summary>
    /// <param name="isRemoved">Selects the paths to remove.</param>
    /// <param name="isSource">Tells whether an intent produced a path.</param>
    /// <returns>Remaining rules, or <see langword="null"/> when nothing remains.</returns>
    internal ProgressionRules? WithoutPaths(
        Func<ProgressionPath, bool> isRemoved,
        Func<ProgressionIntent, ProgressionPath, bool> isSource)
    {
        if (!_paths.Any(isRemoved))
        {
            return this;
        }

        ProgressionIntent[] removedIntents =
            [.. _intents.Where(intent => _paths.Any(path => isRemoved(path) && isSource(intent, path)))];
        ProgressionIntent[] keptIntents = [.. _intents.Except(removedIntents)];
        ProgressionPath[] keptPaths =
            [.. _paths.Where(path => !isRemoved(path) && !removedIntents.Any(intent => isSource(intent, path)))];

        return keptPaths.Length == 0
            ? null
            : keptPaths.All(path => keptIntents.Any(intent => isSource(intent, path)))
              && keptIntents.All(intent => keptPaths.Any(path => isSource(intent, path)))
                ? FromPersisted(keptIntents, keptPaths)
                : new ProgressionRules(keptPaths);
    }

    private static bool Produces(ProgressionIntent intent, ProgressionPath path) =>
        path.Destination.StageId.Equals(intent.DestinationStageId)
        && path.Outcome == intent.Outcome
        && (path.Destination.SlotKey is { } slotKey
            ? intent.DestinationSlotKeys.Contains(slotKey, StringComparer.Ordinal)
            : path.Destination.GroupId is { } groupId
                ? intent.DestinationGroupIds.Contains(groupId)
                : path.Destination.TargetsForm
                    ? intent.TargetsForm
                    : intent.TargetsPopulation);

    /// <inheritdoc />
    public bool Equals(ProgressionRules? other) =>
        other is not null
        && _intents.SequenceEqual(other._intents)
        && _paths.SequenceEqual(other._paths);

    /// <inheritdoc />
    public override int GetHashCode() =>
        _paths.Aggregate(_intents.Aggregate(0, HashCode.Combine), HashCode.Combine);

    private static ProgressionPath[] NormalizePaths(IReadOnlyList<ProgressionPath> paths)
    {
        if (paths.Count == 0)
        {
            throw new DomainException(
                "Progression rules require at least one path.",
                RulesErrorCodes.ProgressionRulesInvalid);
        }

        var sources = paths
            .Select(p => (p.SourcePairKey, p.Outcome))
            .ToArray();
        if (sources.Distinct().Count() != sources.Length)
        {
            throw new DomainException(
                "Progression paths must have unique source pair key and outcome pairs.",
                RulesErrorCodes.ProgressionRulesInvalid);
        }

        var slotDestinationKeys = paths
            .Where(p => p.Destination.TargetsSlot)
            .Select(p => (p.Destination.StageId, p.Destination.SlotKey))
            .ToArray();
        return slotDestinationKeys.Distinct().Count() != slotDestinationKeys.Length ? throw new DomainException("Progression paths must target unique slot destinations.", RulesErrorCodes.ProgressionRulesInvalid) : [.. paths.OrderBy(p => p.SourcePairKey, StringComparer.Ordinal).ThenBy(p => p.Outcome).ThenBy(p => p.Destination.StageId.Value).ThenBy(p => p.Destination.SlotKey ?? string.Empty, StringComparer.Ordinal).ThenBy(p => p.Destination.GroupId?.Value ?? Guid.Empty)];
    }
}

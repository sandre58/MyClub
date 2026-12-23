// -----------------------------------------------------------------------
// <copyright file="Stage.GroupRebuild.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages.Events;

namespace MyClub.PlayUp.Domain.Stages;

public sealed partial class Stage
{
    /// <summary>
    /// Empties every group and drops group resolution provenances, ahead of a structure rebuild
    /// that keeps group identities. Draft only.
    /// </summary>
    public void EmptyGroups()
    {
        EnsureStructureMutable();

        foreach (var group in _groups)
        {
            group.ReplaceMembership([]);
        }

        _groupResolutionProvenances.Clear();
    }

    /// <summary>
    /// Whether qualification or progression rules of this stage use one of <paramref name="groupIds"/>.
    /// </summary>
    /// <param name="groupIds">Group identities of this or another stage.</param>
    /// <returns><see langword="true"/> when at least one path uses one of them.</returns>
    public bool ReferencesAnyGroup(IReadOnlySet<GroupId> groupIds)
    {
        ArgumentNullException.ThrowIfNull(groupIds);

        return (Regulation.QualificationRules?.Paths.Any(path =>
                    (path.Source.GroupId is { } source && groupIds.Contains(source))
                    || (path.Destination.GroupId is { } target && groupIds.Contains(target))) ?? false)
               || (Regulation.ProgressionRules?.Paths.Any(path =>
                   path.Destination.GroupId is { } target && groupIds.Contains(target)) ?? false);
    }

    /// <summary>
    /// Aligns the qualification rules of this stage with its rebuilt groups. Draft only. Ranks that
    /// exceed the new capacities are kept: flow diagnostics report them and Prepare refuses them.
    /// </summary>
    /// <param name="removed">Removed group identities of this stage.</param>
    /// <param name="previousOrder">Group order of this stage before the rebuild.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The number of qualification paths removed.</returns>
    public int ReconcileSourceGroupRules(
        IReadOnlySet<GroupId> removed,
        IReadOnlyList<GroupId> previousOrder,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(removed);
        ArgumentNullException.ThrowIfNull(previousOrder);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();

        if (Regulation.QualificationRules is not { } qualification)
        {
            return 0;
        }

        var (rules, count) = qualification.WithSourceGroups(removed, previousOrder, [.. _groups.Select(group => group.Id)]);
        ApplyRegulationWithoutGroups(Regulation.WithQualificationRules(rules), clock);
        return count;
    }

    /// <summary>
    /// Removes the exit rules of this stage that target a removed group of another stage. Draft only.
    /// </summary>
    /// <param name="removed">Removed destination group identities.</param>
    /// <param name="clock">The clock used for domain events.</param>
    /// <returns>The number of qualification and progression paths removed.</returns>
    public (int Qualification, int Progression) RemoveDestinationGroupRules(
        IReadOnlySet<GroupId> removed,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(removed);
        ArgumentNullException.ThrowIfNull(clock);
        EnsureStructureMutable();

        var removedQualification = 0;
        var removedProgression = 0;
        var regulation = Regulation;

        if (regulation.QualificationRules is { } qualification)
        {
            var (rules, count) = qualification.WithoutDestinationGroups(removed);
            regulation = regulation.WithQualificationRules(rules);
            removedQualification = count;
        }

        if (regulation.ProgressionRules is { } progression)
        {
            var (rules, count) = progression.WithoutDestinationGroups(removed);
            regulation = regulation.WithProgressionRules(rules);
            removedProgression = count;
        }

        ApplyRegulationWithoutGroups(regulation, clock);
        return (removedQualification, removedProgression);
    }

    private void ApplyRegulationWithoutGroups(StageRegulation regulation, IClock clock)
    {
        if (regulation.Equals(Regulation))
        {
            return;
        }

        Regulation = regulation;
        Raise(new StageRegulationReplaced(Id, clock));
    }
}

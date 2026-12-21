// -----------------------------------------------------------------------
// <copyright file="QualificationGroupCapacityGuard.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Rules;

/// <summary>
/// Rejects qualification ranks that a Groups stage cannot produce.
/// </summary>
public static class QualificationGroupCapacityGuard
{
    /// <summary>
    /// Ensures every intent and path stays within the supplied group capacities.
    /// </summary>
    /// <param name="groups">Source groups as identity and declared capacity.</param>
    /// <param name="rules">Qualification rules about to be stored.</param>
    public static void Ensure(
        IReadOnlyList<(GroupId Id, int Capacity)> groups,
        QualificationRules rules)
    {
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(rules);

        if (groups.Count == 0)
        {
            return;
        }

        foreach (var intent in rules.Intents)
        {
            EnsureIntent(groups, intent);
        }

        foreach (var path in rules.Paths)
        {
            EnsurePath(groups, path);
        }
    }

    /// <summary>
    /// Highest rank a selection reads from its standing.
    /// </summary>
    /// <param name="selection">Selection mode and bounds.</param>
    /// <returns>Highest selected rank or count.</returns>
    public static int HighestSelectedRank(QualificationSelection selection)
    {
        ArgumentNullException.ThrowIfNull(selection);
        return selection.Mode switch
        {
            SelectionMode.Range => selection.EndValue ?? selection.Value,
            SelectionMode.Top or SelectionMode.Bottom => selection.Value,
            _ => selection.Value
        };
    }

    private static void EnsureIntent(
        IReadOnlyList<(GroupId Id, int Capacity)> groups,
        QualificationIntent intent)
    {
        switch (intent.SourceKind)
        {
            case QualificationIntentSourceKind.SingleGroup:
                var singleCapacity = CapacityOf(groups, intent.GroupId!.Value);
                if (singleCapacity is { } groupCapacity && intent.PositionTo > groupCapacity)
                {
                    throw Invalid(
                        $"Single-group qualification rank {intent.PositionTo} exceeds group capacity {groupCapacity}.");
                }

                break;

            case QualificationIntentSourceKind.EachGroup:
                var minimum = groups.Min(group => group.Capacity);
                if (intent.PositionTo > minimum)
                {
                    throw Invalid(
                        $"Each-group qualification rank {intent.PositionTo} exceeds the smallest group capacity {minimum}.");
                }

                break;

            case QualificationIntentSourceKind.AcrossGroups:
                EnsureAcrossGroups(groups, intent.AcrossGroupsPosition!.Value, intent.PositionTo);
                break;
        }
    }

    private static void EnsurePath(
        IReadOnlyList<(GroupId Id, int Capacity)> groups,
        QualificationPath path)
    {
        var highest = HighestSelectedRank(path.Selection);
        if (path.Source.GroupId is { } groupId)
        {
            var groupCapacity = CapacityOf(groups, groupId);
            if (groupCapacity is { } capacity && highest > capacity)
            {
                throw Invalid(
                    $"Qualification rank {highest} exceeds group capacity {capacity}.");
            }

            return;
        }

        if (path.Source.Scope == RankingScope.AcrossGroups
            && path.Source.AcrossGroupsPosition is { } position)
        {
            EnsureAcrossGroups(groups, position, highest);
        }
    }

    private static void EnsureAcrossGroups(
        IReadOnlyList<(GroupId Id, int Capacity)> groups,
        int position,
        int highestSelectedRank)
    {
        var maxCapacity = groups.Max(group => group.Capacity);
        if (position > maxCapacity)
        {
            throw Invalid(
                $"Across-groups position {position} exceeds the largest group capacity {maxCapacity}.");
        }

        var eligible = groups.Count(group => group.Capacity >= position);
        if (highestSelectedRank > eligible)
        {
            throw Invalid(
                $"Across-groups selection {highestSelectedRank} exceeds the {eligible} groups that can produce position {position}.");
        }
    }

    private static int? CapacityOf(
        IReadOnlyList<(GroupId Id, int Capacity)> groups,
        GroupId groupId)
    {
        foreach (var group in groups)
        {
            if (group.Id.Equals(groupId))
            {
                return group.Capacity;
            }
        }

        return null;
    }

    private static DomainException Invalid(string message) =>
        new(message, RulesErrorCodes.QualificationRulesInvalid);
}

// -----------------------------------------------------------------------
// <copyright file="GroupReferences.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Finds exit rules that use a group which does not exist.
/// </summary>
internal static class GroupReferences
{
    /// <summary>A qualification path ranks a group that <paramref name="source" /> does not have.</summary>
    public static bool HasMissingSourceGroup(Stage source, QualificationRules? rules) =>
        rules?.Paths.Any(path => path.Source.GroupId is { } groupId && source.FindGroup(groupId) is null) ?? false;

    /// <summary>
    /// A destination group is absent from its stage. An unknown destination stage is left to the
    /// stage destination checks.
    /// </summary>
    public static bool HasMissingDestinationGroup(
        IEnumerable<PathDestination> destinations,
        IReadOnlyList<Stage> competitionStages) =>
        destinations.Any(destination =>
            destination.GroupId is { } groupId
            && competitionStages.FirstOrDefault(stage => stage.Id.Equals(destination.StageId)) is { } target
            && target.FindGroup(groupId) is null);
}

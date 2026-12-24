// -----------------------------------------------------------------------
// <copyright file="AddStageGroup.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Application use case: add one group (locale Groups skeleton growth).
/// </summary>
public static class AddStageGroup
{
    /// <summary>
    /// Adds a group. When <paramref name="name" /> is null/blank, uses A, B, … labels.
    /// When <paramref name="capacity" /> is omitted, reuses the shared capacity of existing groups.
    /// </summary>
    public static Group Execute(
        Stage stage,
        Competition competition,
        string? name,
        IClock clock,
        int? capacity = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(clock);

        StageStructureEditGuard.EnsureEditable(stage, competition);

        var resolved = string.IsNullOrWhiteSpace(name)
            ? DefaultGroupLabel(stage.Groups.Count)
            : name.Trim();
        if (capacity is not { } explicitCapacity)
        {
            return RequestedRuleValue.Build(
                () => stage.AddGroup(resolved, clock),
                StageErrorCodes.InvalidDisplayName);
        }

        try
        {
            return RequestedRuleValue.Build(
                () => stage.AddGroup(resolved, explicitCapacity, clock),
                StageErrorCodes.InvalidDisplayName);
        }
        catch (DomainException ex) when (explicitCapacity < Group.MinimumCapacity
                                         && ex.Code == StageErrorCodes.GroupConfigurationInvalid)
        {
            throw new ApplicationFailureException(ex.Message, ApplicationErrorCodes.GroupCapacityOutOfRange, ex);
        }
    }

    private static string DefaultGroupLabel(int index) =>
        index < 26 ? ((char)('A' + index)).ToString() : $"G{index + 1}";
}

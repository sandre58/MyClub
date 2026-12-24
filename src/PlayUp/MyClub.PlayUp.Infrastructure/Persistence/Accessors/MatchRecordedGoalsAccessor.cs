// -----------------------------------------------------------------------
// <copyright file="MatchRecordedGoalsAccessor.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Reflection;
using MyClub.PlayUp.Domain.Matches;

namespace MyClub.PlayUp.Infrastructure.Persistence.Accessors;

/// <summary>
/// Reads and reorders Match._recordedGoals without exposing a Domain persistence API.
/// </summary>
internal static class MatchRecordedGoalsAccessor
{
    private static readonly FieldInfo RecordedGoalsField =
        ReflectionOrderedCollectionAccessor.RequireBackingField(typeof(Match), "_recordedGoals");

    internal static List<RecordedGoal> GetList(Match match)
    {
        ArgumentNullException.ThrowIfNull(match);
        return ReflectionOrderedCollectionAccessor.GetList<RecordedGoal>(match, RecordedGoalsField);
    }

    internal static void Hydrate(Match match, IEnumerable<RecordedGoal> goals)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(goals);
        ReflectionOrderedCollectionAccessor.ReplaceIfOrderChanged(match, RecordedGoalsField, goals);
    }
}

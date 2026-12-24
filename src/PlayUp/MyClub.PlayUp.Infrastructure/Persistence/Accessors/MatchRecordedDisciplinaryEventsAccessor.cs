// -----------------------------------------------------------------------
// <copyright file="MatchRecordedDisciplinaryEventsAccessor.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Reflection;
using MyClub.PlayUp.Domain.Matches;

namespace MyClub.PlayUp.Infrastructure.Persistence.Accessors;

/// <summary>
/// Reads and reorders Match._recordedDisciplinaryEvents without exposing a Domain persistence API.
/// </summary>
internal static class MatchRecordedDisciplinaryEventsAccessor
{
    private static readonly FieldInfo RecordedDisciplinaryEventsField =
        ReflectionOrderedCollectionAccessor.RequireBackingField(typeof(Match), "_recordedDisciplinaryEvents");

    internal static List<RecordedDisciplinaryEvent> GetList(Match match)
    {
        ArgumentNullException.ThrowIfNull(match);
        return ReflectionOrderedCollectionAccessor.GetList<RecordedDisciplinaryEvent>(match, RecordedDisciplinaryEventsField);
    }

    internal static void Hydrate(Match match, IEnumerable<RecordedDisciplinaryEvent> events)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(events);
        ReflectionOrderedCollectionAccessor.ReplaceIfOrderChanged(match, RecordedDisciplinaryEventsField, events);
    }
}

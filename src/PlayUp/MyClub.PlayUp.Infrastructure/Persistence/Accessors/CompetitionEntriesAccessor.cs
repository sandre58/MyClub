// -----------------------------------------------------------------------
// <copyright file="CompetitionEntriesAccessor.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Reflection;
using MyClub.PlayUp.Domain.Competitions;

namespace MyClub.PlayUp.Infrastructure.Persistence.Accessors;

/// <summary>
/// Reads and reorders Competition._entries without exposing a Domain persistence API.
/// </summary>
internal static class CompetitionEntriesAccessor
{
    private static readonly FieldInfo EntriesField =
        ReflectionOrderedCollectionAccessor.RequireBackingField(typeof(Competition), "_entries");

    internal static List<CompetitionEntry> GetList(Competition competition)
    {
        ArgumentNullException.ThrowIfNull(competition);
        return ReflectionOrderedCollectionAccessor.GetList<CompetitionEntry>(competition, EntriesField);
    }

    internal static void Hydrate(Competition competition, IEnumerable<CompetitionEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(entries);
        ReflectionOrderedCollectionAccessor.ReplaceIfOrderChanged(competition, EntriesField, entries);
    }
}

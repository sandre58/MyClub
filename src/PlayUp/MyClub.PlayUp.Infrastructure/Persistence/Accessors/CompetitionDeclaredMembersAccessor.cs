// -----------------------------------------------------------------------
// <copyright file="CompetitionDeclaredMembersAccessor.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Reflection;
using MyClub.PlayUp.Domain.Competitions;

namespace MyClub.PlayUp.Infrastructure.Persistence.Accessors;

/// <summary>
/// Reads and reorders CompetitionEntry._declaredMembers without exposing a Domain persistence API.
/// </summary>
internal static class CompetitionDeclaredMembersAccessor
{
    private static readonly FieldInfo DeclaredMembersField =
        ReflectionOrderedCollectionAccessor.RequireBackingField(typeof(CompetitionEntry), "_declaredMembers");

    internal static List<DeclaredMember> GetList(CompetitionEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return ReflectionOrderedCollectionAccessor.GetList<DeclaredMember>(entry, DeclaredMembersField);
    }

    internal static void Hydrate(CompetitionEntry entry, IEnumerable<DeclaredMember> members)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(members);
        ReflectionOrderedCollectionAccessor.ReplaceIfOrderChanged(entry, DeclaredMembersField, members);
    }
}

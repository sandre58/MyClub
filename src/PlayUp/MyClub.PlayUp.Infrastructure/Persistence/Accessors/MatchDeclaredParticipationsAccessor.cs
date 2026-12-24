// -----------------------------------------------------------------------
// <copyright file="MatchDeclaredParticipationsAccessor.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Reflection;
using MyClub.PlayUp.Domain.Matches;

namespace MyClub.PlayUp.Infrastructure.Persistence.Accessors;

/// <summary>
/// Reads and reorders Match._declaredParticipations without exposing a Domain persistence API.
/// </summary>
internal static class MatchDeclaredParticipationsAccessor
{
    private static readonly FieldInfo DeclaredParticipationsField =
        ReflectionOrderedCollectionAccessor.RequireBackingField(typeof(Match), "_declaredParticipations");

    internal static List<DeclaredParticipation> GetList(Match match)
    {
        ArgumentNullException.ThrowIfNull(match);
        return ReflectionOrderedCollectionAccessor.GetList<DeclaredParticipation>(match, DeclaredParticipationsField);
    }

    internal static void Hydrate(Match match, IEnumerable<DeclaredParticipation> participations)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(participations);
        ReflectionOrderedCollectionAccessor.ReplaceIfOrderChanged(match, DeclaredParticipationsField, participations);
    }
}

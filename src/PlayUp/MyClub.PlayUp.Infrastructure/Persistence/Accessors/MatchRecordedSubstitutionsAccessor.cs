// -----------------------------------------------------------------------
// <copyright file="MatchRecordedSubstitutionsAccessor.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Reflection;
using MyClub.PlayUp.Domain.Matches;

namespace MyClub.PlayUp.Infrastructure.Persistence.Accessors;

/// <summary>
/// Reads and reorders Match._recordedSubstitutions without exposing a Domain persistence API.
/// </summary>
internal static class MatchRecordedSubstitutionsAccessor
{
    private static readonly FieldInfo RecordedSubstitutionsField =
        ReflectionOrderedCollectionAccessor.RequireBackingField(typeof(Match), "_recordedSubstitutions");

    internal static List<RecordedSubstitution> GetList(Match match)
    {
        ArgumentNullException.ThrowIfNull(match);
        return ReflectionOrderedCollectionAccessor.GetList<RecordedSubstitution>(match, RecordedSubstitutionsField);
    }

    internal static void Hydrate(Match match, IEnumerable<RecordedSubstitution> substitutions)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(substitutions);
        ReflectionOrderedCollectionAccessor.ReplaceIfOrderChanged(match, RecordedSubstitutionsField, substitutions);
    }
}

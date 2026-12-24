// -----------------------------------------------------------------------
// <copyright file="ReflectionOrderedCollectionAccessor.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Reflection;

namespace MyClub.PlayUp.Infrastructure.Persistence.Accessors;

/// <summary>
/// Shared reflection helpers for Domain ordered collections backed by private <see cref="List{T}" /> fields.
/// </summary>
internal static class ReflectionOrderedCollectionAccessor
{
    internal static FieldInfo RequireBackingField(Type owner, string fieldName) =>
        owner.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException($"{owner.Name}.{fieldName} backing field was not found.");

    internal static List<TItem> GetList<TItem>(object owner, FieldInfo field)
    {
        ArgumentNullException.ThrowIfNull(owner);
        return (List<TItem>)field.GetValue(owner)!;
    }

    internal static void ReplaceIfOrderChanged<TItem>(
        object owner,
        FieldInfo field,
        IEnumerable<TItem> items)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(items);
        ReplaceListIfOrderChanged(GetList<TItem>(owner, field), items);
    }

    internal static void ReplaceListIfOrderChanged<TItem>(List<TItem> list, IEnumerable<TItem> items)
    {
        var ordered = items as IList<TItem> ?? [.. items];
        if (list.Count == ordered.Count && list.SequenceEqual(ordered))
        {
            return;
        }

        list.Clear();
        list.AddRange(ordered);
    }
}

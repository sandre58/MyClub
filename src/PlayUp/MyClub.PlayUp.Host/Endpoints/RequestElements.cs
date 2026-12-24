// -----------------------------------------------------------------------
// <copyright file="RequestElements.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application;

namespace MyClub.PlayUp.Host.Endpoints;

/// <summary>
/// Rejects a null element in a request array, which JSON binding accepts.
/// </summary>
internal static class RequestElements
{
    /// <summary>
    /// Refuses <paramref name="items" /> when one of them is null. An absent list is accepted.
    /// </summary>
    /// <typeparam name="T">Element type.</typeparam>
    /// <param name="items">The request array.</param>
    internal static void EnsureNoNull<T>(IReadOnlyList<T>? items)
        where T : class
    {
        if (items is not null && items.Any(item => item is null))
        {
            throw new ApplicationFailureException(
                "A request array cannot contain null.",
                ApplicationErrorCodes.InvalidStructureIntent);
        }
    }
}

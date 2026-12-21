// -----------------------------------------------------------------------
// <copyright file="CommonErrorCodes.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Common;

/// <summary>
/// Stable business codes shared across the Domain for cross-cutting invariants.
/// </summary>
public static class CommonErrorCodes
{
    /// <summary>A typed identifier was empty (<see cref="Guid.Empty"/>).</summary>
    public const string IdEmpty = "Common.IdEmpty";
}

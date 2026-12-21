// -----------------------------------------------------------------------
// <copyright file="StageErrors.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Factories for business failures raised repeatedly within the stage aggregate.
/// </summary>
internal static class StageErrors
{
    /// <summary>
    /// Creates the failure raised when a slot key does not exist on the stage.
    /// </summary>
    /// <param name="slotKey">The slot key that was not found.</param>
    /// <returns>A <see cref="DomainException"/> carrying <see cref="StageErrorCodes.SlotNotFound"/>.</returns>
    public static DomainException SlotNotFound(string? slotKey) =>
        new($"Slot '{slotKey}' was not found.", StageErrorCodes.SlotNotFound);
}

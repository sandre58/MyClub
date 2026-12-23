// -----------------------------------------------------------------------
// <copyright file="StageRefusal.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// First refusal of a Stage occupancy command or query.
/// Commands throw it; queries return it without mutating.
/// </summary>
/// <param name="Code">Stable <see cref="StageErrorCodes"/> value.</param>
/// <param name="Message">Domain message for <paramref name="Code"/>.</param>
public sealed record StageRefusal(string Code, string Message)
{
    /// <summary>
    /// Throws this refusal as a <see cref="DomainException"/>.
    /// </summary>
    public void Throw() => throw new DomainException(Message, Code);
}

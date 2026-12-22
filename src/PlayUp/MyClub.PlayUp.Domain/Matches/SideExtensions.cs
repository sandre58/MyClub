// -----------------------------------------------------------------------
// <copyright file="SideExtensions.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Matches;

internal static class SideExtensions
{
    internal static void EnsureDefined(this Side side)
    {
        if (!Enum.IsDefined(side))
        {
            throw new DomainException(
                $"Unknown match side '{side}'.",
                MatchErrorCodes.InvalidSide);
        }
    }
}

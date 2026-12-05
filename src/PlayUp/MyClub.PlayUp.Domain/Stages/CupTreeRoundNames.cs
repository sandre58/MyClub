// -----------------------------------------------------------------------
// <copyright file="CupTreeRoundNames.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Default French round names for multi-round cup trees (materialization only).
/// </summary>
public static class CupTreeRoundNames
{
    private const int NamedDistanceMax = 6;

    /// <summary>
    /// Resolves the default stored French name for a competitive cup round or third place.
    /// </summary>
    /// <param name="cupTreeRoundNumber">Competitive 1-based round, or <see cref="CupShape.ThirdPlaceRoundNumber"/>.</param>
    /// <param name="competitiveRoundCount">Number of competitive rounds in the tree.</param>
    public static string DefaultFrenchName(int cupTreeRoundNumber, int competitiveRoundCount)
    {
        if (cupTreeRoundNumber == CupShape.ThirdPlaceRoundNumber)
        {
            return "Petite finale";
        }

        if (competitiveRoundCount <= 1)
        {
            return cupTreeRoundNumber == 1 ? "Tour 1" : $"Tour {cupTreeRoundNumber}";
        }

        var distanceToFinal = competitiveRoundCount - cupTreeRoundNumber;
        return distanceToFinal switch
        {
            0 => "Finale",
            1 => "Demi-finales",
            2 => "Quarts de finale",
            3 => "Huitièmes de finale",
            4 => "Seizièmes de finale",
            5 => "32es de finale",
            6 => "64es de finale",
            > NamedDistanceMax => $"Tour {cupTreeRoundNumber}",
            _ => $"Tour {cupTreeRoundNumber}",
        };
    }
}

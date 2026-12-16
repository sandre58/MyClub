// -----------------------------------------------------------------------
// <copyright file="SwissRoundOneMaterialization.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Round-1 Swiss match production from occupied bracket pairs (both slots filled, distinct teams).
/// </summary>
internal static class SwissRoundOneMaterialization
{
    internal static bool IsCompletePair(Stage stage, BracketPair pair)
    {
        var slotA = stage.FindSlot(pair.SlotAKey);
        var slotB = stage.FindSlot(pair.SlotBKey);
        if (slotA?.EntryId is not { } home || slotB?.EntryId is not { } away)
        {
            return false;
        }

        return !home.Equals(away);
    }

    internal static bool IsEligible(
        Stage stage,
        BracketPair pair,
        CupBracketPairMaterialization.ResolutionContext? context = null) =>
        IsCompletePair(stage, pair)
        && !CupBracketPairMaterialization.IsConfrontationMaterialized(stage, pair, context);
}

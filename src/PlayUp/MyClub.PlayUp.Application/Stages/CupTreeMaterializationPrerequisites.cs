// -----------------------------------------------------------------------
// <copyright file="CupTreeMaterializationPrerequisites.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Round-by-round cup-tree materialization gates (arbitration 4).
/// </summary>
internal static class CupTreeMaterializationPrerequisites
{
    internal static bool AllowsMaterializingPair(
        Stage stage,
        BracketPair pair,
        CupBracketPairMaterialization.ResolutionContext? context)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(pair);
        if (stage.CupShape is null)
        {
            return true;
        }

        var cupRound = pair.IsThirdPlace
            ? CupShape.ThirdPlaceRoundNumber
            : pair.RoundNumber;
        if (cupRound <= 1)
        {
            return true;
        }

        if (pair.IsThirdPlace)
        {
            var semiRound = stage.CupShape.RoundCount - 1;
            return PairsInCompetitiveRound(stage, semiRound)
                .All(p => CupBracketPairMaterialization.IsConfrontationMaterialized(stage, p, context));
        }

        var previousRound = cupRound - 1;
        return PairsInCompetitiveRound(stage, previousRound)
            .All(p => CupBracketPairMaterialization.IsConfrontationMaterialized(stage, p, context));
    }

    private static IReadOnlyList<BracketPair> PairsInCompetitiveRound(Stage stage, int roundNumber) =>
        CupTreeRoundPairs.PairsInCompetitiveRound(stage, roundNumber);
}

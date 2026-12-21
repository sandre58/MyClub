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
        return stage.CupShape is null
            || (pair.IsThirdPlace
                ? AllowsMaterializingCupRound(stage, CupShape.ThirdPlaceRoundNumber, context)
                : AllowsMaterializingCupRound(stage, pair.RoundNumber, context));
    }

    /// <summary>
    /// Whether bracket pairs in the given cup-tree round may be materialized now (round gates only).
    /// </summary>
    internal static bool AllowsMaterializingCupRound(
        Stage stage,
        int cupTreeRoundNumber,
        CupBracketPairMaterialization.ResolutionContext? context)
    {
        ArgumentNullException.ThrowIfNull(stage);
        if (stage.CupShape is null)
        {
            return cupTreeRoundNumber <= 1;
        }

        switch (cupTreeRoundNumber)
        {
            case 1:
                return true;
            case CupShape.ThirdPlaceRoundNumber:
                {
                    var semiRound = stage.CupShape.RoundCount - 1;
                    return PairsInCompetitiveRound(stage, semiRound)
                        .All(p => CupBracketPairMaterialization.IsConfrontationMaterialized(stage, p, context));
                }

            default:
                {
                    var previousRound = cupTreeRoundNumber - 1;
                    return PairsInCompetitiveRound(stage, previousRound)
                        .All(p => CupBracketPairMaterialization.IsConfrontationMaterialized(stage, p, context));
                }
        }
    }

    private static IReadOnlyList<BracketPair> PairsInCompetitiveRound(Stage stage, int roundNumber) =>
        CupTreeRoundPairs.PairsInCompetitiveRound(stage, roundNumber);
}

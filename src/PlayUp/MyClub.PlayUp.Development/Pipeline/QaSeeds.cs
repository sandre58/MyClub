// -----------------------------------------------------------------------
// <copyright file="QaSeeds.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Development.Runtime;

namespace MyClub.PlayUp.Development.Pipeline;

/// <summary>
/// UI QA (recette) states built only from product use cases through <see cref="CompetitionSeed"/>.
/// States the product cannot reach are not seeded.
/// </summary>
internal static class QaSeeds
{
    /// <summary>
    /// Structure Materialize QA: groups 2×3 Ready without matches (G1), Ready with every match (G3),
    /// Running with every match (R3); cup 8 with one pair placed, Draft (C1), two pairs placed and the
    /// first one materialized, Ready (C2), drawn and fully materialized, Ready (C3). Competitions with
    /// a Ready phase stay Draft so the QA protocol can prepare them.
    /// </summary>
    public static async Task BuildStructureMaterializeAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var g1 = await GroupsTwoByThreeAsync(context, "RECETTE G1 — Groups 0/6 actionable", cancellationToken).ConfigureAwait(false);
        await g1.PrepareStageWithoutMatchesAsync(cancellationToken).ConfigureAwait(false);

        var g3 = await GroupsTwoByThreeAsync(context, "RECETTE G3 — Groups 6/6 terminal", cancellationToken).ConfigureAwait(false);
        await g3.PrepareStageAsync(cancellationToken).ConfigureAwait(false);

        var c1 = await CupEightAsync(context, "RECETTE C1 — Cup 0/1 actionable", cancellationToken).ConfigureAwait(false);
        await c1.PlaceOnPairsAsync(1, cancellationToken).ConfigureAwait(false);

        var c2 = await CupEightAsync(context, "RECETTE C2 — Cup 1/2 partial", cancellationToken).ConfigureAwait(false);
        await c2.PlaceOnPairsAsync(2, cancellationToken).ConfigureAwait(false);
        await c2.PrepareStageWithoutMatchesAsync(cancellationToken).ConfigureAwait(false);
        await c2.MaterializePairsAsync(1, cancellationToken).ConfigureAwait(false);

        var c3 = await CupEightAsync(context, "RECETTE C3 — Cup 4/4 terminal", cancellationToken).ConfigureAwait(false);
        await c3.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        await c3.PrepareStageAsync(cancellationToken).ConfigureAwait(false);

        var r3 = await GroupsTwoByThreeAsync(context, "RECETTE R3 — Running 6/6 terminal", cancellationToken).ConfigureAwait(false);
        await r3.PrepareAsync(cancellationToken).ConfigureAwait(false);
        await r3.StartAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>6 teams, groups 2×3, composition assigned and spread over the groups.</summary>
    private static async Task<CompetitionSeed> GroupsTwoByThreeAsync(
        ScenarioContext context,
        string name,
        CancellationToken cancellationToken)
    {
        var seed = await DraftAsync(context, name, 6, StructureIntent.Groups(2, 3, "Groupes"), cancellationToken)
            .ConfigureAwait(false);
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        return seed;
    }

    /// <summary>8 teams, cup 8 single leg (penalties), full composition, nothing placed.</summary>
    private static async Task<CompetitionSeed> CupEightAsync(
        ScenarioContext context,
        string name,
        CancellationToken cancellationToken)
    {
        var seed = await DraftAsync(context, name, 8, StructureIntent.Cup(8, "Coupe"), cancellationToken).ConfigureAwait(false);
        await seed.UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        await seed.AffectEntriesAsync(.., cancellationToken).ConfigureAwait(false);
        return seed;
    }

    private static async Task<CompetitionSeed> DraftAsync(
        ScenarioContext context,
        string name,
        int teamCount,
        StructureIntent intent,
        CancellationToken cancellationToken)
    {
        var seed = await CompetitionSeed.CreateAsync(context, name, cancellationToken).ConfigureAwait(false);
        await seed.AddTeamsAsync(teamCount, cancellationToken).ConfigureAwait(false);
        await seed.AddRostersAsync(cancellationToken).ConfigureAwait(false);
        await seed.ConfigureAsync(intent, cancellationToken).ConfigureAwait(false);
        return seed;
    }
}

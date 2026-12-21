// -----------------------------------------------------------------------
// <copyright file="DraftSeeds.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Development.Pipeline;

/// <summary>
/// Draft authoring states (composition, draw pending, flows between stages) built only from product
/// use cases through <see cref="CompetitionSeed"/>. Nothing is started.
/// </summary>
internal static class DraftSeeds
{
    /// <summary>Cup 16: entries registered, composition empty, Random draw rules engaged.</summary>
    public static async Task BuildCupDrawPendingAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var seed = await CupSixteenAsync(context, "Coupe — tirage en attente", cancellationToken).ConfigureAwait(false);
        await seed.UseRandomDrawRulesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Cup 16 with 10 of 16 entries in the composition, no draw rules.</summary>
    public static async Task BuildCupCompositionPartialAsync(ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var seed = await CupSixteenAsync(context, "Coupe — composition partielle", cancellationToken)
            .ConfigureAwait(false);
        await seed.AffectEntriesAsync(..10, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Cup 16 with the full composition and Random draw rules: draw pending.</summary>
    public static async Task BuildCupCompositionCompleteAsync(ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var seed = await CupSixteenAsync(context, "Coupe — composition complète", cancellationToken)
            .ConfigureAwait(false);
        await seed.AffectEntriesAsync(.., cancellationToken).ConfigureAwait(false);
        await seed.UseRandomDrawRulesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Groups 3×[6,4,3] (13 teams): full composition, empty groups, six degressive pots.
    /// Association labels in entry names hint shared pools for manual QA.
    /// </summary>
    public static async Task BuildGroupsHeterogeneousDraftAsync(ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var seed = await CompetitionSeed.CreateAsync(context, "Groupes hétérogènes — pré-tirage", cancellationToken)
            .ConfigureAwait(false);
        await seed.AddNamedTeamsAsync(HeterogeneousDraftTeamNames(), cancellationToken).ConfigureAwait(false);
        await seed.AddRostersAsync(cancellationToken).ConfigureAwait(false);
        await seed.ConfigureAsync(StructureIntent.Groups([6, 4, 3], "Phase de groupes"), cancellationToken)
            .ConfigureAwait(false);
        await seed.AffectEntriesAsync(.., cancellationToken).ConfigureAwait(false);
        await seed.UsePotDrawRulesAsync(6, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Groups 4×4: full composition, empty groups, draw rules with 4 pots.</summary>
    public static async Task BuildGroupsDrawPendingAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var seed = await DraftAsync(
                context,
                "Groupes — tirage en attente",
                16,
                StructureIntent.Groups(4, 4, "Phase de groupes"),
                cancellationToken)
            .ConfigureAwait(false);
        await seed.AffectEntriesAsync(.., cancellationToken).ConfigureAwait(false);
        await seed.UsePotDrawRulesAsync(4, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Three group competitions for the manual placement screen: empty groups, pot rules with empty
    /// groups, and a Ready stage with matches on a full heterogeneous grid (3 and 4).
    /// Materialize requires every group to hold exactly its declared capacity.
    /// </summary>
    public static async Task BuildGroupsManualPlacementAsync(ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var manual = await GroupsTwoByFourAsync(context, "Placement groupes — manuel", cancellationToken)
            .ConfigureAwait(false);
        await manual.AffectEntriesAsync(.., cancellationToken).ConfigureAwait(false);

        var draw = await GroupsTwoByFourAsync(context, "Placement groupes — tirage", cancellationToken)
            .ConfigureAwait(false);
        await draw.AffectEntriesAsync(.., cancellationToken).ConfigureAwait(false);
        await draw.UsePotDrawRulesAsync(4, cancellationToken).ConfigureAwait(false);

        var match = await DraftAsync(
                context,
                "Placement groupes — match",
                8,
                StructureIntent.Groups([3, 4], "Phase de groupes"),
                cancellationToken)
            .ConfigureAwait(false);
        await match.AffectEntriesAsync(.., cancellationToken).ConfigureAwait(false);
        await match.PlaceInGroupAsync(0, ..3, cancellationToken).ConfigureAwait(false);
        await match.PlaceInGroupAsync(1, 3..7, cancellationToken).ConfigureAwait(false);
        await match.PrepareAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Championship 8 with its composition assigned, stays Draft (healthy Structure edit surface). The product
    /// materializes matches only on a Ready stage and refuses to revert a stage with matches to Draft.
    /// </summary>
    public static async Task BuildChampionshipStructureDraftAsync(ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var seed = await DraftAsync(
                context,
                "Championnat — structure Draft",
                8,
                StructureIntent.Championship("Championnat"),
                cancellationToken)
            .ConfigureAwait(false);
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Groups 2×4 (composition only) → QF: top 2 of each group auto placed on the QF places.</summary>
    public static async Task BuildFluxQualifDraftAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var seed = await GroupsTwoByFourAsync(context, "Flux — Qualification Draft", cancellationToken)
            .ConfigureAwait(false);
        await seed.AffectEntriesAsync(.., cancellationToken).ConfigureAwait(false);
        var quarter = await seed.AddStageAsync(StructureIntent.Cup(4, "Quarts de finale"), cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(seed.PrimaryStageId!.Value)
            .QualifyGroupsToPlacesAsync(quarter, 1, 2, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Groups 2×2 + 2 direct entries on a championship fed by each group winner (form).</summary>
    public static Task BuildFluxQualFormDraftAsync(ScenarioContext context, CancellationToken cancellationToken) =>
        PhaseFlowSeeds.QualFormGraphAsync(context, cancellationToken, "Flux — Qual Forme Championnat");

    /// <summary>Cup 4 (composition only) → semi-final winners into the two groups of a downstream stage.</summary>
    public static async Task BuildFluxProgGroupDraftAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var seed = await DraftAsync(
                context,
                "Flux — Prog Groupe",
                4,
                StructureIntent.Cup(4, "Demi-finales"),
                cancellationToken)
            .ConfigureAwait(false);
        await seed.AffectEntriesAsync(.., cancellationToken).ConfigureAwait(false);
        await seed.UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        var groups = await seed.AddStageAsync(StructureIntent.Groups(2, 2, "Poules"), cancellationToken)
            .ConfigureAwait(false);
        await seed.RouteAsync([(ProgressionOutcome.Winner, groups)], cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Semi-finals (composition only) → winners to the final, losers to the bronze match; places 1–4 awarded.</summary>
    public static async Task BuildFluxProgPlacementDraftAsync(ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var seed = await DraftAsync(
                context,
                "Flux — Progression + Attribution Draft",
                4,
                StructureIntent.Cup(4, "Demi-finales"),
                cancellationToken)
            .ConfigureAwait(false);
        await seed.AffectEntriesAsync(.., cancellationToken).ConfigureAwait(false);
        await seed.UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        await AddFinalsAsync(seed, seed.PrimaryStageId!.Value, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Groups 2×4 (composition only) and a QF stage with no exit or attribution yet.</summary>
    public static async Task BuildFluxEmptyRelationsDraftAsync(ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var seed = await GroupsTwoByFourAsync(context, "Flux — Relations vides Draft", cancellationToken)
            .ConfigureAwait(false);
        await seed.AffectEntriesAsync(.., cancellationToken).ConfigureAwait(false);
        await seed.AddStageAsync(StructureIntent.Cup(4, "Quarts de finale"), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Full Draft graph: groups 2×4 → top 2 auto placed on the semi-final places → final and bronze
    /// match, places 1–4 awarded.
    /// </summary>
    public static async Task BuildFluxFullGraphDraftAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var seed = await GroupsTwoByFourAsync(context, "Flux — Graphe complet Draft", cancellationToken)
            .ConfigureAwait(false);
        var groups = seed.PrimaryStageId!.Value;
        await seed.AffectEntriesAsync(.., cancellationToken).ConfigureAwait(false);
        var semi = await seed.AddStageAsync(StructureIntent.Cup(4, "Demi-finales"), cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(semi).UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(groups).QualifyGroupsToPlacesAsync(semi, 1, 2, cancellationToken).ConfigureAwait(false);
        await AddFinalsAsync(seed, semi, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Final and bronze stages fed by <paramref name="semi" /> (winners / losers), places 1–4 awarded.</summary>
    private static async Task AddFinalsAsync(CompetitionSeed seed, StageId semi, CancellationToken cancellationToken)
    {
        var final = await seed.AddStageAsync(StructureIntent.Cup(2, "Finale"), cancellationToken).ConfigureAwait(false);
        var bronze = await seed.AddStageAsync(StructureIntent.Cup(2, "Match pour la 3e place"), cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(semi)
            .RouteAsync([(ProgressionOutcome.Winner, final), (ProgressionOutcome.Loser, bronze)], cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(final).UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        await seed.AwardPlacesAsync(1, 2, cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(bronze).UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        await seed.AwardPlacesAsync(3, 4, cancellationToken).ConfigureAwait(false);
    }

    private static Task<CompetitionSeed> CupSixteenAsync(
        ScenarioContext context,
        string name,
        CancellationToken cancellationToken) =>
        DraftAsync(context, name, 16, StructureIntent.Cup(16, "Tour à élimination"), cancellationToken);

    private static Task<CompetitionSeed> GroupsTwoByFourAsync(
        ScenarioContext context,
        string name,
        CancellationToken cancellationToken) =>
        DraftAsync(context, name, 8, StructureIntent.Groups(2, 4, "Phase de groupes"), cancellationToken);

    private static string[] HeterogeneousDraftTeamNames() =>
    [
        "Asso Est — Nord 1",
        "Asso Est — Nord 2",
        "Asso Est — Nord 3",
        "Asso Ouest — Mer 1",
        "Asso Ouest — Mer 2",
        "Asso Ouest — Mer 3",
        "Asso Sud — Plaine 1",
        "Asso Sud — Plaine 2",
        "Asso Sud — Plaine 3",
        "Asso Centre — Haut 1",
        "Asso Centre — Haut 2",
        "Asso Libre — A",
        "Asso Libre — B"
    ];

    /// <summary>Create → teams → rosters → configure the primary stage. Nothing assigned.</summary>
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

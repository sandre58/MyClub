// -----------------------------------------------------------------------
// <copyright file="PhaseFlowSeeds.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Development.Scenarios;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Development.Pipeline;

/// <summary>
/// Multi-stage states (qualification, progression) built only from product use cases through
/// <see cref="CompetitionSeed"/>.
/// </summary>
internal static class PhaseFlowSeeds
{
    /// <summary>
    /// Groups [4, 4, 5] (13 teams) fully played → Qual (Top2 + 2 best thirds) pending on an 8-team Cup.
    /// </summary>
    public static async Task BuildGroupsHeterogeneousToKoAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var seed = await CompetitionSeed.CreateAsync(context, "Groupes hétérogènes → KO 8", cancellationToken)
            .ConfigureAwait(false);
        await seed.AddTeamsAsync(13, cancellationToken).ConfigureAwait(false);
        await seed.AddRostersAsync(cancellationToken).ConfigureAwait(false);
        await seed.ConfigureAsync(StructureIntent.Groups([4, 4, 5], "Phase de groupes"), cancellationToken)
            .ConfigureAwait(false);
        var groups = seed.PrimaryStageId!.Value;
        var knockout = await seed.AddStageAsync(StructureIntent.Cup(8, "Phase à élimination"), cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(knockout).UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(groups)
            .QualifyGroupsAndBestRankedToPopulationAsync(knockout, 2, 3, 2, cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(groups).AffectEntriesAsync(.., cancellationToken).ConfigureAwait(false);
        await seed.PlaceInGroupAsync(0, ..4, cancellationToken).ConfigureAwait(false);
        await seed.PlaceInGroupAsync(1, 4..8, cancellationToken).ConfigureAwait(false);
        await seed.PlaceInGroupAsync(2, 8.., cancellationToken).ConfigureAwait(false);
        await seed.PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        await seed.PlayPercentAsync(100, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Groups 2×4 finished → top 2 of each group → QF population → product Slot Draw. QF stays Draft.
    /// </summary>
    public static async Task BuildGroupsToKoMidAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var (seed, quarter) = await GroupsToQuarterFinalsAsync(
                context,
                "Groupes → QF (mi-parcours)",
                (seed, quarter) => seed.QualifyGroupsToPopulationAsync(quarter, 1, 2, cancellationToken),
                drawPlaces: true,
                cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(quarter).DrawPlacesAsync(cancellationToken).ConfigureAwait(false);
        await CompleteGroupsAsync(seed, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Groups 2×4 finished → top 2 auto placed on QF places (no draw). QF stays Draft.</summary>
    public static async Task BuildQualAutoPlaceMidAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var (seed, _) = await GroupsToQuarterFinalsAsync(
                context,
                "Qual Auto Place → QF",
                (seed, quarter) => seed.QualifyGroupsToPlacesAsync(quarter, 1, 2, cancellationToken),
                drawPlaces: false,
                cancellationToken)
            .ConfigureAwait(false);
        await CompleteGroupsAsync(seed, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Groups 2×4 finished → winners auto placed (side A), runners-up to the population, then a
    /// Slot Draw fills the remaining places. QF stays Draft.
    /// </summary>
    public static async Task BuildQualHybridAutoDrawMidAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var (seed, quarter) = await GroupsToQuarterFinalsAsync(
                context,
                "Qual hybride Auto + Tirage",
                (seed, quarter) => seed.QualifyGroupsHybridAsync(quarter, cancellationToken),
                drawPlaces: true,
                cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(quarter).DrawPlacesAsync(cancellationToken).ConfigureAwait(false);
        await CompleteGroupsAsync(seed, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Cup QF played and completed → winners placed on SF places. SF stays Draft.</summary>
    public static async Task BuildProgAutoPlaceMidAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var (seed, _) = await CupQfSfScenario
            .BuildQuarterFinalsPlayedAsync(context, "Prog Auto Place → SF", cancellationToken)
            .ConfigureAwait(false);
        await seed.CompleteStageAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Groups 2×2 finished (competition running) → group winners join the championship form next to
    /// two direct entries. Championship stays Draft.
    /// </summary>
    public static async Task BuildQualFormToChampMidAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var (seed, _) = await QualFormGraphAsync(context, cancellationToken).ConfigureAwait(false);
        await seed.PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        await seed.PlayPercentAsync(100, cancellationToken).ConfigureAwait(false);
        await seed.ApplyQualificationAsync(cancellationToken).ConfigureAwait(false);
        await seed.CompleteStageAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Qual → form graph; championship Ready with its two direct entries only (qualified pending).</summary>
    public static async Task BuildQualFormChampReadyPartialAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var (seed, champ) = await QualFormGraphAsync(context, cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(champ).PrepareStageWithoutMatchesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Groups finished and qualification applied; championship complete (4) and Ready, no matches.</summary>
    public static async Task BuildQualFormChampReadyFullAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var (seed, champ) = await QualFormGraphAsync(context, cancellationToken).ConfigureAwait(false);
        await FinishGroupsStageOnlyAsync(seed, cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(champ).PrepareStageWithoutMatchesAsync(cancellationToken).ConfigureAwait(false);
        await seed.PrepareCompetitionAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Groups finished, qualification applied, championship materialized and started.</summary>
    public static Task BuildQualFormChampRunningAsync(ScenarioContext context, CancellationToken cancellationToken) =>
        QualFormChampRunningAsync(context, "Qual Forme → Championnat", cancellationToken);

    /// <summary>Groups finished, qualification applied, championship materialized and started. Focus: championship.</summary>
    internal static async Task<CompetitionSeed> QualFormChampRunningAsync(
        ScenarioContext context,
        string name,
        CancellationToken cancellationToken)
    {
        var (seed, champ) = await QualFormGraphAsync(context, cancellationToken, name).ConfigureAwait(false);
        await FinishGroupsStageOnlyAsync(seed, cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(champ).PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        return seed;
    }

    /// <summary>
    /// 6 teams: 4 in groups 2×2, 2 entered directly in a championship stage fed by each group winner
    /// (form). Everything Draft. Focus: groups.
    /// </summary>
    internal static async Task<(CompetitionSeed Seed, StageId Champ)> QualFormGraphAsync(
        ScenarioContext context,
        CancellationToken cancellationToken,
        string name = "Qual Forme → Championnat")
    {
        var seed = await CompetitionSeed.CreateAsync(context, name, cancellationToken)
            .ConfigureAwait(false);
        await seed.AddTeamsAsync(6, cancellationToken).ConfigureAwait(false);
        await seed.AddRostersAsync(cancellationToken).ConfigureAwait(false);
        await seed.ConfigureAsync(StructureIntent.Groups(2, 2, "Phase de groupes"), cancellationToken).ConfigureAwait(false);
        var groups = seed.PrimaryStageId!.Value;
        await seed.AssignEntriesAsync(..4, cancellationToken).ConfigureAwait(false);
        var champ = await seed.AddStageAsync(StructureIntent.Championship("Championnat"), cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(champ).AssignEntriesAsync(4.., cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(groups).QualifyGroupsToFormAsync(champ, 1, 1, cancellationToken).ConfigureAwait(false);
        return (seed, champ);
    }

    /// <summary>
    /// 8 teams in groups 2×4 + QF knockout stage (single leg, penalties) wired by <paramref name="qualify"/>;
    /// groups played to the end and qualification applied. Focus: groups.
    /// </summary>
    private static async Task<(CompetitionSeed Seed, StageId Quarter)> GroupsToQuarterFinalsAsync(
        ScenarioContext context,
        string name,
        Func<CompetitionSeed, StageId, Task<CompetitionSeed>> qualify,
        bool drawPlaces,
        CancellationToken cancellationToken)
    {
        var seed = await CompetitionSeed.CreateAsync(context, name, cancellationToken).ConfigureAwait(false);
        await seed.AddTeamsAsync(8, cancellationToken).ConfigureAwait(false);
        await seed.AddRostersAsync(cancellationToken).ConfigureAwait(false);
        await seed.ConfigureAsync(StructureIntent.Groups(2, 4, "Phase de groupes"), cancellationToken).ConfigureAwait(false);
        var groups = seed.PrimaryStageId!.Value;
        var quarter = await seed.AddStageAsync(StructureIntent.Cup(4, "Quarts de finale"), cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(quarter).UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        if (drawPlaces)
        {
            // Draw rules must be engaged while the competition is still Draft.
            await seed.UseRandomDrawRulesAsync(cancellationToken).ConfigureAwait(false);
        }

        await qualify(seed.FocusStage(groups), quarter).ConfigureAwait(false);
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        await seed.PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        await seed.PlayPercentAsync(100, cancellationToken).ConfigureAwait(false);
        await seed.ApplyQualificationAsync(cancellationToken).ConfigureAwait(false);
        return (seed, quarter);
    }

    /// <summary>Groups stage only (competition not started): prepare, start, play, apply qualification, complete.</summary>
    private static async Task FinishGroupsStageOnlyAsync(CompetitionSeed seed, CancellationToken cancellationToken)
    {
        await seed.PrepareStageAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartStageAsync(cancellationToken).ConfigureAwait(false);
        await seed.PlayPercentAsync(100, cancellationToken).ConfigureAwait(false);
        await seed.ApplyQualificationAsync(cancellationToken).ConfigureAwait(false);
        await seed.CompleteStageAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task CompleteGroupsAsync(CompetitionSeed seed, CancellationToken cancellationToken) =>
        await seed.FocusStage(seed.PrimaryStageId!.Value).CompleteStageAsync(cancellationToken).ConfigureAwait(false);
}

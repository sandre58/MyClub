// -----------------------------------------------------------------------
// <copyright file="ScenarioOrchestration.SwissDevScenarios.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Development.Orchestration;

internal static partial class ScenarioOrchestration
{
    public static Task BuildSwissDraftEmptyAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default) =>
        BuildSwissDevAsync(
            context,
            scope: "swiss-draft-empty",
            displayName: "Suisse — brouillon cases vides",
            teamCount: 8,
            roundCount: 3,
            lifecycle: SwissDevLifecycle.DraftEmptyCases,
            cancellationToken);

    public static Task BuildSwissReadyOddSevenAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default) =>
        BuildSwissDevAsync(
            context,
            scope: "swiss-ready-odd-7",
            displayName: "Suisse — prête 7 équipes (Exempt)",
            teamCount: 7,
            roundCount: 3,
            lifecycle: SwissDevLifecycle.ReadyEmptyCases,
            cancellationToken);

    public static Task BuildSwissReadyManualPartialAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default) =>
        BuildSwissDevAsync(
            context,
            scope: "swiss-ready-manual-partial",
            displayName: "Suisse — placement manuel partiel",
            teamCount: 8,
            roundCount: 3,
            lifecycle: SwissDevLifecycle.ReadyTwoManualPlacements,
            cancellationToken);

    public static Task BuildSwissReadyCasesFullNoMatchesAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default) =>
        BuildSwissDevAsync(
            context,
            scope: "swiss-ready-cases-full",
            displayName: "Suisse — cases pleines sans matchs",
            teamCount: 8,
            roundCount: 3,
            lifecycle: SwissDevLifecycle.ReadyAllCasesNoMatches,
            cancellationToken);

    public static Task BuildSwissReadyPartialMatchesAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default) =>
        BuildSwissDevAsync(
            context,
            scope: "swiss-ready-partial-matches",
            displayName: "Suisse — un match tour 1, cases restantes vides",
            teamCount: 8,
            roundCount: 3,
            lifecycle: SwissDevLifecycle.ReadyOnePairMaterialized,
            cancellationToken);

    public static Task BuildSwissReadyRoundOneCompleteAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default) =>
        BuildSwissDevAsync(
            context,
            scope: "swiss-ready-r1-complete",
            displayName: "Suisse — tour 1 complet, prête à démarrer",
            teamCount: 8,
            roundCount: 3,
            lifecycle: SwissDevLifecycle.ReadyRoundOneMaterializedNotStarted,
            cancellationToken);

    public static Task BuildSwissRunningRoundOneUnplayedAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default) =>
        BuildSwissDevAsync(
            context,
            scope: "swiss-running-r1-unplayed",
            displayName: "Suisse — en cours tour 1 sans résultat",
            teamCount: 8,
            roundCount: 3,
            lifecycle: SwissDevLifecycle.RunningRoundOneUnplayed,
            cancellationToken);

    public static Task BuildSwissRunningRoundOneCompleteAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default) =>
        BuildSwissDevAsync(
            context,
            scope: "swiss-running-r1-complete",
            displayName: "Suisse — tour 1 joué, tour 2 non généré",
            teamCount: 8,
            roundCount: 3,
            lifecycle: SwissDevLifecycle.RunningRoundOneFinishedNoRoundTwo,
            cancellationToken);

    public static Task BuildSwissSuspendedAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default) =>
        BuildSwissDevAsync(
            context,
            scope: "swiss-suspended",
            displayName: "Suisse — suspendue (milieu de tournoi)",
            teamCount: 8,
            roundCount: 3,
            lifecycle: SwissDevLifecycle.SuspendedMidTournament,
            cancellationToken);

    private enum SwissDevLifecycle
    {
        DraftEmptyCases,
        ReadyEmptyCases,
        ReadyTwoManualPlacements,
        ReadyAllCasesNoMatches,
        ReadyOnePairMaterialized,
        ReadyRoundOneMaterializedNotStarted,
        RunningRoundOneUnplayed,
        RunningRoundOneFinishedNoRoundTwo,
        SuspendedMidTournament
    }

    private static async Task BuildSwissDevAsync(
        ScenarioContext context,
        string scope,
        string displayName,
        int teamCount,
        int roundCount,
        SwissDevLifecycle lifecycle,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = displayName,
            Format = RecipeFormat.Swiss,
            TeamCount = teamCount,
            SwissRoundCount = roundCount,
            StageName = "Suisse",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(
                context,
                recipe,
                cancellationToken,
                competitionLocalKey: scope)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(
                context,
                competition,
                recipe,
                identityScope: scope,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var stage = ConfigurePrimaryStage(context, competition, recipe, stageLocalKey: scope);
        AssignRootComposition(stage, entries, context.Clock);
        var stages = new[] { stage };
        var orderedEntries = entries
            .Where(entry => entry.Status == EntryStatus.Active)
            .OrderBy(entry => entry.Id.Value)
            .Select(entry => entry.Id)
            .ToArray();

        switch (lifecycle)
        {
            case SwissDevLifecycle.DraftEmptyCases:
                break;
            case SwissDevLifecycle.ReadyEmptyCases:
                SeedLifecycle.PrepareOnly(context, competition, stage, stages);
                break;
            case SwissDevLifecycle.ReadyTwoManualPlacements:
                SeedSlotDraw.EngageRandomDrawRules(stage, context.Clock);
                PlaceOnSwissCases(stage, stages, orderedEntries, count: 2, context);
                SeedLifecycle.PrepareOnly(context, competition, stage, stages);
                break;
            case SwissDevLifecycle.ReadyAllCasesNoMatches:
                PlaceOnSwissCases(stage, stages, orderedEntries, count: orderedEntries.Length, context);
                SeedLifecycle.PrepareOnly(context, competition, stage, stages);
                break;
            case SwissDevLifecycle.ReadyOnePairMaterialized:
                PlaceOnSwissCases(stage, stages, orderedEntries, count: 2, context);
                SeedLifecycle.PrepareOnly(context, competition, stage, stages);
                MaterializeSwissRoundOne(context, competition, stage, [SwissEntryRound.PairKey(1)]);
                break;
            case SwissDevLifecycle.ReadyRoundOneMaterializedNotStarted:
                PlaceOnSwissCases(stage, stages, orderedEntries, count: orderedEntries.Length, context);
                SeedLifecycle.PrepareOnly(context, competition, stage, stages);
                MaterializeSwissRoundOne(context, competition, stage, planEntireRound: true);
                break;
            case SwissDevLifecycle.RunningRoundOneUnplayed:
                StartSwissRoundOneFromCases(context, competition, stage, stages, orderedEntries);
                break;
            case SwissDevLifecycle.RunningRoundOneFinishedNoRoundTwo:
                var roundOne = StartSwissRoundOneFromCases(context, competition, stage, stages, orderedEntries);
                PlayMatches(context, competition, roundOne, roundOne.Count);
                break;
            case SwissDevLifecycle.SuspendedMidTournament:
                SeedLifecycle.ApplyStructuredLifecycleSwiss(
                    context,
                    competition,
                    stage,
                    StructuredSeedLifecycle.Suspended);
                break;
            default:
                throw new InvalidOperationException($"Unsupported Swiss dev lifecycle '{lifecycle}'.");
        }

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static void PlaceOnSwissCases(
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        EntryId[] entries,
        int count,
        ScenarioContext context)
    {
        for (var index = 0; index < count; index++)
        {
            var slotKey = SwissEntryRound.SlotKey(index + 1);
            var slot = stage.FindSlot(slotKey)
                       ?? throw new InvalidOperationException($"Swiss slot '{slotKey}' was not found.");
            _ = AssignEntryToSlot.Execute(
                stage,
                slotKey,
                entries[index],
                slot.EntryId,
                competitionStages,
                context.Clock);
        }
    }

    private static IReadOnlyList<Match> MaterializeSwissRoundOne(
        ScenarioContext context,
        Competition competition,
        Stage stage,
        IReadOnlyList<string>? pairKeys = null,
        bool planEntireRound = false)
    {
        var result = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            pairKeys,
            [],
            context.Clock,
            [stage],
            planEntireRound: planEntireRound);
        foreach (var match in result.CreatedMatches)
        {
            context.Matches.Add(match);
        }

        MatchEnrichment.ApplyKickoffs(context, competition, stage, result.CreatedMatches);
        return result.CreatedMatches;
    }

    private static IReadOnlyList<Match> StartSwissRoundOneFromCases(
        ScenarioContext context,
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage> competitionStages,
        EntryId[] orderedEntries)
    {
        PlaceOnSwissCases(stage, competitionStages, orderedEntries, orderedEntries.Length, context);
        SeedLifecycle.PrepareOnly(context, competition, stage, competitionStages);
        var roundOne = MaterializeSwissRoundOne(context, competition, stage, planEntireRound: true);
        StartStage.ExecuteForLoadedMatches(stage, context.Clock, roundOne);
        StartCompetition.Execute(competition, context.Clock);
        return roundOne;
    }
}

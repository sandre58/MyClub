// -----------------------------------------------------------------------
// <copyright file="QaSeeds.cs" company="Stéphane ANDRE">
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
/// UI QA (recette) states built only from product use cases through <see cref="CompetitionSeed"/>.
/// States the product cannot reach are not seeded.
/// </summary>
internal static class QaSeeds
{
    /// <summary>
    /// Points the "Poules" runner-up needs to qualify for "Condition": exactly what it has when qualification
    /// is applied (three wins), more than the runner-up has once the leader's two wins are reversed.
    /// </summary>
    private const int FreshnessConditionPoints = 9;

    /// <summary>
    /// Structure Materialize QA: groups 2×3 Ready without matches (G1), Ready with every match (G3),
    /// Running with every match (R3); cup 8 with one pair placed, Draft (C1), two pairs placed and the
    /// first one materialized, Ready (C2), drawn and fully materialized, Ready (C3). Competitions with
    /// a Ready phase stay Draft so the QA protocol can prepare them.
    /// </summary>
    public static async Task BuildStructureMaterializeAsync(ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var g1 = await GroupsTwoByThreeAsync(context, "RECETTE G1 — Groups 0/6 actionable", cancellationToken)
            .ConfigureAwait(false);
        await g1.PrepareStageWithoutMatchesAsync(cancellationToken).ConfigureAwait(false);

        var g3 = await GroupsTwoByThreeAsync(context, "RECETTE G3 — Groups 6/6 terminal", cancellationToken)
            .ConfigureAwait(false);
        await g3.PrepareStageAsync(cancellationToken).ConfigureAwait(false);

        var c1 = await CupEightAsync(context, "RECETTE C1 — Cup 0/1 actionable", cancellationToken)
            .ConfigureAwait(false);
        await c1.PlaceOnPairsAsync(1, cancellationToken).ConfigureAwait(false);

        var c2 = await CupEightAsync(context, "RECETTE C2 — Cup 1/2 partial", cancellationToken).ConfigureAwait(false);
        await c2.PlaceOnPairsAsync(2, cancellationToken).ConfigureAwait(false);
        await c2.PrepareStageWithoutMatchesAsync(cancellationToken).ConfigureAwait(false);
        await c2.MaterializePairsAsync(1, cancellationToken).ConfigureAwait(false);

        var c3 = await CupEightAsync(context, "RECETTE C3 — Cup 4/4 terminal", cancellationToken).ConfigureAwait(false);
        await c3.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        await c3.PrepareStageAsync(cancellationToken).ConfigureAwait(false);

        var r3 = await GroupsTwoByThreeAsync(context, "RECETTE R3 — Running 6/6 terminal", cancellationToken)
            .ConfigureAwait(false);
        await r3.PrepareAsync(cancellationToken).ConfigureAwait(false);
        await r3.StartAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Suspended-phase production QA (CTRL-O3-MAT): groups suspended with the competition (S1) or alone
    /// (S2) after half the matches are played; championship fed by groups, phase suspended (S3); Swiss
    /// suspended after round 1 (S4); cups Ready with no place filled (S5), one pair placed (S6), 5 of 8
    /// teams assigned (S7); cup started then suspended (S8).
    /// </summary>
    public static async Task BuildCtrlO3MatAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var s1 = await GroupsHalfPlayedAsync(
                context,
                "CTRL-O3-MAT S1 — Groups suspendu (comp+phase)",
                cancellationToken)
            .ConfigureAwait(false);
        await s1.SuspendAsync(cancellationToken).ConfigureAwait(false);

        var s2 = await GroupsHalfPlayedAsync(
                context,
                "CTRL-O3-MAT S2 — Groups phase suspendue (comp Running)",
                cancellationToken)
            .ConfigureAwait(false);
        await s2.SuspendStageAsync(cancellationToken).ConfigureAwait(false);

        var s3 = await PhaseFlowSeeds
            .QualFormChampRunningAsync(context, "CTRL-O3-MAT S3 — Championnat suspendu", cancellationToken)
            .ConfigureAwait(false);
        await s3.SuspendStageAsync(cancellationToken).ConfigureAwait(false);

        var s4 = await CompetitionSeed
            .CreateSwissDraftAsync(context, "CTRL-O3-MAT S4 — Swiss suspendu", 8, 3, "Swiss", cancellationToken)
            .ConfigureAwait(false);
        await s4.StartSwissFromCasesAsync(cancellationToken).ConfigureAwait(false);
        await s4.SuspendAsync(cancellationToken).ConfigureAwait(false);

        var s5 = await CupEightAsync(context, "CTRL-O3-MAT S5 — Cup Ready places vides (comp Ready)", cancellationToken)
            .ConfigureAwait(false);
        await PrepareWithoutMatchesAsync(s5, cancellationToken).ConfigureAwait(false);

        var s6 = await CupEightAsync(
                context,
                "CTRL-O3-MAT S6 — Cup Ready places partielles (comp Ready)",
                cancellationToken)
            .ConfigureAwait(false);
        await s6.PlaceOnPairsAsync(1, cancellationToken).ConfigureAwait(false);
        await PrepareWithoutMatchesAsync(s6, cancellationToken).ConfigureAwait(false);

        var s7 = await DraftAsync(
                context,
                "CTRL-O3-MAT S7 — Cup Ready déficit population (comp Ready)",
                8,
                StructureIntent.Cup(8, "Coupe"),
                cancellationToken)
            .ConfigureAwait(false);
        await s7.UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        await s7.AffectEntriesAsync(..5, cancellationToken).ConfigureAwait(false);
        await PrepareWithoutMatchesAsync(s7, cancellationToken).ConfigureAwait(false);

        var s8 = await CupEightAsync(
                context,
                "CTRL-O3-MAT S8 — Cup suspendu entrée complète (comp Running)",
                cancellationToken)
            .ConfigureAwait(false);
        await s8.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        await s8.PrepareAsync(cancellationToken).ConfigureAwait(false);
        await s8.StartAsync(cancellationToken).ConfigureAwait(false);
        await s8.SuspendStageAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Resolution visual QA (T3), seven competitions built by product stories: a "League" winner on the
    /// first place of a "Terminal" final whose qualification rule is then replaced, or whose result is
    /// reversed; "Phase A" → "Phase B" → "Phase C" with the "Phase A" result reversed (stale upstream);
    /// rank 3 of three emptied by a withdrawal (indeterminate); population and group qualifiers whose rule
    /// is replaced; and a played "Championnat" whose first team withdraws.
    /// </summary>
    public static async Task BuildResolutionVisualAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var ruleSlot =
            await LeagueWinnerToTerminalAsync(context, ResolutionVisualRecetteNames.QualRuleSlot, cancellationToken)
                .ConfigureAwait(false);
        await ruleSlot.Seed.QualifyOverallToPlacesAsync(ruleSlot.Terminal, 2, 2, cancellationToken)
            .ConfigureAwait(false);

        var score = await LeagueWinnerToTerminalAsync(
                context,
                ResolutionVisualRecetteNames.UpstreamScoreSlot,
                cancellationToken)
            .ConfigureAwait(false);
        var winner = await score.Seed.PlaceOccupantAsync(score.Terminal, 0, cancellationToken).ConfigureAwait(false);
        await score.Seed.ReverseResultOfAsync(winner, cancellationToken).ConfigureAwait(false);

        await AmontCascadeAsync(context, cancellationToken).ConfigureAwait(false);
        await IndeterminateAsync(context, cancellationToken).ConfigureAwait(false);
        await RuleReplacedOnPopulationAsync(context, cancellationToken).ConfigureAwait(false);
        await RuleReplacedOnGroupAsync(context, cancellationToken).ConfigureAwait(false);

        var withdrawn = await DraftAsync(
                context,
                ResolutionVisualRecetteNames.WithdrawnOccupant,
                4,
                StructureIntent.Championship("Championnat"),
                cancellationToken)
            .ConfigureAwait(false);
        await withdrawn.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        await withdrawn.PrepareAsync(cancellationToken).ConfigureAwait(false);
        await withdrawn.StartAsync(cancellationToken).ConfigureAwait(false);
        await withdrawn.PlayPercentAsync(100, cancellationToken).ConfigureAwait(false);
        await withdrawn.WithdrawEntryAsync(0, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Freshness actions QA: one running competition. "Poules" (five teams, all played) sends rank 1 to
    /// "Tableau", rank 5 to "Classement" and rank 2 (with a points threshold) to "Condition"; the winners
    /// of "Tableau" and "Nul" go on to "Aval" and "A départager". Then the product story makes each
    /// occupant stale or indeterminate: the "Poules" leader loses two wins (stale "Tableau", "Aval" stale
    /// upstream, runner-up under the "Condition" threshold), "Nul"'s played tie is corrected to a draw, and the last team
    /// withdraws (empty rank 5).
    /// </summary>
    public static async Task BuildFreshnessActionsAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var seed = await DraftAsync(
                context,
                FreshnessActionsRecetteNames.Competition,
                5,
                StructureIntent.Championship("Poules"),
                cancellationToken)
            .ConfigureAwait(false);
        var poules = seed.PrimaryStageId!.Value;
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        var stages = new Dictionary<string, StageId>(StringComparer.Ordinal);
        foreach (var name in new[] { "Tableau", "Aval", "Classement", "Condition", "Nul", "A départager" })
        {
            // "Aval" keeps two places no rule feeds, for the manual placement e2e spec.
            var size = name is "A départager" ? 2 : 4;
            stages[name] = await seed.AddStageAsync(StructureIntent.Cup(size, name), cancellationToken)
                .ConfigureAwait(false);
            await seed.FocusStage(stages[name]).UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        }

        await seed.FocusStage(poules).QualifyOverallRanksAsync(
                [
                    (1, stages["Tableau"], null), (5, stages["Classement"], null),
                    (2, stages["Condition"], FreshnessConditionPoints)
                ],
                cancellationToken)
            .ConfigureAwait(false);
        foreach (var (source, destination) in new[] { ("Tableau", "Aval"), ("Nul", "A départager") })
        {
            await seed.FocusStage(stages[source]).SendWinnersToAsync(stages[destination], cancellationToken)
                .ConfigureAwait(false);
        }

        // A championship gets its matches only before the competition starts: play it first.
        await seed.FocusStage(poules).PrepareStageAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartStageAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(poules).PlaySmallerEntryIdWinsAsync(cancellationToken).ConfigureAwait(false);
        await seed.ApplyQualificationAsync(cancellationToken).ConfigureAwait(false);
        foreach (var cup in new[] { "Tableau", "Nul" })
        {
            await seed.FocusStage(stages[cup]).FillEmptyPlacesAsync(cancellationToken).ConfigureAwait(false);
            await seed.PrepareStageAsync(cancellationToken).ConfigureAwait(false);
        }

        await seed.PrepareCompetitionAsync(cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(stages["Tableau"]).StartAsync(cancellationToken).ConfigureAwait(false);
        foreach (var cup in new[] { "Tableau", "Nul" })
        {
            if (cup != "Tableau")
            {
                await seed.FocusStage(stages[cup]).StartStageAsync(cancellationToken).ConfigureAwait(false);
            }

            await seed.FocusStage(stages[cup]).PlayScoreAsync(1, 0, cancellationToken).ConfigureAwait(false);
            await seed.ApplyProgressionsAsync(cancellationToken).ConfigureAwait(false);
        }

        var leader = await seed.PlaceOccupantAsync(stages["Tableau"], 0, cancellationToken).ConfigureAwait(false);
        for (var reversed = 0; reversed < 2; reversed++)
        {
            await seed.FocusStage(poules).ReverseResultOfAsync(leader, cancellationToken).ConfigureAwait(false);
        }

        var drawn = await seed.PlaceOccupantAsync(stages["Nul"], 0, cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(stages["Nul"]).CorrectResultOfAsync(drawn, 1, 1, cancellationToken).ConfigureAwait(false);
        var last = await seed.PlaceOccupantAsync(stages["Classement"], 0, cancellationToken).ConfigureAwait(false);
        await seed.WithdrawEntryAsync(last, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Cascade replace QA (T4), stale but not confirmed. Simple: running "Championnat" (two groups of two,
    /// home wins 2–0) sends group A's winner to the first place of a two-team "Finale" whose other place
    /// holds a group B team placed by hand and whose match is scheduled; then that winner's result is
    /// reversed. Played: the same with the final played 1–0 (a goal recorded). Transitive: "Poules" (four
    /// groups of two) → "Milieu" (two groups of two winners) → "Finale", all played, then the finalist's
    /// "Poules" result is reversed. Completed: the "Finale" played and completed before the correction.
    /// Direct: a single started "Finale" filled by hand.
    /// </summary>
    public static async Task BuildCascadeReplaceAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var simple = await GroupWinnerToFinalAsync(context, CascadeReplaceRecetteNames.Simple, cancellationToken)
            .ConfigureAwait(false);
        await ReverseFinalistResultAsync(simple, cancellationToken).ConfigureAwait(false);

        var played = await GroupWinnerToFinalAsync(context, CascadeReplaceRecetteNames.Played, cancellationToken)
            .ConfigureAwait(false);
        await played.Seed.FocusStage(played.Final).StartStageAsync(cancellationToken).ConfigureAwait(false);
        await played.Seed.PlayWithHomeGoalAsync(cancellationToken).ConfigureAwait(false);
        await ReverseFinalistResultAsync(played, cancellationToken).ConfigureAwait(false);

        var transitive = await TransitiveAsync(context, cancellationToken).ConfigureAwait(false);
        await ReverseFinalistResultAsync(transitive, cancellationToken).ConfigureAwait(false);

        var completed = await GroupWinnerToFinalAsync(context, CascadeReplaceRecetteNames.Completed, cancellationToken)
            .ConfigureAwait(false);
        await completed.Seed.FocusStage(completed.Final).StartStageAsync(cancellationToken).ConfigureAwait(false);
        await completed.Seed.PlayAsync(1, cancellationToken).ConfigureAwait(false);
        await completed.Seed.CompleteStageAsync(cancellationToken).ConfigureAwait(false);
        await ReverseFinalistResultAsync(completed, cancellationToken).ConfigureAwait(false);

        var direct = await DraftAsync(
                context,
                CascadeReplaceRecetteNames.Direct,
                4,
                StructureIntent.Cup(2, "Finale"),
                cancellationToken)
            .ConfigureAwait(false);
        await direct.AffectEntriesAsync(.., cancellationToken).ConfigureAwait(false);
        await direct.PlaceOnPairsAsync(1, cancellationToken).ConfigureAwait(false);
        await direct.PrepareAsync(cancellationToken).ConfigureAwait(false);
        await direct.StartAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Deferred participants QA (T5). Three running two-team "Poule" (match won 2–0 at home) feeding a
    /// "Demi-finale" whose match is planned before anyone qualifies: planned (no side known), one side
    /// (rank 1 applied, then rank 2 added to the rules but not applied) and both sides (ranks 1 and 2
    /// applied). Plus running "Poules" (two groups of two, one match played 1–0) whose winners feed a planned
    /// "Demi-finale" match that stays out of the group standing.
    /// </summary>
    public static async Task BuildDeferredParticipantsAsync(ScenarioContext context,
        CancellationToken cancellationToken)
    {
        await PouleToPlannedSemiAsync(context, DeferredParticipantsRecetteNames.Planned, 2, cancellationToken)
            .ConfigureAwait(false);

        var oneSide =
            await PouleToPlannedSemiAsync(context, DeferredParticipantsRecetteNames.OneSide, 1, cancellationToken)
                .ConfigureAwait(false);
        await oneSide.Seed.ApplyQualificationAsync(cancellationToken).ConfigureAwait(false);
        await oneSide.Seed.QualifyOverallToPlacesAsync(oneSide.Semi, 1, 2, cancellationToken).ConfigureAwait(false);

        var both = await PouleToPlannedSemiAsync(
                context,
                DeferredParticipantsRecetteNames.BothSides,
                2,
                cancellationToken)
            .ConfigureAwait(false);
        await both.Seed.ApplyQualificationAsync(cancellationToken).ConfigureAwait(false);

        var pool = await DraftAsync(
                context,
                DeferredParticipantsRecetteNames.PoolStanding,
                4,
                StructureIntent.Groups(2, 2, "Poules"),
                cancellationToken)
            .ConfigureAwait(false);
        var poolStage = pool.PrimaryStageId!.Value;
        await pool.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        var poolSemi = await pool.AddStageAsync(StructureIntent.Cup(2, "Demi-finale"), cancellationToken)
            .ConfigureAwait(false);
        await pool.FocusStage(poolStage).QualifyGroupsToPlacesAsync(poolSemi, 1, 1, cancellationToken)
            .ConfigureAwait(false);
        await PlanSemiThenStartAsync(pool, poolStage, poolSemi, cancellationToken).ConfigureAwait(false);
        await pool.PlayScoreAsync(1, 0, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Resolution freshness QA (T3), twice (qualification rule replace, upstream score correction): a
    /// running two-team "League" with its match won 2–0 at home, whose winner is auto placed on the first
    /// place of a "Terminal" final. Occupants start current; the QA protocol makes them stale.
    /// </summary>
    public static async Task BuildResolutionFreshnessQualSlotAsync(ScenarioContext context,
        CancellationToken cancellationToken)
    {
        await LeagueWinnerToTerminalAsync(context, "RECETTE T3 — Qual slot fraîcheur", cancellationToken)
            .ConfigureAwait(false);
        await LeagueWinnerToTerminalAsync(context, "RECETTE T3 — Score upstream fraîcheur", cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// "Championnat" groups A (teams 1–2) and B (teams 3–4), home wins 2–0; group A's winner applied to the
    /// first place of a "Finale" (Cup 2), team 3 placed by hand on the second; the final is scheduled.
    /// </summary>
    private static async Task<(CompetitionSeed Seed, StageId First, StageId Final)> GroupWinnerToFinalAsync(
        ScenarioContext context,
        string name,
        CancellationToken cancellationToken)
    {
        var seed = await DraftAsync(context, name, 4, StructureIntent.Groups(2, 2, "Championnat"), cancellationToken)
            .ConfigureAwait(false);
        var groups = seed.PrimaryStageId!.Value;
        await seed.AffectEntriesAsync(.., cancellationToken).ConfigureAwait(false);
        await seed.PlaceInGroupAsync(0, ..2, cancellationToken).ConfigureAwait(false);
        await seed.PlaceInGroupAsync(1, 2.., cancellationToken).ConfigureAwait(false);
        var final = await seed.AddStageAsync(StructureIntent.Cup(2, "Finale"), cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(final).AffectEntriesAsync(2..3, cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(groups).QualifyGroupWinnerToFirstPlaceAsync(final, 0, cancellationToken)
            .ConfigureAwait(false);
        await seed.PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        await PlayHomeWinsAndApplyAsync(seed, 2, cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(final).PlaceEntryAsync(1, 2, cancellationToken).ConfigureAwait(false);
        await seed.PrepareStageAsync(cancellationToken).ConfigureAwait(false);
        return (seed, groups, final);
    }

    /// <summary>"Poules" 4×2 → "Milieu" 2×2 (A, B winners → M1; C, D winners → M2) → "Finale" scheduled.</summary>
    private static async Task<(CompetitionSeed Seed, StageId First, StageId Final)> TransitiveAsync(
        ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var seed = await DraftAsync(
                context,
                CascadeReplaceRecetteNames.Transitive,
                8,
                StructureIntent.Groups(4, 2, "Poules"),
                cancellationToken)
            .ConfigureAwait(false);
        var poules = seed.PrimaryStageId!.Value;
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        var milieu = await seed.AddStageAsync(StructureIntent.Groups(2, 2, "Milieu"), cancellationToken)
            .ConfigureAwait(false);
        var final = await seed.AddStageAsync(StructureIntent.Cup(2, "Finale"), cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(poules).QualifyGroupWinnersToGroupsAsync(milieu, [0, 0, 1, 1], cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(milieu).QualifyGroupsToPlacesAsync(final, 1, 1, cancellationToken).ConfigureAwait(false);

        // Groups phases get their matches only before the competition starts: play them first.
        foreach (var (stage, matchCount) in new[] { (poules, 4), (milieu, 2) })
        {
            await seed.FocusStage(stage).PrepareStageAsync(cancellationToken).ConfigureAwait(false);
            await seed.StartStageAsync(cancellationToken).ConfigureAwait(false);
            await PlayHomeWinsAndApplyAsync(seed, matchCount, cancellationToken).ConfigureAwait(false);
        }

        await seed.FocusStage(final).PrepareStageAsync(cancellationToken).ConfigureAwait(false);
        await seed.PrepareCompetitionAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        return (seed, poules, final);
    }

    /// <summary>Reverses, in the first stage, the result of the team on the final's first place: it becomes stale.</summary>
    private static async Task ReverseFinalistResultAsync(
        (CompetitionSeed Seed, StageId First, StageId Final) graph,
        CancellationToken cancellationToken)
    {
        var finalist = await graph.Seed.PlaceOccupantAsync(graph.Final, 0, cancellationToken).ConfigureAwait(false);
        await graph.Seed.FocusStage(graph.First).ReverseResultOfAsync(finalist, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// "Phase A" (groups 2×2) winner of A → "Phase B" (Cup 4, rest by hand) → winners → "Phase C"; then the result is
    /// reversed.
    /// </summary>
    private static async Task AmontCascadeAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var seed = await DraftAsync(
                context,
                ResolutionVisualRecetteNames.AmontPerimeCascade,
                4,
                StructureIntent.Groups(2, 2, "Phase A"),
                cancellationToken)
            .ConfigureAwait(false);
        var phaseA = seed.PrimaryStageId!.Value;
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        var phaseB = await seed.AddStageAsync(StructureIntent.Cup(4, "Phase B"), cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(phaseB).UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        var phaseC = await seed.AddStageAsync(StructureIntent.Cup(2, "Phase C"), cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(phaseA).QualifyGroupWinnerToFirstPlaceAsync(phaseB, 0, cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(phaseB).SendWinnersToAsync(phaseC, cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(phaseA).PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        await PlayHomeWinsAndApplyAsync(seed, 2, cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(phaseB).FillEmptyPlacesAsync(cancellationToken).ConfigureAwait(false);
        await seed.PrepareStageAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartStageAsync(cancellationToken).ConfigureAwait(false);
        for (var semi = 0; semi < 2; semi++)
        {
            await seed.PlayScoreAsync(1, 0, cancellationToken).ConfigureAwait(false);
        }

        await seed.ApplyProgressionsAsync(cancellationToken).ConfigureAwait(false);
        var qualified = await seed.PlaceOccupantAsync(phaseB, 0, cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(phaseA).ReverseResultOfAsync(qualified, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Three-team "League" all played, rank 3 → "Terminal" first place, then that team withdraws.</summary>
    private static async Task IndeterminateAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var seed = await DraftAsync(
                context,
                ResolutionVisualRecetteNames.IndeterminateQual,
                3,
                StructureIntent.Championship("League"),
                cancellationToken)
            .ConfigureAwait(false);
        var league = seed.PrimaryStageId!.Value;
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        var terminal = await seed.AddStageAsync(StructureIntent.Cup(2, "Terminal"), cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(league).QualifyOverallToPlacesAsync(terminal, 3, 3, cancellationToken)
            .ConfigureAwait(false);
        await seed.PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        await PlayHomeWinsAndApplyAsync(seed, 3, cancellationToken).ConfigureAwait(false);
        var last = await seed.PlaceOccupantAsync(terminal, 0, cancellationToken).ConfigureAwait(false);
        await seed.WithdrawEntryAsync(last, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Four-team "League" ranks 1–2 → "Knockout" population, applied, then the rule moves to ranks 3–4.</summary>
    private static async Task RuleReplacedOnPopulationAsync(ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var seed = await DraftAsync(
                context,
                ResolutionVisualRecetteNames.QualRulePopulation,
                4,
                StructureIntent.Championship("League"),
                cancellationToken)
            .ConfigureAwait(false);
        var league = seed.PrimaryStageId!.Value;
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        var knockout = await seed.AddStageAsync(StructureIntent.Cup(4, "Knockout"), cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(league).QualifyOverallToPopulationAsync(knockout, 1, 2, cancellationToken)
            .ConfigureAwait(false);
        await seed.PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        await PlayHomeWinsAndApplyAsync(seed, 6, cancellationToken).ConfigureAwait(false);
        await seed.QualifyOverallToPopulationAsync(knockout, 3, 4, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>"Poules source" (2×2) winners → group A of "Poules destination", applied, then rerouted to group B.</summary>
    private static async Task RuleReplacedOnGroupAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var seed = await DraftAsync(
                context,
                ResolutionVisualRecetteNames.QualRuleGroup,
                4,
                StructureIntent.Groups(2, 2, "Poules source"),
                cancellationToken)
            .ConfigureAwait(false);
        var source = seed.PrimaryStageId!.Value;
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        var destination = await seed
            .AddStageAsync(StructureIntent.Groups(2, 2, "Poules destination"), cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(source).QualifyGroupWinnersToGroupsAsync(destination, [0, 0], cancellationToken)
            .ConfigureAwait(false);
        await seed.PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        await PlayHomeWinsAndApplyAsync(seed, 2, cancellationToken).ConfigureAwait(false);
        await seed.QualifyGroupWinnersToGroupsAsync(destination, [1, 1], cancellationToken).ConfigureAwait(false);
    }

    private static async Task PlayHomeWinsAndApplyAsync(
        CompetitionSeed seed,
        int matchCount,
        CancellationToken cancellationToken)
    {
        for (var played = 0; played < matchCount; played++)
        {
            await seed.PlayScoreAsync(2, 0, cancellationToken).ConfigureAwait(false);
        }

        await seed.ApplyQualificationAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Two-team "Poule" (ranks 1..<paramref name="qualified" /> → "Demi-finale"), semi planned, poule started and
    /// played 2–0.
    /// </summary>
    private static async Task<(CompetitionSeed Seed, StageId Semi)> PouleToPlannedSemiAsync(
        ScenarioContext context,
        string name,
        int qualified,
        CancellationToken cancellationToken)
    {
        var seed = await DraftAsync(context, name, 2, StructureIntent.Championship("Poule"), cancellationToken)
            .ConfigureAwait(false);
        var poule = seed.PrimaryStageId!.Value;
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        var semi = await seed.AddStageAsync(StructureIntent.Cup(2, "Demi-finale"), cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(poule).QualifyOverallToPlacesAsync(semi, 1, qualified, cancellationToken)
            .ConfigureAwait(false);
        await PlanSemiThenStartAsync(seed, poule, semi, cancellationToken).ConfigureAwait(false);
        await seed.PlayScoreAsync(2, 0, cancellationToken).ConfigureAwait(false);
        return (seed, semi);
    }

    /// <summary>Semi prepared with its match planned (no participant yet), then the first stage prepared and started.</summary>
    private static async Task PlanSemiThenStartAsync(
        CompetitionSeed seed,
        StageId first,
        StageId semi,
        CancellationToken cancellationToken)
    {
        await seed.FocusStage(semi).PrepareStageWithoutMatchesAsync(cancellationToken).ConfigureAwait(false);
        await seed.MaterializePairsAsync(1, cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(first).PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Two-team "League" running, match won 2–0 at home, winner placed on a "Terminal" final.</summary>
    private static async Task<(CompetitionSeed Seed, StageId Terminal)> LeagueWinnerToTerminalAsync(
        ScenarioContext context,
        string name,
        CancellationToken cancellationToken)
    {
        var seed = await DraftAsync(context, name, 2, StructureIntent.Championship("League"), cancellationToken)
            .ConfigureAwait(false);
        var league = seed.PrimaryStageId!.Value;
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        var terminal = await seed.AddStageAsync(StructureIntent.Cup(2, "Terminal"), cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(league).QualifyOverallToPlacesAsync(terminal, 1, 1, cancellationToken)
            .ConfigureAwait(false);
        await seed.PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        await seed.PlayScoreAsync(2, 0, cancellationToken).ConfigureAwait(false);
        await seed.ApplyQualificationAsync(cancellationToken).ConfigureAwait(false);
        return (seed, terminal);
    }

    /// <summary>Groups 2×3 prepared and started, 3 of 6 matches played.</summary>
    private static async Task<CompetitionSeed> GroupsHalfPlayedAsync(
        ScenarioContext context,
        string name,
        CancellationToken cancellationToken)
    {
        var seed = await GroupsTwoByThreeAsync(context, name, cancellationToken).ConfigureAwait(false);
        await seed.PrepareAsync(cancellationToken).ConfigureAwait(false);
        await seed.StartAsync(cancellationToken).ConfigureAwait(false);
        await seed.PlayAsync(3, cancellationToken).ConfigureAwait(false);
        return seed;
    }

    private static async Task PrepareWithoutMatchesAsync(CompetitionSeed seed, CancellationToken cancellationToken)
    {
        await seed.PrepareStageWithoutMatchesAsync(cancellationToken).ConfigureAwait(false);
        await seed.PrepareCompetitionAsync(cancellationToken).ConfigureAwait(false);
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
        var seed = await DraftAsync(context, name, 8, StructureIntent.Cup(8, "Coupe"), cancellationToken)
            .ConfigureAwait(false);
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

    /// <summary>
    /// Invariants QA (EXEC-001): a Draft "Demi-finales" cup of four whose winners go to the "Finale" places, left
    /// on its default two-legged format with no penalty shootout, so preparing the competition is refused with
    /// ConfrontationUndecidable. Built entirely through the product: the refusal comes at Prepare, not authoring.
    /// </summary>
    /// <param name="context">Scenario context.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the Draft graph is seeded.</returns>
    public static async Task BuildInvariantsExecUndecidableAsync(ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var seed = await CompetitionSeed
            .CreateAsync(context, "Invariants — ConfrontationUndecidable", cancellationToken)
            .ConfigureAwait(false);
        await seed.AddTeamsAsync(4, cancellationToken).ConfigureAwait(false);
        await seed.AddRostersAsync(cancellationToken).ConfigureAwait(false);
        await seed.ConfigureAsync(StructureIntent.Cup(4, "Demi-finales"), cancellationToken).ConfigureAwait(false);
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        var final = await seed.AddStageAsync(StructureIntent.Cup(2, "Finale"), cancellationToken).ConfigureAwait(false);

        // Intentionally no UseSingleLegAsync: the necessary progression has no shootout to decide a tie.
        await seed.SendWinnersToAsync(final, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Structure QA: Draft "Poules" 2×4 whose winners go to a "Barrages" population (single leg, shootout);
    /// the barrage winner goes to the "Finale" population and the loser to the "Match pour la 3e place" one.
    /// Then one FORGED step: the runners-up of each group are sent to a stage that does not exist
    /// (DanglingQualificationTarget → StructureGraphInvalid). The product never lets a qualification aim at a
    /// missing stage, and no use case removes a stage, so this anomaly can only be forged.
    /// </summary>
    /// <param name="context">Scenario context.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A task that completes when the Draft graph is seeded.</returns>
    public static async Task BuildStructureGraphInvalidAsync(ScenarioContext context,
        CancellationToken cancellationToken)
    {
        var seed = await CompetitionSeed.CreateAsync(context, "Structure — graphe invalide", cancellationToken)
            .ConfigureAwait(false);
        await seed.AddTeamsAsync(8, cancellationToken).ConfigureAwait(false);
        await seed.AddRostersAsync(cancellationToken).ConfigureAwait(false);
        await seed.ConfigureAsync(StructureIntent.Groups(2, 4, "Poules"), cancellationToken).ConfigureAwait(false);
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        var groups = seed.PrimaryStageId!.Value;
        var barrages = await seed.AddStageAsync(StructureIntent.Cup(2, "Barrages"), cancellationToken)
            .ConfigureAwait(false);
        var final = await seed.AddStageAsync(StructureIntent.Cup(2, "Finale"), cancellationToken).ConfigureAwait(false);
        var bronze = await seed.AddStageAsync(StructureIntent.Cup(2, "Match pour la 3e place"), cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(barrages).UseSingleLegAsync(cancellationToken).ConfigureAwait(false);
        await seed.RouteToPopulationsAsync(
                [(ProgressionOutcome.Winner, final), (ProgressionOutcome.Loser, bronze)],
                cancellationToken)
            .ConfigureAwait(false);
        await seed.FocusStage(groups).QualifyGroupsToPopulationAsync(barrages, 1, 1, cancellationToken)
            .ConfigureAwait(false);

        var ghost = context.Ids.Stage("ghost-stage");
        await seed.ForgeStageAsync(
                groups,
                (stage, clock) =>
                {
                    var intents = stage.Regulation.QualificationRules!.Intents
                        .Append(
                            new QualificationIntent(
                                context.Ids.Intent("qual-ghost-p2"),
                                2,
                                QualificationIntentSourceKind.EachGroup,
                                2,
                                2,
                                ghost))
                        .ToArray();
                    var groupOrder = stage.Groups.OrderBy(group => group.Name, StringComparer.Ordinal)
                        .Select(group => group.Id).ToArray();
                    stage.ReplaceQualificationRules(QualificationRules.FromIntents(intents, groupOrder), clock);
                },
                cancellationToken)
            .ConfigureAwait(false);
    }
}

// -----------------------------------------------------------------------
// <copyright file="RegulationSeeds.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Development.Pipeline;

/// <summary>
/// Règlement / Confrontation QA states built only from product use cases through
/// <see cref="CompetitionSeed"/>. Everything stays Draft so the regulation remains editable.
/// </summary>
internal static class RegulationSeeds
{
    /// <summary>
    /// Regulation hub: 16 teams in 4 classifying groups (custom standing rules, 4 pots) → top 2 of each
    /// group to a final phase QF/SF two legs (away goals, ET, penalties) · single-leg final, places 1–2 awarded.
    /// </summary>
    public static async Task BuildRegulationDemoAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var seed = await CompetitionSeed.CreateAsync(context, "Démo Règlement", cancellationToken).ConfigureAwait(false);
        await seed.ReplaceRegulationAsync(
                regulation => new Regulation(new EntryRules(minimumTeams: 8, maximumTeams: 16), regulation.MatchRules, regulation.StandingRules),
                cancellationToken)
            .ConfigureAwait(false);
        await seed.AddTeamsAsync(16, cancellationToken).ConfigureAwait(false);
        await seed.AddRostersAsync(cancellationToken).ConfigureAwait(false);
        await seed.ConfigureAsync(StructureIntent.Groups(4, 4, "Groupes"), cancellationToken).ConfigureAwait(false);
        var groups = seed.PrimaryStageId!.Value;
        await seed.ReplaceStandingRulesAsync(
                new StandingRules(
                    new PointsPolicy(winPoints: 3, drawPoints: 1, lossPoints: 0),
                    [
                        RankingCriterion.Points,
                        RankingCriterion.Wins,
                        RankingCriterion.GoalDifference,
                        RankingCriterion.GoalsFor,
                        RankingCriterion.HeadToHead
                    ]),
                cancellationToken)
            .ConfigureAwait(false);
        await seed.UsePotDrawRulesAsync(4, cancellationToken).ConfigureAwait(false);
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);

        var knockout = await seed.AddStageAsync(StructureIntent.CupTree(4, 3, thirdPlaceEnabled: false, "Phase finale"), cancellationToken)
            .ConfigureAwait(false);
        var twoLegs = RichTwoLegs();
        await seed.FocusStage(knockout)
            .UseTieFormatsAsync(twoLegs, [twoLegs, twoLegs, SingleLegDecided()], cancellationToken)
            .ConfigureAwait(false);
        await seed.AwardPlacesAsync(1, 2, cancellationToken).ConfigureAwait(false);
        await seed.FocusStage(groups).QualifyGroupsToPopulationAsync(knockout, 1, 2, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Single final, rich two-leg format everywhere (homogeneous tokens), places 1–2 awarded.</summary>
    public static async Task BuildRegulationTieHomogeneousAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var seed = await CompetitionSeed.CreateAsync(context, "Démo Confrontation homogène", cancellationToken)
            .ConfigureAwait(false);
        await seed.AddTeamsAsync(2, cancellationToken).ConfigureAwait(false);
        await seed.AddRostersAsync(cancellationToken).ConfigureAwait(false);
        await seed.ConfigureAsync(StructureIntent.Cup(2, "Finale"), cancellationToken).ConfigureAwait(false);
        var twoLegs = RichTwoLegs();
        await seed.UseTieFormatsAsync(twoLegs, [twoLegs], cancellationToken).ConfigureAwait(false);
        await seed.AwardPlacesAsync(1, 2, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Cup tree QF → SF → F, a distinct format per round and a default matching none of them; full
    /// composition, no draw rules; plus an empty downstream knockout phase to author exits.
    /// </summary>
    public static async Task BuildConfrontationMultiRoundAsync(ScenarioContext context, CancellationToken cancellationToken)
    {
        var seed = await CompetitionSeed.CreateAsync(context, "Démo Confrontation multi-tours", cancellationToken)
            .ConfigureAwait(false);
        await seed.AddTeamsAsync(8, cancellationToken).ConfigureAwait(false);
        await seed.AddRostersAsync(cancellationToken).ConfigureAwait(false);
        await seed.ConfigureAsync(StructureIntent.CupTree(4, 3, thirdPlaceEnabled: false, "Tableau"), cancellationToken)
            .ConfigureAwait(false);
        await seed.UseTieFormatsAsync(
                new TieFormat(TieFormat.TwoLegs, aggregateScoring: true, awayGoalsRule: new AwayGoalsRule()),
                [
                    new TieFormat(TieFormat.SingleLeg, aggregateScoring: false),
                    new TieFormat(TieFormat.TwoLegs, aggregateScoring: true, awayGoalsRule: new AwayGoalsRule(), extraTimeRule: new ExtraTimeRule()),
                    SingleLegDecided()
                ],
                cancellationToken)
            .ConfigureAwait(false);
        await seed.AffectEntriesAsync(.., cancellationToken).ConfigureAwait(false);
        await seed.AddStageAsync(StructureIntent.Cup(4, "Phase aval"), cancellationToken).ConfigureAwait(false);
    }

    private static TieFormat RichTwoLegs() =>
        new(
            TieFormat.TwoLegs,
            aggregateScoring: true,
            awayGoalsRule: new AwayGoalsRule(),
            extraTimeRule: new ExtraTimeRule(),
            penaltyShootoutRule: new PenaltyShootoutRule());

    private static TieFormat SingleLegDecided() =>
        new(
            TieFormat.SingleLeg,
            aggregateScoring: false,
            extraTimeRule: new ExtraTimeRule(),
            penaltyShootoutRule: new PenaltyShootoutRule());
}

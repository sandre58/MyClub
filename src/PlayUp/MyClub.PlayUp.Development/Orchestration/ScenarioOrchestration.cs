// -----------------------------------------------------------------------
// <copyright file="ScenarioOrchestration.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Development.Generators;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;
using MyClub.PlayUp.TestKit;

namespace MyClub.PlayUp.Development.Orchestration;

/// <summary>
/// Internal helpers that orchestrate Domain / Application operations for scenarios (not a fluent builder).
/// </summary>
internal static partial class ScenarioOrchestration
{
    public static async Task<Competition> CreateCompetitionAsync(
        ScenarioContext context,
        string name,
        Regulation? regulation = null,
        string? shortName = null,
        string? logoAsset = null,
        DateTimeOffset? scheduledStart = null,
        DateTimeOffset? scheduledEnd = null,
        string competitionLocalKey = "competition",
        CancellationToken cancellationToken = default)
    {
        // Birth via TestKit (RegulationPacks + optional deterministic id); DevSeed adds presentation / logos.
        var situation = TestCompetition.Create(
            name,
            context.Clock,
            MatchEnrichment.WithDiscipline(regulation ?? RegulationPacks.Standard()),
            context.Ids.Competition(competitionLocalKey));
        var competition = situation.Competition;
        var logoMediaId = await context.Logos.GetOrImportAsync(logoAsset, cancellationToken).ConfigureAwait(false);
        if (shortName is not null || logoMediaId is not null)
        {
            competition.UpdatePresentation(ShortName.Create(shortName), logoMediaId, context.Clock);
        }

        MatchEnrichment.ApplyRandomCompetitionSchedule(context, competition, scheduledStart, scheduledEnd);

        context.Competitions.Add(competition);
        return competition;
    }

    private static async Task<Competition> CreateCompetitionFromRecipeAsync(
        ScenarioContext context,
        CompetitionRecipe recipe,
        CancellationToken cancellationToken,
        Regulation? regulation = null,
        string competitionLocalKey = "competition")
    {
        if (recipe.TeamNames != TeamNameSource.Dataset
            || string.IsNullOrWhiteSpace(recipe.DatasetCompetitionKey))
        {
            return await CreateCompetitionAsync(
                    context,
                    recipe.DisplayName,
                    regulation: regulation,
                    competitionLocalKey: competitionLocalKey,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        var dataset = context.Datasets.Get(recipe.DatasetCompetitionKey);
        return await CreateCompetitionAsync(
            context,
            recipe.DisplayName,
            regulation: regulation,
            shortName: dataset.ShortName,
            logoAsset: dataset.LogoAsset,
            scheduledStart: dataset.ScheduledStart,
            scheduledEnd: dataset.ScheduledEnd,
            competitionLocalKey: competitionLocalKey,
            cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    public static async Task<IReadOnlyList<CompetitionEntry>> RegisterTeamsAsync(
        ScenarioContext context,
        Competition competition,
        CompetitionRecipe recipe,
        int? countOverride = null,
        string? identityScope = null,
        CancellationToken cancellationToken = default)
    {
        var count = countOverride ?? recipe.TeamCount;
        var situation = TestCompetition.For(competition, context.Clock);
        var entries = new List<CompetitionEntry>(count);
        var scopePrefix = string.IsNullOrEmpty(identityScope) ? string.Empty : $"{identityScope}-";
        for (var i = 0; i < count; i++)
        {
            context.Clock.Advance(TimeSpan.FromHours(2) + TimeSpan.FromMinutes(i));
            var logoAsset = TeamNameGenerator.ResolveLogoAsset(
                recipe.TeamNames,
                recipe.DatasetCompetitionKey,
                context.Datasets,
                i);
            var logoMediaId = await context.Logos.GetOrImportAsync(logoAsset, cancellationToken).ConfigureAwait(false);
            var (displayName, presentation) = TeamNameGenerator.CreatePresentation(i,
                recipe.TeamNames,
                recipe.DatasetCompetitionKey,
                context.Datasets,
                logoMediaId);
            situation.WithTeam(
                displayName,
                context.Ids.Team($"{scopePrefix}team-{i}"),
                context.Ids.Entry($"{scopePrefix}entry-{i}"),
                presentation);
            entries.Add(competition.Entries[^1]);
        }

        MatchEnrichment.SeedRosters(context, competition);
        return entries;
    }

    /// <summary>
    /// Seeds Affectation authoring on a root (or B2) stage from registered teams.
    /// Syncs runtime <see cref="Stage.CompositionEntries"/> by diff — never seeds mid-round Apply membership as Affectation.
    /// </summary>
    /// <param name="stage">Stage receiving Affectation authoring.</param>
    /// <param name="entries">Competition entries (Active preferred).</param>
    /// <param name="clock">Clock for domain events.</param>
    /// <param name="take">Optional partial take (first N Active) for incomplete Affectation QA.</param>
    public static void AssignRootComposition(
        Stage stage,
        IReadOnlyList<CompetitionEntry> entries,
        IClock clock,
        int? take = null)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(clock);

        var active = entries.Where(entry => entry.Status == EntryStatus.Active);
        var selected = take is { } limit ? active.Take(limit) : active;
        stage.ReplaceAffectationAuthoring([.. selected.Select(entry => entry.Id)], clock);
    }

    public static Stage ConfigurePrimaryStage(
        ScenarioContext context,
        Competition competition,
        CompetitionRecipe recipe,
        string stageLocalKey = "stage")
    {
        var intent = CompetitionRecipeValidator.ToStructureIntent(recipe);
        var situation = TestCompetition.For(competition, context.Clock)
            .WithStructure(intent, context.Ids.Stage(stageLocalKey));
        var stage = situation.RequirePrimaryStage();
        context.Stages.Add(stage);
        return stage;
    }

    public static void PlayMatches(
        ScenarioContext context,
        Competition competition,
        IReadOnlyList<Match> matches,
        int count) =>
        MatchEnrichment.PlayMatches(context, competition, matches, count, decisive: false);

    /// <summary>
    /// Draft multi-phase graph with intentional Structure validity issues (dangling Qual population
    /// targets) and a multi-destination progression — Topology / anomaly QA, stays Draft.
    /// </summary>
    public static async Task BuildStructureGraphInvalidAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Structure — graphe invalide",
            Format = RecipeFormat.Groups,
            TeamCount = 8,
            GroupCount = 2,
            PlacesPerGroup = 4,
            StageName = "Poules",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var groups = ConfigurePrimaryStage(context, competition, recipe);
        groups.ReplaceDrawRules(null, context.Clock);

        var barrages = CreateKnockoutStage(
            context,
            competition,
            "barrages",
            "Barrages",
            "Barrages",
            ["BR-1-A", "BR-1-B"]);
        var finale = CreateKnockoutStage(
            context,
            competition,
            "final",
            "Finale",
            "Finale",
            ["F-A", "F-B"]);
        var bronze = CreateKnockoutStage(
            context,
            competition,
            "bronze",
            "Match pour la 3e place",
            "Match pour la 3e place",
            ["BRZ-A", "BRZ-B"]);

        // Two valid population destinations + two dangling stage targets → DanglingQualificationTarget.
        var ghostStageId = StageId.New();
        var orderedGroups = groups.Groups.OrderBy(group => group.Name, StringComparer.Ordinal).ToArray();
        if (orderedGroups.Length != 2)
        {
            throw new InvalidOperationException(
                $"Expected 2 groups for structure-graph-invalid, found {orderedGroups.Length}.");
        }

        var groupOrder = orderedGroups.Select(group => group.Id).ToArray();
        groups.ReplaceQualificationRules(
            QualificationRules.FromIntents(
                [
                    new QualificationIntent(
                        context.Ids.Intent("qual-br-g0-p1"),
                        order: 1,
                        QualificationIntentSourceKind.SingleGroup,
                        positionFrom: 1,
                        positionTo: 1,
                        barrages.Id,
                        groupId: orderedGroups[0].Id),
                    new QualificationIntent(
                        context.Ids.Intent("qual-br-g1-p1"),
                        order: 2,
                        QualificationIntentSourceKind.SingleGroup,
                        positionFrom: 1,
                        positionTo: 1,
                        barrages.Id,
                        groupId: orderedGroups[1].Id),
                    new QualificationIntent(
                        context.Ids.Intent("qual-ghost-g0-p2"),
                        order: 3,
                        QualificationIntentSourceKind.SingleGroup,
                        positionFrom: 2,
                        positionTo: 2,
                        ghostStageId,
                        groupId: orderedGroups[0].Id),
                    new QualificationIntent(
                        context.Ids.Intent("qual-ghost-g1-p2"),
                        order: 4,
                        QualificationIntentSourceKind.SingleGroup,
                        positionFrom: 2,
                        positionTo: 2,
                        ghostStageId,
                        groupId: orderedGroups[1].Id)
                ],
                groupOrder),
            context.Clock);

        var barragesFixture = AddCupRoundFixture(barrages, barrages.Rounds[0].Id, context.Clock);
        barrages.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(
                    ToSourcePairKey(barragesFixture),
                    ProgressionOutcome.Winner,
                    ProgressionDestination.ForPopulation(finale.Id)),
                new ProgressionPath(
                    ToSourcePairKey(barragesFixture),
                    ProgressionOutcome.Loser,
                    ProgressionDestination.ForPopulation(bronze.Id))
            ]),
            context.Clock,
            [barrages, finale, bronze]);
        EnsureDecisiveRoundTieFormats(barrages, context.Clock);

        SeedMaterialization.AssignGroupsRoundRobin(groups, entries);
        _ = SeedMaterialization.MaterializeGroupsMatches(context, competition, groups);

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Invariants QA — EXEC-001 ConfrontationUndecidable (Prepare Gate).
    /// Necessary Prog without TAB — Draft persistable; Prepare must refuse.
    /// </summary>
    public static async Task BuildInvariantsExecUndecidableAsync(
        ScenarioContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        var recipe = new CompetitionRecipe
        {
            DisplayName = "Invariants — ConfrontationUndecidable",
            Format = RecipeFormat.Cup,
            TeamCount = 4,
            BracketSize = 4,
            StageName = "Demi-finales",
            TeamNames = TeamNameSource.Generated
        };

        var competition = await CreateCompetitionFromRecipeAsync(context, recipe, cancellationToken)
            .ConfigureAwait(false);
        var entries = await RegisterTeamsAsync(context, competition, recipe, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var sfSlotKeys = PairSlotKeys("SF", pairCount: 2);
        var semi = CreateKnockoutStage(
            context, competition, "sf", "Demi-finales", "Demi-finales", sfSlotKeys);
        AssignRootComposition(semi, entries, context.Clock);
        var sfFixtures = AddRoundFixtures(semi, count: 2, context.Clock);

        var final = CreateKnockoutStage(
            context, competition, "final", "Finale", "Finale", ["F-A", "F-B"]);

        // Intentionally no TAB — EXEC-001 on necessary Progression.
        WireWinnerProgressionToSlots(
            context.Ids,
            semi,
            final,
            sfFixtures,
            ["F-A", "F-B"],
            context.Clock,
            "prog-exec-undecidable");

        await context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static Stage CreateKnockoutStage(
        ScenarioContext context,
        Competition competition,
        string stageKey,
        string stageName,
        string roundName,
        IReadOnlyList<string> slotKeys)
    {
        // Topology via TestKit (non-classifying KO). Persist through DevSeed stage port.
        var stage = TestCompetition.For(competition, context.Clock)
            .AddKnockoutStage(stageName, roundName, slotKeys, context.Ids.Stage(stageKey));
        context.Stages.Add(stage);
        return stage;
    }

    private static string[] PairSlotKeys(string prefix, int pairCount)
    {
        var keys = new string[pairCount * 2];
        for (var i = 0; i < pairCount; i++)
        {
            keys[i * 2] = $"{prefix}-{i + 1}-A";
            keys[(i * 2) + 1] = $"{prefix}-{i + 1}-B";
        }

        return keys;
    }

    private static Fixture[] AddRoundFixtures(Stage stage, int count, IClock clock) => stage.Rounds.Count == 0
        ? throw new InvalidOperationException($"Stage '{stage.Name.Value}' has no rounds for fixtures.")
        : AddFixturesToRound(stage, stage.Rounds[0].Id, count, clock);

    private static Fixture[] AddFixturesToRound(Stage stage, RoundId roundId, int count, IClock clock)
    {
        if (!stage.HasRound(roundId))
        {
            throw new InvalidOperationException(
                $"Stage '{stage.Name.Value}' does not contain round '{roundId}'.");
        }

        var fixtures = new Fixture[count];
        for (var i = 0; i < count; i++)
        {
            fixtures[i] = AddCupRoundFixture(stage, roundId, clock);
        }

        return fixtures;
    }

    private static Fixture AddCupRoundFixture(Stage stage, RoundId roundId, IClock clock)
    {
        if (stage.BracketPairs.Count == 0)
        {
            return stage.AddFixture(roundId, clock);
        }

        var pair = stage.BracketPairs.FirstOrDefault(p => stage.FindFixtureByBracketPairKey(p.PairKey) is null)
                   ?? throw new InvalidOperationException(
                       $"Stage '{stage.Name.Value}' has no free BracketPair for a new fixture.");
        return stage.AddFixture(roundId, clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);
    }

    /// <summary>
    /// Prog Auto Place: Winner of each fixture → destination Place (dual-write on Apply).
    /// Authoring SoT = one intent with N DestinationSlotKeys (fixture order ↔ keys).
    /// </summary>
    private static void WireWinnerProgressionToSlots(
        DeterministicIdFactory ids,
        Stage source,
        Stage destination,
        Fixture[] fixtures,
        string[] slotKeys,
        IClock clock,
        string intentKey = "prog-place")
    {
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(fixtures);
        ArgumentNullException.ThrowIfNull(slotKeys);
        ArgumentNullException.ThrowIfNull(clock);

        if (fixtures.Length != slotKeys.Length)
        {
            throw new InvalidOperationException(
                $"Prog Auto Place requires fixture count ({fixtures.Length}) to match slot count ({slotKeys.Length}).");
        }

        if (fixtures.Length == 0)
        {
            throw new InvalidOperationException("Prog Auto Place requires at least one fixture.");
        }

        var round = source.Rounds.FirstOrDefault(candidate =>
            fixtures.All(fixture => candidate.Fixtures.Any(rf => rf.Id.Equals(fixture.Id))));
        if (round is null || round.Fixtures.Count != fixtures.Length)
        {
            throw new InvalidOperationException(
                "Prog Auto Place fixtures must be exactly the fixtures of one source round.");
        }

        // Align slot keys to Expand fixture order (round storage), not caller array order.
        var keyByFixture = fixtures
            .Zip(slotKeys, (fixture, key) => (fixture.Id, key))
            .ToDictionary(pair => pair.Id, pair => pair.key);
        var orderedKeys = round.Fixtures.Select(fixture => keyByFixture[fixture.Id]).ToArray();

        source.ReplaceProgressionRules(
            ProgressionRules.FromIntents(
                [
                    new ProgressionIntent(
                        ids.Intent(intentKey),
                        order: 1,
                        round.Id,
                        ProgressionOutcome.Winner,
                        destination.Id,
                        orderedKeys)
                ],
                source.Rounds,
                source.BracketPairs),
            clock,
            [source, destination]);
        EnsureDecisiveRoundTieFormats(source, clock);
    }

    /// <summary>
    /// Cup: structural Path identity is Fixture.BracketPairKey (PairKey).
    /// </summary>
    private static string ToSourcePairKey(Fixture fixture) =>
        !string.IsNullOrWhiteSpace(fixture.BracketPairKey)
            ? fixture.BracketPairKey
            : throw new InvalidOperationException(
                $"Fixture '{fixture.Id}' has no BracketPairKey; cannot author Progression Path.");

    /// <summary>
    /// Ensures every round can always decide a draw (TAB) when Progression / Placement makes the confrontation necessary.
    /// Preserves legs / aggregate / away goals / ET when already authored.
    /// </summary>
    private static void EnsureDecisiveRoundTieFormats(Stage stage, IClock clock)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(clock);

        foreach (var round in stage.Rounds)
        {
            var current = Stage.ResolveEffectiveTieFormat(round, stage.Regulation);
            if (current.CanAlwaysDecideDraw())
            {
                continue;
            }

            var decisive = new TieFormat(
                current.NumberOfLegs,
                current.AggregateScoring,
                current.AwayGoalsRule is null ? null : new AwayGoalsRule(),
                current.ExtraTimeRule is null ? null : new ExtraTimeRule(),
                new PenaltyShootoutRule());
            stage.ReplaceRoundTieFormat(round.Id, decisive, clock);
        }
    }

    private static Fixture[] OrderedFixtures(Stage stage, int expectedCount)
    {
        var fixtures = stage.Rounds[0].Fixtures
            .OrderBy(fixture => fixture.Id.Value)
            .Take(expectedCount)
            .ToArray();
        return fixtures.Length != expectedCount
            ? throw new InvalidOperationException(
                $"Expected {expectedCount} fixtures on stage '{stage.Name.Value}', found {fixtures.Length}.")
            : fixtures;
    }
}

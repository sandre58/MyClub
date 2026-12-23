// -----------------------------------------------------------------------
// <copyright file="CompetitionSeed.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Development.Generators;
using MyClub.PlayUp.Development.Recipes;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Development.Pipeline;

/// <summary>
/// Pipeline-first seed builder: every step is a product use case on <see cref="UseCaseExecutor"/>
/// (same locks, guards and commits as HTTP). A seeded state is therefore reachable from the UI.
/// </summary>
/// <remarks>
/// Each step commits on its own, like a user clicking through the app. Competition, team, entry and
/// member ids come from the executor's <see cref="DeterministicIdentityGenerator"/>, so a seed yields
/// the same entries and fixtures on every run; ids created inside aggregates still vary.
/// </remarks>
public sealed class CompetitionSeed
{
    private const int SheetStarters = 11;
    private const int SheetBench = 7;

    /// <summary>Match sheets one <see cref="PlayAsync"/> call fills at most (see <see cref="WithMatchSheets"/>).</summary>
    private const int SheetsPerPlay = 4;

    private static readonly TimeSpan[] KickoffTimes = [new(15, 0, 0), new(17, 0, 0), new(20, 0, 0)];

    private readonly ScenarioContext _context;
    private readonly List<EntryId> _registered = [];
    private readonly UseCaseExecutor _useCases;
    private bool _matchSheets;

    private CompetitionSeed(ScenarioContext context, UseCaseExecutor useCases, CompetitionId id)
    {
        _context = context;
        _useCases = useCases;
        Id = id;
    }

    /// <summary>Gets the competition identity.</summary>
    public CompetitionId Id { get; }

    /// <summary>Gets the primary stage identity once <see cref="ConfigureAsync"/> ran.</summary>
    public StageId? PrimaryStageId { get; private set; }

    /// <summary>
    /// Gets the stage that stage-scoped steps act on: the primary stage, or the one picked with
    /// <see cref="FocusStage"/>.
    /// </summary>
    public StageId? CurrentStageId { get; private set; }

    /// <summary>
    /// Creates a Draft competition through <see cref="UseCaseExecutor.CreateCompetitionAsync"/>.
    /// </summary>
    /// <param name="context">Scenario context (must carry <see cref="ScenarioContext.UseCases"/>).</param>
    /// <param name="name">Competition display name.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The seed handle for the next steps.</returns>
    public static async Task<CompetitionSeed> CreateAsync(
        ScenarioContext context,
        string name,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        var useCases = context.UseCases
                       ?? throw new InvalidOperationException(
                           "ScenarioContext.UseCases is required for pipeline-first seeds.");
        var summary = await useCases.CreateCompetitionAsync(name, cancellationToken).ConfigureAwait(false);
        return new CompetitionSeed(context, useCases, new CompetitionId(summary.Id));
    }

    /// <summary>
    /// Creates a competition from a <see cref="CompetitionRecipe"/> and stops at a configured Draft with every
    /// team assigned: dataset presentation and schedule when the recipe names a dataset
    /// (<c>UpdateCompetitionPresentation</c>, <c>SetCompetitionSchedule</c>), its teams with their dataset
    /// names and logos, rosters, then the recipe's structure. The regulation allows yellow and red cards. Matches it plays
    /// get match sheets
    /// (<see cref="WithMatchSheets"/>).
    /// </summary>
    /// <param name="context">Scenario context with <see cref="ScenarioContext.UseCases"/>.</param>
    /// <param name="recipe">Competition recipe.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The seed, on the recipe's primary stage.</returns>
    public static async Task<CompetitionSeed> CreateFromRecipeAsync(
        ScenarioContext context,
        CompetitionRecipe recipe,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        var seed = (await CreateAsync(context, recipe.DisplayName, cancellationToken).ConfigureAwait(false))
            .WithMatchSheets();
        if (recipe.TeamNames == TeamNameSource.Dataset && !string.IsNullOrWhiteSpace(recipe.DatasetCompetitionKey))
        {
            var dataset = context.Datasets.Get(recipe.DatasetCompetitionKey);
            var logo = await context.Logos.GetOrImportAsync(dataset.LogoAsset, cancellationToken).ConfigureAwait(false);
            await seed._useCases
                .UpdateCompetitionPresentationAsync(seed.Id, dataset.ShortName, logo?.Value, cancellationToken)
                .ConfigureAwait(false);
            await seed._useCases.SetCompetitionScheduleAsync(
                    seed.Id,
                    dataset.ScheduledStart,
                    dataset.ScheduledEnd,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        // Match sheets record yellow and red cards: the regulation must allow them.
        await seed.ReplaceRegulationAsync(
                regulation => new Regulation(
                    regulation.EntryRules,
                    regulation.MatchRules,
                    regulation.StandingRules,
                    new DisciplinaryRules([DisciplinaryType.Yellow, DisciplinaryType.Red])),
                cancellationToken)
            .ConfigureAwait(false);
        await seed.AddTeamsAsync(recipe.TeamCount, recipe.TeamNames, recipe.DatasetCompetitionKey, cancellationToken)
            .ConfigureAwait(false);
        await seed.AddRostersAsync(cancellationToken).ConfigureAwait(false);
        await seed.ConfigureAsync(CompetitionRecipeValidator.ToStructureIntent(recipe), cancellationToken)
            .ConfigureAwait(false);
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        return seed;
    }

    /// <summary>
    /// Create → teams (+ rosters) → configure → affectation → prepare: the common “Prêt” baseline.
    /// </summary>
    /// <param name="context">Scenario context.</param>
    /// <param name="name">Competition display name.</param>
    /// <param name="teamCount">Generated teams to register.</param>
    /// <param name="intent">Primary stage structure.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The seed, competition Ready with matches Scheduled.</returns>
    public static async Task<CompetitionSeed> CreateReadyAsync(
        ScenarioContext context,
        string name,
        int teamCount,
        StructureIntent intent,
        CancellationToken cancellationToken = default)
    {
        var seed = await CreateAsync(context, name, cancellationToken).ConfigureAwait(false);
        await seed.AddTeamsAsync(teamCount, cancellationToken).ConfigureAwait(false);
        await seed.AddRostersAsync(cancellationToken).ConfigureAwait(false);
        await seed.ConfigureAsync(intent, cancellationToken).ConfigureAwait(false);
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        await seed.PrepareAsync(cancellationToken).ConfigureAwait(false);
        return seed;
    }

    /// <summary>
    /// Swiss baseline: create → teams (+ rosters) → configure Swiss → affectation. Stage stays Draft, cases empty.
    /// </summary>
    /// <param name="context">Scenario context.</param>
    /// <param name="name">Competition display name.</param>
    /// <param name="teamCount">Teams (= Swiss cases).</param>
    /// <param name="roundCount">Planned rounds.</param>
    /// <param name="stageName">Stage name.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The seed.</returns>
    public static async Task<CompetitionSeed> CreateSwissDraftAsync(
        ScenarioContext context,
        string name,
        int teamCount,
        int roundCount,
        string? stageName,
        CancellationToken cancellationToken = default)
    {
        var seed = await CreateAsync(context, name, cancellationToken).ConfigureAwait(false);
        await seed.AddTeamsAsync(teamCount, cancellationToken).ConfigureAwait(false);
        await seed.AddRostersAsync(cancellationToken).ConfigureAwait(false);
        await seed.ConfigureAsync(StructureIntent.Swiss(roundCount, teamCount, stageName), cancellationToken)
            .ConfigureAwait(false);
        await seed.AssignAllEntriesAsync(cancellationToken).ConfigureAwait(false);
        return seed;
    }

    /// <summary>Replaces the regulation (<c>ReplaceRegulation</c>) from the current one.</summary>
    /// <param name="build">Builds the replacement from the current regulation.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> ReplaceRegulationAsync(
        Func<Regulation, Regulation> build,
        CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromMinutes(5));
        await _useCases.ReplaceRegulationAsync(Id, build, cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Declares a generated squad (players + staff) on every entry without members
    /// (one <c>AddDeclaredMembers</c> per entry: the whole squad in one write).
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> AddRostersAsync(CancellationToken cancellationToken = default)
    {
        var entries = await EntriesInRegistrationOrderAsync(cancellationToken).ConfigureAwait(false);
        for (var teamIndex = 0; teamIndex < entries.Count; teamIndex++)
        {
            var entry = entries[teamIndex];
            if (entry.DeclaredMembers.Count > 0)
            {
                continue;
            }

            DeclaredMemberSpec[] squad =
            [
                .. SquadGenerator.ForTeam(teamIndex, entry.DisplayName)
                    .Select(member => new DeclaredMemberSpec(member.DisplayName, member.Role))
            ];
            await _useCases.AddDeclaredMembersAsync(Id, entry.Id, squad, cancellationToken).ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>Withdraws (forfait) <paramref name="entryId" />.</summary>
    /// <param name="entryId">Entry to withdraw.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> WithdrawEntryAsync(EntryId entryId,
        CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromHours(1));
        await _useCases.WithdrawEntryAsync(Id, entryId, cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Withdraws (forfait) the entry registered at <paramref name="registrationIndex" />.</summary>
    /// <param name="registrationIndex">0-based registration order.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> WithdrawEntryAsync(
        int registrationIndex,
        CancellationToken cancellationToken = default)
    {
        var entries = await EntriesInRegistrationOrderAsync(cancellationToken).ConfigureAwait(false);
        Tick(TimeSpan.FromHours(1));
        await _useCases.WithdrawEntryAsync(Id, entries[registrationIndex].Id, cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Registers <paramref name="count" /> teams named from <paramref name="source" />: dataset rows bring their
    /// short name, logo and colours (<c>AddEntry</c>).
    /// </summary>
    /// <param name="count">Teams to add.</param>
    /// <param name="source">Name source.</param>
    /// <param name="datasetKey">Dataset competition key when <paramref name="source" /> is a dataset.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> AddTeamsAsync(
        int count,
        TeamNameSource source,
        string? datasetKey,
        CancellationToken cancellationToken = default)
    {
        if (source != TeamNameSource.Dataset)
        {
            return await AddTeamsAsync(count, cancellationToken).ConfigureAwait(false);
        }

        for (var i = 0; i < count; i++)
        {
            Tick(TimeSpan.FromMinutes(5));
            var index = _registered.Count;
            var logoAsset = TeamNameGenerator.ResolveLogoAsset(source, datasetKey, _context.Datasets, index);
            var logo = await _context.Logos.GetOrImportAsync(logoAsset, cancellationToken).ConfigureAwait(false);
            var (name, presentation) =
                TeamNameGenerator.CreatePresentation(index, source, datasetKey, _context.Datasets, logo);
            await _useCases.AddEntryAsync(
                    Id,
                    name,
                    shortName: presentation.ShortName.Value,
                    logoMediaId: presentation.LogoMediaId?.Value,
                    primaryColor: presentation.PrimaryColor?.Value,
                    secondaryColor: presentation.SecondaryColor?.Value,
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            var competition = await RequireCompetitionAsync(cancellationToken).ConfigureAwait(false);
            _registered.Add(competition.Entries.Select(entry => entry.Id).Except(_registered).Single());
        }

        return this;
    }

    /// <summary>Registers <paramref name="count" /> generated teams (one <c>AddEntry</c> each).</summary>
    /// <param name="count">Number of teams.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> AddTeamsAsync(int count, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        for (var i = 0; i < count; i++)
        {
            Tick(TimeSpan.FromMinutes(5));
            await _useCases.AddEntryAsync(
                    Id,
                    TeamNameGenerator.Create(_registered.Count),
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            // Product ids are not ordered within a millisecond: remember registration order explicitly.
            var competition = await RequireCompetitionAsync(cancellationToken).ConfigureAwait(false);
            _registered.Add(competition.Entries.Select(entry => entry.Id).Except(_registered).Single());
        }

        return this;
    }

    /// <summary>Configures the primary stage (<c>ConfigureStructure</c>).</summary>
    /// <param name="intent">Structure intent (championship, groups, cup, swiss).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> ConfigureAsync(
        StructureIntent intent,
        CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromMinutes(5));
        var (result, _) = await _useCases.ConfigureStructureAsync(Id, intent, cancellationToken).ConfigureAwait(false);
        PrimaryStageId = result.Stage.Id;
        CurrentStageId = result.Stage.Id;
        return this;
    }

    /// <summary>
    /// Puts every Active entry in the primary stage Affectation, then spreads them over groups
    /// (round-robin in registration order) when the stage has groups.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> AssignAllEntriesAsync(CancellationToken cancellationToken = default) =>
        await AssignEntriesAsync(.., cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Same as <see cref="AssignAllEntriesAsync"/> for the active entries in <paramref name="registrations" />
    /// (registration order), e.g. group-stage teams versus teams entering a later stage directly.
    /// </summary>
    /// <param name="registrations">Range over active entries in registration order.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> AssignEntriesAsync(Range registrations,
        CancellationToken cancellationToken = default)
    {
        var stageId = RequireStage();
        var entryIds = await AffectAsync(registrations, cancellationToken).ConfigureAwait(false);

        var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        if (IsCup(stage))
        {
            await DrawSlotsAsync(stageId, cancellationToken).ConfigureAwait(false);
            return this;
        }

        var groups = stage.Groups.Select(group => group.Id).ToArray();
        for (var g = 0; g < groups.Length; g++)
        {
            var members = entryIds.Where((_, index) => index % groups.Length == g).ToArray();
            await _useCases.AssignEntriesToGroupAsync(stageId, groups[g], members, cancellationToken)
                .ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>
    /// Sets the current stage's affectation (composition) to the active entries in
    /// <paramref name="registrations" />, without placing them on groups or places.
    /// </summary>
    /// <param name="registrations">Range over active entries in registration order.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> AffectEntriesAsync(Range registrations,
        CancellationToken cancellationToken = default)
    {
        await AffectAsync(registrations, cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Places the given active entries (registration order) in one group of the current stage.</summary>
    /// <param name="groupIndex">Group index, groups ordered by name.</param>
    /// <param name="registrations">Range over active entries in registration order.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PlaceInGroupAsync(
        int groupIndex,
        Range registrations,
        CancellationToken cancellationToken = default)
    {
        var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        var group = stage.Groups.OrderBy(g => g.Name, StringComparer.Ordinal).ElementAt(groupIndex);
        var entryIds = (await ActiveEntryIdsAsync(cancellationToken).ConfigureAwait(false))[registrations];
        await _useCases.AssignEntriesToGroupAsync(stage.Id, group.Id, entryIds, cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Prepare stage → materialize matches → prepare competition (Structure “Prêt”).
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PrepareAsync(CancellationToken cancellationToken = default)
    {
        await PrepareStageAsync(cancellationToken).ConfigureAwait(false);
        await _useCases.PrepareCompetitionAsync(Id, cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Prepares the current stage and materializes its matches (cup: from occupied slots).</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PrepareStageAsync(CancellationToken cancellationToken = default)
    {
        var stageId = RequireStage();
        Tick(TimeSpan.FromHours(1));
        await _useCases.PrepareStageAsync(stageId, cancellationToken).ConfigureAwait(false);
        var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        if (stage.IsSwiss)
        {
            // Swiss round 1 comes from the cases (MaterializeSwissRoundOneAsync), later rounds from GenerateNextRound.
            return this;
        }

        if (IsCup(stage))
        {
            await _useCases.MaterializeCupFromOccupiedSlotsAsync(stageId, null, true, cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            await _useCases.MaterializeMatchesAsync(stageId, cancellationToken).ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>Starts the current stage then the competition.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> StartAsync(CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromDays(1));
        await _useCases.StartStageAsync(RequireStage(), cancellationToken).ConfigureAwait(false);
        await _useCases.StartCompetitionAsync(Id, cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Starts the current stage only (later stage of a Running competition).</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> StartStageAsync(CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromDays(1));
        await _useCases.StartStageAsync(RequireStage(), cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Completes the current stage only (the competition keeps running).</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> CompleteStageAsync(CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromHours(1));
        await _useCases.CompleteStageAsync(RequireStage(), cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Appends a stage to the competition (<c>AddCompetitionStage</c>); focus is unchanged.</summary>
    /// <param name="intent">Structure of the new stage.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The new stage identity.</returns>
    public async Task<StageId> AddStageAsync(StructureIntent intent, CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromMinutes(5));
        var (stage, _) = await _useCases.AddCompetitionStageAsync(Id, intent, cancellationToken).ConfigureAwait(false);
        return stage.Id;
    }

    /// <summary>Makes <paramref name="stageId" /> the stage that stage-scoped steps act on.</summary>
    /// <param name="stageId">A stage of this competition.</param>
    /// <returns>This seed.</returns>
    public CompetitionSeed FocusStage(StageId stageId)
    {
        CurrentStageId = stageId;
        return this;
    }

    /// <summary>Sets the current stage's first round to a single leg decided on penalties (<c>ReplaceRoundTieFormat</c>).</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> UseSingleLegAsync(CancellationToken cancellationToken = default)
    {
        var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        await _useCases.ReplaceRoundTieFormatAsync(
                stage.Id,
                stage.Rounds[0].Id,
                new TieFormat(TieFormat.SingleLeg, false, penaltyShootoutRule: new PenaltyShootoutRule()),
                cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Confrontation formats of the current knockout stage (<c>ReplaceStageDefaultTieFormat</c>, then
    /// <c>ReplaceRoundTieFormat</c> per round in bracket order).
    /// </summary>
    /// <param name="defaultTie">Stage default format.</param>
    /// <param name="roundTies">One format per round, first round first; fewer leaves later rounds on the default.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> UseTieFormatsAsync(
        TieFormat defaultTie,
        IReadOnlyList<TieFormat> roundTies,
        CancellationToken cancellationToken = default)
    {
        var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        Tick(TimeSpan.FromMinutes(5));
        await _useCases.ReplaceStageDefaultTieFormatAsync(stage.Id, defaultTie, cancellationToken)
            .ConfigureAwait(false);
        var rounds = stage.Rounds.OrderBy(round => round.CupTreeRoundNumber ?? int.MaxValue).ToArray();
        for (var index = 0; index < roundTies.Count; index++)
        {
            await _useCases.ReplaceRoundTieFormatAsync(stage.Id, rounds[index].Id, roundTies[index], cancellationToken)
                .ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>Standing rules of the current stage (<c>ReplaceStageStandingRules</c>).</summary>
    /// <param name="standingRules">Points policy and ranking criteria.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> ReplaceStandingRulesAsync(
        StandingRules standingRules,
        CancellationToken cancellationToken = default)
    {
        await _useCases.ReplaceStageStandingRulesAsync(RequireStage(), standingRules, cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Sends the winners of the current stage's first round to the places of
    /// <paramref name="destinationStageId" /> (<c>ReplaceStageProgressionIntents</c>, Prog Auto Place).
    /// </summary>
    /// <param name="destinationStageId">Knockout stage whose places receive the winners.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public Task<CompetitionSeed> SendWinnersToAsync(
        StageId destinationStageId,
        CancellationToken cancellationToken = default) =>
        RouteAsync([(ProgressionOutcome.Winner, destinationStageId)], cancellationToken);

    /// <summary>
    /// Sends the winners of the current stage's first round into the population of
    /// <paramref name="destinationStageId" />; a draw then fills its places.
    /// </summary>
    /// <param name="destinationStageId">Stage whose population receives the winners.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public Task<CompetitionSeed> SendWinnersToPopulationAsync(
        StageId destinationStageId,
        CancellationToken cancellationToken = default) =>
        RouteToPopulationsAsync([(ProgressionOutcome.Winner, destinationStageId)], cancellationToken);

    /// <summary>
    /// Sends outcomes of the current stage's first round into destination populations
    /// (<c>ReplaceStageProgressionIntents</c>, no place keys); a draw then fills their places.
    /// </summary>
    /// <param name="routes">Outcome → destination stage, in order.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> RouteToPopulationsAsync(
        IReadOnlyList<(ProgressionOutcome Outcome, StageId Destination)> routes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(routes);
        var source = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        Tick(TimeSpan.FromMinutes(5));
        await _useCases.ReplaceStageProgressionIntentsAsync(
                source.Id,
                [
                    .. routes.Select((route, index) => new ProgressionIntentSpec(
                        null,
                        index + 1,
                        source.Rounds[0].Id,
                        route.Outcome,
                        route.Destination))
                ],
                cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// FORGED: applies a Domain mutation to <paramref name="stageId" /> directly, without the product's use cases
    /// and their gates. Only for QA anomalies the product refuses to build (e.g. a qualification aimed at a stage
    /// that does not exist); never for a state the product can reach. The only tracked load in the builder: every
    /// other read is read-only, because a use case refuses to start its locked write with a stage or match
    /// already tracked.
    /// </summary>
    /// <param name="stageId">Stage to mutate.</param>
    /// <param name="forge">The Domain mutation.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> ForgeStageAsync(
        StageId stageId,
        Action<Stage, IClock> forge,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(forge);
        var stage = await _context.Stages.GetByIdForUpdateAsync(stageId, cancellationToken).ConfigureAwait(false)
                    ?? throw new InvalidOperationException($"Stage '{stageId}' not found.");
        Tick(TimeSpan.FromMinutes(5));
        forge(stage, _context.Clock);
        await _context.UnitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // The forged stage stays tracked after the save: later use cases must load it inside their lock.
        _context.UnitOfWork.ClearTrackedChanges();
        return this;
    }

    /// <summary>
    /// Replaces the current stage's progression (<c>ReplaceStageProgressionIntents</c>): each outcome of
    /// the first round goes to a destination stage, on its first places (knockout) or into its first groups,
    /// one per first-round pair. A larger destination keeps its other places free.
    /// </summary>
    /// <param name="routes">Outcome → destination stage, in order.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> RouteAsync(
        IReadOnlyList<(ProgressionOutcome Outcome, StageId Destination)> routes,
        CancellationToken cancellationToken = default)
    {
        var source = await RequireStageAsync(cancellationToken).ConfigureAwait(false);

        // The product wants exactly one destination place (or group) per first-round pair.
        var places = source.PlaceableSlotKeys.Count;
        var pairs = places > 1 ? places / 2 : int.MaxValue;
        var intents = new List<ProgressionIntentSpec>();
        foreach (var (outcome, destinationStageId) in routes)
        {
            var destination = await _context.Stages
                                  .GetByIdReadOnlyAsync(destinationStageId, StageLoadProfile.Full, cancellationToken)
                                  .ConfigureAwait(false)
                              ?? throw new InvalidOperationException($"Stage '{destinationStageId}' not found.");
            var toGroups = destination.Groups.Count > 0;
            string[]? slotKeys = toGroups
                ? null
                : [.. destination.PlaceableSlotKeys.Order(StringComparer.Ordinal).Take(pairs)];
            GroupId[]? groupIds = toGroups ? [..destination.Groups.OrderBy(group => group.Name, StringComparer.Ordinal).Select(group => group.Id).Take(pairs)] : null;
            intents.Add(
                new ProgressionIntentSpec(
                    null,
                    intents.Count + 1,
                    source.Rounds[0].Id,
                    outcome,
                    destinationStageId,
                    slotKeys,
                    DestinationGroupIds: groupIds));
        }

        Tick(TimeSpan.FromMinutes(5));
        await _useCases.ReplaceStageProgressionIntentsAsync(source.Id, intents, cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Final placement (Attribution) of the current knockout stage: winner and loser of its final pair take
    /// <paramref name="winnerRank" /> and <paramref name="loserRank" /> (<c>ReplaceStageFinalRankingRules</c>).
    /// </summary>
    /// <param name="winnerRank">Rank awarded to the winner.</param>
    /// <param name="loserRank">Rank awarded to the loser.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> AwardPlacesAsync(
        int winnerRank,
        int loserRank,
        CancellationToken cancellationToken = default)
    {
        var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        var finalRound = stage.BracketPairs.Max(pair => pair.RoundNumber);
        var pairKey = stage.BracketPairs.Single(pair => pair.RoundNumber == finalRound && !pair.IsThirdPlace).PairKey;
        await _useCases.ReplaceStageFinalRankingRulesAsync(
                stage.Id,
                [
                    new FinalRankingPathSpec(pairKey, ProgressionOutcome.Winner, winnerRank),
                    new FinalRankingPathSpec(pairKey, ProgressionOutcome.Loser, loserRank)
                ],
                cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Applies the progression outcome of every decided fixture of the current stage
    /// (<c>ApplyProgressionOutcome</c>): winners take their destination places.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> ApplyProgressionsAsync(CancellationToken cancellationToken = default)
    {
        var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        var finished = (await StageMatchesAsync(cancellationToken).ConfigureAwait(false))
            .Where(match => match.Status == MatchStatus.Finished)
            .Select(match => match.Id)
            .ToHashSet();
        var decided = stage.Rounds
            .SelectMany(round => round.Fixtures)
            .Where(fixture => fixture.MatchIds.Count > 0 && fixture.MatchIds.All(finished.Contains))
            .Select(fixture => fixture.Id)
            .ToArray();
        foreach (var fixtureId in decided)
        {
            await _useCases.ApplyProgressionOutcomeAsync(stage.Id, fixtureId, cancellationToken).ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>
    /// From now on, the first <see cref="SheetsPerPlay"/> matches of the last matchday or round each
    /// <see cref="PlayAsync"/> call plays get a match sheet through the product: eleven starters and a bench per side (
    /// <c>AddDeclaredParticipation</c>), goals
    /// with assists and the odd own goal (<c>RecordGoal</c>), cards (<c>RecordDisciplinaryEvent</c>) and
    /// substitutions (<c>RecordSubstitution</c>). Earlier matches keep a bare result: a sheet costs about fifty
    /// use cases, one transaction each, and a sheet on every played match made the template seeds several times
    /// slower on PostgreSQL. Used by the dataset templates; QA scenarios keep bare results.
    /// </summary>
    /// <returns>This seed.</returns>
    public CompetitionSeed WithMatchSheets()
    {
        _matchSheets = true;
        return this;
    }

    /// <summary>
    /// Gives about 70 % of the current stage's matches a Saturday kickoff on one pitch, spread over the
    /// competition schedule (<c>ApplySchedule</c>).
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> ScheduleKickoffsAsync(CancellationToken cancellationToken = default)
    {
        var competition = await RequireCompetitionAsync(cancellationToken).ConfigureAwait(false);
        var stage = await _context.Stages
                        .GetByIdReadOnlyAsync(RequireStage(), StageLoadProfile.Full, cancellationToken)
                        .ConfigureAwait(false)
                    ?? throw new InvalidOperationException("Stage not found.");
        var positions = StageMatchOrder.Positions(stage);
        MatchId[] matches =
        [
            .. (await UnplayedMatchIdsAsync(cancellationToken).ConfigureAwait(false))
            .OrderBy(id => positions.GetValueOrDefault(id))
        ];
        var start = competition.ScheduledStart ?? new DateTimeOffset(2025, 8, 16, 0, 0, 0, TimeSpan.Zero);
        var end = competition.ScheduledEnd is { } scheduledEnd && scheduledEnd > start
            ? scheduledEnd
            : start.AddMonths(9);
        var span = Math.Max(TimeSpan.FromDays(1).Ticks, (end - start).Ticks);
        var pitch = _context.Ids.Resource("pitch-1").Value;
        var assignments = new List<ScheduleAssignmentDto>();
        var pitchFreeAt = DateTimeOffset.MinValue;
        for (var index = 0; index < matches.Length; index++)
        {
            if (!_context.Entropy.Chance(70))
            {
                continue;
            }

            var day = start.AddTicks(span * index / matches.Length);
            var saturday = day.Date.AddDays(((int)DayOfWeek.Saturday - (int)day.DayOfWeek + 7) % 7);
            var time = KickoffTimes[_context.Entropy.Next(KickoffTimes.Length)];

            // One pitch, matches in sporting order: a kickoff never precedes the end of the previous one.
            var kickoff = new DateTimeOffset(saturday + time, TimeSpan.Zero);
            if (kickoff < pitchFreeAt)
            {
                kickoff = pitchFreeAt;
            }

            pitchFreeAt = kickoff.AddMinutes(ScheduleGenerationLimits.DefaultMatchDurationMinutes);
            assignments.Add(new ScheduleAssignmentDto(matches[index].Value, kickoff, pitch));
        }

        if (assignments.Count > 0)
        {
            await _useCases.ApplyScheduleAsync(
                    RequireStage(),
                    assignments,
                    [.. assignments.Select(a => a.MatchId)],
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>
    /// Finishes the first <paramref name="count" /> unplayed matches of the primary stage
    /// (<c>FinishMatch</c>, deterministic scores).
    /// </summary>
    /// <param name="count">Matches to finish; capped at the unplayed count.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PlayAsync(int count, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var played = (await OrderedStageMatchesAsync(cancellationToken).ConfigureAwait(false))
            .Where(match => match.Match.Status != MatchStatus.Finished)
            .Take(count)
            .ToArray();
        var lastRound = played.Length > 0 ? played[^1].Round : 0;
        var sheets = 0;
        var knockout = IsCup(await RequireStageAsync(cancellationToken).ConfigureAwait(false));
        foreach (var (match, round) in played)
        {
            var matchId = match.Id;
            Tick(TimeSpan.FromHours(2));
            var (home, away) = ScoreGenerator.Create(_context.Entropy);
            if (knockout && home == away)
            {
                // A single-leg knockout tie needs a winner.
                home++;
            }

            if (_matchSheets && round == lastRound && sheets++ < SheetsPerPlay)
            {
                await FillMatchSheetAsync(matchId, home, away, cancellationToken).ConfigureAwait(false);
            }

            await _useCases.FinishMatchAsync(matchId, ResultGenerator.Played(home, away), cancellationToken)
                .ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>Plays a share of the primary stage matches (0–100 %).</summary>
    /// <param name="percent">Share of all stage matches to have finished.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PlayPercentAsync(int percent, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(percent);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(percent, 100);
        var total = (await StageMatchesAsync(cancellationToken).ConfigureAwait(false)).Count;
        var finished = total - (await UnplayedMatchIdsAsync(cancellationToken).ConfigureAwait(false)).Length;
        var target = total * percent / 100;
        return await PlayAsync(Math.Max(0, target - finished), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Completes the primary stage then the competition (normal completion).</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> CompleteAsync(CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromHours(1));
        await _useCases.CompleteStageAsync(RequireStage(), cancellationToken).ConfigureAwait(false);
        await _useCases.CompleteCompetitionAsync(Id, CompletionMode.Normal, cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Suspends the current stage only; the competition keeps running.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> SuspendStageAsync(CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromHours(1));
        await _useCases.SuspendStageAsync(RequireStage(), cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Suspends the primary stage then the competition.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> SuspendAsync(CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromHours(1));
        await _useCases.SuspendStageAsync(RequireStage(), cancellationToken).ConfigureAwait(false);
        await _useCases.SuspendCompetitionAsync(Id, cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Archives a completed competition.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> ArchiveAsync(CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromDays(1));
        await _useCases.ArchiveCompetitionAsync(Id, cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Applies <see cref="SeedProgress"/> to a started competition: prepared = 0 %, running = 50 %,
    /// finished = 100 % + completion.
    /// </summary>
    /// <param name="progress">Requested progress.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> ApplyProgressAsync(
        SeedProgress progress,
        CancellationToken cancellationToken = default) =>
        (await RequireStageAsync(cancellationToken).ConfigureAwait(false)).IsSwiss
            ? await ApplySwissProgressAsync(progress, cancellationToken).ConfigureAwait(false)
            : progress switch
            {
                SeedProgress.Prepared => this,
                SeedProgress.Running => await PlayPercentAsync(50, cancellationToken).ConfigureAwait(false),
                SeedProgress.Finished => await (await PlayPercentAsync(100, cancellationToken).ConfigureAwait(false))
                    .CompleteAsync(cancellationToken).ConfigureAwait(false),
                _ => throw new InvalidOperationException($"Unsupported seed progress '{progress}'.")
            };

    /// <summary>
    /// Every entry on a case → prepare → round 1 from the cases → start (round 1 unplayed).
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> StartSwissFromCasesAsync(CancellationToken cancellationToken = default)
    {
        await PlaceOnSwissCasesAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        await PrepareAsync(cancellationToken).ConfigureAwait(false);
        await MaterializeSwissRoundOneAsync(cancellationToken).ConfigureAwait(false);
        return await StartAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Engages Random draw rules on the current stage (<c>ReplaceStageDrawRules</c>).</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> UseRandomDrawRulesAsync(CancellationToken cancellationToken = default)
    {
        await _useCases.ReplaceStageDrawRulesAsync(RequireStage(), new DrawRules(DrawMode.Random), cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>Random draw rules with <paramref name="potCount" /> pots (<c>ReplaceStageDrawRules</c>).</summary>
    /// <param name="potCount">Number of pots.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> UsePotDrawRulesAsync(
        int potCount,
        CancellationToken cancellationToken = default) =>
        await UsePotDrawRulesAsync(potCount, null, cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Random draw rules with <paramref name="potCount" /> pots and optional constraints
    /// (<c>ReplaceStageDrawRules</c>).
    /// </summary>
    /// <param name="potCount">Number of pots.</param>
    /// <param name="constraints">Optional draw constraints (e.g. <c>MaxSameAssociationPerGroup</c>).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> UsePotDrawRulesAsync(
        int potCount,
        IReadOnlyList<DrawConstraint>? constraints,
        CancellationToken cancellationToken = default)
    {
        await _useCases.ReplaceStageDrawRulesAsync(
                RequireStage(),
                new DrawRules(DrawMode.Random, potRules: new PotRules(potCount), constraints: constraints),
                cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>Registers teams with the given display names (one <c>AddEntry</c> each).</summary>
    /// <param name="displayNames">Entry display names in registration order.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> AddNamedTeamsAsync(
        IReadOnlyList<string> displayNames,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(displayNames);
        foreach (var name in displayNames)
        {
            Tick(TimeSpan.FromMinutes(5));
            await _useCases.AddEntryAsync(Id, name, cancellationToken: cancellationToken).ConfigureAwait(false);
            var competition = await RequireCompetitionAsync(cancellationToken).ConfigureAwait(false);
            _registered.Add(competition.Entries.Select(entry => entry.Id).Except(_registered).Single());
        }

        return this;
    }

    /// <summary>
    /// Places the first <paramref name="count" /> active entries (registration order) on Swiss cases
    /// S1, S2… (<c>AssignEntryToSlot</c>); all of them when <paramref name="count" /> is null.
    /// </summary>
    /// <param name="count">Entries to place.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PlaceOnSwissCasesAsync(
        int? count = null,
        CancellationToken cancellationToken = default)
    {
        var stageId = RequireStage();
        var entryIds = await ActiveEntryIdsAsync(cancellationToken).ConfigureAwait(false);
        var placed = Math.Min(count ?? entryIds.Length, entryIds.Length);
        Tick(TimeSpan.FromMinutes(5));
        for (var index = 0; index < placed; index++)
        {
            await _useCases.AssignEntryToSlotAsync(
                    stageId,
                    SwissEntryRound.SlotKey(index + 1),
                    entryIds[index],
                    null,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>
    /// Creates Swiss round 1 matches from occupied cases (<c>MaterializeCupFromOccupiedSlots</c>):
    /// the given pairs only, or the whole round when <paramref name="pairNumbers" /> is empty.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <param name="pairNumbers">1-based pair numbers (P1, P2…).</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> MaterializeSwissRoundOneAsync(
        CancellationToken cancellationToken = default,
        params int[] pairNumbers)
    {
        ArgumentNullException.ThrowIfNull(pairNumbers);
        Tick(TimeSpan.FromMinutes(5));
        var pairKeys = pairNumbers.Length == 0 ? null : pairNumbers.Select(SwissEntryRound.PairKey).ToArray();
        await _useCases.MaterializeCupFromOccupiedSlotsAsync(
                RequireStage(),
                pairKeys,
                pairKeys is null,
                cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>Generates the next Swiss round (<c>GenerateNextRound</c>).</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> GenerateNextRoundAsync(CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromDays(2));
        await _useCases.GenerateNextRoundAsync(RequireStage(), cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Places active entries (registration order) by hand on the first <paramref name="pairCount" />
    /// entry-round pairs of the current knockout stage, A then B (<c>AssignEntryToSlot</c>).
    /// </summary>
    /// <param name="pairCount">Pairs to fill, in pair-key order.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PlaceOnPairsAsync(int pairCount, CancellationToken cancellationToken = default)
    {
        var stageId = RequireStage();
        var keys = await PairSlotKeysAsync(stageId, cancellationToken).ConfigureAwait(false);
        var entryIds = await ActiveEntryIdsAsync(cancellationToken).ConfigureAwait(false);
        var slots = keys.Take(pairCount).SelectMany(pair => new[] { pair.A, pair.B }).ToArray();
        Tick(TimeSpan.FromMinutes(5));
        for (var index = 0; index < slots.Length; index++)
        {
            await _useCases.AssignEntryToSlotAsync(stageId, slots[index], entryIds[index], null, cancellationToken)
                .ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>
    /// Materializes the matches of the first <paramref name="pairCount" /> entry-round pairs of the
    /// current (Ready) knockout stage only (<c>MaterializeCupFromOccupiedSlots</c>).
    /// </summary>
    /// <param name="pairCount">Pairs to materialize, in pair-key order.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> MaterializePairsAsync(int pairCount,
        CancellationToken cancellationToken = default)
    {
        var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        var firstRound = stage.BracketPairs.Min(pair => pair.RoundNumber);
        string[] pairKeys =
        [
            .. stage.BracketPairs
                .Where(pair => pair.RoundNumber == firstRound && !pair.IsThirdPlace)
                .Select(pair => pair.PairKey)
                .Order(StringComparer.Ordinal)
                .Take(pairCount)
        ];
        await _useCases.MaterializeCupFromOccupiedSlotsAsync(stage.Id, pairKeys, false, cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>Prepares the current stage only (<c>PrepareStage</c>), without materializing matches.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PrepareStageWithoutMatchesAsync(CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromHours(1));
        await _useCases.PrepareStageAsync(RequireStage(), cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Prepares the competition (<c>PrepareCompetition</c>).</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PrepareCompetitionAsync(CancellationToken cancellationToken = default)
    {
        await _useCases.PrepareCompetitionAsync(Id, cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Product Slot Draw on the current stage's places: Random draw rules, then the default inputs
    /// (partial when some places are already filled), generate, publish and apply.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> DrawPlacesAsync(CancellationToken cancellationToken = default)
    {
        await DrawSlotsAsync(RequireStage(), cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Top <paramref name="positionFrom" />–<paramref name="positionTo" /> of each group → destination population.</summary>
    /// <param name="destinationStageId">Destination stage.</param>
    /// <param name="positionFrom">First qualifying rank.</param>
    /// <param name="positionTo">Last qualifying rank.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public Task<CompetitionSeed> QualifyGroupsToPopulationAsync(
        StageId destinationStageId,
        int positionFrom,
        int positionTo,
        CancellationToken cancellationToken = default) =>
        ReplaceQualificationAsync(
            [QualificationIntent("qual-each", 1, positionFrom, positionTo, destinationStageId)],
            cancellationToken);

    /// <summary>
    /// Top ranks of each group, then the best teams ranked <paramref name="acrossGroupsPosition" /> across groups →
    /// destination population (<c>ReplaceStageQualificationRules</c>, EachGroup + AcrossGroups), e.g. the Euro's
    /// best thirds.
    /// </summary>
    /// <param name="destinationStageId">Destination stage whose population receives the qualifiers.</param>
    /// <param name="positionTo">Last qualifying rank of each group (from 1).</param>
    /// <param name="acrossGroupsPosition">Group rank compared across groups.</param>
    /// <param name="bestCount">How many of those qualify.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public Task<CompetitionSeed> QualifyGroupsAndBestRankedToPopulationAsync(
        StageId destinationStageId,
        int positionTo,
        int acrossGroupsPosition,
        int bestCount,
        CancellationToken cancellationToken = default) =>
        ReplaceQualificationAsync(
            [
                QualificationIntent("qual-each", 1, 1, positionTo, destinationStageId),
                QualificationIntent(
                    "qual-across",
                    2,
                    1,
                    bestCount,
                    destinationStageId,
                    sourceKind: QualificationIntentSourceKind.AcrossGroups,
                    acrossGroupsPosition: acrossGroupsPosition)
            ],
            cancellationToken);

    /// <summary>
    /// Top ranks of each group → destination places, auto placed (pair order, A then B) on apply.
    /// </summary>
    /// <param name="destinationStageId">Knockout destination stage.</param>
    /// <param name="positionFrom">First qualifying rank.</param>
    /// <param name="positionTo">Last qualifying rank.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> QualifyGroupsToPlacesAsync(
        StageId destinationStageId,
        int positionFrom,
        int positionTo,
        CancellationToken cancellationToken = default)
    {
        var keys = await PairSlotKeysAsync(destinationStageId, cancellationToken).ConfigureAwait(false);
        return await ReplaceQualificationAsync(
                [
                    QualificationIntent(
                        "qual-place",
                        1,
                        positionFrom,
                        positionTo,
                        destinationStageId,
                        [.. keys.SelectMany(pair => new[] { pair.A, pair.B })])
                ],
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Top ranks of each group → destination stage form (championship / Swiss composition).</summary>
    /// <param name="destinationStageId">Destination stage.</param>
    /// <param name="positionFrom">First qualifying rank.</param>
    /// <param name="positionTo">Last qualifying rank.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public Task<CompetitionSeed> QualifyGroupsToFormAsync(
        StageId destinationStageId,
        int positionFrom,
        int positionTo,
        CancellationToken cancellationToken = default) =>
        ReplaceQualificationAsync(
            [QualificationIntent("qual-form", 1, positionFrom, positionTo, destinationStageId, destinationForm: true)],
            cancellationToken);

    /// <summary>
    /// Hybrid: group winners auto placed on side A of each destination pair, runners-up to the
    /// population (left for a Slot Draw).
    /// </summary>
    /// <param name="destinationStageId">Knockout destination stage.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> QualifyGroupsHybridAsync(
        StageId destinationStageId,
        CancellationToken cancellationToken = default)
    {
        var keys = await PairSlotKeysAsync(destinationStageId, cancellationToken).ConfigureAwait(false);
        return await ReplaceQualificationAsync(
                [
                    QualificationIntent(
                        "qual-hybrid-p1-place",
                        1,
                        1,
                        1,
                        destinationStageId,
                        [.. keys.Select(pair => pair.A)]),
                    QualificationIntent("qual-hybrid-p2-pop", 2, 2, 2, destinationStageId)
                ],
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Overall ranks <paramref name="positionFrom" />–<paramref name="positionTo" /> of the current stage
    /// (single table) → the first places of the destination knockout stage, auto placed on apply.
    /// </summary>
    /// <param name="destinationStageId">Knockout destination stage.</param>
    /// <param name="positionFrom">First qualifying rank.</param>
    /// <param name="positionTo">Last qualifying rank.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> QualifyOverallToPlacesAsync(
        StageId destinationStageId,
        int positionFrom,
        int positionTo,
        CancellationToken cancellationToken = default)
    {
        var keys = await PairSlotKeysAsync(destinationStageId, cancellationToken).ConfigureAwait(false);
        string[] places = [.. keys.SelectMany(pair => new[] { pair.A, pair.B }).Take(positionTo - positionFrom + 1)];
        return await ReplaceQualificationAsync(
                [
                    QualificationIntent(
                        "qual-overall",
                        1,
                        positionFrom,
                        positionTo,
                        destinationStageId,
                        places,
                        sourceKind: QualificationIntentSourceKind.Overall)
                ],
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Finishes the next unplayed match of the current stage with an explicit score (<c>FinishMatch</c>).</summary>
    /// <param name="homeGoals">Home goals.</param>
    /// <param name="awayGoals">Away goals.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PlayScoreAsync(
        int homeGoals,
        int awayGoals,
        CancellationToken cancellationToken = default)
    {
        var matchId = (await UnplayedMatchIdsAsync(cancellationToken).ConfigureAwait(false))[0];
        Tick(TimeSpan.FromHours(2));
        await _useCases.FinishMatchAsync(matchId, ResultGenerator.Played(homeGoals, awayGoals), cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Places the entry registered at <paramref name="registrationIndex" /> on the place at
    /// <paramref name="placeIndex" /> (pair-key order, A then B) of the current knockout stage (<c>AssignEntryToSlot</c>).
    /// </summary>
    /// <param name="placeIndex">0-based place index.</param>
    /// <param name="registrationIndex">0-based registration order.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PlaceEntryAsync(
        int placeIndex,
        int registrationIndex,
        CancellationToken cancellationToken = default)
    {
        var stageId = RequireStage();
        var keys = await PairSlotKeysAsync(stageId, cancellationToken).ConfigureAwait(false);
        var place = keys.SelectMany(pair => new[] { pair.A, pair.B }).ElementAt(placeIndex);
        var entryId = (await ActiveEntryIdsAsync(cancellationToken).ConfigureAwait(false))[registrationIndex];
        Tick(TimeSpan.FromMinutes(5));
        await _useCases.AssignEntryToSlotAsync(stageId, place, entryId, null, cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Finishes the next unplayed match of the current stage 1–0, the home side's first declared member
    /// starting and scoring (<c>AddDeclaredParticipation</c>, <c>RecordGoal</c>, <c>FinishMatch</c>).
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PlayWithHomeGoalAsync(CancellationToken cancellationToken = default)
    {
        var matchId = (await UnplayedMatchIdsAsync(cancellationToken).ConfigureAwait(false))[0];
        var match = await _context.Matches.GetByIdReadOnlyAsync(matchId, cancellationToken).ConfigureAwait(false)
                    ?? throw new InvalidOperationException($"Match '{matchId}' not found.");
        var entries = await EntriesInRegistrationOrderAsync(cancellationToken).ConfigureAwait(false);
        var scorer = entries.Single(entry => entry.Id == match.HomeEntryId).DeclaredMembers[0].Id;
        Tick(TimeSpan.FromHours(1));
        await _useCases.AddDeclaredParticipationAsync(
                matchId,
                scorer,
                Side.Home,
                CompositionStatus.Starter,
                9,
                cancellationToken)
            .ConfigureAwait(false);
        await _useCases.RecordGoalAsync(matchId, scorer, Side.Home, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        Tick(TimeSpan.FromHours(2));
        await _useCases.FinishMatchAsync(matchId, ResultGenerator.Played(1, 0), cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Reverses the score of the finished match of the current stage that <paramref name="entryId" /> won (the first one
    /// in run-stable
    /// order) (<c>CorrectMatchResult</c>): downstream qualification occupants become stale.
    /// </summary>
    /// <param name="entryId">Entry whose match is corrected.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> ReverseResultOfAsync(EntryId entryId,
        CancellationToken cancellationToken = default)
    {
        var matches =
            (await OrderedStageMatchesAsync(cancellationToken).ConfigureAwait(false)).Select(row => row.Match);
        var match = matches.First(candidate => candidate.Status == MatchStatus.Finished
                                               && ((candidate.HomeEntryId == entryId &&
                                                    candidate.Result!.Score.HomeGoals >
                                                    candidate.Result.Score.AwayGoals)
                                                   || (candidate.AwayEntryId == entryId &&
                                                       candidate.Result!.Score.AwayGoals >
                                                       candidate.Result.Score.HomeGoals)));
        var score = match.Result!.Score;
        Tick(TimeSpan.FromHours(1));
        await _useCases.CorrectMatchResultAsync(
                match.Id,
                ResultGenerator.Played(score.AwayGoals, score.HomeGoals),
                cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Corrects the first finished match of the current stage that <paramref name="entryId" /> played to
    /// <paramref name="homeGoals" />–<paramref name="awayGoals" /> (<c>CorrectMatchResult</c>).
    /// </summary>
    /// <param name="entryId">Entry whose match is corrected.</param>
    /// <param name="homeGoals">Home goals.</param>
    /// <param name="awayGoals">Away goals.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> CorrectResultOfAsync(
        EntryId entryId,
        int homeGoals,
        int awayGoals,
        CancellationToken cancellationToken = default)
    {
        var matches =
            (await OrderedStageMatchesAsync(cancellationToken).ConfigureAwait(false)).Select(row => row.Match);
        var match = matches.First(candidate => candidate.Status == MatchStatus.Finished
                                               && (candidate.HomeEntryId == entryId ||
                                                   candidate.AwayEntryId == entryId));
        Tick(TimeSpan.FromHours(1));
        await _useCases
            .CorrectMatchResultAsync(match.Id, ResultGenerator.Played(homeGoals, awayGoals), cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>Entry on the place at <paramref name="placeIndex" /> (pair-key order) of a knockout stage.</summary>
    /// <param name="stageId">Knockout stage.</param>
    /// <param name="placeIndex">0-based place index.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The occupant.</returns>
    public async Task<EntryId> PlaceOccupantAsync(
        StageId stageId,
        int placeIndex,
        CancellationToken cancellationToken = default)
    {
        var keys = await PairSlotKeysAsync(stageId, cancellationToken).ConfigureAwait(false);
        var place = keys.SelectMany(pair => new[] { pair.A, pair.B }).ElementAt(placeIndex);
        var stage = await _context.Stages.GetByIdReadOnlyAsync(stageId, StageLoadProfile.Full, cancellationToken)
                        .ConfigureAwait(false)
                    ?? throw new InvalidOperationException($"Stage '{stageId}' not found.");
        return stage.FindSlot(place)?.EntryId ?? throw new InvalidOperationException($"Place '{place}' is empty.");
    }

    /// <summary>
    /// Winner of the group at <paramref name="groupIndex" /> (by name) of the current stage → the first place
    /// of the destination knockout stage.
    /// </summary>
    /// <param name="destinationStageId">Knockout destination stage.</param>
    /// <param name="groupIndex">0-based source group index.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> QualifyGroupWinnerToFirstPlaceAsync(
        StageId destinationStageId,
        int groupIndex,
        CancellationToken cancellationToken = default)
    {
        var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        var group = stage.Groups.OrderBy(candidate => candidate.Name, StringComparer.Ordinal).ElementAt(groupIndex);
        var keys = await PairSlotKeysAsync(destinationStageId, cancellationToken).ConfigureAwait(false);
        return await ReplaceQualificationAsync(
                [
                    QualificationIntent(
                        "qual-group-winner",
                        1,
                        1,
                        1,
                        destinationStageId,
                        [keys[0].A],
                        sourceKind: QualificationIntentSourceKind.SingleGroup,
                        groupId: group.Id.Value)
                ],
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Winner of each group of the current stage → a group of the destination stage: source group
    /// <c>i</c> (product group order) goes to the destination group at <paramref name="destinationGroupIndexes" />[i]
    /// (destination groups by name).
    /// </summary>
    /// <param name="destinationStageId">Groups destination stage.</param>
    /// <param name="destinationGroupIndexes">Destination group index per source group.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> QualifyGroupWinnersToGroupsAsync(
        StageId destinationStageId,
        IReadOnlyList<int> destinationGroupIndexes,
        CancellationToken cancellationToken = default)
    {
        var destination = await _context.Stages
                              .GetByIdReadOnlyAsync(destinationStageId, StageLoadProfile.Full, cancellationToken)
                              .ConfigureAwait(false)
                          ?? throw new InvalidOperationException($"Stage '{destinationStageId}' not found.");
        var groups = destination.Groups.OrderBy(group => group.Name, StringComparer.Ordinal)
            .Select(group => group.Id.Value).ToArray();
        Guid[] groupIds = [.. destinationGroupIndexes.Select(index => groups[index])];
        return await ReplaceQualificationAsync(
                [
                    QualificationIntent(
                        "qual-groups",
                        1,
                        1,
                        1,
                        destinationStageId,
                        destinationGroupIds: groupIds)
                ],
                cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Fills every empty first-round place of the current knockout stage by hand, with the active entries
    /// not already on one of its places, in registration order (<c>ReplaceStageManualEntries</c>,
    /// then <c>AssignEntryToSlot</c>).
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> FillEmptyPlacesAsync(CancellationToken cancellationToken = default)
    {
        var stage = await RequireStageAsync(cancellationToken).ConfigureAwait(false);
        var keys = await PairSlotKeysAsync(stage.Id, cancellationToken).ConfigureAwait(false);
        var placed = stage.Slots.Where(slot => slot.EntryId is not null).Select(slot => slot.EntryId!.Value)
            .ToHashSet();
        string[] empty =
            [.. keys.SelectMany(pair => new[] { pair.A, pair.B }).Where(key => stage.FindSlot(key)?.EntryId is null)];
        EntryId[] entries =
        [
            .. (await ActiveEntryIdsAsync(cancellationToken).ConfigureAwait(false)).Where(id => !placed.Contains(id))
            .Take(empty.Length)
        ];
        Tick(TimeSpan.FromMinutes(5));
        await _useCases.ReplaceStageManualEntriesAsync(stage.Id, entries, cancellationToken)
            .ConfigureAwait(false);
        for (var index = 0; index < entries.Length; index++)
        {
            await _useCases.AssignEntryToSlotAsync(stage.Id, empty[index], entries[index], null, cancellationToken)
                .ConfigureAwait(false);
        }

        return this;
    }

    /// <summary>
    /// Overall ranks of the current stage (single table) → the first place of each destination knockout
    /// stage, with an optional points threshold (<c>ReplaceStageQualificationIntents</c>).
    /// </summary>
    /// <param name="routes">Rank → destination stage, with its minimum points if any.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> QualifyOverallRanksAsync(
        IReadOnlyList<(int Rank, StageId Destination, int? MinimumPoints)> routes,
        CancellationToken cancellationToken = default)
    {
        var intents = new List<QualificationIntentSpec>();
        foreach (var (rank, destination, minimumPoints) in routes)
        {
            var keys = await PairSlotKeysAsync(destination, cancellationToken).ConfigureAwait(false);
            intents.Add(
                QualificationIntent(
                        $"qual-rank-{rank}",
                        intents.Count + 1,
                        rank,
                        rank,
                        destination,
                        [keys[0].A],
                        sourceKind: QualificationIntentSourceKind.Overall) with
                    {
                        MinimumPoints = minimumPoints
                    });
        }

        return await ReplaceQualificationAsync(intents, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Overall ranks <paramref name="positionFrom" />–<paramref name="positionTo" /> of the current stage →
    /// the destination stage's population (composition, no place).
    /// </summary>
    /// <param name="destinationStageId">Destination stage.</param>
    /// <param name="positionFrom">First qualifying rank.</param>
    /// <param name="positionTo">Last qualifying rank.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public Task<CompetitionSeed> QualifyOverallToPopulationAsync(
        StageId destinationStageId,
        int positionFrom,
        int positionTo,
        CancellationToken cancellationToken = default) =>
        ReplaceQualificationAsync(
            [
                QualificationIntent(
                    "qual-overall-population",
                    1,
                    positionFrom,
                    positionTo,
                    destinationStageId,
                    sourceKind: QualificationIntentSourceKind.Overall)
            ],
            cancellationToken);

    /// <summary>Applies the current stage's qualification from its standings (<c>ApplyQualification</c>).</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> ApplyQualificationAsync(CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromHours(1));
        await _useCases.ApplyQualificationAsync(RequireStage(), cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Same rule as the product's structure inference: rounds without Swiss settings.</summary>
    private static bool IsCup(Stage stage) => stage is { IsSwiss: false, Rounds.Count: > 0 };

    private StageId RequireStage() =>
        CurrentStageId ?? throw new InvalidOperationException("Call ConfigureAsync before stage steps.");

    private async Task<Stage> RequireStageAsync(CancellationToken cancellationToken)
    {
        var stageId = RequireStage();
        return await _context.Stages.GetByIdReadOnlyAsync(stageId, StageLoadProfile.Full, cancellationToken)
                   .ConfigureAwait(false)
               ?? throw new InvalidOperationException($"Stage '{stageId}' not found.");
    }

    /// <summary>
    /// Product Slot Draw on a cup stage: Random draw rules → create → generate → publish and apply.
    /// Reproducible because the seed's executor draws from a seeded random source.
    /// </summary>
    private async Task DrawSlotsAsync(StageId stageId, CancellationToken cancellationToken)
    {
        Tick(TimeSpan.FromMinutes(5));
        var stage = await _context.Stages.GetByIdReadOnlyAsync(stageId, StageLoadProfile.Full, cancellationToken)
            .ConfigureAwait(false);
        if (stage?.Regulation.DrawRules is null)
        {
            // Draw rules are a structure edit: only possible before the competition starts.
            await _useCases.ReplaceStageDrawRulesAsync(stageId, new DrawRules(DrawMode.Random), cancellationToken)
                .ConfigureAwait(false);
        }

        // Places already filled (auto placed qualification) stay out of the pool: partial draw.
        var intent = stage?.Slots.Any(slot => slot.EntryId is not null) == true
            ? DrawInputsIntent.Partial
            : DrawInputsIntent.Default;
        var draw = await _useCases
            .CreateDrawAsync(stageId, DrawResolutionKind.Slot, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var drawId = new DrawId(draw.DrawId);
        await _useCases.ConfigureDrawInputsAsync(stageId, drawId, intent, cancellationToken).ConfigureAwait(false);
        await _useCases.GenerateDrawAsync(stageId, drawId, cancellationToken).ConfigureAwait(false);
        await _useCases.PublishAndApplyDrawAsync(stageId, drawId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Swiss progress on a started stage (round 1 materialized): prepared = round 1 unplayed;
    /// running = round 1 played, round 2 generated and half played; finished = every planned round
    /// generated and played, then completion.
    /// </summary>
    private async Task<CompetitionSeed> ApplySwissProgressAsync(
        SeedProgress progress,
        CancellationToken cancellationToken)
    {
        var rounds = (await RequireStageAsync(cancellationToken).ConfigureAwait(false)).SwissSettings!.RoundCount;
        switch (progress)
        {
            case SeedProgress.Prepared:
                return this;
            case SeedProgress.Running:
                await PlayPercentAsync(100, cancellationToken).ConfigureAwait(false);
                await GenerateNextRoundAsync(cancellationToken).ConfigureAwait(false);
                var roundTwo = (await UnplayedMatchIdsAsync(cancellationToken).ConfigureAwait(false)).Length;
                return await PlayAsync(Math.Max(1, roundTwo / 2), cancellationToken).ConfigureAwait(false);
            case SeedProgress.Finished:
                await PlayPercentAsync(100, cancellationToken).ConfigureAwait(false);
                for (var round = 2; round <= rounds; round++)
                {
                    await GenerateNextRoundAsync(cancellationToken).ConfigureAwait(false);
                    await PlayPercentAsync(100, cancellationToken).ConfigureAwait(false);
                }

                return await CompleteAsync(cancellationToken).ConfigureAwait(false);
            default:
                throw new InvalidOperationException($"Unsupported seed progress '{progress}'.");
        }
    }

    private QualificationIntentSpec QualificationIntent(
        string key,
        int order,
        int positionFrom,
        int positionTo,
        StageId destinationStageId,
        IReadOnlyList<string>? destinationSlotKeys = null,
        bool destinationForm = false,
        QualificationIntentSourceKind sourceKind = QualificationIntentSourceKind.EachGroup,
        IReadOnlyList<Guid>? destinationGroupIds = null,
        Guid? groupId = null,
        int? acrossGroupsPosition = null) =>
        new(
            _context.Ids.Intent(key).Value,
            order,
            sourceKind,
            positionFrom,
            positionTo,
            destinationStageId.Value,
            groupId,
            acrossGroupsPosition,
            DestinationSlotKeys: destinationSlotKeys,
            DestinationGroupIds: destinationGroupIds,
            DestinationForm: destinationForm);

    private async Task<CompetitionSeed> ReplaceQualificationAsync(
        IReadOnlyList<QualificationIntentSpec> intents,
        CancellationToken cancellationToken)
    {
        Tick(TimeSpan.FromMinutes(5));
        await _useCases.ReplaceStageQualificationIntentsAsync(RequireStage(), intents, cancellationToken)
            .ConfigureAwait(false);
        return this;
    }

    /// <summary>Entry-round pairs of a knockout stage, in pair-key order.</summary>
    private async Task<(string A, string B)[]> PairSlotKeysAsync(StageId stageId, CancellationToken cancellationToken)
    {
        var stage = await _context.Stages.GetByIdReadOnlyAsync(stageId, StageLoadProfile.Full, cancellationToken)
                        .ConfigureAwait(false)
                    ?? throw new InvalidOperationException($"Stage '{stageId}' not found.");
        var firstRound = stage.BracketPairs.Min(pair => pair.RoundNumber);
        return
        [
            .. stage.BracketPairs
                .Where(pair => pair.RoundNumber == firstRound && !pair.IsThirdPlace)
                .OrderBy(pair => pair.PairKey, StringComparer.Ordinal)
                .Select(pair => (pair.SlotAKey, pair.SlotBKey))
        ];
    }

    private async Task<EntryId[]> AffectAsync(Range registrations, CancellationToken cancellationToken)
    {
        var entryIds = (await ActiveEntryIdsAsync(cancellationToken).ConfigureAwait(false))[registrations];
        Tick(TimeSpan.FromMinutes(5));
        await _useCases.ReplaceStageManualEntriesAsync(RequireStage(), entryIds, cancellationToken)
            .ConfigureAwait(false);
        return entryIds;
    }

    private void Tick(TimeSpan delta)
    {
        if (_context.Clock is { } clock)
        {
            clock.Advance(delta);
        }
    }

    /// <summary>Match sheet of a match about to finish <paramref name="homeGoals" />–<paramref name="awayGoals" />.</summary>
    private async Task FillMatchSheetAsync(
        MatchId matchId,
        int homeGoals,
        int awayGoals,
        CancellationToken cancellationToken)
    {
        var match = (await StageMatchesAsync(cancellationToken).ConfigureAwait(false))
            .Single(m => m.Id.Equals(matchId));
        var competition = await RequireCompetitionAsync(cancellationToken).ConfigureAwait(false);
        var sheet = new Dictionary<Side, (List<MemberId> Starters, List<MemberId> Bench)>();
        foreach (var (entryId, side) in new[] { (match.HomeEntryId, Side.Home), (match.AwayEntryId, Side.Away) })
        {
            var entry = competition.GetEntry(entryId!.Value);
            var players = entry.DeclaredMembers.Where(member => member.Role == DeclaredMemberRole.Player).ToList();
            _context.Entropy.Shuffle(players);
            var starters = new List<MemberId>();
            var bench = new List<MemberId>();
            foreach (var (player, index) in players.Take(SheetStarters + SheetBench)
                         .Select((player, index) => (player, index)))
            {
                var status = index < SheetStarters ? CompositionStatus.Starter : CompositionStatus.Bench;
                await _useCases.AddDeclaredParticipationAsync(
                        matchId,
                        player.Id,
                        side,
                        status,
                        SquadGenerator.ResolveJersey(entry, player),
                        cancellationToken)
                    .ConfigureAwait(false);
                (status == CompositionStatus.Starter ? starters : bench).Add(player.Id);
            }

            sheet[side] = (starters, bench);
        }

        // Substitutions are only recorded on a started match.
        await _useCases.StartMatchAsync(matchId, cancellationToken).ConfigureAwait(false);
        foreach (var (side, goals) in new[] { (Side.Home, homeGoals), (Side.Away, awayGoals) })
        {
            var credited = sheet[side].Starters;
            var opponents = sheet[side == Side.Home ? Side.Away : Side.Home].Starters;
            for (var goal = 0; goal < goals && credited.Count > 0; goal++)
            {
                if (opponents.Count > 0 && _context.Entropy.Chance(6))
                {
                    await _useCases.RecordGoalAsync(
                            matchId,
                            opponents[_context.Entropy.Next(opponents.Count)],
                            side,
                            cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    continue;
                }

                var scorer = credited[_context.Entropy.Next(credited.Count)];
                var others = credited.Where(id => !id.Equals(scorer)).ToList();
                MemberId? assister = others.Count > 0 && _context.Entropy.Chance(55)
                    ? others[_context.Entropy.Next(others.Count)]
                    : null;
                await _useCases.RecordGoalAsync(matchId, scorer, side, assister, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        var onPitch = sheet.Values.SelectMany(side => side.Starters).ToList();
        var yellows = _context.Entropy.NextInclusive(0, 4);
        var cards = Enumerable.Range(0, yellows).Select(_ => DisciplinaryType.Yellow)
            .Concat(_context.Entropy.Chance(12) ? [DisciplinaryType.Red] : [])
            .ToList();
        foreach (var card in cards)
        {
            await _useCases.RecordDisciplinaryEventAsync(
                    matchId,
                    onPitch[_context.Entropy.Next(onPitch.Count)],
                    card,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        foreach (var (side, (starters, bench)) in sheet)
        {
            var outs = starters.ToList();
            var ins = bench.ToList();
            _context.Entropy.Shuffle(outs);
            _context.Entropy.Shuffle(ins);
            var count = Math.Min(_context.Entropy.NextInclusive(0, 3), Math.Min(outs.Count, ins.Count));
            for (var index = 0; index < count; index++)
            {
                await _useCases.RecordSubstitutionAsync(matchId, outs[index], ins[index], side, cancellationToken)
                    .ConfigureAwait(false);
            }
        }
    }

    private async Task<Competition> RequireCompetitionAsync(CancellationToken cancellationToken) =>
        await _context.Competitions.GetByIdReadOnlyAsync(Id, cancellationToken).ConfigureAwait(false)
        ?? throw new InvalidOperationException($"Competition '{Id}' not found.");

    private async Task<IReadOnlyList<CompetitionEntry>> EntriesInRegistrationOrderAsync(
        CancellationToken cancellationToken)
    {
        var byId = (await RequireCompetitionAsync(cancellationToken).ConfigureAwait(false)).Entries
            .ToDictionary(entry => entry.Id);
        return [.. _registered.Select(id => byId[id])];
    }

    private async Task<EntryId[]> ActiveEntryIdsAsync(CancellationToken cancellationToken) =>
    [
        .. (await EntriesInRegistrationOrderAsync(cancellationToken).ConfigureAwait(false))
        .Where(entry => entry.Status == EntryStatus.Active)
        .Select(entry => entry.Id)
    ];

    private async Task<IReadOnlyList<Match>> MatchesOfStageAsync(StageId stageId, CancellationToken cancellationToken)
    {
        var byStage = await _context.Matches.ListByStageIdsReadOnlyAsync([stageId], cancellationToken)
            .ConfigureAwait(false);
        return byStage.TryGetValue(stageId, out var list) ? list : [];
    }

    private Task<IReadOnlyList<Match>> StageMatchesAsync(CancellationToken cancellationToken) =>
        MatchesOfStageAsync(RequireStage(), cancellationToken);

    private async Task<MatchId[]> UnplayedMatchIdsAsync(CancellationToken cancellationToken) =>
    [
        .. (await OrderedStageMatchesAsync(cancellationToken).ConfigureAwait(false))
        .Where(match => match.Match.Status != MatchStatus.Finished)
        .Select(match => match.Match.Id)
    ];

    /// <summary>
    /// Matches of the current stage in a run-stable order: matchday / round number, then home and away
    /// registration order. Neither the store's order (PostgreSQL returns rows unordered) nor product
    /// match ids (not ordered within a millisecond) are stable, so a seed that picks "the first" match uses this.
    /// Each match comes with its matchday / round number (1-based, <see cref="int.MaxValue"/> when outside any).
    /// </summary>
    private async Task<IReadOnlyList<(Match Match, int Round)>> OrderedStageMatchesAsync(
        CancellationToken cancellationToken)
    {
        var stageId = RequireStage();
        var stage = await _context.Stages.GetByIdReadOnlyAsync(stageId, StageLoadProfile.Full, cancellationToken)
                        .ConfigureAwait(false)
                    ?? throw new InvalidOperationException($"Stage '{stageId}' not found.");
        var slotOf = new Dictionary<MatchId, int>();
        var number = 0;
        foreach (var fixtures in stage.Matchdays.OrderBy(matchday => matchday.Number)
                     .Select(matchday => matchday.Fixtures)
                     .Concat(stage.Rounds.Select(round => round.Fixtures)))
        {
            number++;
            foreach (var matchId in fixtures.SelectMany(fixture => fixture.MatchIds))
            {
                slotOf.TryAdd(matchId, number);
            }
        }

        var registration = _registered.Select((id, index) => (id, index))
            .ToDictionary(pair => pair.id, pair => pair.index);

        return
        [
            .. (await StageMatchesAsync(cancellationToken).ConfigureAwait(false))
            .Select(match => (Match: match, Round: slotOf.GetValueOrDefault(match.Id, int.MaxValue)))
            .OrderBy(match => match.Round)
            .ThenBy(match => rank(match.Match.HomeEntryId))
            .ThenBy(match => rank(match.Match.AwayEntryId))
        ];

        int rank(EntryId? entryId) =>
            entryId is { } id && registration.TryGetValue(id, out var index) ? index : int.MaxValue;
    }
}

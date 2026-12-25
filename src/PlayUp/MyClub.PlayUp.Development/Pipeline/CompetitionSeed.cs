// -----------------------------------------------------------------------
// <copyright file="CompetitionSeed.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Pipeline;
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
public sealed partial class CompetitionSeed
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

    /// <summary>Makes <paramref name="stageId" /> the stage that stage-scoped steps act on.</summary>
    /// <param name="stageId">A stage of this competition.</param>
    /// <returns>This seed.</returns>
    public CompetitionSeed FocusStage(StageId stageId)
    {
        CurrentStageId = stageId;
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

    private void Tick(TimeSpan delta)
    {
        if (_context.Clock is { } clock)
        {
            clock.Advance(delta);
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

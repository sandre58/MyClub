// -----------------------------------------------------------------------
// <copyright file="CompetitionSeed.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Development.Generators;
using MyClub.PlayUp.Development.Runtime;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;

namespace MyClub.PlayUp.Development.Pipeline;

/// <summary>
/// Pipeline-first seed builder: every step is a product use case on <see cref="UseCaseExecutor"/>
/// (same locks, guards and commits as HTTP). A seeded state is therefore reachable from the UI.
/// </summary>
/// <remarks>
/// Each step commits on its own, like a user clicking through the app. Identities come from the
/// product (<c>Guid.CreateVersion7</c>), not from <see cref="DeterministicIdFactory"/>. Team names,
/// counts and the drawn score sequence are stable for a seed; fixtures are not, because the product
/// orders entries by id when materializing matches.
/// </remarks>
public sealed class CompetitionSeed
{
    private readonly ScenarioContext _context;
    private readonly UseCaseExecutor _useCases;
    private readonly List<EntryId> _registered = [];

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
            ?? throw new InvalidOperationException("ScenarioContext.UseCases is required for pipeline-first seeds.");
        var summary = await useCases.CreateCompetitionAsync(name, cancellationToken).ConfigureAwait(false);
        return new CompetitionSeed(context, useCases, new CompetitionId(summary.Id));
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
    /// (one <c>AddDeclaredMember</c> per member).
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

            foreach (var member in SquadGenerator.ForTeam(teamIndex, entry.DisplayName))
            {
                await _useCases.AddDeclaredMemberAsync(Id, entry.Id, member.DisplayName, member.Role, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        return this;
    }

    /// <summary>Withdraws (forfait) the entry registered at <paramref name="registrationIndex"/>.</summary>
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

    /// <summary>Registers <paramref name="count"/> generated teams (one <c>AddEntry</c> each).</summary>
    /// <param name="count">Number of teams.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> AddTeamsAsync(int count, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        for (var i = 0; i < count; i++)
        {
            Tick(TimeSpan.FromMinutes(5));
            await _useCases.AddEntryAsync(Id, TeamNameGenerator.Create(_registered.Count), cancellationToken: cancellationToken)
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
        return this;
    }

    /// <summary>
    /// Puts every Active entry in the primary stage Affectation, then spreads them over groups
    /// (round-robin in registration order) when the stage has groups.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> AssignAllEntriesAsync(CancellationToken cancellationToken = default)
    {
        var stageId = RequireStage();
        var entryIds = await ActiveEntryIdsAsync(cancellationToken).ConfigureAwait(false);
        Tick(TimeSpan.FromMinutes(5));
        await _useCases.ReplaceStageAffectationAuthoringAsync(stageId, entryIds, cancellationToken)
            .ConfigureAwait(false);

        var stage = await _context.Stages.GetByIdForUpdateAsync(stageId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Stage '{stageId}' not found after configure.");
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
    /// Prepare stage → materialize matches → prepare competition (Structure “Prêt”).
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PrepareAsync(CancellationToken cancellationToken = default)
    {
        var stageId = RequireStage();
        Tick(TimeSpan.FromHours(1));
        await _useCases.PrepareStageAsync(stageId, cancellationToken).ConfigureAwait(false);
        await _useCases.MaterializeMatchesAsync(stageId, cancellationToken).ConfigureAwait(false);
        await _useCases.PrepareCompetitionAsync(Id, cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>Starts the primary stage then the competition.</summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> StartAsync(CancellationToken cancellationToken = default)
    {
        Tick(TimeSpan.FromDays(1));
        await _useCases.StartStageAsync(RequireStage(), cancellationToken).ConfigureAwait(false);
        await _useCases.StartCompetitionAsync(Id, cancellationToken).ConfigureAwait(false);
        return this;
    }

    /// <summary>
    /// Finishes the first <paramref name="count"/> unplayed matches of the primary stage
    /// (<c>FinishMatch</c>, deterministic scores).
    /// </summary>
    /// <param name="count">Matches to finish; capped at the unplayed count.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>This seed.</returns>
    public async Task<CompetitionSeed> PlayAsync(int count, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var unplayed = await UnplayedMatchIdsAsync(cancellationToken).ConfigureAwait(false);
        foreach (var matchId in unplayed.Take(count))
        {
            Tick(TimeSpan.FromHours(2));
            var (home, away) = ScoreGenerator.Create(_context.Entropy);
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
        progress switch
        {
            SeedProgress.Prepared => this,
            SeedProgress.Running => await PlayPercentAsync(50, cancellationToken).ConfigureAwait(false),
            SeedProgress.Finished => await (await PlayPercentAsync(100, cancellationToken).ConfigureAwait(false))
                .CompleteAsync(cancellationToken).ConfigureAwait(false),
            _ => throw new InvalidOperationException($"Unsupported seed progress '{progress}'.")
        };

    private StageId RequireStage() =>
        PrimaryStageId ?? throw new InvalidOperationException("Call ConfigureAsync before stage steps.");

    private void Tick(TimeSpan delta)
    {
        if (_context.Clock is ControlledClock clock)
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

    private async Task<IReadOnlyList<Match>> StageMatchesAsync(CancellationToken cancellationToken)
    {
        var stageId = RequireStage();
        var byStage = await _context.Matches.ListByStageIdsReadOnlyAsync([stageId], cancellationToken)
            .ConfigureAwait(false);
        return byStage.TryGetValue(stageId, out var list) ? list : [];
    }

    /// <summary>
    /// Unplayed matches in a run-stable order: matchday / round number, then home and away
    /// registration order. Product match ids are not ordered within a millisecond, so they are not used.
    /// </summary>
    private async Task<MatchId[]> UnplayedMatchIdsAsync(CancellationToken cancellationToken)
    {
        var stageId = RequireStage();
        var stage = await _context.Stages.GetByIdForUpdateAsync(stageId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Stage '{stageId}' not found.");
        var slotOf = new Dictionary<MatchId, int>();
        var number = 0;
        foreach (var fixtures in stage.Matchdays.OrderBy(matchday => matchday.Number).Select(matchday => matchday.Fixtures)
                     .Concat(stage.Rounds.Select(round => round.Fixtures)))
        {
            number++;
            foreach (var matchId in fixtures.SelectMany(fixture => fixture.MatchIds))
            {
                slotOf.TryAdd(matchId, number);
            }
        }

        var registration = _registered.Select((id, index) => (id, index)).ToDictionary(pair => pair.id, pair => pair.index);
        int Rank(EntryId? entryId) =>
            entryId is { } id && registration.TryGetValue(id, out var index) ? index : int.MaxValue;

        return
        [
            .. (await StageMatchesAsync(cancellationToken).ConfigureAwait(false))
                .Where(match => match.Status != MatchStatus.Finished)
                .OrderBy(match => slotOf.GetValueOrDefault(match.Id, int.MaxValue))
                .ThenBy(match => Rank(match.HomeEntryId))
                .ThenBy(match => Rank(match.AwayEntryId))
                .Select(match => match.Id)
        ];
    }
}

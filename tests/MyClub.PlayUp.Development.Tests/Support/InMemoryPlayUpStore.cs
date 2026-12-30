// -----------------------------------------------------------------------
// <copyright file="InMemoryPlayUpStore.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.Media.Application.Abstractions;
using MyClub.Media.Domain;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Development.Tests.Support;

/// <summary>
/// Reference-keeping in-memory ports for running pipeline-first seeds without PostgreSQL.
/// Aggregates are shared instances (no copy, no tracking): enough to exercise Domain/Application
/// rules, not persistence mapping. Persistence stays covered by the Testcontainers suites.
/// </summary>
internal sealed class InMemoryPlayUpStore :
    ICompetitionRepository,
    IStageRepository,
    IStageScheduleRepository,
    IStageDrawsRepository,
    IStageStandingPenaltiesRepository,
    IMatchRepository,
    IUnitOfWork
{
    private readonly Dictionary<CompetitionId, Competition> _competitions = [];
    private readonly Dictionary<MatchId, Match> _matches = [];
    private readonly bool _reverseListOrder;
    private readonly Dictionary<StageId, Stage> _stages = [];
    private readonly Dictionary<StageId, StageSchedule> _schedules = [];
    private readonly Dictionary<StageId, StageDraws> _draws = [];
    private readonly Dictionary<StageId, StageStandingPenalties> _standingPenalties = [];
    private bool _stageOrMatchTracked;

    /// <summary>Initializes a new instance of the <see cref="InMemoryPlayUpStore"/> class.</summary>
    /// <param name="reverseListOrder">
    /// Returns match lists in reverse insertion order. PostgreSQL returns rows without a guaranteed order, so a seed
    /// that depends on the store's order passes in memory and diverges on the Host: this flag exposes it.
    /// </param>
    public InMemoryPlayUpStore(bool reverseListOrder = false) => _reverseListOrder = reverseListOrder;

    public IReadOnlyCollection<Competition> Competitions => _competitions.Values;

    public IReadOnlyCollection<Stage> AllStages => _stages.Values;

    public IReadOnlyCollection<StageSchedule> AllSchedules => _schedules.Values;

    public IReadOnlyDictionary<StageId, StageDraws> DrawsByStage => _draws;

    public IReadOnlyCollection<Match> Matches => _matches.Values;

    // ICompetitionRepository
    public Task DeleteAsync(Competition competition, CancellationToken cancellationToken = default)
    {
        foreach (var match in _matches.Values.Where(match => match.CompetitionId == competition.Id).ToList())
        {
            _matches.Remove(match.Id);
        }

        foreach (var stageId in competition.StageIds)
        {
            _stages.Remove(stageId);
            _schedules.Remove(stageId);
            _draws.Remove(stageId);
            _standingPenalties.Remove(stageId);
        }

        _competitions.Remove(competition.Id);
        return Task.CompletedTask;
    }

    public Task<Competition?> GetByIdForUpdateAsync(CompetitionId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_competitions.GetValueOrDefault(id));

    public Task<Competition?> GetByIdReadOnlyAsync(CompetitionId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_competitions.GetValueOrDefault(id));

    Task<CompetitionStatus?> ICompetitionRepository.GetStatusReadOnlyAsync(
        CompetitionId id,
        CancellationToken cancellationToken) =>
        Task.FromResult(_competitions.GetValueOrDefault(id)?.Status);

    public Task<DisciplinaryRules?> GetDisciplinaryRulesReadOnlyAsync(
        CompetitionId id,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(_competitions.GetValueOrDefault(id)?.Regulation.DisciplinaryRules);

    public Task<MatchSheetEntry?> GetMatchSheetEntryReadOnlyAsync(
        CompetitionId id,
        EntryId entryId,
        CancellationToken cancellationToken = default)
    {
        var entry = _competitions.GetValueOrDefault(id)?.Entries.FirstOrDefault(candidate => candidate.Id.Equals(entryId));
        return Task.FromResult(
            entry is null
                ? null
                : new MatchSheetEntry(
                    entry.Id,
                    entry.Status,
                    [.. entry.DeclaredMembers.Select(member => new MatchSheetEntryMember(member.Id, member.Role))]));
    }

    public Task<IReadOnlyList<Competition>> ListAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Competition>>([.. _competitions.Values]);

    public Task<IReadOnlyList<CompetitionListRow>> ListRowsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<CompetitionListRow>>(
        [
            .. _competitions.Values.Select(competition => new CompetitionListRow(
                competition.Id,
                competition.Name,
                competition.Status,
                competition.ShortName,
                competition.LogoMediaId,
                competition.ScheduledStart,
                competition.ScheduledEnd))
        ]);

    public Task<int> CountStagesReadOnlyAsync(CompetitionId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_stages.Values.Count(stage => stage.CompetitionId.Equals(id)));

    public void Add(Competition competition) => _competitions.Add(competition.Id, competition);

    // IMatchRepository
    public Task<CompetitionId?> GetCompetitionIdReadOnlyAsync(
        MatchId id,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<CompetitionId?>(_matches.TryGetValue(id, out var match) ? match.CompetitionId : null);

    public Task<Match?> GetByIdForUpdateAsync(MatchId id, CancellationToken cancellationToken = default) =>
        Track(_matches.GetValueOrDefault(id));

    public Task<Match?> GetByIdReadOnlyAsync(MatchId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_matches.GetValueOrDefault(id));

    public Task<IReadOnlyList<Match>> ListByStageForUpdateAsync(
        StageId stageId,
        CancellationToken cancellationToken = default) =>
        Track(MatchesOf(stageId));

    public Task<IReadOnlyDictionary<StageId, IReadOnlyList<Match>>> ListByStageIdsForUpdateAsync(
        IReadOnlyList<StageId> stageIds,
        CancellationToken cancellationToken = default) =>
        Track<IReadOnlyDictionary<StageId, IReadOnlyList<Match>>>(MatchesByStage(stageIds));

    public Task<IReadOnlyDictionary<StageId, IReadOnlyList<Match>>> ListByStageIdsReadOnlyAsync(
        IReadOnlyList<StageId> stageIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<StageId, IReadOnlyList<Match>>>(MatchesByStage(stageIds));

    public Task<IReadOnlyList<MatchSummaryRow>> ListSummaryRowsByStageReadOnlyAsync(
        StageId stageId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<MatchSummaryRow>>([.. MatchesOf(stageId).Select(ToSummaryRow)]);

    public Task<IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>> ListSummaryRowsByStageIdsReadOnlyAsync(
        IReadOnlyList<StageId> stageIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>>(
            stageIds.Distinct().ToDictionary(
                id => id,
                id => (IReadOnlyList<MatchSummaryRow>)[.. MatchesOf(id).Select(ToSummaryRow)]));

    public Task<IReadOnlyDictionary<StageId, IReadOnlyList<MatchAttentionSlice>>>
        ListAttentionSlicesByStageIdsReadOnlyAsync(
            IReadOnlyList<StageId> stageIds,
            CancellationToken cancellationToken = default) =>
        Task.FromResult(MatchAttentionSlice.FromMatchesByStage(MatchesByStage(stageIds)));

    public Task<IReadOnlyList<MatchSheetMemberRef>> ListSheetMemberRefsByCompetitionReadOnlyAsync(
        CompetitionId competitionId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<MatchSheetMemberRef>>([]);

    public void Add(Match match) => _matches.Add(match.Id, match);

    public void Remove(Match match) => _matches.Remove(match.Id);

    // IStageRepository
    Task<StageStatus?> IStageRepository.GetStatusReadOnlyAsync(StageId id, CancellationToken cancellationToken) =>
        Task.FromResult(_stages.GetValueOrDefault(id)?.Status);

    public Task<StageSchedule?> FindScheduleForUpdateAsync(StageId stageId, CancellationToken cancellationToken = default) =>
        Track(_schedules.GetValueOrDefault(stageId));

    public Task<IReadOnlyDictionary<StageId, StageSchedule>> GetSchedulesForUpdateAsync(
        IReadOnlyCollection<StageId> stageIds,
        CancellationToken cancellationToken = default)
    {
        _stageOrMatchTracked = true;
        return Task.FromResult<IReadOnlyDictionary<StageId, StageSchedule>>(
            stageIds.Distinct().Where(_schedules.ContainsKey).ToDictionary(id => id, id => _schedules[id]));
    }

    public Task<IReadOnlyDictionary<StageId, StageSchedule>> GetSchedulesReadOnlyAsync(
        IReadOnlyCollection<StageId> stageIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<StageId, StageSchedule>>(
            stageIds.Distinct().Where(_schedules.ContainsKey).ToDictionary(id => id, id => _schedules[id]));

    public void AddSchedule(StageSchedule schedule) => _schedules[schedule.Id] = schedule;

    public Task<StageDraws?> FindDrawsForUpdateAsync(StageId stageId, CancellationToken cancellationToken = default) =>
        Track(_draws.GetValueOrDefault(stageId));

    public Task<IReadOnlyDictionary<StageId, StageDraws>> GetDrawsForUpdateAsync(
        IReadOnlyCollection<StageId> stageIds,
        CancellationToken cancellationToken = default)
    {
        _stageOrMatchTracked = true;
        return Task.FromResult<IReadOnlyDictionary<StageId, StageDraws>>(
            stageIds.Distinct().Where(_draws.ContainsKey).ToDictionary(id => id, id => _draws[id]));
    }

    public Task<IReadOnlyDictionary<StageId, StageDraws>> GetDrawsReadOnlyAsync(
        IReadOnlyCollection<StageId> stageIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<StageId, StageDraws>>(
            stageIds.Distinct().Where(_draws.ContainsKey).ToDictionary(id => id, id => _draws[id]));

    public void AddDraws(StageDraws draws) => _draws[draws.Id] = draws;

    public Task<StageStandingPenalties?> FindStandingPenaltiesForUpdateAsync(
        StageId stageId,
        CancellationToken cancellationToken = default) =>
        Track(_standingPenalties.GetValueOrDefault(stageId));

    public Task<IReadOnlyDictionary<StageId, StageStandingPenalties>> GetStandingPenaltiesReadOnlyAsync(
        IReadOnlyCollection<StageId> stageIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<StageId, StageStandingPenalties>>(
            stageIds.Distinct().Where(_standingPenalties.ContainsKey).ToDictionary(id => id, id => _standingPenalties[id]));

    public void AddStandingPenalties(StageStandingPenalties penalties) => _standingPenalties[penalties.Id] = penalties;

    public Task<Stage?> GetByIdForUpdateAsync(StageId id, CancellationToken cancellationToken = default) =>
        Track(_stages.GetValueOrDefault(id));

    public Task<IReadOnlyList<Stage>> GetByIdsForUpdateAsync(
        IReadOnlyList<StageId> ids,
        CancellationToken cancellationToken = default) =>
        Track(Stages(ids));

    public Task<Stage?> GetByIdReadOnlyAsync(
        StageId id,
        StageLoadProfile profile,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(_stages.GetValueOrDefault(id));

    public Task<CompetitionId?> GetCompetitionIdReadOnlyAsync(
        StageId id,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<CompetitionId?>(_stages.TryGetValue(id, out var stage) ? stage.CompetitionId : null);

    public Task<IReadOnlyList<Stage>> GetByIdsReadOnlyAsync(
        IReadOnlyList<StageId> ids,
        StageLoadProfile profile,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Stages(ids));

    public Task<IReadOnlyList<Stage>> GetByIdsReadOnlyAsync(
        IReadOnlyList<StageId> ids,
        StageReadCapabilities capabilities,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Stages(ids));

    public Task<IReadOnlyList<StageSummaryRow>> ListSummariesReadOnlyAsync(
        IReadOnlyList<StageId> ids,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StageSummaryRow>>(
            [.. Stages(ids).Select(stage => new StageSummaryRow(stage.Id, stage.Name.Value, stage.Status))]);

    public void Add(Stage stage) => _stages.Add(stage.Id, stage);

    public void Remove(Stage stage) => _stages.Remove(stage.Id);

    // IUnitOfWork
    public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public void ClearTrackedChanges() => _stageOrMatchTracked = false;

    /// <summary>Same guard as PlayUpDbContext: a locked write must load its stages and matches inside the lock.</summary>
    public Task ExecuteExclusiveAsync(
        CompetitionId competitionId,
        Func<CancellationToken, Task> write,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(write);
        return _stageOrMatchTracked
            ? throw new InvalidOperationException(
                "An exclusive competition write must load its stage and matches inside the lock. A tracked stage or match is already present.")
            : write(cancellationToken);
    }

    private static MatchSummaryRow ToSummaryRow(Match match) =>
        new(match.Id, match.StageId, match.Status, match.HomeEntryId, match.AwayEntryId, match.Result);

    private IReadOnlyList<Stage> Stages(IReadOnlyList<StageId> ids) =>
        [.. ids.Where(_stages.ContainsKey).Select(id => _stages[id])];

    private IReadOnlyList<Match> MatchesOf(StageId stageId)
    {
        var matches = _matches.Values.Where(match => match.StageId.Equals(stageId));
        return [.. _reverseListOrder ? matches.Reverse() : matches];
    }

    private Dictionary<StageId, IReadOnlyList<Match>> MatchesByStage(IReadOnlyList<StageId> stageIds) =>
        stageIds.Distinct().ToDictionary(id => id, MatchesOf);

    /// <summary>Like EF, a for-update load stays tracked until the tracker is cleared.</summary>
    private Task<T> Track<T>(T loaded)
    {
        _stageOrMatchTracked = true;
        return Task.FromResult(loaded);
    }

    /// <summary>Media ports kept in memory: dataset templates import their logos through MediaService.</summary>
    internal sealed class InMemoryMedia : IMediaRepository, IMediaStorage, IMediaReferenceChecker
    {
        private readonly Dictionary<string, byte[]> _blobs = new(StringComparer.Ordinal);
        private readonly Dictionary<MediaId, MediaItem> _items = [];

        public Task<bool> ExistsAsync(Guid mediaId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.Keys.Any(id => id.Value == mediaId));

        public Task<MediaItem?> GetByIdAsync(MediaId id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.GetValueOrDefault(id));

        public Task<bool> ExistsAsync(MediaId id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.ContainsKey(id));

        public void Add(MediaItem media) => _items[media.Id] = media;

        public void Remove(MediaItem media) => _items.Remove(media.Id);

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public async Task Save(
            string storageKey,
            Stream content,
            CancellationToken cancellationToken = default)
        {
            await using var buffer = new MemoryStream();
            await content.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
            _blobs[storageKey] = buffer.ToArray();
        }

        public Task<Stream> OpenRead(string storageKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<Stream>(new MemoryStream(_blobs[storageKey], false));

        public Task<bool> Delete(string storageKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(_blobs.Remove(storageKey));
    }
}

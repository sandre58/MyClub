// -----------------------------------------------------------------------
// <copyright file="SwissRoundOneDrawQ2DematerializeTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class SwissRoundOneDrawQ2DematerializeTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero));
    private readonly RecordingMatchRepository _matches = new();

    [Fact]
    public void Remove_round_one_in_ready_cancels_published_swiss_draw()
    {
        var (competition, stage) = CreateReadySwiss();
        var draw = stage.Draws.Single(d => d.Kind == DrawResolutionKind.Swiss);
        var round1 = GenerateNextRound.Execute(competition, stage, [], _clock, [stage]);
        Track(round1.CreatedMatches);

        DematerializeSwissLastRound.Execute(
            competition,
            stage,
            _matches.AllTracked,
            _matches,
            _clock);

        stage.GetDraw(draw.Id).Status.Should().Be(DrawStatus.Cancelled);
        SwissRoundOneDrawSupport.TryGetPublishedSwissDraw(stage).Should().BeNull();
    }

    [Fact]
    public void After_round_one_removal_generate_requires_new_published_draw()
    {
        var (competition, stage) = CreateReadySwiss();
        var round1 = GenerateNextRound.Execute(competition, stage, [], _clock, [stage]);
        Track(round1.CreatedMatches);

        DematerializeSwissLastRound.Execute(
            competition,
            stage,
            _matches.AllTracked,
            _matches,
            _clock);

        var act = () => GenerateNextRound.Execute(competition, stage, [], _clock, [stage]);
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.SwissRoundOneDrawRequired);

        SwissRoundOneDrawTestSupport.CreatePublishRandomDraw(competition, stage, [stage], _clock, seed: 7);
        var again = GenerateNextRound.Execute(competition, stage, [], _clock, [stage]);
        again.RoundIndex.Should().Be(1);
        again.CreatedMatches.Should().HaveCount(2);
    }

    [Fact]
    public void Remove_round_one_clears_match_schedule_placements()
    {
        var (competition, stage) = CreateReadySwiss();
        var kickoff = _clock.UtcNow.AddDays(2);
        var resourceId = new ResourceId(Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"));
        var round1 = GenerateNextRound.Execute(competition, stage, [], _clock, [stage]);
        stage.ApplyMatchPlacements(
            [new MatchPlacement(round1.CreatedMatches[0].Id, kickoff, resourceId)],
            [round1.CreatedMatches[0].Id]);
        Track(round1.CreatedMatches);

        DematerializeSwissLastRound.Execute(
            competition,
            stage,
            _matches.AllTracked,
            _matches,
            _clock);

        stage.MatchPlacements.Should().BeEmpty();
    }

    private (Competition Competition, Stage Stage) CreateReadySwiss()
    {
        var competition = CreateCompetition.Execute("SwissQ2", _clock);
        for (var i = 0; i < 4; i++)
        {
            AddEntry.Execute(competition, $"T{i}", _clock);
        }

        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Swiss(3), _clock, []).Stage;
        stage.ReplaceAffectationAuthoring([.. competition.Entries.Select(e => e.Id)], _clock);
        ChampionshipSwissPhasePlaces.FillCompositionToPlacesCapacity(competition, stage, [stage], _clock);
        stage.Prepare(_clock);
        SwissRoundOneDrawTestSupport.CreatePublishRandomDraw(competition, stage, [stage], _clock);
        return (competition, stage);
    }

    private void Track(IReadOnlyList<Match> created)
    {
        foreach (var match in created)
        {
            _matches.Track(match);
        }
    }

    private sealed class RecordingMatchRepository : IMatchRepository
    {
        private readonly List<Match> _tracked = [];

        public IReadOnlyList<Match> AllTracked => _tracked;

        public void Track(Match match)
        {
            ArgumentNullException.ThrowIfNull(match);
            if (_tracked.All(candidate => !candidate.Id.Equals(match.Id)))
            {
                _tracked.Add(match);
            }
        }

        public Task<Match?> GetByIdForUpdateAsync(MatchId id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CompetitionId?> GetCompetitionIdReadOnlyAsync(MatchId id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Match>> GetByIdsForUpdateAsync(
            IReadOnlyList<MatchId> ids,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Match?> GetByIdReadOnlyAsync(MatchId id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Match>> ListByStageForUpdateAsync(
            StageId stageId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Match>>([.. _tracked.Where(match => match.StageId.Equals(stageId))]);

        public Task<IReadOnlyDictionary<StageId, IReadOnlyList<Match>>> ListByStageIdsForUpdateAsync(
            IReadOnlyList<StageId> stageIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<StageId, IReadOnlyList<Match>>> ListByStageIdsReadOnlyAsync(
            IReadOnlyList<StageId> stageIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<MatchSummaryRow>> ListSummaryRowsByStageReadOnlyAsync(
            StageId stageId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>> ListSummaryRowsByStageIdsReadOnlyAsync(
            IReadOnlyList<StageId> stageIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<StageId, IReadOnlyList<MatchAttentionSlice>>> ListAttentionSlicesByStageIdsReadOnlyAsync(
            IReadOnlyList<StageId> stageIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<MatchSheetMemberRef>> ListSheetMemberRefsByCompetitionReadOnlyAsync(
            CompetitionId competitionId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public void Add(Match match) => Track(match);

        public void Remove(Match match)
        {
            _tracked.RemoveAll(candidate => candidate.Id.Equals(match.Id));
        }
    }
}

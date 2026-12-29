// -----------------------------------------------------------------------
// <copyright file="DeleteEntryTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Competitions;

public sealed class DeleteEntryTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 9, 3, 10, 0, 0, TimeSpan.Zero));
    private readonly RecordingMatchRepository _matches = new();

    [Fact]
    public void DeleteEntry_without_matches_removes_the_row()
    {
        var competition = CreateCompetition.Execute("Cup", _clock);
        var entry = AddEntry.Execute(competition, "Alpha", _clock);

        DeleteEntry.Execute(
            competition,
            entry.Id,
            [],
            [],
            new Dictionary<StageId, StageSchedule>(),
            _matches,
            _clock);

        competition.Entries.Should().BeEmpty();
        _matches.Removed.Should().BeEmpty();
    }

    [Fact]
    public void DeleteEntry_on_Ready_returns_competition_to_Draft()
    {
        var competition = CreateReadyCompetition();
        var entry = competition.Entries[0];

        DeleteEntry.Execute(
            competition,
            entry.Id,
            [],
            [],
            new Dictionary<StageId, StageSchedule>(),
            _matches,
            _clock);

        competition.Status.Should().Be(CompetitionStatus.Draft);
        competition.Entries.Should().NotContain(candidate => candidate.Id.Equals(entry.Id));
    }

    [Fact]
    public void DeleteEntries_on_Ready_returns_competition_to_Draft()
    {
        var competition = CreateReadyCompetition();
        var first = competition.Entries[0];
        var second = competition.Entries[1];

        DeleteEntries.Execute(
            competition,
            [first.Id, second.Id],
            [],
            [],
            new Dictionary<StageId, StageSchedule>(),
            _matches,
            _clock);

        competition.Status.Should().Be(CompetitionStatus.Draft);
        competition.Entries.Should().BeEmpty();
    }

    [Fact]
    public void DeleteEntry_with_match_removes_match_then_entry()
    {
        var competition = CreateCompetition.Execute("Cup", _clock);
        var home = AddEntry.Execute(competition, "Alpha", _clock);
        var away = AddEntry.Execute(competition, "Beta", _clock);
        var match = Match.Create(competition.Id, StageId.New(), home.Id, away.Id, _clock);

        DeleteEntry.Execute(
            competition,
            home.Id,
            [],
            [match],
            new Dictionary<StageId, StageSchedule>(),
            _matches,
            _clock);

        competition.Entries.Should().ContainSingle(e => e.Id == away.Id);
        _matches.Removed.Should().ContainSingle().Which.Id.Should().Be(match.Id);
    }

    [Fact]
    public void DeleteEntries_deletes_all_and_cascades_matches()
    {
        var competition = CreateCompetition.Execute("Cup", _clock);
        var home = AddEntry.Execute(competition, "Alpha", _clock);
        var away = AddEntry.Execute(competition, "Beta", _clock);
        var match = Match.Create(competition.Id, StageId.New(), home.Id, away.Id, _clock);

        DeleteEntries.Execute(
            competition,
            [home.Id, away.Id],
            [],
            [match],
            new Dictionary<StageId, StageSchedule>(),
            _matches,
            _clock);

        competition.Entries.Should().BeEmpty();
        _matches.Removed.Should().ContainSingle().Which.Id.Should().Be(match.Id);
    }

    [Fact]
    public void DeleteEntry_of_a_team_composed_in_a_ready_cup_is_refused_before_any_write()
    {
        var competition = CreateCompetition.Execute("Coupe prête", _clock);
        var home = AddEntry.Execute(competition, "Alpha", _clock);
        var away = AddEntry.Execute(competition, "Beta", _clock);
        var stage = Stage.Create(
            competition.Id,
            new StageName("Tableau"),
            SampleRegulations.Standard(),
            _clock);
        competition.AddStage(stage.Id, _clock);
        stage.AddRound("Tour 1", _clock);
        stage.AddSlot("S1");
        stage.AddSlot("S2");
        stage.SeedEntryRoundBracketPairs();
        stage.ReplaceManualEntries([home.Id, away.Id], _clock);
        stage.AssignEntryToSlot("S1", home.Id, CompetitionInboundFeeds.For(stage, stage), _clock);
        stage.AssignEntryToSlot("S2", away.Id, CompetitionInboundFeeds.For(stage, stage), _clock);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["P1"],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        competition.Prepare(_clock);

        competition.Status.Should().Be(CompetitionStatus.Ready);
        stage.Status.Should().Be(StageStatus.Ready);
        stage.CompositionEntries.Should().Contain(entry => entry.EntryId.Equals(home.Id));
        var match = materialized.CreatedMatches.Should().ContainSingle().Subject;
        var fixture = stage.Rounds.SelectMany(round => round.Fixtures).Should().ContainSingle().Subject;
        fixture.MatchIds.Should().Contain(match.Id);
        var slotOccupant = stage.FindSlot("S1")!.EntryId;
        var entryCount = competition.Entries.Count;

        var act = () => DeleteEntry.Execute(
            competition,
            home.Id,
            [stage],
            materialized.CreatedMatches,
            new Dictionary<StageId, StageSchedule>(),
            _matches,
            _clock);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.StructureLocked);
        competition.Status.Should().Be(CompetitionStatus.Ready);
        competition.Entries.Should().HaveCount(entryCount);
        competition.Entries.Should().Contain(entry => entry.Id.Equals(home.Id));
        stage.Status.Should().Be(StageStatus.Ready);
        stage.CompositionEntries.Should().Contain(entry => entry.EntryId.Equals(home.Id));
        stage.FindSlot("S1")!.EntryId.Should().Be(slotOccupant);
        fixture.MatchIds.Should().Contain(match.Id);
        match.Status.Should().Be(MatchStatus.Scheduled);
        _matches.Removed.Should().BeEmpty();
    }

    [Fact]
    public void DeleteEntry_of_a_team_composed_in_a_ready_swiss_is_refused_before_any_write()
    {
        var (competition, stage, matches) = CreateReadySwiss(4);
        var home = matches[0].HomeEntryId!.Value;
        var slotOccupant = stage.Slots.Single(slot => slot.EntryId is { } id && id.Equals(home)).EntryId;
        var entryCount = competition.Entries.Count;

        var act = () => DeleteEntry.Execute(
            competition,
            home,
            [stage],
            matches,
            new Dictionary<StageId, StageSchedule>(),
            _matches,
            _clock);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.StructureLocked);
        competition.Entries.Should().HaveCount(entryCount);
        stage.FindSlot("S1")!.EntryId.Should().NotBeNull();
        stage.FindSlot("S1")!.EntryId.Should().Be(slotOccupant);
        stage.Matchdays.Should().ContainSingle();
        matches.Should().OnlyContain(match => match.Status == MatchStatus.Scheduled);
        _matches.Removed.Should().BeEmpty();
    }

    [Fact]
    public void DeleteEntry_of_the_swiss_bye_in_a_ready_phase_changes_nothing()
    {
        var (competition, stage, matches) = CreateReadySwiss(7);
        var bye = stage.SwissByeHistory.Should().ContainSingle().Subject;
        bye.RoundIndex.Should().Be(1);
        var entryCount = competition.Entries.Count;
        var matchCount = matches.Count;

        var act = () => DeleteEntry.Execute(
            competition,
            bye.EntryId,
            [stage],
            matches,
            new Dictionary<StageId, StageSchedule>(),
            _matches,
            _clock);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.StructureLocked);
        competition.Entries.Should().HaveCount(entryCount);
        stage.SwissByeHistory.Should().ContainSingle().Which.EntryId.Should().Be(bye.EntryId);
        stage.FindSlot("S7")!.EntryId.Should().Be(bye.EntryId);
        matches.Should().HaveCount(matchCount);
        _matches.Removed.Should().BeEmpty();
    }

    [Fact]
    public void DeleteEntry_on_a_ready_stage_is_refused_before_any_write()
    {
        var competition = CreateCompetition.Execute("Ready delete", _clock);
        var home = AddEntry.Execute(competition, "Alpha", _clock);
        var away = AddEntry.Execute(competition, "Beta", _clock);
        var configured = ConfigureStructure.Execute(competition, null, StructureIntent.Championship(), _clock, [], TestStageDraws.Empty);
        var stage = configured.Stage;
        stage.ReplaceManualEntries([home.Id, away.Id], _clock);
        stage.Prepare(_clock);
        var matchday = stage.Matchdays[0];
        var fixture = stage.AddFixture(matchday.Id, _clock);
        var match = Match.Create(competition.Id, stage.Id, home.Id, away.Id, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        competition.Prepare(_clock);

        competition.Status.Should().Be(CompetitionStatus.Ready);
        stage.Status.Should().Be(StageStatus.Ready);
        stage.Capabilities.CanRemoveMatchProduction.Should().BeTrue();
        var entryCount = competition.Entries.Count;

        var act = () => DeleteEntry.Execute(
            competition,
            home.Id,
            [stage],
            [match],
            new Dictionary<StageId, StageSchedule>(),
            _matches,
            _clock);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.StructureLocked);
        competition.Entries.Should().HaveCount(entryCount);
        fixture.MatchIds.Should().Contain(match.Id);
        _matches.Removed.Should().BeEmpty();
    }

    [Fact]
    public void Empty_lot_is_refused()
    {
        var competition = CreateCompetition.Execute("Cup", _clock);

        var act = () => DeleteEntries.Execute(
            competition,
            [],
            [],
            [],
            new Dictionary<StageId, StageSchedule>(),
            _matches,
            _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.EmptyEntryLot);
    }

    private Competition CreateReadyCompetition()
    {
        var competition = CreateCompetition.Execute("Ready delete", _clock);
        AddEntry.Execute(competition, "Alpha", _clock);
        AddEntry.Execute(competition, "Beta", _clock);
        competition.AddStage(StageId.New(), _clock);
        competition.Prepare(_clock);
        competition.Status.Should().Be(CompetitionStatus.Ready);
        return competition;
    }

    private (Competition Competition, Stage Stage, IReadOnlyList<Match> Matches) CreateReadySwiss(int teamCount)
    {
        var competition = CreateCompetition.Execute("Swiss delete", _clock);
        for (var i = 0; i < teamCount; i++)
        {
            AddEntry.Execute(competition, $"T{i}", _clock);
        }

        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(2, teamCount), competition.Regulation.EntryRules);
        competition.AddStage(stage.Id, _clock);
        ChampionshipSwissPhasePlaces.FillCompositionToPlacesCapacity(competition, stage, [stage], _clock);
        stage.Prepare(_clock);
        SwissCaseRoundOne.PlaceComposition(stage, [stage], _clock);
        var created = SwissCaseRoundOne.Materialize(competition, stage, stage.DrawsOf(), _clock, [stage]);
        competition.Prepare(_clock);
        return (competition, stage, created);
    }

    private sealed class RecordingMatchRepository : IMatchRepository
    {
        public List<Match> Removed { get; } = [];

        public Task<Match?> GetByIdForUpdateAsync(MatchId id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CompetitionId?> GetCompetitionIdReadOnlyAsync(MatchId id,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Match?> GetByIdReadOnlyAsync(MatchId id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Match>> ListByStageForUpdateAsync(
            StageId stageId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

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

        public Task<IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>>
            ListSummaryRowsByStageIdsReadOnlyAsync(
                IReadOnlyList<StageId> stageIds,
                CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<StageId, IReadOnlyList<MatchAttentionSlice>>>
            ListAttentionSlicesByStageIdsReadOnlyAsync(
                IReadOnlyList<StageId> stageIds,
                CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<MatchSheetMemberRef>> ListSheetMemberRefsByCompetitionReadOnlyAsync(
            CompetitionId competitionId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public void Add(Match match) => throw new NotSupportedException();

        public void Remove(Match match) => Removed.Add(match);
    }
}

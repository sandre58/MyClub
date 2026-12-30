// -----------------------------------------------------------------------
// <copyright file="GenerateNextRoundTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class GenerateNextRoundTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 26, 15, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Execute_round1_while_ready_requires_case_materialization()
    {
        var (competition, stage) = CreateReadySwiss(4, 3);

        var act = () => GenerateNextRound.Execute(competition, stage, [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.SwissRoundOneRequiresCaseMaterialization);
        stage.Matchdays.Should().BeEmpty();
        stage.Status.Should().Be(StageStatus.Ready);
    }

    [Fact]
    public void Execute_round1_while_running_requires_case_materialization()
    {
        var (competition, stage) = CreateReadySwiss(4, 3);

        var start = () => stage.Start(_clock, []);
        start.Should().Throw<DomainException>()
            .Which.Message.Should().Contain("S1");

        var act = () => GenerateNextRound.Execute(competition, stage, [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>());
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.SwissRoundOneRequiresCaseMaterialization);
        stage.Status.Should().Be(StageStatus.Ready);
    }

    [Fact]
    public void Execute_round2_after_finished_round1_is_progressive()
    {
        var (competition, stage, round1) = CreateRunningWithRoundOne(4, 3);
        FinishAll(round1);

        var allMatches = round1.ToList();
        var round2 = GenerateNextRound.Execute(competition, stage, allMatches, _clock, [stage], new Dictionary<StageId, StageStandingPenalties>());

        round2.RoundIndex.Should().Be(2);
        round2.CreatedMatches.Should().HaveCount(2);
        stage.Matchdays.Should().HaveCount(2);

        foreach (var match in round2.CreatedMatches)
        {
            allMatches.Should().NotContain(prior =>
                (prior.HomeEntryId.Equals(match.HomeEntryId) && prior.AwayEntryId.Equals(match.AwayEntryId))
                || (prior.HomeEntryId.Equals(match.AwayEntryId) && prior.AwayEntryId.Equals(match.HomeEntryId)));
        }
    }

    [Fact]
    public void Execute_rejects_when_previous_round_not_finished()
    {
        var (competition, stage, round1) = CreateRunningWithRoundOne(4, 3);
        var act = () => GenerateNextRound.Execute(competition, stage, round1, _clock, [stage], new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.SwissRoundGenerationFailure);
    }

    [Fact]
    public void Execute_odd_participants_records_bye_without_fixture()
    {
        var (competition, stage) = CreateReadySwiss(3, 2);
        SwissCaseRoundOne.PlaceComposition(stage, [stage], _clock);

        var created = SwissCaseRoundOne.Materialize(competition, stage, stage.DrawsOf(), _clock, [stage]);

        created.Should().ContainSingle();
        stage.SwissByeHistory.Should().ContainSingle()
            .Which.RoundIndex.Should().Be(1);
        stage.Matchdays[0].Fixtures.Should().ContainSingle();
        stage.Slots.Should()
            .Contain(slot => slot.SlotKey == "S3" && slot.EntryId.Equals(stage.SwissByeHistory[0].EntryId));
    }

    [Fact]
    public void Execute_odd_participants_never_gives_a_team_a_second_bye()
    {
        var (competition, stage, roundOne) = CreateRunningWithRoundOne(5, 3);
        var matches = roundOne.ToList();

        for (var round = 2; round <= 3; round++)
        {
            FinishAll([.. matches.Where(match => match.Status == MatchStatus.Scheduled)]);
            var created = GenerateNextRound.Execute(competition, stage, matches, _clock, [stage], new Dictionary<StageId, StageStandingPenalties>());
            matches.AddRange(created.CreatedMatches);
        }

        stage.SwissByeHistory.Select(bye => bye.RoundIndex).Should().Equal(1, 2, 3);
        stage.SwissByeHistory.Select(bye => bye.EntryId).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Execute_rejects_when_stage_not_running()
    {
        var competition = CreateCompetition.Execute("Swiss", _clock);
        AddEntry.Execute(competition, "A", _clock);
        AddEntry.Execute(competition, "B", _clock);
        var stage = Stage.Create(competition.Id, new StageName("S"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(2));
        competition.AddStage(stage.Id, _clock);
        stage.Prepare(_clock);

        var act = () => GenerateNextRound.Execute(competition, stage, [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.SwissRoundOneRequiresCaseMaterialization);
    }

    [Fact]
    public void Execute_rejects_when_not_swiss()
    {
        var competition = CreateCompetition.Execute("Champ", _clock);
        AddEntry.Execute(competition, "A", _clock);
        AddEntry.Execute(competition, "B", _clock);
        var configured = ConfigureStructure.Execute(competition, null, StructureIntent.Championship(), _clock, [], TestStageDraws.Empty);
        configured.Stage.Prepare(_clock);
        configured.Stage.Start(_clock, []);
        competition.Prepare(_clock);
        competition.Start(_clock);

        var act = () => GenerateNextRound.Execute(competition, configured.Stage, [], _clock, [configured.Stage], new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.SwissRoundGenerationFailure);
    }

    [Fact]
    public void Execute_rejects_when_all_rounds_already_generated()
    {
        var (competition, stage, first) = CreateRunningWithRoundOne(2, 1);
        FinishAll(first);

        var act = () => GenerateNextRound.Execute(competition, stage, first, _clock, [stage], new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.SwissRoundGenerationFailure);
    }

    [Fact]
    public void Domain_AddMatchday_allowed_while_swiss_running_and_used_by_uc()
    {
        var (competition, stage, round1) = CreateRunningWithRoundOne(4, 3);
        FinishAll(round1);
        GenerateNextRound.Execute(competition, stage, round1, _clock, [stage], new Dictionary<StageId, StageStandingPenalties>());
        stage.AddMatchday(3, _clock).Number.Should().Be(3);
        stage.Status.Should().Be(StageStatus.Running);
        stage.IsSwiss.Should().BeTrue();
        stage.Capabilities.CanProduceMatches.Should().BeTrue();
        stage.Capabilities.CanEditStructure.Should().BeFalse();
    }

    [Fact]
    public void Execute_round2_refuses_a_fed_swiss_whose_composition_exceeds_the_cases()
    {
        var competition = CreateCompetition.Execute("Fed", _clock);
        var entries = Enumerable.Range(0, 5).Select(i => AddEntry.Execute(competition, $"T{i}", _clock).Id).ToArray();
        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(3, 4), competition.Regulation.EntryRules);
        competition.AddStage(stage.Id, _clock);
        stage.ReplaceManualEntries([.. entries.Take(4)], _clock);
        stage.Prepare(_clock);
        competition.Prepare(_clock);
        SwissCaseRoundOne.PlaceComposition(stage, [stage], _clock);
        var roundOne = SwissCaseRoundOne.Materialize(competition, stage, stage.DrawsOf(), _clock, [stage]);
        stage.Start(_clock, MaterializedParticipantSnapshots.FromMatches(roundOne));
        competition.Start(_clock);
        FinishAll(roundOne);
        stage.AddResolvedPopulationEntry(entries[4], _clock, ResolutionProvenance.Unverified());

        var source = Stage.Create(competition.Id, new StageName("Groups"), SampleRegulations.Standard(), _clock);
        var group = source.AddGroup("A", _clock);
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.FromGroup(group.Id),
                    new QualificationSelection(SelectionMode.Top, 1),
                    PathDestination.ForForm(stage.Id))
            ]),
            _clock);

        var act = () => GenerateNextRound.Execute(competition, stage, roundOne, _clock, [source, stage], new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.SwissCompositionSlotMismatch);
        stage.Matchdays.Should().ContainSingle();
    }

    private (Competition Competition, Stage Stage) CreateReadySwiss(int participantCount, int roundCount)
    {
        var competition = CreateCompetition.Execute("Swiss", _clock);
        for (var i = 0; i < participantCount; i++)
        {
            AddEntry.Execute(competition, $"T{i}", _clock);
        }

        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(roundCount, participantCount), competition.Regulation.EntryRules);
        competition.AddStage(stage.Id, _clock);
        ChampionshipSwissPhasePlaces.FillCompositionToPlacesCapacity(competition, stage, [stage], _clock);
        stage.Prepare(_clock);
        competition.Prepare(_clock);
        return (competition, stage);
    }

    private (Competition Competition, Stage Stage, IReadOnlyList<Match> RoundOne) CreateRunningWithRoundOne(
        int participantCount,
        int roundCount)
    {
        var (competition, stage) = CreateReadySwiss(participantCount, roundCount);
        SwissCaseRoundOne.PlaceComposition(stage, [stage], _clock);
        var roundOne = SwissCaseRoundOne.Materialize(competition, stage, stage.DrawsOf(), _clock, [stage]);
        stage.Start(_clock, MaterializedParticipantSnapshots.FromMatches(roundOne));
        competition.Start(_clock);
        return (competition, stage, roundOne);
    }

    private void FinishAll(IReadOnlyList<Match> matches)
    {
        foreach (var match in matches)
        {
            match.Start(_clock);
            match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        }
    }
}

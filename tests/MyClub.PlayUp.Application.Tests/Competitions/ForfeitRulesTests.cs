// -----------------------------------------------------------------------
// <copyright file="ForfeitRulesTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Competitions;

public sealed class ForfeitRulesTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 29, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Stored_non_strict_scale_can_open_and_archive_the_competition()
    {
        var regulation = new Regulation(
            new EntryRules(2, 16),
            new MatchRules(new MatchDuration(45, 2, 15), new AdministrativeResultPolicy(0, 3)),
            StandingRules.Default);
        var competition = Competition.Create(new CompetitionName("Stored scale"), regulation, _clock);
        competition.AddEntry(TeamId.New(), "A", _clock);
        competition.AddEntry(TeamId.New(), "B", _clock);
        var stage = Stage.Create(competition.Id, new StageName("Main"), regulation, _clock);
        competition.AddStage(stage.Id, _clock);

        competition.Prepare(_clock);
        competition.Start(_clock);
        competition.Complete(CompletionMode.Administrative, _clock);
        competition.Archive(_clock);

        competition.Status.Should().Be(CompetitionStatus.Archived);
        competition.Regulation.MatchRules.AdministrativeResultPolicy.ForfeitWinnerGoals.Should().Be(0);
        stage.Regulation.MatchRules.AdministrativeResultPolicy.ForfeitLoserGoals.Should().Be(3);
    }

    [Fact]
    public void Cup_two_leg_accepted_scale_makes_the_withdrawn_first_leg_winner_lose_the_tie()
    {
        var ctx = CreateTwoLegCup(new AdministrativeResultPolicy(1, 0));
        ctx.First.Finish(new MatchResult(ResultType.Played, new Score(5, 0)), _clock);

        WithdrawEntry.Execute(ctx.Competition, ctx.Home.Id, [ctx.Stage], [ctx.First, ctx.Second], _clock);

        ctx.Second.Result!.Type.Should().Be(ResultType.Forfeit);
        ctx.Second.Result.Score.Should().Be(new Score(1, 0));
        var outcome = FixtureOutcomeResolver.Resolve(
            new TieFormat(TieFormat.TwoLegs, true),
            FixtureConfrontationSnapshotAssembler.Assemble(ctx.Fixture, [ctx.First, ctx.Second]));
        outcome.WinnerEntryId.Should().Be(ctx.Away.Id);
        outcome.LoserEntryId.Should().Be(ctx.Home.Id);
    }

    [Theory]
    [InlineData("Championship", ResultType.Forfeit)]
    [InlineData("Championship", ResultType.WalkOver)]
    [InlineData("Groups", ResultType.Forfeit)]
    [InlineData("Groups", ResultType.WalkOver)]
    [InlineData("Swiss", ResultType.Forfeit)]
    [InlineData("Swiss", ResultType.WalkOver)]
    [InlineData("Cup", ResultType.Forfeit)]
    [InlineData("Cup", ResultType.WalkOver)]
    public void Recorded_forfeit_stands_when_the_beneficiary_withdraws_and_the_other_side_is_active(
        string format,
        ResultType resultType)
    {
        var setup = CreateRunningFormat(format);
        var match = setup.Match;
        var atFault = match.HomeEntryId!.Value;
        var beneficiary = match.AwayEntryId!.Value;
        match.Finish(new MatchResult(resultType, new Score(0, 3)), _clock);

        WithdrawEntry.Execute(setup.Competition, beneficiary, setup.Stages, setup.Matches, _clock);

        match.Result!.Type.Should().Be(resultType);
        match.Result.Score.Should().Be(new Score(0, 3));
        setup.Competition.GetEntry(atFault).Status.Should().Be(EntryStatus.Active);
        if (setup.Stage.Regulation.StandingRules is { } rules)
        {
            var standing = CalculateStanding.Execute(
                setup.Participants,
                setup.Matches,
                rules,
                []);
            standing.Rows.Single(row => row.EntryId.Equals(beneficiary)).Points.Should().Be(3);
        }
    }

    [Fact]
    public void Recorded_forfeit_becomes_nil_nil_when_the_side_at_fault_withdraws_after_the_beneficiary()
    {
        var (competition, stage, home, away, match) = CreateRunningPair();
        match.Finish(new MatchResult(ResultType.Forfeit, new Score(0, 3)), _clock);

        WithdrawEntry.Execute(competition, away.Id, [stage], [match], _clock);
        match.Result!.Score.Should().Be(new Score(0, 3));

        WithdrawEntry.Execute(competition, home.Id, [stage], [match], _clock);

        match.Result!.Type.Should().Be(ResultType.Forfeit);
        match.Result.Score.Should().Be(new Score(0, 0));
    }

    [Fact]
    public void Automatic_forfeit_then_the_other_withdrawal_still_yields_nil_nil()
    {
        var (competition, stage, home, away, match) = CreateRunningPair();

        WithdrawEntry.Execute(competition, home.Id, [stage], [match], _clock);
        WithdrawEntry.Execute(competition, away.Id, [stage], [match], _clock);

        match.Result!.Score.Should().Be(new Score(0, 0));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Batch_withdrawal_after_a_recorded_forfeit_yields_nil_nil(bool homeFirst)
    {
        var (competition, stage, home, away, match) = CreateRunningPair();
        match.Finish(new MatchResult(ResultType.Forfeit, new Score(0, 3)), _clock);
        var order = homeFirst ? new[] { home.Id, away.Id } : [away.Id, home.Id];

        WithdrawEntries.Execute(competition, order, [stage], [match], _clock);

        match.Result!.Type.Should().Be(ResultType.Forfeit);
        match.Result.Score.Should().Be(new Score(0, 0));
    }

    [Theory]
    [InlineData("Championship")]
    [InlineData("Groups")]
    [InlineData("Swiss")]
    public void Double_forfeit_gives_each_side_zero_points_in_the_phase_standing(string format)
    {
        var setup = CreateRunningFormat(format);
        setup.Match.Finish(new MatchResult(ResultType.Forfeit, new Score(0, 0)), _clock);
        var rules = setup.Stage.Regulation.StandingRules!;

        var standing = CalculateStanding.Execute(setup.Participants, setup.Matches, rules, []);
        var home = standing.Rows.Single(row => row.EntryId.Equals(setup.Match.HomeEntryId!.Value));
        var away = standing.Rows.Single(row => row.EntryId.Equals(setup.Match.AwayEntryId!.Value));

        home.Points.Should().Be(0);
        away.Points.Should().Be(0);
        home.Losses.Should().Be(1);
        away.Losses.Should().Be(1);
        home.Draws.Should().Be(0);
        away.Draws.Should().Be(0);
    }

    [Fact]
    public void Cup_two_leg_recorded_first_leg_forfeit_then_beneficiary_withdrawal_leaves_the_tie_undecided()
    {
        var ctx = CreateTwoLegCup(new AdministrativeResultPolicy(3, 0));
        ctx.First.Finish(new MatchResult(ResultType.Forfeit, new Score(0, 3)), _clock);

        WithdrawEntry.Execute(ctx.Competition, ctx.Away.Id, [ctx.Stage], [ctx.First, ctx.Second], _clock);

        ctx.First.Result!.Score.Should().Be(new Score(0, 3));
        ctx.Second.Result!.Type.Should().Be(ResultType.Forfeit);
        var act = () => FixtureOutcomeResolver.Resolve(
            new TieFormat(TieFormat.TwoLegs, true),
            FixtureConfrontationSnapshotAssembler.Assemble(ctx.Fixture, [ctx.First, ctx.Second]));
        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeUndecided);
    }

    [Fact]
    public void Withdrawal_does_not_rewrite_a_forfeit_on_a_completed_groups_stage()
    {
        var competition = CreateCompetition.Execute("Completed groups", _clock);
        foreach (var index in Enumerable.Range(0, 4))
        {
            AddEntry.Execute(competition, $"T{index}", _clock);
        }

        var groups = AddCompetitionStage.Execute(competition, StructureIntent.Groups(2, 2), _clock, []);
        var next = AddCompetitionStage.Execute(competition, StructureIntent.Championship("Next"), _clock, [groups]);
        AssignGroups(groups, competition);
        StageMaterializationTestSupport.EnsureReadyForMaterialize(
            competition,
            groups,
            new[] { groups, next }.DrawsByStage(),
            [groups, next],
            _clock);
        next.Prepare(_clock);
        competition.Prepare(_clock);
        competition.Start(_clock);
        var groupMatches = MaterializeMatches.Execute(
            competition,
            groups,
            groups.DrawsOf(),
            [],
            _clock,
            [groups, next]).CreatedMatches;
        StartStageTestSupport.ExecuteForLoadedMatches(groups, _clock, groupMatches);

        var recorded = groupMatches[0];
        recorded.Finish(new MatchResult(ResultType.Forfeit, new Score(0, 3)), _clock);
        foreach (var match in groupMatches.Skip(1))
        {
            match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        }

        CompleteStage.Execute(groups, groupMatches, _clock, [groups, next], [], competition);
        groups.Status.Should().Be(StageStatus.Completed);

        var beneficiary = recorded.AwayEntryId!.Value;
        WithdrawEntry.Execute(competition, beneficiary, [groups, next], groupMatches, _clock);

        recorded.Result!.Type.Should().Be(ResultType.Forfeit);
        recorded.Result.Score.Should().Be(new Score(0, 3));
        var standing = CalculateStanding.Execute(
            groups.CompositionEntries.Select(entry => entry.EntryId).ToArray(),
            groupMatches,
            groups.Regulation.StandingRules!,
            []);
        standing.Rows.Single(row => row.EntryId.Equals(beneficiary)).Points.Should().Be(3);
    }

    private static void AssignGroups(Stage stage, Competition competition)
    {
        var entries = competition.Entries.OrderBy(entry => entry.Id.Value).ToArray();
        stage.AssignEntryToGroup(stage.Groups[0].Id, entries[0].Id);
        stage.AssignEntryToGroup(stage.Groups[0].Id, entries[1].Id);
        stage.AssignEntryToGroup(stage.Groups[1].Id, entries[2].Id);
        stage.AssignEntryToGroup(stage.Groups[1].Id, entries[3].Id);
    }

    private FormatSetup CreateRunningFormat(string format) =>
        format switch
        {
            "Championship" => CreateRunningChampionship(),
            "Groups" => CreateRunningGroups(),
            "Swiss" => CreateRunningSwiss(),
            "Cup" => CreateRunningCup(),
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, null)
        };

    private FormatSetup CreateRunningChampionship()
    {
        var situation = TestCompetition.Create("Championship forfeit", _clock)
            .WithTeams(4)
            .WithStructure(StructureIntent.Championship());
        var stage = situation.RequirePrimaryStage();
        StageMaterializationTestSupport.EnsureReadyForMaterialize(
            situation.Competition,
            stage,
            situation.DrawsByStage,
            situation.Stages,
            _clock);
        situation.PrepareCompetition();
        situation.StartCompetition();
        var matches = MaterializeMatches.Execute(
            situation.Competition,
            stage,
            stage.DrawsOf(),
            [],
            _clock,
            situation.Stages).CreatedMatches;
        StartStageTestSupport.ExecuteForLoadedMatches(stage, _clock, matches);
        return new FormatSetup(
            situation.Competition,
            stage,
            situation.Stages,
            matches,
            matches[0],
            stage.CompositionEntries.Select(entry => entry.EntryId).ToArray());
    }

    private FormatSetup CreateRunningGroups()
    {
        var situation = TestCompetition.Create("Groups forfeit", _clock)
            .WithTeams(4)
            .WithStructure(StructureIntent.Groups(2, 2));
        var stage = situation.RequirePrimaryStage();
        AssignGroups(stage, situation.Competition);
        StageMaterializationTestSupport.EnsureReadyForMaterialize(
            situation.Competition,
            stage,
            situation.DrawsByStage,
            situation.Stages,
            _clock);
        situation.PrepareCompetition();
        situation.StartCompetition();
        var matches = MaterializeMatches.Execute(
            situation.Competition,
            stage,
            stage.DrawsOf(),
            [],
            _clock,
            situation.Stages).CreatedMatches;
        StartStageTestSupport.ExecuteForLoadedMatches(stage, _clock, matches);
        return new FormatSetup(
            situation.Competition,
            stage,
            situation.Stages,
            matches,
            matches[0],
            stage.CompositionEntries.Select(entry => entry.EntryId).ToArray());
    }

    private FormatSetup CreateRunningSwiss()
    {
        var situation = TestCompetition.Create("Swiss forfeit", _clock)
            .WithTeams(4)
            .WithStructure(StructureIntent.Swiss(3, 4));
        var stage = situation.RequirePrimaryStage();
        situation.PreparePrimaryStage();
        var entries = stage.CompositionEntries.Select(entry => entry.EntryId).ToArray();
        var slots = stage.Slots.OrderBy(slot => slot.SlotKey, StringComparer.Ordinal).ToArray();
        for (var index = 0; index < entries.Length; index++)
        {
            stage.AssignEntryToSlot(
                slots[index].SlotKey,
                entries[index],
                CompetitionInboundFeeds.For(stage, stage),
                _clock);
        }

        var matches = MaterializeCupFromOccupiedSlots.Execute(
            situation.Competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            situation.Stages,
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true).CreatedMatches;
        situation.PrepareCompetition();
        situation.StartCompetition();
        StartStageTestSupport.ExecuteForLoadedMatches(stage, _clock, matches);
        return new FormatSetup(
            situation.Competition,
            stage,
            situation.Stages,
            matches,
            matches[0],
            entries);
    }

    private FormatSetup CreateRunningCup()
    {
        var competition = CreateCompetition.Execute("Cup forfeit", _clock);
        var home = AddEntry.Execute(competition, "Home", _clock);
        var away = AddEntry.Execute(competition, "Away", _clock);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Cup(2),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        stage.ReplaceManualEntries([home.Id, away.Id], _clock);
        stage.AssignEntryToSlot("S1", home.Id, CompetitionInboundFeeds.For(stage, stage), _clock);
        stage.AssignEntryToSlot("S2", away.Id, CompetitionInboundFeeds.For(stage, stage), _clock);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        var created = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        competition.Prepare(_clock);
        competition.Start(_clock);
        stage.Start(_clock, MaterializedParticipantSnapshots.FromMatches(created.CreatedMatches));
        return new FormatSetup(
            competition,
            stage,
            [stage],
            created.CreatedMatches,
            created.CreatedMatches[0],
            [home.Id, away.Id]);
    }

    private TwoLegCup CreateTwoLegCup(AdministrativeResultPolicy policy)
    {
        var regulation = new Regulation(
            new EntryRules(2, 16),
            new MatchRules(new MatchDuration(45, 2, 15), policy),
            StandingRules.Default);
        var competition = Competition.Create(new CompetitionName("Two-leg scale"), regulation, _clock);
        var home = competition.AddEntry(TeamId.New(), "Home", _clock);
        var away = competition.AddEntry(TeamId.New(), "Away", _clock);
        var stage = Stage.Create(competition.Id, new StageName("QF"), regulation, _clock);
        competition.AddStage(stage.Id, _clock);
        stage.AddRound("R1", new TieFormat(TieFormat.TwoLegs, true), _clock);
        var fixture = stage.AddFixture(stage.Rounds[0].Id, _clock);
        var first = Match.Create(competition.Id, stage.Id, home.Id, away.Id, _clock);
        var second = Match.Create(competition.Id, stage.Id, away.Id, home.Id, _clock);
        stage.AttachMatch(fixture.Id, first.Id, 1, _clock);
        stage.AttachMatch(fixture.Id, second.Id, 2, _clock);
        competition.Prepare(_clock);
        competition.Start(_clock);
        return new TwoLegCup(competition, stage, fixture, home, away, first, second);
    }

    private (
        Competition Competition,
        Stage Stage,
        CompetitionEntry Home,
        CompetitionEntry Away,
        Match Match) CreateRunningPair()
    {
        var competition = CreateCompetition.Execute("Pair forfeit", _clock);
        var home = AddEntry.Execute(competition, "Home", _clock);
        var away = AddEntry.Execute(competition, "Away", _clock);
        var stage = Stage.Create(competition.Id, new StageName("Main"), competition.Regulation, _clock);
        competition.AddStage(stage.Id, _clock);
        competition.Prepare(_clock);
        competition.Start(_clock);
        var match = Match.Create(competition.Id, stage.Id, home.Id, away.Id, _clock);
        return (competition, stage, home, away, match);
    }

    private sealed record FormatSetup(
        Competition Competition,
        Stage Stage,
        IReadOnlyList<Stage> Stages,
        IReadOnlyList<Match> Matches,
        Match Match,
        IReadOnlyList<EntryId> Participants);

    private sealed record TwoLegCup(
        Competition Competition,
        Stage Stage,
        Fixture Fixture,
        CompetitionEntry Home,
        CompetitionEntry Away,
        Match First,
        Match Second);
}

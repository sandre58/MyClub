// -----------------------------------------------------------------------
// <copyright file="StructureInboundArrivalTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;
using Match = MyClub.PlayUp.Domain.Matches.Match;

namespace MyClub.PlayUp.Application.Tests.Reads;

public sealed class StructureInboundArrivalTests
{
    private static readonly IReadOnlyDictionary<StageId, StageStandingPenalties> NoPenalties =
        new Dictionary<StageId, StageStandingPenalties>();

    private readonly FakeClock _clock = new(new DateTimeOffset(2027, 1, 1, 8, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData("Slot")]
    [InlineData("Group")]
    [InlineData("Form")]
    [InlineData("Population")]
    [InlineData("Swiss")]
    public void Expected_team_is_the_team_apply_writes(string kind)
    {
        var scenario = League(3, competition => [Destination(competition, "Next", kind)]);

        var before = Hub(scenario, 0);
        var arrival = before.InboundComposition!.Rules.Should().ContainSingle().Subject.Arrival;
        arrival.Should().NotBeNull();
        arrival!.EntryId.Should().Be(scenario.Entries[0].Value);
        arrival.DisplayName.Should().Be("T0");
        arrival.State.Should().Be(StructureInboundArrivalState.ToApply);

        var applied = Apply(scenario);

        applied.Should().ContainSingle().Which.EntryId.Value.Should().Be(arrival.EntryId);
        Hub(scenario, 0).InboundComposition!.Rules.Should().ContainSingle()
            .Which.Arrival.Should().BeNull();
    }

    [Fact]
    public void Expected_team_never_counts_as_a_resolved_seat()
    {
        var scenario = League(3, competition => [Destination(competition, "Next", "Slot")]);

        var hub = Hub(scenario, 0);

        hub.InboundComposition!.Rules.Should().ContainSingle().Which.Arrival.Should().NotBeNull();
        hub.InboundComposition.ResolvedCount.Should().Be(0);
        hub.InboundComposition.Rules[0].Seats.Should().OnlyContain(seat => seat.EntryId == null);
        hub.CompositionBandResolvedCount.Should().Be(0);
    }

    [Fact]
    public void No_team_is_announced_while_a_planned_match_is_missing()
    {
        var scenario = League(4, competition => [Destination(competition, "Next", "Slot")], playedPairs: 5);

        var inbound = Hub(scenario, 0).InboundComposition!;

        inbound.Rules.Should().OnlyContain(rule => rule.Arrival == null);
        inbound.Sources.Should().ContainSingle().Which.Should().Be(
            new StructureInboundSourceProgressDto(scenario.Source.Id.Value, 5, 6));
    }

    [Fact]
    public void Progress_is_known_before_the_first_match()
    {
        var scenario = League(4, competition => [Destination(competition, "Next", "Slot")], playedPairs: 0);

        var hub = Hub(scenario, 0);

        hub.BlockedInboundSources.Should().BeNullOrEmpty();
        hub.InboundComposition!.Sources.Should().ContainSingle().Which.Should().Be(
            new StructureInboundSourceProgressDto(scenario.Source.Id.Value, 0, 6));
    }

    [Fact]
    public void Open_match_hides_the_team_and_cancelled_match_counts_as_finished()
    {
        var scenario = League(3, competition => [Destination(competition, "Next", "Slot")], playedPairs: 2);
        var last = Match.Create(
            scenario.Competition.Id,
            scenario.Source.Id,
            scenario.Entries[1],
            scenario.Entries[2],
            _clock);
        scenario.Matches.Add(last);

        var open = Hub(scenario, 0).InboundComposition!;
        open.Rules.Should().OnlyContain(rule => rule.Arrival == null);
        open.Sources.Should().ContainSingle().Which.FinishedMatches.Should().Be(2);

        last.Cancel(_clock);

        var cancelled = Hub(scenario, 0).InboundComposition!;
        cancelled.Rules.Should().ContainSingle().Which.Arrival.Should().NotBeNull();
        cancelled.Sources.Should().ContainSingle().Which.FinishedMatches.Should().Be(3);
    }

    [Fact]
    public void Missing_swiss_rounds_count_as_planned_matches()
    {
        var competition = CreateCompetition.Execute("Swiss source", _clock);
        var entries = AddTeams(competition, 4);
        var swiss = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        swiss.SetSwissSettings(new SwissSettings(3, 4), competition.Regulation.EntryRules);
        competition.AddStage(swiss.Id, _clock);
        swiss.ReplaceManualEntries(entries, _clock);
        var next = Destination(competition, "Next", "Population");
        swiss.ReplaceQualificationRules(new QualificationRules([Path(1, next, "Population")]), _clock);
        Start(competition);
        var scenario = new Scenario(competition, swiss, [next], entries, []);

        Hub(scenario, 0).InboundComposition!.Sources.Should().ContainSingle().Which.Should().Be(
            new StructureInboundSourceProgressDto(swiss.Id.Value, 0, 6));
    }

    [Fact]
    public void Block_in_another_phase_keeps_the_team_visible_but_not_ready()
    {
        var scenario = League(
            3,
            competition =>
            [
                Destination(competition, "Open", "Slot"),
                Destination(competition, "Busy", "Slot")
            ]);
        var busy = scenario.Destinations[1];
        busy.AddResolvedPopulationEntry(scenario.Entries[2], _clock, ResolutionProvenance.Unverified());
        busy.AssignEntryToSlot("S1", scenario.Entries[2], CompetitionInboundFeeds.For(busy, busy), _clock);

        var hub = Hub(scenario, 0);

        hub.ApplicableQualificationSources.Should().BeNullOrEmpty();
        hub.InboundComposition!.Rules.Should().ContainSingle().Which.Arrival!.State
            .Should().Be(StructureInboundArrivalState.Blocked);
        var reason = hub.BlockedInboundSources.Should().ContainSingle()
            .Which.Reasons.Should().ContainSingle().Subject;
        reason.BlockedStageId.Should().Be(busy.Id.Value);
        reason.FeedKeys.Should().Equal($"q-{scenario.Source.Id.Value}-2");

        var busyHub = Hub(scenario, 1);
        busyHub.BlockedInboundSources!.Single().Reasons.Single().FeedKeys
            .Should().Equal(busyHub.InboundComposition!.Rules.Single().FeedKey);
    }

    [Fact]
    public void Two_teams_for_the_last_group_place_are_not_offered()
    {
        var scenario = League(
            3,
            competition =>
            {
                var groups = Stage.Create(
                    competition.Id,
                    new StageName("Poules"),
                    SampleRegulations.Standard(),
                    _clock);
                groups.AddGroup("A", 2, _clock);
                groups.AddMatchday(1, _clock);
                competition.AddStage(groups.Id, _clock);
                var held = AddEntry.Execute(competition, "Held", _clock).Id;
                groups.AddResolvedPopulationEntry(held, _clock, ResolutionProvenance.Unverified());
                groups.AssignEntryToGroup(groups.Groups[0].Id, held);
                return [groups, groups];
            });
        var hub = Hub(scenario, 0);

        hub.ApplicableQualificationSources.Should().BeNullOrEmpty();
        hub.BlockedInboundSources.Should().ContainSingle()
            .Which.Reasons.Should().ContainSingle()
            .Which.Code.Should().Be(BlockedInboundCodes.GroupFull);
        var apply = () => Apply(scenario);
        apply.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.GroupFull);
    }

    [Fact]
    public void Two_winners_for_the_last_group_place_are_offered_one_by_one()
    {
        var competition = CreateCompetition.Execute("Two winners", _clock);
        var entries = AddTeams(competition, 5);
        var source = Stage.Create(competition.Id, new StageName("Semi-finals"), SampleRegulations.Standard(), _clock);
        source.AddRound("First round", _clock);
        string[] slots = ["A1", "B1", "A2", "B2"];
        foreach (var slot in slots)
        {
            source.AddSlot(slot);
        }

        competition.AddStage(source.Id, _clock);
        source.ReplaceBracketPairs([new BracketPair("P1", "A1", "B1"), new BracketPair("P2", "A2", "B2")]);
        var groups = Stage.Create(competition.Id, new StageName("Poules"), SampleRegulations.Standard(), _clock);
        groups.AddGroup("A", 2, _clock);
        groups.AddMatchday(1, _clock);
        competition.AddStage(groups.Id, _clock);
        var groupId = groups.Groups[0].Id;
        groups.AddResolvedPopulationEntry(entries[4], _clock, ResolutionProvenance.Unverified());
        groups.AssignEntryToGroup(groupId, entries[4]);
        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath("P1", ProgressionOutcome.Winner, PathDestination.ForGroup(groups.Id, groupId)),
                new ProgressionPath("P2", ProgressionOutcome.Winner, PathDestination.ForGroup(groups.Id, groupId))
            ]),
            _clock,
            [source, groups]);
        var matches = new List<Match>();
        for (var pair = 0; pair < 2; pair++)
        {
            var (home, away) = (entries[pair * 2], entries[(pair * 2) + 1]);
            source.ApplyResolvedEntry(slots[pair * 2], home, _clock, ResolutionProvenance.Unverified());
            source.ApplyResolvedEntry(slots[(pair * 2) + 1], away, _clock, ResolutionProvenance.Unverified());
            var fixture = source.AddFixture(
                source.Rounds[0].Id,
                _clock,
                slots[pair * 2],
                slots[(pair * 2) + 1],
                $"P{pair + 1}");
            var match = Match.Create(competition.Id, source.Id, home, away, _clock);
            source.AttachMatch(fixture.Id, match.Id, 1, _clock);
            matches.Add(Finish(match));
        }

        Start(competition);
        var scenario = new Scenario(competition, source, [groups], entries, matches);

        var hub = Hub(scenario, 0);

        var offered = hub.ApplicableProgressionSources.Should().ContainSingle()
            .Which.FixtureIds.Should().ContainSingle().Subject;
        hub.InboundComposition!.Rules.Select(rule => rule.Arrival!.State).Should().BeEquivalentTo(
            [StructureInboundArrivalState.ToApply, StructureInboundArrivalState.Blocked]);
        hub.BlockedInboundSources.Should().ContainSingle()
            .Which.Reasons.Should().ContainSingle()
            .Which.Code.Should().Be(BlockedInboundCodes.GroupFull);
        ApplyProgressionOutcome.Execute(
                source,
                new FixtureId(offered),
                [matches[0]],
                scenario.Stages,
                _clock)
            .Should().ContainSingle();
    }

    [Fact]
    public void Swiss_block_does_not_announce_the_teams_already_applied()
    {
        var scenario = League(
            3,
            competition =>
            [
                Destination(competition, "Cup", "Slot"),
                Destination(competition, "Swiss", "Swiss")
            ]);
        Apply(scenario);
        var swiss = scenario.Destinations[1];
        swiss.AssignEntryToSlot(
            swiss.Slots[0].SlotKey,
            scenario.Entries[1],
            CompetitionInboundFeeds.For(swiss, scenario.Stages),
            _clock);
        scenario.Matches[2].CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 2)), _clock);

        var hub = Hub(scenario, 1);
        hub.ApplicableQualificationSources.Should().BeNullOrEmpty();
        hub.BlockedInboundSources.Should().ContainSingle()
            .Which.Reasons.Should().ContainSingle()
            .Which.Code.Should().Be(BlockedInboundCodes.SwissPreviousTeamOccupiesSlot);
        hub.InboundComposition!.Rules.Should().ContainSingle()
            .Which.Arrival!.EntryId.Should().Be(scenario.Entries[2].Value);

        var cup = Hub(scenario, 0);
        cup.InboundComposition!.Rules.Should().ContainSingle().Which.Arrival.Should().BeNull();
        cup.BlockedInboundSources.Should().BeNullOrEmpty();
    }

    [Fact]
    public void Withdrawn_winner_is_announced_because_apply_keeps_its_place()
    {
        var (scenario, fixture) = Cup();
        scenario.Competition.WithdrawEntry(scenario.Entries[0], _clock);

        var arrival = Hub(scenario, 0).InboundComposition!.Rules.Should().ContainSingle().Subject.Arrival;
        arrival!.EntryId.Should().Be(scenario.Entries[0].Value);

        var applied = ApplyProgressionOutcome.Execute(
            scenario.Source,
            fixture.Id,
            scenario.Matches,
            scenario.Stages,
            _clock);
        applied.Should().ContainSingle().Which.EntryId.Value.Should().Be(arrival.EntryId);
    }

    [Fact]
    public void Withdrawn_team_is_not_announced_by_a_qualification()
    {
        var scenario = League(3, competition => [Destination(competition, "Next", "Slot")]);
        WithdrawEntry.Execute(
            scenario.Competition,
            scenario.Entries[0],
            scenario.Stages,
            scenario.Matches,
            _clock);

        Hub(scenario, 0).InboundComposition!.Rules.Should().ContainSingle()
            .Which.Arrival!.EntryId.Should().Be(scenario.Entries[1].Value);
    }

    [Fact]
    public void Team_applied_before_its_withdrawal_is_not_announced_again()
    {
        var scenario = League(3, competition => [Destination(competition, "Next", "Slot")]);
        Apply(scenario);
        WithdrawEntry.Execute(
            scenario.Competition,
            scenario.Entries[0],
            scenario.Stages,
            scenario.Matches,
            _clock);

        Hub(scenario, 0).InboundComposition!.Rules.Should().ContainSingle()
            .Which.Arrival.Should().BeNull();
    }

    [Fact]
    public void Completed_destination_announces_nothing()
    {
        var scenario = League(3, competition => [Destination(competition, "Next", "Population")]);
        var destination = scenario.Destinations[0];
        destination.Prepare(_clock);
        destination.Start(_clock, []);
        destination.Complete(_clock);

        var inbound = Hub(scenario, 0).InboundComposition!;

        inbound.Rules.Should().OnlyContain(rule => rule.Arrival == null);
        inbound.Sources.Should().BeNull();
    }

    private static QualificationPath Path(int order, Stage destination, string kind) =>
        new(
            order,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, order),
            kind switch
            {
                "Slot" => PathDestination.ForSlot(destination.Id, "S1"),
                "Group" => PathDestination.ForGroup(destination.Id, destination.Groups[0].Id),
                "Form" or "Swiss" => PathDestination.ForForm(destination.Id),
                _ => PathDestination.ForPopulation(destination.Id)
            });

    private static string KindOf(Stage destination) =>
        destination switch
        {
            { IsSwiss: true } => "Swiss",
            { Slots.Count: > 0 } => "Slot",
            { Groups.Count: > 0 } => "Group",
            { Name.Value: "Form" } => "Form",
            _ => "Population"
        };

    private static IReadOnlyList<MatchSummaryRow> Rows(Scenario scenario, Stage stage) =>
    [
        .. scenario.Matches
            .Where(match => match.StageId.Equals(stage.Id))
            .Select(match => new MatchSummaryRow(
                match.Id,
                match.StageId,
                match.Status,
                match.HomeEntryId,
                match.AwayEntryId,
                match.Result,
                match.HasObservedLive))
    ];

    private static StructureStageHubSummaryDto Hub(Scenario scenario, int destination) =>
        StructureViewAssembler.Assemble(
                scenario.Competition,
                scenario.Stages,
                scenario.Stages.DrawsByStage(),
                NoPenalties,
                matchSummariesByStage: scenario.Stages.ToDictionary(stage => stage.Id, stage => Rows(scenario, stage)))
            .Stages.Single(stage => stage.StageId == scenario.Destinations[destination].Id.Value);

    private IReadOnlyList<QualificationInstruction> Apply(Scenario scenario)
    {
        var standings = PhaseStandings.From(scenario.Competition, scenario.Source, scenario.Matches, NoPenalties);
        var (overall, groups) = standings.ForQualification();
        return ApplyQualification.Execute(
            scenario.Source,
            overall,
            groups,
            scenario.Matches,
            scenario.Stages,
            NoPenalties,
            _clock);
    }

    private Scenario League(
        int teams,
        Func<Competition, Stage[]> destinations,
        int? playedPairs = null)
    {
        var competition = CreateCompetition.Execute("Arrivals", _clock);
        var entries = AddTeams(competition, teams);
        var league = Stage.Create(competition.Id, new StageName("League"), SampleRegulations.Standard(), _clock);
        league.AddMatchday(1, _clock);
        competition.AddStage(league.Id, _clock);
        league.ReplaceManualEntries(entries, _clock);
        var next = destinations(competition);
        league.ReplaceQualificationRules(
            new QualificationRules(
                [.. next.Select((destination, index) => Path(index + 1, destination, KindOf(destination)))]),
            _clock);

        var matches = new List<Match>();
        for (var home = 0; home < entries.Length; home++)
        {
            for (var away = home + 1; away < entries.Length; away++)
            {
                if (playedPairs is { } limit && matches.Count >= limit)
                {
                    break;
                }

                matches.Add(Finish(Match.Create(competition.Id, league.Id, entries[home], entries[away], _clock)));
            }
        }

        Start(competition);
        return new Scenario(competition, league, next, entries, matches);
    }

    private (Scenario Scenario, Fixture Fixture) Cup()
    {
        var competition = CreateCompetition.Execute("Cup arrivals", _clock);
        var entries = AddTeams(competition, 2);
        var source = Stage.Create(competition.Id, new StageName("QF"), SampleRegulations.Standard(), _clock);
        source.AddRound("First round", _clock);
        source.AddSlot("KO-A");
        source.AddSlot("KO-B");
        competition.AddStage(source.Id, _clock);
        source.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        var destination = Destination(competition, "Next", "Slot");
        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath("P1", ProgressionOutcome.Winner, PathDestination.ForSlot(destination.Id, "S1"))
            ]),
            _clock,
            [source, destination]);
        source.ApplyResolvedEntry("KO-A", entries[0], _clock, ResolutionProvenance.Unverified());
        source.ApplyResolvedEntry("KO-B", entries[1], _clock, ResolutionProvenance.Unverified());
        var fixture = source.AddFixture(source.Rounds[0].Id, _clock, "KO-A", "KO-B", "P1");
        var match = Match.Create(competition.Id, source.Id, entries[0], entries[1], _clock);
        source.AttachMatch(fixture.Id, match.Id, 1, _clock);
        Finish(match);
        Start(competition);
        return (new Scenario(competition, source, [destination], entries, [match]), fixture);
    }

    private Stage Destination(Competition competition, string name, string kind)
    {
        var stage = Stage.Create(
            competition.Id,
            new StageName(kind == "Form" ? "Form" : name),
            SampleRegulations.Standard(),
            _clock);
        switch (kind)
        {
            case "Slot":
                stage.AddRound("First round", _clock);
                stage.AddSlot("S1");
                break;
            case "Group":
                stage.AddGroup("A", 4, _clock);
                stage.AddMatchday(1, _clock);
                break;
            case "Swiss":
                stage.SetSwissSettings(new SwissSettings(3, 4), competition.Regulation.EntryRules);
                break;
            default:
                stage.AddMatchday(1, _clock);
                break;
        }

        competition.AddStage(stage.Id, _clock);
        return stage;
    }

    private EntryId[] AddTeams(Competition competition, int count) =>
        [.. Enumerable.Range(0, count).Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)];

    private Match Finish(Match match)
    {
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        return match;
    }

    private void Start(Competition competition)
    {
        competition.Prepare(_clock);
        competition.Start(_clock);
    }

    private sealed record Scenario(
        Competition Competition,
        Stage Source,
        Stage[] Destinations,
        EntryId[] Entries,
        List<Match> Matches)
    {
        public Stage[] Stages { get; } = [Source, .. Destinations.Distinct()];
    }
}

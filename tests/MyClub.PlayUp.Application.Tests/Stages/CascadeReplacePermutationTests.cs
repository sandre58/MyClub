// -----------------------------------------------------------------------
// <copyright file="CascadeReplacePermutationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Stages.CascadeReplace;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class CascadeReplacePermutationTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 5, 16, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Swapped_ranks_keep_both_teams_in_the_population_and_leave_matches_alone(int clicked)
    {
        var world = CreateWorld();
        var destination = world.AddDestination("Next");
        destination.AddMatchday(1, _clock);
        world.Apply(destination, PathDestination.ForPopulation(destination.Id), PathDestination.ForPopulation(destination.Id));
        var match = world.Attach(destination, destination.Matchdays[0], world.Entries[0], world.Entries[1]);
        match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        world.SwapFirstAndSecond();

        var result = world.Confirm(destination, PopulationTarget(world.Entries[clicked]));

        Population(destination).Should().BeEquivalentTo([world.Entries[0], world.Entries[1]]);
        match.HomeEntryId.Should().Be(world.Entries[0]);
        match.AwayEntryId.Should().Be(world.Entries[1]);
        match.Status.Should().Be(MatchStatus.Finished);
        result.PlayedMatches.Should().BeEmpty();
        world.Stale(destination).Should().BeFalse();
    }

    [Fact]
    public void A_newly_qualified_team_takes_over_the_population_matches()
    {
        var world = CreateWorld();
        var destination = world.AddDestination("Next");
        destination.AddMatchday(1, _clock);
        world.Apply(destination, PathDestination.ForPopulation(destination.Id), PathDestination.ForPopulation(destination.Id));
        var match = world.Attach(destination, destination.Matchdays[0], world.Entries[0], world.Entries[1]);
        match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        world.SetScore(1, 2, 0, 9);

        var result = world.Confirm(destination, PopulationTarget(world.Entries[1]));

        Population(destination).Should().BeEquivalentTo([world.Entries[0], world.Entries[2]]);
        match.HomeEntryId.Should().Be(world.Entries[0]);
        match.AwayEntryId.Should().Be(world.Entries[2]);
        match.Status.Should().Be(MatchStatus.Scheduled);
        result.PlayedMatches.Should().ContainSingle().Which.MatchId.Should().Be(match.Id.Value);
    }

    [Fact]
    public void A_swap_with_a_newcomer_moves_the_matches_of_the_team_that_leaves()
    {
        var world = CreateWorld();
        var destination = world.AddDestination("Next");
        destination.AddMatchday(1, _clock);
        var outsider = world.AddTeam("Outsider");
        destination.AddResolvedPopulationEntry(outsider, _clock, ResolutionProvenance.Unverified());
        world.Apply(destination, PathDestination.ForPopulation(destination.Id), PathDestination.ForPopulation(destination.Id));
        var first = world.Attach(destination, destination.Matchdays[0], world.Entries[0], outsider);
        var second = world.Attach(destination, destination.Matchdays[0], outsider, world.Entries[1]);
        world.PutThirdFirst();

        world.Confirm(destination, PopulationTarget(world.Entries[0]));

        Population(destination).Should().BeEquivalentTo([world.Entries[0], world.Entries[2], outsider]);
        first.HomeEntryId.Should().Be(world.Entries[0]);
        second.AwayEntryId.Should().Be(world.Entries[2]);
    }

    [Fact]
    public void Swapped_ranks_exchange_the_two_sides_of_a_tie()
    {
        var world = CreateWorld();
        var destination = world.AddDestination("Final");
        var fixture = world.AddTie(destination, "P1", "A", "B");
        world.Apply(destination, PathDestination.ForSlot(destination.Id, "A"), PathDestination.ForSlot(destination.Id, "B"));
        var match = world.Attach(destination, fixture, world.Entries[0], world.Entries[1]);
        match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        world.SwapFirstAndSecond();

        var planned = world.Preview(destination, SlotTarget(destination, "A"));
        match.Status.Should().Be(MatchStatus.Finished);
        destination.FindSlot("A")!.EntryId.Should().Be(world.Entries[0]);
        var executed = world.Confirm(destination, SlotTarget(destination, "A"));

        executed.Should().BeEquivalentTo(planned);
        destination.FindSlot("A")!.EntryId.Should().Be(world.Entries[1]);
        destination.FindSlot("B")!.EntryId.Should().Be(world.Entries[0]);
        match.HomeEntryId.Should().Be(world.Entries[1]);
        match.AwayEntryId.Should().Be(world.Entries[0]);
        match.Status.Should().Be(MatchStatus.Scheduled);
        executed.PlayedMatches.Should().ContainSingle().Which.MatchId.Should().Be(match.Id.Value);
        world.Stale(destination).Should().BeFalse();
    }

    [Fact]
    public void Three_places_rotate_across_separate_ties()
    {
        var world = CreateWorld();
        var destination = world.AddDestination("Semi");
        var opponents = new[] { world.AddTeam("X"), world.AddTeam("Y"), world.AddTeam("Z") };
        var fixtures = new[]
        {
            world.AddTie(destination, "P1", "A", "XA"),
            world.AddTie(destination, "P2", "B", "XB"),
            world.AddTie(destination, "P3", "C", "XC")
        };
        world.Direct(destination, "XA", opponents[0]);
        world.Direct(destination, "XB", opponents[1]);
        world.Direct(destination, "XC", opponents[2]);
        world.Apply(
            destination,
            PathDestination.ForSlot(destination.Id, "A"),
            PathDestination.ForSlot(destination.Id, "B"),
            PathDestination.ForSlot(destination.Id, "C"));
        var matches = fixtures
            .Select((fixture, index) => world.Attach(destination, fixture, world.Entries[index], opponents[index]))
            .ToArray();
        world.PutThirdFirst();

        world.Confirm(destination, SlotTarget(destination, "A"));

        matches.Select(match => match.HomeEntryId).Should()
            .Equal(world.Entries[2], world.Entries[0], world.Entries[1]);
        matches.Select(match => match.AwayEntryId).Should().Equal(opponents.Cast<EntryId?>());
    }

    [Fact]
    public void Swapped_group_winners_follow_their_new_groups()
    {
        var world = CreateWorld();
        var destination = world.AddDestination("Groups");
        var groupA = destination.AddGroup("A", _clock);
        var groupB = destination.AddGroup("B", _clock);
        destination.AddMatchday(1, _clock);
        var x = world.AddTeam("X");
        var y = world.AddTeam("Y");
        destination.AssignEntryToGroup(groupA.Id, x);
        destination.AssignEntryToGroup(groupB.Id, y);
        world.Apply(
            destination,
            PathDestination.ForGroup(destination.Id, groupA.Id),
            PathDestination.ForGroup(destination.Id, groupB.Id));
        var matchA = world.Attach(destination, destination.Matchdays[0], world.Entries[0], x);
        var matchB = world.Attach(destination, destination.Matchdays[0], world.Entries[1], y);
        world.SwapFirstAndSecond();

        world.Confirm(destination, new CascadeReplaceTarget(
            StructureResolutionOccupantTarget.Group,
            world.Entries[0].Value,
            null,
            groupA.Id.Value));

        groupA.EntryIds.Should().BeEquivalentTo([x, world.Entries[1]]);
        groupB.EntryIds.Should().BeEquivalentTo([y, world.Entries[0]]);
        matchA.HomeEntryId.Should().Be(world.Entries[1]);
        matchB.HomeEntryId.Should().Be(world.Entries[0]);
        Population(destination).Should().Contain([world.Entries[0], world.Entries[1]]);
    }

    [Fact]
    public void A_live_match_whose_sides_stay_does_not_block_a_population_swap()
    {
        var world = CreateWorld();
        var destination = world.AddDestination("Next");
        destination.AddMatchday(1, _clock);
        world.Apply(destination, PathDestination.ForPopulation(destination.Id), PathDestination.ForPopulation(destination.Id));
        var match = world.Attach(destination, destination.Matchdays[0], world.Entries[0], world.Entries[1]);
        match.Start(_clock);
        world.SwapFirstAndSecond();

        world.Confirm(destination, PopulationTarget(world.Entries[0]));

        match.Status.Should().Be(MatchStatus.Live);
        world.Stale(destination).Should().BeFalse();
    }

    [Fact]
    public void Swapped_ranks_leave_hand_placed_swiss_cases_alone()
    {
        var world = CreateWorld();
        var destination = world.AddDestination("Swiss");
        destination.SetSwissSettings(new SwissSettings(3, 4), world.Competition.Regulation.EntryRules);
        world.Apply(destination, PathDestination.ForForm(destination.Id), PathDestination.ForForm(destination.Id));
        destination.AssignEntryToSlot("S1", world.Entries[0], CompetitionInboundFeeds.For(destination, destination), _clock);
        destination.AssignEntryToSlot("S2", world.Entries[1], CompetitionInboundFeeds.For(destination, destination), _clock);
        world.SwapFirstAndSecond();

        world.Confirm(destination, PopulationTarget(world.Entries[0]));

        destination.FindSlot("S1")!.EntryId.Should().Be(world.Entries[0]);
        destination.FindSlot("S2")!.EntryId.Should().Be(world.Entries[1]);
        Population(destination).Should().BeEquivalentTo([world.Entries[0], world.Entries[1]]);
        world.Stale(destination).Should().BeFalse();
    }

    [Fact]
    public void A_successor_already_in_the_phase_cannot_take_over_played_places()
    {
        var world = CreateWorld();
        var destination = world.AddDestination("Next");
        destination.AddMatchday(1, _clock);
        world.Apply(destination, PathDestination.ForPopulation(destination.Id), PathDestination.ForPopulation(destination.Id));
        destination.AddResolvedPopulationEntry(world.Entries[2], _clock, ResolutionProvenance.Unverified());
        world.Attach(destination, destination.Matchdays[0], world.Entries[0], world.Entries[1]);
        world.SetScore(1, 2, 0, 9);

        var act = () => world.Preview(destination, PopulationTarget(world.Entries[1]));

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.DuplicateEntry);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_hand_added_team_blocks_the_replacement_only_when_it_has_matches(bool hasMatch)
    {
        var world = CreateWorld();
        var destination = world.AddDestination("Next");
        destination.AddMatchday(1, _clock);
        world.Apply(destination, PathDestination.ForPopulation(destination.Id), PathDestination.ForPopulation(destination.Id));
        destination.ReplaceManualEntries([world.Entries[1]], _clock);
        if (hasMatch)
        {
            world.Attach(destination, destination.Matchdays[0], world.Entries[0], world.Entries[1]);
        }

        world.SetScore(1, 2, 0, 9);

        var act = () => world.Preview(destination, PopulationTarget(world.Entries[1]));

        if (hasMatch)
        {
            act.Should().Throw<ApplicationFailureException>()
                .Which.Code.Should().Be(ApplicationErrorCodes.CascadeReplaceDirectAssignment);
        }
        else
        {
            act.Should().NotThrow();
        }
    }

    [Fact]
    public void A_stale_case_that_exchanges_no_team_is_left_for_its_own_replacement()
    {
        var world = CreateWorld(4);
        var destination = world.AddDestination("Semi");
        var x = world.AddTeam("X");
        var y = world.AddTeam("Y");
        var first = world.AddTie(destination, "P1", "A", "XA");
        var second = world.AddTie(destination, "P2", "B", "XB");
        world.Direct(destination, "XA", x);
        world.Direct(destination, "XB", y);
        world.Apply(destination, PathDestination.ForSlot(destination.Id, "A"), PathDestination.ForSlot(destination.Id, "B"));
        var clicked = world.Attach(destination, first, world.Entries[0], x);
        var live = world.Attach(destination, second, world.Entries[1], y);
        live.Start(_clock);

        // Ranks become T2, T3, T0, T1: neither case receives a team the other holds.
        world.SetScore(0, 2, 0, 9);
        world.SetScore(1, 2, 0, 9);
        world.SetScore(0, 3, 0, 9);
        world.SetScore(1, 3, 0, 9);

        world.Confirm(destination, SlotTarget(destination, "A"));

        clicked.HomeEntryId.Should().Be(world.Entries[2]);
        live.HomeEntryId.Should().Be(world.Entries[1]);
        destination.FindSlot("B")!.EntryId.Should().Be(world.Entries[1]);
        world.Stale(destination).Should().BeTrue();
    }

    [Fact]
    public void A_linked_path_whose_rule_was_split_blocks_the_replacement()
    {
        var world = CreateWorld(4);
        var destination = world.AddDestination("Next");
        world.Apply(destination, PathDestination.ForPopulation(destination.Id), PathDestination.ForPopulation(destination.Id));
        world.ReplaceRanks(destination, 1, 3, 4);
        world.SetScore(0, 1, 0, 9);

        var act = () => world.Preview(destination, PopulationTarget(world.Entries[0]));

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.CascadeReplaceIndeterminate);
    }

    private static CascadeReplaceTarget PopulationTarget(EntryId entryId) =>
        new(StructureResolutionOccupantTarget.Population, entryId.Value, null, null);

    private static CascadeReplaceTarget SlotTarget(Stage stage, string slot) =>
        new(StructureResolutionOccupantTarget.Slot, stage.FindSlot(slot)!.EntryId!.Value.Value, slot, null);

    private static EntryId[] Population(Stage stage) =>
        [.. stage.CompositionEntries.Select(entry => entry.EntryId)];

    private World CreateWorld(int teams = 3)
    {
        var competition = CreateCompetition.Execute($"Permutation {Guid.NewGuid():N}", _clock);
        var entries = Enumerable.Range(0, teams)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        var league = Stage.Create(competition.Id, new StageName("League"), SampleRegulations.Standard(), _clock);
        league.AddMatchday(1, _clock);
        competition.AddStage(league.Id, _clock);

        // Every pairing is won by the lower index, so the initial ranks follow the team index.
        var results = new List<Match>();
        for (var home = 0; home < entries.Length; home++)
        {
            for (var away = home + 1; away < entries.Length; away++)
            {
                var match = Match.Create(competition.Id, league.Id, entries[home], entries[away], _clock);
                match.Finish(new MatchResult(ResultType.Played, new Score(3 - home, 0)), _clock);
                results.Add(match);
            }
        }

        return new World(_clock, competition, league, entries, results);
    }

    private sealed class World(
        FakeClock clock,
        Competition competition,
        Stage league,
        EntryId[] entries,
        List<Match> matches)
    {
        private readonly List<Stage> _stages = [league];

        public Competition Competition => competition;

        public EntryId[] Entries => entries;

        public EntryId AddTeam(string name) => AddEntry.Execute(competition, name, clock).Id;

        public Stage AddDestination(string name)
        {
            var stage = Stage.Create(competition.Id, new StageName(name), SampleRegulations.Standard(), clock);
            competition.AddStage(stage.Id, clock);
            _stages.Add(stage);
            return stage;
        }

        public Fixture AddTie(Stage stage, string pairKey, string slotA, string slotB)
        {
            if (stage.Rounds.Count == 0)
            {
                stage.AddRound("R", new TieFormat(TieFormat.SingleLeg, false), clock);
            }

            stage.AddSlot(slotA);
            stage.AddSlot(slotB);
            stage.ReplaceBracketPairs([.. stage.BracketPairs, new BracketPair(pairKey, slotA, slotB)]);
            return stage.AddFixture(stage.Rounds[0].Id, clock, slotA, slotB, pairKey);
        }

        public void Direct(Stage stage, string slot, EntryId entry)
        {
            stage.AddResolvedPopulationEntry(entry, clock, ResolutionProvenance.Unverified());
            stage.AssignEntryToSlot(slot, entry, CompetitionInboundFeeds.For(stage, stage), clock);
        }

        // One qualification path per destination, in rank order.
        public void Apply(Stage destination, params PathDestination[] destinations)
        {
            var paths = destinations
                .Select((target, index) => new QualificationPath(
                    index + 1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, index + 1),
                    target))
                .ToArray();
            league.ReplaceQualificationRules(new QualificationRules(paths), clock);
            var standing = CalculateStanding.Execute(entries, matches, league.Regulation.StandingRules!, []);
            ApplyQualification.Execute(
                league,
                standing,
                [league, destination],
                new Dictionary<StageId, StageStandingPenalties>(),
                clock);
        }

        public void ReplaceRanks(Stage destination, params int[] ranks) =>
            league.ReplaceQualificationRules(
                new QualificationRules(
                [
                    .. ranks.Select((rank, index) => new QualificationPath(
                        index + 1,
                        QualificationSource.Overall(),
                        new QualificationSelection(SelectionMode.Position, rank),
                        PathDestination.ForPopulation(destination.Id)))
                ]),
                clock);

        public Match Attach(Stage stage, Fixture fixture, EntryId home, EntryId away)
        {
            var match = Match.Create(competition.Id, stage.Id, home, away, clock);
            stage.AttachMatch(fixture.Id, match.Id, 1, clock);
            matches.Add(match);
            return match;
        }

        public Match Attach(Stage stage, Matchday matchday, EntryId home, EntryId away) =>
            Attach(stage, stage.AddFixture(matchday.Id, clock), home, away);

        public void SetScore(int home, int away, int homeGoals, int awayGoals) =>
            matches.Single(match =>
                    match.StageId.Equals(league.Id)
                    && match.HomeEntryId.Equals(entries[home])
                    && match.AwayEntryId.Equals(entries[away]))
                .CorrectMatchResult(new MatchResult(ResultType.Played, new Score(homeGoals, awayGoals)), clock);

        // Ranks become T1, T0, T2.
        public void SwapFirstAndSecond() => SetScore(0, 1, 0, 5);

        // Ranks become T2, T0, T1.
        public void PutThirdFirst()
        {
            SetScore(0, 2, 0, 9);
            SetScore(1, 2, 0, 9);
        }

        public CascadeReplaceResult Preview(Stage stage, CascadeReplaceTarget target) =>
            CascadeReplace.Plan(
                competition,
                stage.Id,
                target,
                _stages,
                _stages.ToArray().DrawsByStage(),
                matches,
                clock,
                new Dictionary<StageId, StageStandingPenalties>());

        public CascadeReplaceResult Confirm(Stage stage, CascadeReplaceTarget target) =>
            CascadeReplace.Execute(
                competition,
                stage.Id,
                target,
                _stages,
                _stages.ToArray().DrawsByStage(),
                matches,
                clock,
                new Dictionary<StageId, StageStandingPenalties>());

        public bool Stale(Stage stage) =>
            ResolutionFreshnessDetector.Inspect(
                    competition,
                    _stages,
                    _stages.ToArray().DrawsByStage(),
                    matches.GroupBy(match => match.StageId).ToDictionary(
                        group => group.Key,
                        group => (IReadOnlyList<MatchSummaryRow>)[
                            .. group.Select(match => new MatchSummaryRow(
                                match.Id,
                                match.StageId,
                                match.Status,
                                match.HomeEntryId,
                                match.AwayEntryId,
                                match.Result,
                                match.HasObservedLive))
                        ]),
                    new Dictionary<StageId, StageStandingPenalties>())
                .Any(row => row.StageId == stage.Id.Value && row.State == StructureResolutionFreshness.Perime);
    }
}

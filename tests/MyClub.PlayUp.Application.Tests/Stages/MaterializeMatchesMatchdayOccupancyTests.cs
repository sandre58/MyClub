// -----------------------------------------------------------------------
// <copyright file="MaterializeMatchesMatchdayOccupancyTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

/// <summary>
/// Completing a partially generated Championship or Groups stage never books a team twice on a matchday.
/// </summary>
public sealed class MaterializeMatchesMatchdayOccupancyTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 30, 12, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(MatchGenerationFormat.SingleRoundRobin, 4)]
    [InlineData(MatchGenerationFormat.SingleRoundRobin, 5)]
    [InlineData(MatchGenerationFormat.DoubleRoundRobin, 4)]
    [InlineData(MatchGenerationFormat.DoubleRoundRobin, 5)]
    public void Championship_completion_keeps_one_match_per_team_and_matchday(
        MatchGenerationFormat format,
        int teamCount)
    {
        // Every non-empty set of removed matches would be too large for double round robin; sample them.
        for (var seed = 0; seed < 200; seed++)
        {
            var world = Championship(teamCount, format);
            var removed = world.Matches.Where((_, index) => Picked(seed, index)).ToList();
            world.Remove(removed);
            var kept = world.MatchdayByMatch();

            var result = world.Generate();

            result.CreatedMatches.Should().HaveCount(removed.Count, $"seed {seed}");
            AssertOneMatchPerTeamAndMatchday(world, $"seed {seed}");
            Moved(world, kept).Should().BeEmpty($"seed {seed}");
        }
    }

    [Theory]
    [InlineData(MatchGenerationFormat.SingleRoundRobin)]
    [InlineData(MatchGenerationFormat.DoubleRoundRobin)]
    public void Groups_completion_keeps_one_match_per_team_and_matchday(MatchGenerationFormat format)
    {
        for (var seed = 0; seed < 200; seed++)
        {
            var world = Groups(format, 4, 5);
            var removed = world.Matches.Where((_, index) => Picked(seed, index)).ToList();
            world.Remove(removed);
            var kept = world.MatchdayByMatch();

            var result = world.Generate();

            result.CreatedMatches.Should().HaveCount(removed.Count, $"seed {seed}");
            AssertOneMatchPerTeamAndMatchday(world, $"seed {seed}");
            Moved(world, kept).Should().BeEmpty($"seed {seed}");
        }
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public void Championship_missing_return_legs_are_placed_after_their_first_leg(int teamCount)
    {
        for (var seed = 0; seed < 200; seed++)
        {
            var world = Championship(teamCount, MatchGenerationFormat.DoubleRoundRobin);
            var firstLegDays = teamCount - 1;
            var days = world.MatchdayByMatch();
            var removed = world.Matches
                .Where((match, index) => days[match.Id] > firstLegDays && Picked(seed, index))
                .ToList();
            world.Remove(removed);

            var created = world.Generate().CreatedMatches;

            var after = world.MatchdayByMatch();
            foreach (var match in created)
            {
                var firstLeg = world.Matches.Single(other =>
                    other.HomeEntryId.Equals(match.AwayEntryId) && other.AwayEntryId.Equals(match.HomeEntryId));
                after[match.Id].Should().BeGreaterThan(after[firstLeg.Id], $"seed {seed}");
            }
        }
    }

    [Fact]
    public void Return_leg_skips_a_free_matchday_that_precedes_its_first_leg()
    {
        var world = Championship(2, MatchGenerationFormat.DoubleRoundRobin);
        world.Remove([.. world.Matches]);
        var (home, away) = MaterializeMatches.BuildRoundRobinRounds(
            world.EntryIds,
            MatchGenerationFormat.DoubleRoundRobin)[0][0];
        var firstLegDay = world.Stage.Matchdays.Single(matchday => matchday.Number == 2);
        world.Attach(firstLegDay, home, away);

        var created = world.Generate().CreatedMatches.Should().ContainSingle().Subject;

        world.MatchdayByMatch()[created.Id].Should().Be(3);
    }

    [Theory]
    [InlineData(MatchGenerationFormat.SingleRoundRobin, 2)]
    [InlineData(MatchGenerationFormat.SingleRoundRobin, 7)]
    [InlineData(MatchGenerationFormat.SingleRoundRobin, 8)]
    [InlineData(MatchGenerationFormat.DoubleRoundRobin, 7)]
    [InlineData(MatchGenerationFormat.DoubleRoundRobin, 8)]
    public void Fresh_championship_generation_keeps_the_round_robin_matchdays(
        MatchGenerationFormat format,
        int teamCount)
    {
        var world = Championship(teamCount, format);
        var rounds = MaterializeMatches.BuildRoundRobinRounds(world.EntryIds, format);

        var days = world.MatchdayByMatch();
        var actual = world.Matches.Select(match => (days[match.Id], match.HomeEntryId, match.AwayEntryId));
        var expected = rounds.SelectMany((round, index) =>
            round.Select(pair => (index + 1, (EntryId?)pair.Home, (EntryId?)pair.Away)));

        actual.Should().BeEquivalentTo(expected);
        world.Stage.Matchdays.Should().HaveCount(rounds.Count);
    }

    // With an odd field every team rests once, so one newcomer fits in the existing matchdays.
    // With an even field the matchdays are full and the newcomer needs one more per opponent.
    [Theory]
    [InlineData(MatchGenerationFormat.SingleRoundRobin, 3, 3)]
    [InlineData(MatchGenerationFormat.SingleRoundRobin, 4, 7)]
    [InlineData(MatchGenerationFormat.SingleRoundRobin, 5, 5)]
    [InlineData(MatchGenerationFormat.DoubleRoundRobin, 3, 6)]
    [InlineData(MatchGenerationFormat.DoubleRoundRobin, 4, 14)]
    public void Widened_qualification_completes_with_the_fewest_matchdays_without_moving_matches(
        MatchGenerationFormat format,
        int teamCount,
        int expectedMatchdays)
    {
        // The position of the newcomer in identity order changes the round-robin rounds.
        for (var newcomer = 0; newcomer <= teamCount; newcomer++)
        {
            var world = FedByQualification(teamCount, newcomer, format);
            var kept = world.MatchdayByMatch();

            world.WidenByOne();
            var result = world.Generate();

            var legs = format == MatchGenerationFormat.DoubleRoundRobin ? 2 : 1;
            result.CreatedMatches.Should().HaveCount(teamCount * legs, $"newcomer position {newcomer}");
            AssertOneMatchPerTeamAndMatchday(world, $"newcomer position {newcomer}");
            Moved(world, kept).Should().BeEmpty();
            world.Stage.Matchdays.Should().HaveCount(expectedMatchdays, $"newcomer position {newcomer}");
        }
    }

    [Theory]
    [InlineData(false, MatchGenerationFormat.SingleRoundRobin)]
    [InlineData(true, MatchGenerationFormat.SingleRoundRobin)]
    [InlineData(false, MatchGenerationFormat.DoubleRoundRobin)]
    [InlineData(true, MatchGenerationFormat.DoubleRoundRobin)]
    public void Partial_generation_then_cascade_replacement_then_generation_has_no_conflict(
        bool groups,
        MatchGenerationFormat format)
    {
        var matchCount = (groups ? 6 : 3) * (format == MatchGenerationFormat.DoubleRoundRobin ? 2 : 1);
        for (var mask = 1; mask < 1 << matchCount; mask++)
        {
            var world = groups ? GroupsFedByQualification(format) : FedByQualification(3, 3, format);
            world.Matches.Should().HaveCount(matchCount);
            var removed = world.Matches.Where((_, index) => (mask & (1 << index)) != 0).ToList();
            world.Remove(removed);
            var kept = world.MatchdayByMatch();

            world.ReplaceDroppedFirstPlace();
            var result = world.Generate();

            result.CreatedMatches.Should().HaveCount(removed.Count, $"mask {mask}");
            AssertOneMatchPerTeamAndMatchday(world, $"mask {mask}");
            Moved(world, kept).Should().BeEmpty($"mask {mask}");
        }
    }

    private static List<MatchId> Moved(World world, Dictionary<MatchId, int> before)
    {
        var after = world.MatchdayByMatch();
        return [.. before.Where(pair => after[pair.Key] != pair.Value).Select(pair => pair.Key)];
    }

    private static void AssertOneMatchPerTeamAndMatchday(World world, string because)
    {
        var days = world.MatchdayByMatch();
        world.Matches
            .SelectMany(match => new[]
            {
                (Day: days[match.Id], Team: match.HomeEntryId!.Value),
                (Day: days[match.Id], Team: match.AwayEntryId!.Value)
            })
            .Should()
            .OnlyHaveUniqueItems(because);
    }

    private static EntryId Id(int value) => new(Guid.Parse($"00000000-0000-0000-0000-{value:D12}"));

    // Spreads the removed matches over many subsets while staying reproducible.
    private static bool Picked(int seed, int index) =>
        ((((uint)(seed + 1) * 2654435761u) >> (index % 24)) & 1u) == 1u;

    private World Championship(int teamCount, MatchGenerationFormat format)
    {
        var competition = CreateCompetition.Execute("Occupancy", _clock);
        var ids = AddEntries(competition, teamCount);
        var stage = ConfigureStructure.Execute(
                competition,
                null,
                StructureIntent.Championship("League", format),
                _clock,
                [],
                TestStageDraws.Empty)
            .Stage;
        stage.ReplaceManualEntries(ids, _clock);

        var world = new World(_clock, competition, stage, ids, [stage]);
        world.Prepare();
        world.Generate();
        return world;
    }

    // A championship fed by the first places of a source whose ranking leaves the newcomer just outside.
    private World FedByQualification(int teamCount, int newcomer, MatchGenerationFormat format)
    {
        var competition = CreateCompetition.Execute("Occupancy widening", _clock);
        var ids = AddEntries(competition, teamCount + 1);
        var ranking = ids.Where((_, index) => index != newcomer).Append(ids[newcomer]).ToList();
        var source = ConfigureStructure.Execute(
                competition,
                null,
                StructureIntent.Championship("Source"),
                _clock,
                [],
                TestStageDraws.Empty)
            .Stage;
        source.ReplaceManualEntries(ids, _clock);
        var destination = Stage.Create(competition.Id, new StageName("Next"), competition.Regulation, _clock);
        destination.AddMatchday(1, _clock);
        destination.SetMatchGenerationFormat(format);
        competition.AddStage(destination.Id, _clock);
        Stage[] stages = [source, destination];
        var intentId = Guid.NewGuid();

        void Qualify(int places) => ReplaceStageQualificationRules.Execute(
            source,
            source.DrawsOf(),
            [
                new QualificationIntentSpec(
                    intentId,
                    1,
                    QualificationIntentSourceKind.Overall,
                    1,
                    places,
                    destination.Id.Value,
                    DestinationForm: true)
            ],
            _clock,
            stages);

        Qualify(teamCount);
        var played = PlaySource(competition, source, stages, ranking);

        void Apply() => ApplyStanding(source, stages, ids, played);

        Apply();
        World? world = null;
        world = new World(_clock, competition, destination, [.. ranking.Take(teamCount)], stages)
        {
            WidenByOne = () =>
            {
                Qualify(teamCount + 1);
                Apply();
            },
            ReplaceDroppedFirstPlace = () => CascadeAfterDrop(competition, destination, stages, played, world!.Matches, ranking[0])
        };
        world.Prepare();
        world.Generate();
        return world;
    }

    private World GroupsFedByQualification(MatchGenerationFormat format)
    {
        var competition = CreateCompetition.Execute("Occupancy cascade groups", _clock);
        var ids = AddEntries(competition, 6);
        var source = ConfigureStructure.Execute(
                competition,
                null,
                StructureIntent.Championship("Source"),
                _clock,
                [],
                TestStageDraws.Empty)
            .Stage;
        source.ReplaceManualEntries(ids, _clock);
        var destination = AddCompetitionStage.Execute(competition, StructureIntent.Groups(2, 3, "Next", format), _clock, [source]);
        Stage[] stages = [source, destination];
        var groupA = destination.Groups[0].Id.Value;
        var groupB = destination.Groups[1].Id.Value;

        ReplaceStageQualificationRules.Execute(
            source,
            source.DrawsOf(),
            [
                new QualificationIntentSpec(
                    Guid.NewGuid(),
                    1,
                    QualificationIntentSourceKind.Overall,
                    1,
                    3,
                    destination.Id.Value,
                    DestinationGroupIds: [groupA, groupA, groupA]),
                new QualificationIntentSpec(
                    Guid.NewGuid(),
                    2,
                    QualificationIntentSourceKind.Overall,
                    4,
                    6,
                    destination.Id.Value,
                    DestinationGroupIds: [groupB, groupB, groupB])
            ],
            _clock,
            stages);

        var played = PlaySource(competition, source, stages, ids);
        ApplyStanding(source, stages, ids, played);

        World? world = null;
        world = new World(_clock, competition, destination, ids, stages)
        {
            ReplaceDroppedFirstPlace = () => CascadeAfterDrop(competition, destination, stages, played, world!.Matches, ids[0])
        };
        world.Prepare();
        world.Generate();
        return world;
    }

    private IReadOnlyList<Match> PlaySource(
        Competition competition,
        Stage source,
        Stage[] stages,
        IReadOnlyList<EntryId> ranking)
    {
        StageMaterializationTestSupport.EnsureReadyForMaterialize(
            competition,
            source,
            stages.DrawsByStage(),
            stages,
            _clock);
        var played = MaterializeMatches.Execute(competition, source, source.DrawsOf(), [], _clock, stages)
            .CreatedMatches;
        var order = ranking.ToList();
        foreach (var match in played)
        {
            var homeWins = order.IndexOf(match.HomeEntryId!.Value) < order.IndexOf(match.AwayEntryId!.Value);
            match.Finish(
                new MatchResult(ResultType.Played, homeWins ? new Score(2, 0) : new Score(0, 2)),
                _clock);
        }

        return played;
    }

    private void ApplyStanding(Stage source, Stage[] stages, IReadOnlyList<EntryId> ids, IReadOnlyList<Match> played) =>
        ApplyQualification.Execute(
            source,
            CalculateStanding.Execute(ids, played, source.Regulation.StandingRules!, []),
            stages,
            new Dictionary<StageId, StageStandingPenalties>(),
            _clock);

    // Corrects the source so that its first team loses every match, then confirms the replacement.
    private void CascadeAfterDrop(
        Competition competition,
        Stage destination,
        Stage[] stages,
        IReadOnlyList<Match> played,
        IReadOnlyList<Match> destinationMatches,
        EntryId first)
    {
        foreach (var match in played.Where(match => match.Involves(first)))
        {
            var firstIsHome = match.HomeEntryId!.Value.Equals(first);
            match.CorrectMatchResult(
                new MatchResult(ResultType.Played, firstIsHome ? new Score(0, 2) : new Score(2, 0)),
                _clock);
        }

        CascadeReplace.Execute(
            competition,
            destination.Id,
            new CascadeReplaceTarget(StructureResolutionOccupantTarget.Population, first.Value, null, null),
            stages,
            stages.DrawsByStage(),
            [.. played, .. destinationMatches],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());
    }

    private List<EntryId> AddEntries(Competition competition, int count)
    {
        var ids = Enumerable.Range(0, count).Select(index => Id(index + 1)).ToList();
        foreach (var (id, index) in ids.Select((id, index) => (id, index)))
        {
            AddEntry.Execute(competition, $"T{index}", _clock, entryId: id);
        }

        return ids;
    }

    private World Groups(MatchGenerationFormat format, params int[] sizes)
    {
        var competition = CreateCompetition.Execute("Occupancy groups", _clock);
        var ids = AddEntries(competition, sizes.Sum());
        var stage = ConfigureStructure.Execute(
                competition,
                null,
                StructureIntent.Groups(sizes.Length, sizes.Max(), "Pools", format),
                _clock,
                [],
                TestStageDraws.Empty)
            .Stage;
        var next = 0;
        foreach (var (group, size) in stage.Groups.Zip(sizes))
        {
            stage.SetGroupCapacity(group.Id, size, 0);
            foreach (var id in ids.Skip(next).Take(size))
            {
                stage.AssignEntryToGroup(group.Id, id);
            }

            next += size;
        }

        var world = new World(_clock, competition, stage, ids, [stage]);
        world.Prepare();
        world.Generate();
        return world;
    }

    private sealed class World(
        FakeClock clock,
        Competition competition,
        Stage stage,
        List<EntryId> entryIds,
        Stage[] stages)
    {
        public Stage Stage => stage;

        public IReadOnlyList<EntryId> EntryIds => entryIds;

        public List<Match> Matches { get; } = [];

        public Action WidenByOne { get; init; } = () => { };

        public Action ReplaceDroppedFirstPlace { get; init; } = () => { };

        public void Prepare() =>
            StageMaterializationTestSupport.EnsureReadyForMaterialize(
                competition,
                stage,
                stages.DrawsByStage(),
                stages,
                clock);

        public MaterializeMatchesResult Generate()
        {
            var result = MaterializeMatches.Execute(competition, stage, stage.DrawsOf(), Matches, clock, stages);
            Matches.AddRange(result.CreatedMatches);
            return result;
        }

        public void Attach(Matchday matchday, EntryId home, EntryId away)
        {
            var fixture = stage.AddFixture(matchday.Id, clock);
            var match = Match.Create(competition.Id, stage.Id, home, away, clock);
            stage.AttachMatch(fixture.Id, match.Id, 1, clock);
            Matches.Add(match);
        }

        public void Remove(IReadOnlyList<Match> removed)
        {
            foreach (var match in removed)
            {
                var fixture = stage.Matchdays
                    .SelectMany(matchday => matchday.Fixtures)
                    .Single(candidate => candidate.MatchIds.Contains(match.Id));
                stage.RemoveFixture(fixture.Id, clock);
                Matches.Remove(match);
            }
        }

        public Dictionary<MatchId, int> MatchdayByMatch() =>
            stage.Matchdays
                .SelectMany(matchday => matchday.Fixtures.SelectMany(fixture => fixture.MatchIds)
                    .Select(matchId => (matchId, matchday.Number)))
                .ToDictionary(pair => pair.matchId, pair => pair.Number);
    }
}

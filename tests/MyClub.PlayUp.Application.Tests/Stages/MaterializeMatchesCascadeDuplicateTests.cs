// -----------------------------------------------------------------------
// <copyright file="MaterializeMatchesCascadeDuplicateTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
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
/// Issue #858: after a cascade replacement, generating a single round-robin must not
/// create the reverse of an existing pair. Entry identities are fixed so the cascade
/// leaves inverted pairs on the current packing rule.
/// </summary>
public sealed class MaterializeMatchesCascadeDuplicateTests
{
    // Smallest id starts first and drops to fourth, so destination pairs invert.
    private static readonly EntryId[] FourFixedIds =
    [
        new(Guid.Parse("00000000-0000-0000-0000-000000000001")),
        new(Guid.Parse("00000000-0000-0000-0000-000000000002")),
        new(Guid.Parse("00000000-0000-0000-0000-000000000003")),
        new(Guid.Parse("00000000-0000-0000-0000-000000000004"))
    ];

    private static readonly EntryId[] SixFixedIds =
    [
        new(Guid.Parse("00000000-0000-0000-0000-000000000001")),
        new(Guid.Parse("00000000-0000-0000-0000-000000000002")),
        new(Guid.Parse("00000000-0000-0000-0000-000000000003")),
        new(Guid.Parse("00000000-0000-0000-0000-000000000004")),
        new(Guid.Parse("00000000-0000-0000-0000-000000000005")),
        new(Guid.Parse("00000000-0000-0000-0000-000000000006"))
    ];

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero));

    private static void AssertCoveredAfterCascade(IssueWorld world, Stage destination)
    {
        var summaries = Summaries(world.DestinationMatches);
        MaterializeMatches.CountUncoveredDeterminedPairs(
                world.Competition,
                destination,
                world.DestinationMatches,
                world.Stages)
            .Should().Be(0);
        StageConfrontationMaterializationState.CountEligibleUnmaterialized(
                world.Competition,
                destination,
                destination.DrawsOf(),
                summaries,
                world.Stages,
                new Dictionary<StageId, StageStandingPenalties>())
            .Should().Be(0);

        var view = StructureViewAssembler.Assemble(
            world.Competition,
            world.Stages,
            world.Stages.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>(),
            matchSummariesByStage: new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
            {
                [world.Source.Id] = Summaries(world.SourceMatches),
                [destination.Id] = summaries
            });
        var materialize = view.Stages.Single(stage => stage.StageId == destination.Id.Value).Materialize!;
        materialize.EligibleCount.Should().Be(0);
        materialize.CommandEnabled.Should().BeFalse();

        StageStartReadinessGuard.TryGetDisabledReasonCode(
                destination,
                destination.DrawsOf(),
                world.Competition,
                summaries,
                world.Stages,
                new Dictionary<StageId, StageStandingPenalties>())
            .Should().BeNull();
        var start = () => StageStartReadinessGuard.EnsureReadyToStart(
            destination,
            destination.DrawsOf(),
            world.Competition,
            summaries,
            world.Stages,
            new Dictionary<StageId, StageStandingPenalties>());
        start.Should().NotThrow();
    }

    private static Standing StandingOf(Stage source, IReadOnlyList<EntryId> entries, IReadOnlyList<Match> matches) =>
        CalculateStanding.Execute(entries, matches, source.Regulation.StandingRules!, []);

    private static IReadOnlyList<MatchSummaryRow> Summaries(IReadOnlyList<Match> matches) =>
        StageStartReadinessGuard.ToSummaryRows(matches);

    private static void AssertNoDuplicateUnorderedPairs(IReadOnlyList<Match> matches)
    {
        var unordered = matches
            .Select(match => Unordered(match.HomeEntryId!.Value, match.AwayEntryId!.Value))
            .ToList();
        unordered.Should().OnlyHaveUniqueItems();
    }

    private static void AssertDirectedPairsAreUnique(IReadOnlyList<Match> matches)
    {
        matches
            .Select(match => (match.HomeEntryId, match.AwayEntryId))
            .Should()
            .OnlyHaveUniqueItems();
    }

    private static void AssertNoTeamTwiceOnAMatchday(Stage stage, IReadOnlyList<Match> matches)
    {
        var byId = matches.ToDictionary(match => match.Id);
        foreach (var matchday in stage.Matchdays)
        {
            var seen = new HashSet<EntryId>();
            foreach (var matchId in matchday.Fixtures.SelectMany(fixture => fixture.MatchIds))
            {
                if (!byId.TryGetValue(matchId, out var match)
                    || match.HomeEntryId is not { } home
                    || match.AwayEntryId is not { } away)
                {
                    continue;
                }

                seen.Add(home).Should().BeTrue($"team {home} already plays on matchday {matchday.Number}");
                seen.Add(away).Should().BeTrue($"team {away} already plays on matchday {matchday.Number}");
            }
        }
    }

    private static (EntryId Left, EntryId Right) Unordered(EntryId home, EntryId away) =>
        home.Value.CompareTo(away.Value) <= 0 ? (home, away) : (away, home);

    [Fact]
    public void Championship_cascade_then_generate_creates_no_duplicate_and_leaves_start_unblocked()
    {
        var world = ChampionshipFedByQualification(MatchGenerationFormat.SingleRoundRobin);
        world.DropFirstToFourth();
        world.ConfirmCascade(world.Destination);

        AssertCoveredAfterCascade(world, world.Destination);
        var created = Generate(world, world.Destination, world.DestinationMatches);
        created.CreatedMatches.Should().BeEmpty();
        created.AlreadyComplete.Should().BeTrue();
        world.DestinationMatches.AddRange(created.CreatedMatches);

        AssertNoDuplicateUnorderedPairs(world.DestinationMatches);
        AssertNoTeamTwiceOnAMatchday(world.Destination, world.DestinationMatches);
        AssertCoveredAfterCascade(world, world.Destination);
    }

    [Fact]
    public void Groups_cascade_then_generate_creates_no_duplicate_and_leaves_start_unblocked()
    {
        var world = GroupsFedByQualification(MatchGenerationFormat.SingleRoundRobin);
        world.DropFirstToFourth();
        world.ConfirmCascade(world.Destination);

        AssertCoveredAfterCascade(world, world.Destination);
        var created = Generate(world, world.Destination, world.DestinationMatches);
        created.CreatedMatches.Should().BeEmpty();
        created.AlreadyComplete.Should().BeTrue();
        world.DestinationMatches.AddRange(created.CreatedMatches);

        AssertNoDuplicateUnorderedPairs(world.DestinationMatches);
        AssertNoTeamTwiceOnAMatchday(world.Destination, world.DestinationMatches);
        AssertCoveredAfterCascade(world, world.Destination);
    }

    [Fact]
    public void Championship_double_round_robin_cascade_keeps_legs_distinct_and_recreates_a_missing_return()
    {
        var world = ChampionshipFedByQualification(MatchGenerationFormat.DoubleRoundRobin);
        world.DestinationMatches.Should().HaveCount(6);
        world.DropFirstToFourth();
        world.ConfirmCascade(world.Destination);

        AssertCoveredAfterCascade(world, world.Destination);
        var afterCascade = Generate(world, world.Destination, world.DestinationMatches);
        afterCascade.CreatedMatches.Should().BeEmpty();

        var outbound = world.DestinationMatches[0];
        var reverse = world.DestinationMatches.Single(match =>
            match.HomeEntryId.Equals(outbound.AwayEntryId) && match.AwayEntryId.Equals(outbound.HomeEntryId));
        var reverseFixtureId = world.Destination.Matchdays
            .SelectMany(matchday => matchday.Fixtures)
            .First(fixture => fixture.MatchIds.Contains(reverse.Id))
            .Id;
        world.Destination.RevertToDraft(world.Competition.Regulation, _clock);
        world.Destination.DetachMatch(reverseFixtureId, reverse.Id, _clock);
        world.Destination.Prepare(_clock);
        world.DestinationMatches.Remove(reverse);

        MaterializeMatches.CountUncoveredDeterminedPairs(
                world.Competition,
                world.Destination,
                world.DestinationMatches,
                world.Stages)
            .Should().Be(1);

        var completed = Generate(world, world.Destination, world.DestinationMatches);
        completed.CreatedMatches.Should().ContainSingle();
        completed.CreatedMatches[0].HomeEntryId.Should().Be(reverse.HomeEntryId);
        completed.CreatedMatches[0].AwayEntryId.Should().Be(reverse.AwayEntryId);
        world.DestinationMatches.AddRange(completed.CreatedMatches);
        world.DestinationMatches.Should().HaveCount(6);
        AssertDirectedPairsAreUnique(world.DestinationMatches);
    }

    [Fact]
    public void Groups_double_round_robin_cascade_keeps_legs_distinct_and_recreates_a_missing_return()
    {
        var world = GroupsFedByQualification(MatchGenerationFormat.DoubleRoundRobin);
        world.DestinationMatches.Should().HaveCount(12);
        world.DropFirstToFourth();
        world.ConfirmCascade(world.Destination);

        AssertCoveredAfterCascade(world, world.Destination);
        Generate(world, world.Destination, world.DestinationMatches).CreatedMatches.Should().BeEmpty();

        var outbound = world.DestinationMatches[0];
        var reverse = world.DestinationMatches.Single(match =>
            match.HomeEntryId.Equals(outbound.AwayEntryId) && match.AwayEntryId.Equals(outbound.HomeEntryId));
        var reverseFixtureId = world.Destination.Matchdays
            .SelectMany(matchday => matchday.Fixtures)
            .First(fixture => fixture.MatchIds.Contains(reverse.Id))
            .Id;
        world.Destination.RevertToDraft(world.Competition.Regulation, _clock);
        world.Destination.DetachMatch(reverseFixtureId, reverse.Id, _clock);
        world.Destination.Prepare(_clock);
        world.DestinationMatches.Remove(reverse);

        MaterializeMatches.CountUncoveredDeterminedPairs(
                world.Competition,
                world.Destination,
                world.DestinationMatches,
                world.Stages)
            .Should().Be(1);

        var completed = Generate(world, world.Destination, world.DestinationMatches);
        completed.CreatedMatches.Should().ContainSingle();
        completed.CreatedMatches[0].HomeEntryId.Should().Be(reverse.HomeEntryId);
        completed.CreatedMatches[0].AwayEntryId.Should().Be(reverse.AwayEntryId);
    }

    [Fact]
    public void Single_round_robin_generated_with_lower_id_at_home_stays_complete()
    {
        var situation = TestCompetition.Create("Legacy-858", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Championship());
        var stage = situation.RequirePrimaryStage();
        var ids = situation.Competition.Entries.Select(entry => entry.Id).OrderBy(id => id.Value).ToArray();
        StageMaterializationTestSupport.EnsureReadyForMaterialize(
            situation.Competition,
            stage,
            new[] { stage }.DrawsByStage(),
            [stage],
            _clock);

        var matches = new List<Match>();
        var matchday = stage.Matchdays[0];
        for (var i = 0; i < ids.Length; i++)
        {
            for (var j = i + 1; j < ids.Length; j++)
            {
                var fixture = stage.AddFixture(matchday.Id, _clock);
                var match = Match.Create(situation.Competition.Id, stage.Id, ids[i], ids[j], _clock);
                stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
                matches.Add(match);
            }
        }

        MaterializeMatches.CountUncoveredDeterminedPairs(situation.Competition, stage, matches, [stage])
            .Should().Be(0);
        var generated = MaterializeMatches.Execute(
            situation.Competition,
            stage,
            stage.DrawsOf(),
            matches,
            _clock,
            [stage]);
        generated.CreatedMatches.Should().BeEmpty();
        generated.AlreadyComplete.Should().BeTrue();
        generated.AttachedMatchIds.Should().HaveCount(6);
    }

    [Fact]
    public void Existing_inverted_duplicates_do_not_fail_generation_and_keep_every_attached_match()
    {
        var situation = TestCompetition.Create("Dup-858", _clock)
            .WithTeams("A", "B", "C")
            .WithStructure(StructureIntent.Championship());
        var stage = situation.RequirePrimaryStage();
        var ids = situation.Competition.Entries.Select(entry => entry.Id).OrderBy(id => id.Value).ToArray();
        StageMaterializationTestSupport.EnsureReadyForMaterialize(
            situation.Competition,
            stage,
            new[] { stage }.DrawsByStage(),
            [stage],
            _clock);

        var matchday = stage.Matchdays[0];
        var first = Attach(situation.Competition, stage, matchday, ids[0], ids[1]);
        var reverse = Attach(situation.Competition, stage, matchday, ids[1], ids[0]);
        var second = Attach(situation.Competition, stage, matchday, ids[0], ids[2]);
        var third = Attach(situation.Competition, stage, matchday, ids[1], ids[2]);
        var existing = new List<Match> { first, reverse, second, third };

        var generated = MaterializeMatches.Execute(
            situation.Competition,
            stage,
            stage.DrawsOf(),
            existing,
            _clock,
            [stage]);
        generated.CreatedMatches.Should().BeEmpty();
        generated.AlreadyComplete.Should().BeTrue();
        generated.AttachedMatchIds.Should().HaveCount(4);
        generated.AttachedMatchIds.Should().Contain(first.Id);
        generated.AttachedMatchIds.Should().Contain(reverse.Id);
        generated.AttachedMatchIds.Should().Contain(second.Id);
        generated.AttachedMatchIds.Should().Contain(third.Id);
    }

    [Fact]
    public void Played_inverted_match_is_unchanged_when_generation_runs_after_cascade()
    {
        var world = ChampionshipFedByQualification(MatchGenerationFormat.SingleRoundRobin);
        world.DropFirstToFourth();
        world.ConfirmCascade(world.Destination);

        var inverted = world.DestinationMatches.First(match =>
            match.HomeEntryId!.Value.Value.CompareTo(match.AwayEntryId!.Value.Value) > 0);
        inverted.Finish(new MatchResult(ResultType.Played, new Score(3, 1)), _clock);
        var home = inverted.HomeEntryId;
        var away = inverted.AwayEntryId;

        var generated = Generate(world, world.Destination, world.DestinationMatches);
        generated.CreatedMatches.Should().BeEmpty();
        inverted.Status.Should().Be(MatchStatus.Finished);
        inverted.HomeEntryId.Should().Be(home);
        inverted.AwayEntryId.Should().Be(away);
        inverted.Result.Should().Be(new MatchResult(ResultType.Played, new Score(3, 1)));
    }

    private Match Attach(Competition competition, Stage stage, Matchday matchday, EntryId home, EntryId away)
    {
        var fixture = stage.AddFixture(matchday.Id, _clock);
        var match = Match.Create(competition.Id, stage.Id, home, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        return match;
    }

    private IssueWorld ChampionshipFedByQualification(MatchGenerationFormat format)
    {
        var competition = CreateCompetition.Execute("Champ-858", _clock);
        foreach (var (id, index) in FourFixedIds.Select((id, index) => (id, index)))
        {
            AddEntry.Execute(competition, $"T{index}", _clock, entryId: id);
        }

        var source = ConfigureStructure.Execute(
                competition,
                null,
                StructureIntent.Championship("Source"),
                _clock,
                [],
                TestStageDraws.Empty)
            .Stage;
        var destination = Stage.Create(
            competition.Id,
            new StageName("Next"),
            competition.Regulation,
            _clock);
        destination.AddMatchday(1, _clock);
        destination.SetMatchGenerationFormat(format);
        competition.AddStage(destination.Id, _clock);
        var stages = new[] { source, destination };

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
                    DestinationForm: true)
            ],
            _clock,
            stages);

        StageMaterializationTestSupport.EnsureReadyForMaterialize(
            competition,
            source,
            stages.DrawsByStage(),
            stages,
            _clock);
        var sourceCreated = MaterializeMatches.Execute(
            competition,
            source,
            source.DrawsOf(),
            [],
            _clock,
            stages);
        FinishSourceByIdOrder(sourceCreated.CreatedMatches, FourFixedIds);

        ApplyQualification.Execute(
            source,
            StandingOf(source, FourFixedIds, sourceCreated.CreatedMatches),
            stages,
            new Dictionary<StageId, StageStandingPenalties>(),
            _clock);
        destination.CompositionEntries.Should().HaveCount(3);

        StageMaterializationTestSupport.EnsureReadyForMaterialize(
            competition,
            destination,
            stages.DrawsByStage(),
            stages,
            _clock);
        var destinationCreated = MaterializeMatches.Execute(
            competition,
            destination,
            destination.DrawsOf(),
            [],
            _clock,
            stages);
        destinationCreated.CreatedMatches.Should().HaveCount(
            format == MatchGenerationFormat.DoubleRoundRobin ? 6 : 3);

        return new IssueWorld(
            _clock,
            competition,
            source,
            destination,
            stages,
            FourFixedIds,
            [.. sourceCreated.CreatedMatches],
            [.. destinationCreated.CreatedMatches]);
    }

    private IssueWorld GroupsFedByQualification(MatchGenerationFormat format)
    {
        var competition = CreateCompetition.Execute("Groups-858", _clock);
        foreach (var (id, index) in SixFixedIds.Select((id, index) => (id, index)))
        {
            AddEntry.Execute(competition, $"T{index}", _clock, entryId: id);
        }

        var source = ConfigureStructure.Execute(
                competition,
                null,
                StructureIntent.Championship("Source"),
                _clock,
                [],
                TestStageDraws.Empty)
            .Stage;
        var destination = AddCompetitionStage.Execute(
            competition,
            StructureIntent.Groups(2, 3, "Next", format),
            _clock,
            [source]);
        var stages = new[] { source, destination };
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

        StageMaterializationTestSupport.EnsureReadyForMaterialize(
            competition,
            source,
            stages.DrawsByStage(),
            stages,
            _clock);
        var sourceCreated = MaterializeMatches.Execute(
            competition,
            source,
            source.DrawsOf(),
            [],
            _clock,
            stages);
        FinishSourceByIdOrder(sourceCreated.CreatedMatches, SixFixedIds);

        ApplyQualification.Execute(
            source,
            StandingOf(source, SixFixedIds, sourceCreated.CreatedMatches),
            stages,
            new Dictionary<StageId, StageStandingPenalties>(),
            _clock);
        destination.Groups[0].EntryIds.Should().HaveCount(3);
        destination.Groups[1].EntryIds.Should().HaveCount(3);

        StageMaterializationTestSupport.EnsureReadyForMaterialize(
            competition,
            destination,
            stages.DrawsByStage(),
            stages,
            _clock);
        var destinationCreated = MaterializeMatches.Execute(
            competition,
            destination,
            destination.DrawsOf(),
            [],
            _clock,
            stages);
        destinationCreated.CreatedMatches.Should().HaveCount(
            format == MatchGenerationFormat.DoubleRoundRobin ? 12 : 6);

        return new IssueWorld(
            _clock,
            competition,
            source,
            destination,
            stages,
            SixFixedIds,
            [.. sourceCreated.CreatedMatches],
            [.. destinationCreated.CreatedMatches]);
    }

    private MaterializeMatchesResult Generate(IssueWorld world, Stage destination, List<Match> existing) =>
        MaterializeMatches.Execute(
            world.Competition,
            destination,
            destination.DrawsOf(),
            existing,
            _clock,
            world.Stages);

    private void FinishSourceByIdOrder(IReadOnlyList<Match> matches, IReadOnlyList<EntryId> orderedIds)
    {
        var rank = orderedIds
            .Select((id, index) => (id, index))
            .ToDictionary(pair => pair.id, pair => pair.index);
        foreach (var match in matches)
        {
            var home = match.HomeEntryId!.Value;
            var away = match.AwayEntryId!.Value;
            var homeWins = rank[home] < rank[away];
            match.Finish(
                new MatchResult(ResultType.Played, homeWins ? new Score(2, 0) : new Score(0, 2)),
                _clock);
        }
    }

    private sealed class IssueWorld(
        FakeClock clock,
        Competition competition,
        Stage source,
        Stage destination,
        Stage[] stages,
        EntryId[] entries,
        List<Match> sourceMatches,
        List<Match> destinationMatches)
    {
        public Competition Competition => competition;

        public Stage Source => source;

        public Stage Destination => destination;

        public Stage[] Stages => stages;

        public List<Match> SourceMatches => sourceMatches;

        public List<Match> DestinationMatches => destinationMatches;

        public void DropFirstToFourth()
        {
            var first = entries[0];
            foreach (var match in sourceMatches)
            {
                var home = match.HomeEntryId!.Value;
                var away = match.AwayEntryId!.Value;
                if (!home.Equals(first) && !away.Equals(first))
                {
                    continue;
                }

                var firstIsHome = home.Equals(first);
                match.CorrectMatchResult(
                    new MatchResult(
                        ResultType.Played,
                        firstIsHome ? new Score(0, 2) : new Score(2, 0)),
                    clock);
            }
        }

        public void ConfirmCascade(Stage stage)
        {
            CascadeReplace.Execute(
                competition,
                stage.Id,
                new CascadeReplaceTarget(
                    StructureResolutionOccupantTarget.Population,
                    entries[0].Value,
                    null,
                    null),
                stages,
                stages.DrawsByStage(),
                [.. sourceMatches, .. destinationMatches],
                clock,
                new Dictionary<StageId, StageStandingPenalties>());
        }
    }
}

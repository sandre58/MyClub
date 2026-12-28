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
        destinationCreated.CreatedMatches.Should().HaveCount(3);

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
        destinationCreated.CreatedMatches.Should().HaveCount(6);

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

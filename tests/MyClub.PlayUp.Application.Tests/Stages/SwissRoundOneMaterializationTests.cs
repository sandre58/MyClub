// -----------------------------------------------------------------------
// <copyright file="SwissRoundOneMaterializationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class SwissRoundOneMaterializationTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Plan_entire_round_creates_matches_for_complete_pairs_only()
    {
        var (competition, stage, entries) = CreateReadySwiss(8);
        stage.AssignEntryToSlot("S1", entries[0], CompetitionInboundFeeds.For(stage, [stage]), _clock);
        stage.AssignEntryToSlot("S2", entries[1], CompetitionInboundFeeds.For(stage, [stage]), _clock);
        var stages = new[] { stage };

        var result = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            stages,
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);

        result.CreatedMatches.Should().HaveCount(1);
        stage.FindFixtureByBracketPairKey("P1").Should().NotBeNull();
        stage.FindFixtureByBracketPairKey("P2").Should().BeNull();
    }

    [Fact]
    public void Hub_command_disabled_when_two_singleton_slots_in_different_pairs()
    {
        var (competition, stage, entries) = CreateReadySwiss(8);
        stage.AssignEntryToSlot("S1", entries[0], CompetitionInboundFeeds.For(stage, [stage]), _clock);
        stage.AssignEntryToSlot("S3", entries[1], CompetitionInboundFeeds.For(stage, [stage]), _clock);
        var stages = new[] { stage };

        var materialize = StructureMaterializeAssembler.Assemble(
            competition,
            stage,
            stage.DrawsOf(),
            stages,
            [],
            new Dictionary<StageId, StageStandingPenalties>())!;

        materialize.CommandEnabled.Should().BeFalse();
        materialize.EligibleCount.Should().Be(0);
        materialize.DeterminedCount.Should().Be(0);
        materialize.DisabledReason.Should().Be(
            StructureMaterializeDisabledReasons.NoDeterminedConfrontations);
    }

    [Fact]
    public void Explicit_pair_keys_refuse_incomplete_pair_with_swiss_code()
    {
        var (competition, stage, entries) = CreateReadySwiss(4);
        stage.AssignEntryToSlot("S1", entries[0], CompetitionInboundFeeds.For(stage, [stage]), _clock);
        var stages = new[] { stage };

        var act = () => MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["P1"],
            [],
            _clock,
            stages,
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.SwissPairIncomplete);
    }

    [Fact]
    public void Two_step_materialization_allows_start_when_all_pairs_complete()
    {
        var (competition, stage, entries) = CreateReadySwiss(4);
        stage.AssignEntryToSlot("S1", entries[0], CompetitionInboundFeeds.For(stage, [stage]), _clock);
        stage.AssignEntryToSlot("S2", entries[1], CompetitionInboundFeeds.For(stage, [stage]), _clock);
        stage.AssignEntryToSlot("S3", entries[2], CompetitionInboundFeeds.For(stage, [stage]), _clock);
        stage.AssignEntryToSlot("S4", entries[3], CompetitionInboundFeeds.For(stage, [stage]), _clock);
        var stages = new[] { stage };

        var first = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["P1"],
            [],
            _clock,
            stages,
            new Dictionary<StageId, StageStandingPenalties>());
        first.CreatedMatches.Should().HaveCount(1);

        var second = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["P2"],
            [],
            _clock,
            stages,
            new Dictionary<StageId, StageStandingPenalties>());
        second.CreatedMatches.Should().HaveCount(1);

        stage.Matchdays.Single().Fixtures.Should().HaveCount(2);
        var allMatches = first.CreatedMatches.Concat(second.CreatedMatches).ToArray();
        StartStage.ExecuteForLoadedMatches(stage, _clock, allMatches);
        stage.Status.Should().Be(StageStatus.Running);
    }

    private (Competition Competition, Stage Stage, EntryId[] Entries) CreateReadySwiss(int teamCount)
    {
        var competition = Competition.Create(new CompetitionName("Swiss"), SampleRegulations.Standard(), _clock);
        var entries = Enumerable.Range(0, teamCount)
            .Select(index => competition.AddEntry(TeamId.New(), $"T{index + 1}", _clock).Id)
            .ToArray();
        var stage = Stage.Create(competition.Id, new StageName("Suisse"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(3, teamCount));
        stage.ReplaceAffectationAuthoring(entries, _clock);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        return (competition, stage, entries);
    }
}

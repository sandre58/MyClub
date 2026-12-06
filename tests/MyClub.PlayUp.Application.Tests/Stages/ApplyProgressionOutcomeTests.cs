// -----------------------------------------------------------------------
// <copyright file="ApplyProgressionOutcomeTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Stages.Events;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class ApplyProgressionOutcomeTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 9, 20, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Execute_self_stage_winner_sets_home_entry()
    {
        var ctx = CreateSelfStageContext(homeGoals: 2, awayGoals: 1, withLoserPath: false);

        var results = ApplyProgressionOutcome.Execute(
            ctx.Source,
            ctx.FixtureId,
            [ctx.Match],
            [ctx.Source, ctx.Downstream],
            _clock);

        results.Should().ContainSingle();
        results[0].EntryId.Should().Be(ctx.Home);
        ctx.Downstream.FindSlot("SF1-A")!.EntryId.Should().Be(ctx.Home);
        ctx.Downstream.CompositionEntries.Select(e => e.EntryId).Should().Contain(ctx.Home);
    }

    [Fact]
    public void Execute_cross_stage_place_dual_writes_population_and_slot()
    {
        var competitionId = CompetitionId.New();
        var source = CreateKnockoutStage(competitionId, "QF", ["QF1-A", "QF1-B"]);
        var destination = CreateKnockoutStage(competitionId, "SF", ["SF1-A", "SF1-B"]);
        var home = EntryId.New();
        var away = EntryId.New();
        var (fixtureId, match) = AttachFinishedMatch(source, home, away, homeGoals: 1, awayGoals: 0);
        source.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    ProgressionDestination.ForSlot(destination.Id, "SF1-A"))
            ]),
            _clock,
            [source, destination]);

        var results = ApplyProgressionOutcome.Execute(
            source,
            fixtureId,
            [match],
            [source, destination],
            _clock);

        results.Should().ContainSingle();
        results[0].TargetsPopulation.Should().BeFalse();
        results[0].EntryId.Should().Be(home);
        destination.CompositionEntries.Select(e => e.EntryId).Should().Equal(home);
        destination.FindSlot("SF1-A")!.EntryId.Should().Be(home);
    }

    [Fact]
    public void Execute_cross_stage_adds_destination_population()
    {
        var competitionId = CompetitionId.New();
        var source = CreateKnockoutStage(competitionId, "QF", ["QF1-A", "QF1-B"]);
        var destination = CreateKnockoutStage(competitionId, "SF", ["SF1-A", "SF1-B"]);
        var home = EntryId.New();
        var away = EntryId.New();
        var (fixtureId, match) = AttachFinishedMatch(source, home, away, homeGoals: 1, awayGoals: 0);
        source.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    ProgressionDestination.ForPopulation(destination.Id))
            ]),
            _clock,
            [source, destination]);

        var results = ApplyProgressionOutcome.Execute(
            source,
            fixtureId,
            [match],
            [source, destination],
            _clock);

        results.Should().ContainSingle();
        results[0].TargetsPopulation.Should().BeTrue();
        destination.CompositionEntries.Select(e => e.EntryId).Should().Equal(home);
        destination.FindSlot("SF1-A")!.EntryId.Should().BeNull();
        source.FindSlot("QF1-A")!.EntryId.Should().BeNull();
    }

    [Fact]
    public void Execute_winner_and_loser_paths_resolve_both_destinations()
    {
        var ctx = CreateSelfStageContext(homeGoals: 3, awayGoals: 1, withLoserPath: true);

        var results = ApplyProgressionOutcome.Execute(
            ctx.Source,
            ctx.FixtureId,
            [ctx.Match],
            [ctx.Source, ctx.Downstream],
            _clock);

        results.Should().HaveCount(2);
        ctx.Downstream.FindSlot("SF1-A")!.EntryId.Should().Be(ctx.Home);
        ctx.Downstream.FindSlot("Consolante-1")!.EntryId.Should().Be(ctx.Away);
    }

    [Fact]
    public void Execute_rejects_fixture_without_match()
    {
        var competitionId = CompetitionId.New();
        var stage = CreateKnockoutStage(competitionId, "QF", ["SF1-A", "SF1-B"]);
        var downstream = CreateDownstreamKnockout(competitionId, "SF", "SF1-A", "SF1-B");
        var fixture = AddBoundFixture(stage);
        stage.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(PathKey(fixture),
                    ProgressionOutcome.Winner,
                    new ProgressionDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [stage, downstream]);
        var match = Match.Create(stage.CompetitionId, stage.Id, EntryId.New(), EntryId.New(), _clock);

        var act = () => ApplyProgressionOutcome.Execute(stage, fixture.Id, [match], [stage, downstream], _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.FixtureInvalid);
        downstream.FindSlot("SF1-A")!.EntryId.Should().BeNull();
    }

    [Fact]
    public void Execute_two_leg_fixture_resolves_aggregate_winner()
    {
        var competitionId = CompetitionId.New();
        var stage = Stage.Create(
            competitionId,
            new StageName("QF"),
            SampleRegulations.Standard(),
            _clock);
        var downstream = CreateDownstreamKnockout(competitionId, "SF", "SF1-A");
        stage.AddRound("R1", new TieFormat(TieFormat.TwoLegs, aggregateScoring: true), _clock);
        stage.AddSlot("KO-A");
        stage.AddSlot("KO-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        var fixture = stage.AddFixture(stage.Rounds[0].Id, _clock, "KO-A", "KO-B", "P1");
        var home = EntryId.New();
        var away = EntryId.New();
        var first = Match.Create(stage.CompetitionId, stage.Id, home, away, _clock);
        var second = Match.Create(stage.CompetitionId, stage.Id, away, home, _clock);
        stage.AttachMatch(fixture.Id, first.Id, legIndex: 1, _clock);
        stage.AttachMatch(fixture.Id, second.Id, legIndex: 2, _clock);
        Finish(first, homeGoals: 1, awayGoals: 0);
        Finish(second, homeGoals: 0, awayGoals: 2);
        stage.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(PathKey(fixture),
                    ProgressionOutcome.Winner,
                    new ProgressionDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [stage, downstream]);

        var results = ApplyProgressionOutcome.Execute(
            stage,
            fixture.Id,
            [first, second],
            [stage, downstream],
            _clock);

        results.Should().ContainSingle();
        results[0].EntryId.Should().Be(home);
        downstream.FindSlot("SF1-A")!.EntryId.Should().Be(home);
    }

    [Fact]
    public void Execute_rejects_attachments_count_mismatch_vs_tie_format()
    {
        var competitionId = CompetitionId.New();
        var stage = CreateKnockoutStage(competitionId, "QF", ["SF1-A", "SF1-B"]);
        var downstream = CreateDownstreamKnockout(competitionId, "SF", "SF1-A", "SF1-B");
        var fixture = AddBoundFixture(stage);
        var home = EntryId.New();
        var away = EntryId.New();
        var first = Match.Create(stage.CompetitionId, stage.Id, home, away, _clock);
        var second = Match.Create(stage.CompetitionId, stage.Id, away, home, _clock);
        stage.AttachMatch(fixture.Id, first.Id, legIndex: 1, _clock);
        stage.AttachMatch(fixture.Id, second.Id, legIndex: 2, _clock);
        stage.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(PathKey(fixture),
                    ProgressionOutcome.Winner,
                    new ProgressionDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [stage, downstream]);
        Finish(first, homeGoals: 2, awayGoals: 1);
        Finish(second, homeGoals: 0, awayGoals: 1);

        var act = () => ApplyProgressionOutcome.Execute(
            stage,
            fixture.Id,
            [first, second],
            [stage, downstream],
            _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.FixtureInvalid);
        downstream.FindSlot("SF1-A")!.EntryId.Should().BeNull();
    }

    [Fact]
    public void Execute_rejects_match_not_bound_to_fixture()
    {
        var ctx = CreateSelfStageContext(homeGoals: 2, awayGoals: 1, withLoserPath: false);
        var other = Match.Create(ctx.Source.CompetitionId, ctx.Source.Id, EntryId.New(), EntryId.New(), _clock);
        Finish(other, 1, 0);

        var act = () => ApplyProgressionOutcome.Execute(
            ctx.Source,
            ctx.FixtureId,
            [other],
            [ctx.Source, ctx.Downstream],
            _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.FixtureInvalid);
        ctx.Downstream.FindSlot("SF1-A")!.EntryId.Should().BeNull();
    }

    [Fact]
    public void Execute_tied_match_score_does_not_mutate()
    {
        var ctx = CreateSelfStageContext(homeGoals: 2, awayGoals: 2, withLoserPath: true);

        var act = () => ApplyProgressionOutcome.Execute(
            ctx.Source,
            ctx.FixtureId,
            [ctx.Match],
            [ctx.Source, ctx.Downstream],
            _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeUndecided);
        ctx.Downstream.FindSlot("SF1-A")!.EntryId.Should().BeNull();
        ctx.Downstream.FindSlot("Consolante-1")!.EntryId.Should().BeNull();
    }

    [Fact]
    public void Execute_tied_score_with_shootout_sets_winner()
    {
        var competitionId = CompetitionId.New();
        var source = Stage.Create(
            competitionId,
            new StageName("Knockout"),
            SampleRegulations.Standard(),
            _clock);
        source.AddRound(
            "R1",
            new TieFormat(TieFormat.SingleLeg, false, penaltyShootoutRule: new PenaltyShootoutRule()),
            _clock);
        var downstream = CreateDownstreamKnockout(competitionId, "SF", "SF1-A");
        source.AddSlot("KO-A");
        source.AddSlot("KO-B");
        source.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        var home = EntryId.New();
        var away = EntryId.New();
        var fixture = source.AddFixture(source.Rounds[0].Id, _clock, "KO-A", "KO-B", "P1");
        var match = Match.Create(source.CompetitionId, source.Id, home, away, _clock);
        source.AttachMatch(fixture.Id, match.Id, legIndex: 1, _clock);
        match.Start(_clock);
        match.Finish(
            new MatchResult(
                ResultType.Played,
                new Score(1, 1),
                extraTimePlayed: false,
                new PenaltyShootoutScore(5, 4)),
            _clock);
        source.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(PathKey(fixture),
                    ProgressionOutcome.Winner,
                    new ProgressionDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [source, downstream]);

        var results = ApplyProgressionOutcome.Execute(source, fixture.Id, [match], [source, downstream], _clock);

        results.Should().ContainSingle();
        results[0].EntryId.Should().Be(home);
        downstream.FindSlot("SF1-A")!.EntryId.Should().Be(home);
    }

    [Fact]
    public void Assemble_maps_shootout_from_finished_match()
    {
        var stage = CreateKnockoutStage(CompetitionId.New(), "Knockout", ["SF1-A"]);
        var home = EntryId.New();
        var away = EntryId.New();
        var fixture = stage.AddFixture(stage.Rounds[0].Id, _clock);
        var match = Match.Create(stage.CompetitionId, stage.Id, home, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, legIndex: 1, _clock);
        match.Start(_clock);
        match.Finish(
            new MatchResult(
                ResultType.Played,
                new Score(2, 2),
                extraTimePlayed: true,
                new PenaltyShootoutScore(4, 3)),
            _clock);

        var snapshot = FixtureConfrontationSnapshotAssembler.Assemble(fixture, [match]);

        snapshot.FixtureId.Should().Be(fixture.Id);
        snapshot.Legs.Should().ContainSingle();
        var leg = snapshot.Legs[0];
        leg.Score.Should().Be(new Score(2, 2));
        leg.ExtraTimePlayed.Should().BeTrue();
        leg.PenaltyShootoutScore.Should().Be(new PenaltyShootoutScore(4, 3));
    }

    // Downstream phases use non-canonical slots so Start does not apply the Cup entry-round gate (empty slots in Running stay valid here).
    [Fact]
    public void Execute_applies_when_destination_suspended()
    {
        var competitionId = CompetitionId.New();
        var source = CreateKnockoutStage(competitionId, "QF", ["QF1-A", "QF1-B"]);
        var destination = CreateDownstreamKnockout(competitionId, "SF", "SF1-A", "SF1-B");
        var home = EntryId.New();
        var away = EntryId.New();
        var (fixtureId, match) = AttachFinishedMatch(source, home, away, homeGoals: 1, awayGoals: 0);
        source.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    ProgressionDestination.ForPopulation(destination.Id))
            ]),
            _clock,
            [source, destination]);
        destination.Prepare(_clock);
        destination.Start(_clock, []);
        destination.Suspend(_clock);

        ApplyProgressionOutcome.Execute(source, fixtureId, [match], [source, destination], _clock);

        destination.Status.Should().Be(StageStatus.Suspended);
        destination.CompositionEntries.Select(e => e.EntryId).Should().Equal(home);
        destination.FindSlot("SF1-A")!.EntryId.Should().BeNull();
        destination.Draws.Should().BeEmpty();
    }

    [Fact]
    public void Execute_rejects_when_destination_completed()
    {
        var competitionId = CompetitionId.New();
        var source = CreateKnockoutStage(competitionId, "QF", ["QF1-A", "QF1-B"]);

        // Non-canonical downstream: progression into an empty slot is still allowed once Running under Q1 does not apply.
        var destination = CreateDownstreamKnockout(competitionId, "SF", "SF1-A", "SF1-B");
        var home = EntryId.New();
        var away = EntryId.New();
        var (fixtureId, match) = AttachFinishedMatch(source, home, away, homeGoals: 1, awayGoals: 0);
        source.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    ProgressionDestination.ForPopulation(destination.Id))
            ]),
            _clock,
            [source, destination]);
        destination.Prepare(_clock);
        destination.Start(_clock, []);
        destination.Complete(_clock);

        var act = () => ApplyProgressionOutcome.Execute(
            source,
            fixtureId,
            [match],
            [source, destination],
            _clock);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.InvalidTransition);
        destination.CompositionEntries.Should().BeEmpty();
        destination.FindSlot("SF1-A")!.EntryId.Should().BeNull();
        destination.Status.Should().Be(StageStatus.Completed);
    }

    [Fact]
    public void Execute_rejects_when_match_not_finished()
    {
        var competitionId = CompetitionId.New();
        var stage = CreateKnockoutStage(competitionId, "QF", ["KO-A", "KO-B"]);
        var downstream = CreateDownstreamKnockout(competitionId, "SF", "SF1-A", "Consolante-1");
        var home = EntryId.New();
        var away = EntryId.New();
        var fixture = AddBoundFixture(stage);
        var match = Match.Create(competitionId, stage.Id, home, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, legIndex: 1, _clock);
        stage.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(PathKey(fixture),
                    ProgressionOutcome.Winner,
                    new ProgressionDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [stage, downstream]);

        var act = () => ApplyProgressionOutcome.Execute(stage, fixture.Id, [match], [stage, downstream], _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FixtureOutcomeNotFinished);
        downstream.FindSlot("SF1-A")!.EntryId.Should().BeNull();
    }

    [Fact]
    public void Execute_rejects_missing_destination_stage_without_mutation()
    {
        var competitionId = CompetitionId.New();
        var source = CreateKnockoutStage(competitionId, "QF", ["QF1-A", "QF1-B"]);
        var missingDestinationId = StageId.New();
        var home = EntryId.New();
        var away = EntryId.New();
        var (fixtureId, match) = AttachFinishedMatch(source, home, away, 2, 0);
        var act = () => source.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    new ProgressionDestination(missingDestinationId, "SF1-A"))
            ]),
            _clock,
            [source]);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.InvalidConfiguration);
        source.FindSlot("QF1-A")!.EntryId.Should().BeNull();
    }

    [Fact]
    public void ReplaceProgressionRules_allows_cross_stage_place()
    {
        var competitionId = CompetitionId.New();
        var source = CreateKnockoutStage(competitionId, "QF", ["QF1-A", "QF1-B"]);
        var destination = CreateKnockoutStage(competitionId, "SF", ["SF1-A", "SF1-B"]);
        var fixture = AddBoundFixture(source);

        var act = () => source.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(PathKey(fixture),
                    ProgressionOutcome.Winner,
                    new ProgressionDestination(destination.Id, "SF1-A"))
            ]),
            _clock,
            [source, destination]);

        act.Should().NotThrow();
        source.Regulation.ProgressionRules!.Paths.Should().ContainSingle()
            .Which.Destination.StageId.Should().Be(destination.Id);
    }

    [Fact]
    public void Execute_rejects_match_stage_id_mismatch()
    {
        var competitionId = CompetitionId.New();
        var stage = CreateKnockoutStage(competitionId, "QF", ["SF1-A", "SF1-B"]);
        var downstream = CreateDownstreamKnockout(competitionId, "SF", "SF1-A", "SF1-B");
        var fixture = AddBoundFixture(stage);
        var home = EntryId.New();
        var away = EntryId.New();
        var match = Match.Create(stage.CompetitionId, StageId.New(), home, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, legIndex: 1, _clock);
        Finish(match, 2, 1);
        stage.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(PathKey(fixture),
                    ProgressionOutcome.Winner,
                    new ProgressionDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [stage, downstream]);

        var act = () => ApplyProgressionOutcome.Execute(stage, fixture.Id, [match], [stage, downstream], _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.FixtureInvalid);
        downstream.FindSlot("SF1-A")!.EntryId.Should().BeNull();
    }

    [Fact]
    public void Execute_rejects_match_competition_id_mismatch()
    {
        var competitionId = CompetitionId.New();
        var stage = CreateKnockoutStage(competitionId, "QF", ["SF1-A", "SF1-B"]);
        var downstream = CreateDownstreamKnockout(competitionId, "SF", "SF1-A", "SF1-B");
        var fixture = AddBoundFixture(stage);
        var home = EntryId.New();
        var away = EntryId.New();
        var match = Match.Create(CompetitionId.New(), stage.Id, home, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, legIndex: 1, _clock);
        Finish(match, 2, 1);
        stage.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(PathKey(fixture),
                    ProgressionOutcome.Winner,
                    new ProgressionDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [stage, downstream]);

        var act = () => ApplyProgressionOutcome.Execute(stage, fixture.Id, [match], [stage, downstream], _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.FixtureInvalid);
        downstream.FindSlot("SF1-A")!.EntryId.Should().BeNull();
    }

    [Fact]
    public void Execute_population_succeeds_alongside_destination_direct_slot_assignment()
    {
        var competitionId = CompetitionId.New();
        var source = CreateKnockoutStage(competitionId, "QF", ["QF1-A", "QF1-B"]);
        var destination = CreateKnockoutStage(competitionId, "SF", ["SF1-A", "SF1-B"]);
        var directEntry = EntryId.New();
        destination.ReplaceAffectationAuthoring([directEntry], _clock);
        destination.AssignEntryToSlot("SF1-A", directEntry, [destination]);
        var home = EntryId.New();
        var away = EntryId.New();
        var (fixtureId, match) = AttachFinishedMatch(source, home, away, 2, 1);
        source.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    ProgressionDestination.ForPopulation(destination.Id))
            ]),
            _clock,
            [source, destination]);

        ApplyProgressionOutcome.Execute(source, fixtureId, [match], [source, destination], _clock);

        destination.CompositionEntries.Select(e => e.EntryId).Should().BeEquivalentTo([directEntry, home]);
        destination.FindSlot("SF1-A")!.EntryId.Should().Be(directEntry);
        destination.DirectAssignments.Should().ContainSingle();
    }

    [Fact]
    public void Execute_preflight_second_path_missing_stage_mutates_nothing()
    {
        var competitionId = CompetitionId.New();
        var source = CreateKnockoutStage(competitionId, "QF", ["QF1-A", "QF1-B"]);
        var destination = CreateKnockoutStage(competitionId, "SF", ["SF1-A", "SF1-B"]);
        var missingLoserDestinationId = StageId.New();
        var home = EntryId.New();
        var away = EntryId.New();
        var (fixtureId, match) = AttachFinishedMatch(source, home, away, 2, 0);
        source.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    ProgressionDestination.ForPopulation(destination.Id)),
                new ProgressionPath("P1",
                    ProgressionOutcome.Loser,
                    ProgressionDestination.ForPopulation(missingLoserDestinationId))
            ]),
            _clock,
            [source, destination]);

        var act = () => ApplyProgressionOutcome.Execute(
            source,
            fixtureId,
            [match],
            [source, destination],
            _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StageNotInCompetition);
        destination.CompositionEntries.Should().BeEmpty();
        destination.FindSlot("SF1-A")!.EntryId.Should().BeNull();
    }

    [Fact]
    public void Execute_idempotent_second_call_is_noop_for_events()
    {
        var ctx = CreateSelfStageContext(homeGoals: 2, awayGoals: 1, withLoserPath: false);
        ApplyProgressionOutcome.Execute(ctx.Source, ctx.FixtureId, [ctx.Match], [ctx.Source, ctx.Downstream], _clock);
        ctx.Downstream.ClearDomainEvents();

        ApplyProgressionOutcome.Execute(ctx.Source, ctx.FixtureId, [ctx.Match], [ctx.Source, ctx.Downstream], _clock);

        ctx.Downstream.FindSlot("SF1-A")!.EntryId.Should().Be(ctx.Home);
        ctx.Downstream.DomainEvents.Should().NotContain(e => e is StageSlotOccupantChanged);
    }

    [Fact]
    public void Execute_when_slot_occupied_by_different_entry_rejects_without_mutation()
    {
        var ctx = CreateSelfStageContext(homeGoals: 2, awayGoals: 1, withLoserPath: false);
        var previous = EntryId.New();
        ctx.Downstream.ApplyResolvedEntry("SF1-A", previous, _clock);
        ctx.Downstream.ClearDomainEvents();

        var act = () => ApplyProgressionOutcome.Execute(
            ctx.Source,
            ctx.FixtureId,
            [ctx.Match],
            [ctx.Source, ctx.Downstream],
            _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.SlotOccupancyConflict);
        ctx.Downstream.FindSlot("SF1-A")!.EntryId.Should().Be(previous);
        ctx.Downstream.DomainEvents.Should().NotContain(e => e is StageSlotOccupantChanged);
    }

    [Fact]
    public void Execute_returns_empty_when_no_paths_without_resolving_outcome()
    {
        var competitionId = CompetitionId.New();
        var stage = CreateKnockoutStage(competitionId, "QF", ["SF1-A"]);
        var fixture = stage.AddFixture(stage.Rounds[0].Id, _clock);
        var match = Match.Create(competitionId, stage.Id, EntryId.New(), EntryId.New(), _clock);
        stage.AttachMatch(fixture.Id, match.Id, legIndex: 1, _clock);

        var results = ApplyProgressionOutcome.Execute(stage, fixture.Id, [match], [stage], _clock);

        results.Should().BeEmpty();
        stage.FindSlot("SF1-A")!.EntryId.Should().BeNull();
        match.Status.Should().Be(MatchStatus.Scheduled);
    }

    [Fact]
    public void Execute_rejects_source_stage_not_in_competition_list()
    {
        var ctx = CreateSelfStageContext(homeGoals: 1, awayGoals: 0, withLoserPath: false);
        var other = CreateKnockoutStage(CompetitionId.New(), "Other", ["X"]);

        var act = () => ApplyProgressionOutcome.Execute(
            ctx.Source,
            ctx.FixtureId,
            [ctx.Match],
            [other],
            _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StageNotInCompetition);
    }

    [Fact]
    public void Execute_applies_one_leg_when_round_has_no_tie_format()
    {
        var competitionId = CompetitionId.New();
        var stage = Stage.Create(
            competitionId,
            new StageName("QF"),
            SampleRegulations.Standard(),
            _clock);
        var downstream = CreateDownstreamKnockout(competitionId, "SF", "SF1-A");
        stage.AddRound("R1", tieFormat: null, _clock);
        stage.AddSlot("KO-A");
        stage.AddSlot("KO-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        var home = EntryId.New();
        var away = EntryId.New();
        var (fixtureId, match) = AttachFinishedMatch(stage, home, away, homeGoals: 1, awayGoals: 0);
        stage.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    new ProgressionDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [stage, downstream]);

        var instructions = ApplyProgressionOutcome.Execute(stage, fixtureId, [match], [stage, downstream], _clock);

        instructions.Should().ContainSingle();
        instructions[0].EntryId.Should().Be(home);
        downstream.FindSlot("SF1-A")!.EntryId.Should().Be(home);
    }

    [Fact]
    public void Execute_rejects_when_fixture_is_under_matchday()
    {
        var competitionId = CompetitionId.New();
        var stage = Stage.Create(
            competitionId,
            new StageName("League"),
            SampleRegulations.Standard(),
            _clock);
        var downstream = CreateDownstreamKnockout(competitionId, "SF", "SF1-A");
        var matchday = stage.AddMatchday(1, _clock);
        stage.AddSlot("KO-A");
        stage.AddSlot("KO-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        var fixture = stage.AddFixture(matchday.Id, _clock, "KO-A", "KO-B", "P1");
        var home = EntryId.New();
        var away = EntryId.New();
        var match = Match.Create(stage.CompetitionId, stage.Id, home, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, legIndex: 1, _clock);
        Finish(match, homeGoals: 1, awayGoals: 0);
        stage.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(PathKey(fixture),
                    ProgressionOutcome.Loser,
                    ProgressionDestination.ForSlot(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [stage, downstream]);

        var act = () => ApplyProgressionOutcome.Execute(stage, fixture.Id, [match], [stage, downstream], _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.TieFormatRequired);
        downstream.FindSlot("SF1-A")!.EntryId.Should().BeNull();
    }

    [Fact]
    public void ReplaceProgressionRules_rejects_place_destination_on_source_stage()
    {
        var stage = CreateKnockoutStage(CompetitionId.New(), "QF", ["KO-A", "KO-B", "SF1-A"]);
        var fixture = AddBoundFixture(stage);

        var act = () => stage.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath(PathKey(fixture),
                    ProgressionOutcome.Winner,
                    new ProgressionDestination(stage.Id, "SF1-A"))
            ]),
            _clock,
            [stage]);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(RulesErrorCodes.ProgressionSameStageDestination);
    }

    [Fact]
    public void Assemble_maps_match_fields_without_sports_decisions()
    {
        var stage = CreateKnockoutStage(CompetitionId.New(), "Knockout", ["SF1-A"]);
        var home = EntryId.New();
        var away = EntryId.New();
        var fixture = stage.AddFixture(stage.Rounds[0].Id, _clock);
        var match = Match.Create(stage.CompetitionId, stage.Id, home, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, legIndex: 1, _clock);

        var snapshot = FixtureConfrontationSnapshotAssembler.Assemble(fixture, [match]);

        snapshot.FixtureId.Should().Be(fixture.Id);
        snapshot.Legs.Should().ContainSingle();
        var leg = snapshot.Legs[0];
        leg.LegIndex.Should().Be(1);
        leg.MatchId.Should().Be(match.Id);
        leg.HomeEntryId.Should().Be(home);
        leg.AwayEntryId.Should().Be(away);
        leg.Status.Should().Be(MatchStatus.Scheduled);
        leg.Score.Should().BeNull();
        leg.ExtraTimePlayed.Should().BeFalse();
        leg.PenaltyShootoutScore.Should().BeNull();
    }

    private static string PathKey(Fixture fixture) =>
        fixture.BracketPairKey
        ?? throw new InvalidOperationException($"Fixture '{fixture.Id}' has no BracketPairKey.");

    private SelfStageContext CreateSelfStageContext(int homeGoals, int awayGoals, bool withLoserPath)
    {
        var competitionId = CompetitionId.New();
        var source = Stage.Create(competitionId, new StageName("Knockout"), SampleRegulations.Standard(), _clock);
        var downstream = Stage.Create(competitionId, new StageName("SemiFinal"), SampleRegulations.Standard(), _clock);
        source.AddRound("R1", new TieFormat(TieFormat.SingleLeg, aggregateScoring: false), _clock);
        downstream.AddRound("SF", _clock);
        source.AddSlot("KO-A");
        source.AddSlot("KO-B");
        downstream.AddSlot("SF1-A");
        if (withLoserPath)
        {
            downstream.AddSlot("Consolante-1");
        }

        source.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        var home = EntryId.New();
        var away = EntryId.New();
        var (fixtureId, match) = AttachFinishedMatch(source, home, away, homeGoals, awayGoals);

        var paths = new List<ProgressionPath>
        {
            new("P1", ProgressionOutcome.Winner, new ProgressionDestination(downstream.Id, "SF1-A"))
        };
        if (withLoserPath)
        {
            paths.Add(
                new ProgressionPath("P1",
                    ProgressionOutcome.Loser,
                    new ProgressionDestination(downstream.Id, "Consolante-1")));
        }

        source.ReplaceProgressionRules(new ProgressionRules(paths), _clock, [source, downstream]);
        return new SelfStageContext(source, downstream, fixtureId, match, home, away);
    }

    private Stage CreateDownstreamKnockout(
        CompetitionId competitionId,
        string name,
        params string[] destinationSlotKeys)
    {
        var downstream = Stage.Create(competitionId, new StageName(name), SampleRegulations.Standard(), _clock);
        downstream.AddRound("Next", _clock);
        foreach (var key in destinationSlotKeys)
        {
            downstream.AddSlot(key);
        }

        return downstream;
    }

    private Stage CreateKnockoutStage(CompetitionId competitionId, string name, string[] slotKeys)
    {
        var stage = Stage.Create(competitionId, new StageName(name), SampleRegulations.Standard(), _clock);
        stage.AddRound("R1", new TieFormat(TieFormat.SingleLeg, aggregateScoring: false), _clock);
        foreach (var key in slotKeys)
        {
            stage.AddSlot(key);
        }

        if (slotKeys.Length >= 2 && slotKeys.Length % 2 == 0)
        {
            stage.SeedEntryRoundBracketPairs();
        }

        return stage;
    }

    private Fixture AddBoundFixture(Stage stage)
    {
        if (stage.BracketPairs.Count == 0)
        {
            var slots = stage.Slots.Select(s => s.SlotKey).ToList();
            if (slots.Count >= 2)
            {
                stage.ReplaceBracketPairs([new BracketPair("P1", slots[0], slots[1])]);
            }
            else
            {
                if (stage.FindSlot("KO-A") is null)
                {
                    stage.AddSlot("KO-A");
                }

                if (stage.FindSlot("KO-B") is null)
                {
                    stage.AddSlot("KO-B");
                }

                stage.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
            }
        }

        var pair = stage.BracketPairs.FirstOrDefault(p => stage.FindFixtureByBracketPairKey(p.PairKey) is null)
                   ?? throw new InvalidOperationException("No free BracketPair for fixture.");
        return stage.AddFixture(stage.Rounds[0].Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);
    }

    private (FixtureId FixtureId, Match Match) AttachFinishedMatch(
        Stage stage,
        EntryId home,
        EntryId away,
        int homeGoals,
        int awayGoals)
    {
        var fixture = AddBoundFixture(stage);
        var match = Match.Create(stage.CompetitionId, stage.Id, home, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, legIndex: 1, _clock);
        Finish(match, homeGoals, awayGoals);
        return (fixture.Id, match);
    }

    private void Finish(Match match, int homeGoals, int awayGoals)
    {
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(homeGoals, awayGoals)), _clock);
    }

    private sealed record SelfStageContext(
        Stage Source,
        Stage Downstream,
        FixtureId FixtureId,
        Match Match,
        EntryId Home,
        EntryId Away);
}

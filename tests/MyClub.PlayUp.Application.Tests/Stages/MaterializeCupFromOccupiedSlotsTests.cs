// -----------------------------------------------------------------------
// <copyright file="MaterializeCupFromOccupiedSlotsTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class MaterializeCupFromOccupiedSlotsTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 26, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Execute_creates_positional_fixture_and_single_leg_match()
    {
        var competition = CreateCompetition.Execute("Cup-C2", _clock);
        var stage = CreateSemiStage(competition.Id);
        var a = EntryId.New();
        var b = EntryId.New();
        stage.ApplyResolvedEntry("SF1-A", a, _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF1-B", b, _clock, ResolutionProvenance.Unverified());

        EnsureCupMaterializeReady(stage);
        var result = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["P1"],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

        result.CreatedMatches.Should().HaveCount(1);
        result.AlreadyComplete.Should().BeFalse();
        result.CreatedMatches[0].HomeEntryId.Should().Be(a);
        result.CreatedMatches[0].AwayEntryId.Should().Be(b);

        var fixture = stage.Rounds[0].Fixtures.Should().ContainSingle().Subject;
        fixture.SlotAKey.Should().Be("SF1-A");
        fixture.SlotBKey.Should().Be("SF1-B");
        fixture.BracketPairKey.Should().Be("P1");
        fixture.Attachments.Should().ContainSingle().Which.LegIndex.Should().Be(1);
    }

    [Fact]
    public void Execute_two_legs_creates_mirrored_matches_on_same_fixture()
    {
        var competition = CreateCompetition.Execute("Cup-C2-2L", _clock);
        var stage = CreateSemiStage(
            competition.Id,
            new TieFormat(TieFormat.TwoLegs, true));
        var a = EntryId.New();
        var b = EntryId.New();
        stage.ApplyResolvedEntry("SF1-A", a, _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF1-B", b, _clock, ResolutionProvenance.Unverified());

        EnsureCupMaterializeReady(stage);
        var result = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["P1"],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

        result.CreatedMatches.Should().HaveCount(2);
        result.CreatedMatches[0].HomeEntryId.Should().Be(a);
        result.CreatedMatches[0].AwayEntryId.Should().Be(b);
        result.CreatedMatches[1].HomeEntryId.Should().Be(b);
        result.CreatedMatches[1].AwayEntryId.Should().Be(a);
        stage.Rounds[0].Fixtures.Should().ContainSingle();
        stage.Rounds[0].Fixtures[0].BracketPairKey.Should().Be("P1");
        stage.Rounds[0].Fixtures[0].Attachments.Should().HaveCount(2);
    }

    [Fact]
    public void Execute_without_keys_and_without_plan_entire_round_is_refused()
    {
        var competition = CreateCompetition.Execute("Cup-C2-Selection", _clock);
        var stage = CreateSemiStage(competition.Id);
        stage.ApplyResolvedEntry("SF1-A", EntryId.New(), _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF1-B", EntryId.New(), _clock, ResolutionProvenance.Unverified());
        EnsureCupMaterializeReady(stage);

        var act = () => MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.CupRoundPlanSelectionRequired);
        stage.Rounds[0].Fixtures.Should().BeEmpty();
    }

    [Fact]
    public void Execute_with_keys_plans_only_those_pairs()
    {
        var competition = CreateCompetition.Execute("Cup-C2-Keys", _clock);
        var stage = CreateSemiStage(competition.Id);
        stage.ApplyResolvedEntry("SF1-A", EntryId.New(), _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF1-B", EntryId.New(), _clock, ResolutionProvenance.Unverified());
        EnsureCupMaterializeReady(stage);

        var result = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["P1"],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

        result.CreatedMatches.Should().ContainSingle();
        stage.FindFixtureByBracketPairKey("P1").Should().NotBeNull();
        stage.FindFixtureByBracketPairKey("P2").Should().BeNull();
    }

    [Fact]
    public void Execute_omit_materializes_occupied_and_still_unknown_pairs()
    {
        var competition = CreateCompetition.Execute("Cup-C2-Partial-Eligible", _clock);
        var stage = CreateSemiStage(competition.Id);
        stage.ApplyResolvedEntry("SF1-A", EntryId.New(), _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF1-B", EntryId.New(), _clock, ResolutionProvenance.Unverified());

        // P2 slots are still vacant: a cup pair may be planned before both sides are known.
        EnsureCupMaterializeReady(stage);
        var result = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);

        result.CreatedMatches.Should().HaveCount(2);
        result.CreatedMatches.Should().ContainSingle(match => match.ParticipantsResolved);
        result.CreatedMatches.Should().ContainSingle(match => !match.ParticipantsResolved);
        stage.FindFixtureByBracketPairKey("P1").Should().NotBeNull();
        stage.FindFixtureByBracketPairKey("P2").Should().NotBeNull();
    }

    [Fact]
    public void Execute_materializes_the_side_left_vacant_when_only_one_slot_is_occupied()
    {
        var competition = CreateCompetition.Execute("Cup-C2-Same", _clock);
        var stage = CreateSemiStage(competition.Id);
        var same = EntryId.New();
        stage.ApplyResolvedEntry("SF1-B", same, _clock, ResolutionProvenance.Unverified());
        stage.FindSlot("SF1-A")!.EntryId.Should().BeNull();
        stage.FindSlot("SF1-B")!.EntryId.Should().Be(same);

        EnsureCupMaterializeReady(stage);
        var result = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["P1"],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        var match = result.CreatedMatches.Should().ContainSingle().Subject;
        match.HomeEntryId.Should().BeNull();
        match.AwayEntryId.Should().Be(same);
    }

    [Fact]
    public void Execute_attaches_matches_when_progression_skeleton_fixtures_exist()
    {
        var competition = CreateCompetition.Execute("Cup-skeleton-fixtures", _clock);
        var stage = CreateSemiStage(competition.Id);
        _ = stage.AddFixture(stage.Rounds[0].Id, _clock, "SF1-A", "SF1-B", "P1");
        _ = stage.AddFixture(stage.Rounds[0].Id, _clock, "SF2-A", "SF2-B", "P2");
        stage.ApplyResolvedEntry("SF1-A", EntryId.New(), _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF1-B", EntryId.New(), _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF2-A", EntryId.New(), _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF2-B", EntryId.New(), _clock, ResolutionProvenance.Unverified());

        EnsureCupMaterializeReady(stage);
        var result = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);

        result.AlreadyComplete.Should().BeFalse();
        result.CreatedMatches.Should().HaveCount(2);
        stage.Rounds[0].Fixtures.Should().HaveCount(2);
        stage.Rounds[0].Fixtures.Should().OnlyContain(fixture => fixture.Attachments.Count == 1);
    }

    [Fact]
    public void Execute_omit_when_all_pairs_materialized_is_already_complete()
    {
        var competition = CreateCompetition.Execute("Cup-C2-Idem", _clock);
        var stage = CreateSemiStage(competition.Id);
        var a = EntryId.New();
        var b = EntryId.New();
        stage.ApplyResolvedEntry("SF1-A", a, _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF1-B", b, _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF2-A", EntryId.New(), _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF2-B", EntryId.New(), _clock, ResolutionProvenance.Unverified());

        EnsureCupMaterializeReady(stage);
        MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), null, [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>(), planEntireRound: true);
        var second =
            MaterializeCupFromOccupiedSlots.Execute(
                competition,
                stage,
                stage.DrawsOf(),
                null,
                [],
                _clock,
                [stage],
                new Dictionary<StageId, StageStandingPenalties>(),
                planEntireRound: true);

        second.CreatedMatches.Should().BeEmpty();
        second.AlreadyComplete.Should().BeTrue();
        second.AttachedMatchIds.Should().BeEmpty();
    }

    [Fact]
    public void Execute_explicit_already_materialized_pair_fails()
    {
        var competition = CreateCompetition.Execute("Cup-C2-Explicit-Fail", _clock);
        var stage = CreateSemiStage(competition.Id);
        stage.ApplyResolvedEntry("SF1-A", EntryId.New(), _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF1-B", EntryId.New(), _clock, ResolutionProvenance.Unverified());

        EnsureCupMaterializeReady(stage);
        MaterializeCupFromOccupiedSlots.Execute(competition, stage, stage.DrawsOf(), ["P1"], [], _clock, [stage], new Dictionary<StageId, StageStandingPenalties>());
        var act = () => MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["P1"],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.MaterializationFailure);
    }

    [Fact]
    public void Execute_rejects_partial_legs_when_fixture_bound_to_pair()
    {
        var competition = CreateCompetition.Execute("Cup-C2-Partial", _clock);
        var stage = CreateSemiStage(
            competition.Id,
            new TieFormat(TieFormat.TwoLegs, true));
        var a = EntryId.New();
        var b = EntryId.New();
        stage.ApplyResolvedEntry("SF1-A", a, _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF1-B", b, _clock, ResolutionProvenance.Unverified());
        var fixture = stage.AddFixture(stage.Rounds[0].Id, _clock, "SF1-A", "SF1-B", "P1");
        var leg1 = Match.Create(competition.Id, stage.Id, a, b, _clock);
        stage.AttachMatch(fixture.Id, leg1.Id, 1, _clock);

        EnsureCupMaterializeReady(stage);
        var act = () => MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["P1"],
            [leg1],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.MaterializationFailure);
    }

    [Fact]
    public void Execute_materializes_a_pair_when_one_slot_is_still_empty()
    {
        var competition = CreateCompetition.Execute("Cup-C2-Empty", _clock);
        var stage = CreateSemiStage(competition.Id);
        var home = EntryId.New();
        stage.ApplyResolvedEntry("SF1-A", home, _clock, ResolutionProvenance.Unverified());

        EnsureCupMaterializeReady(stage);
        var result = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["P1"],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        var match = result.CreatedMatches.Should().ContainSingle().Subject;
        match.HomeEntryId.Should().Be(home);
        match.AwayEntryId.Should().BeNull();
        stage.FindSlot("SF1-B")!.EntryId.Should().BeNull();
    }

    [Fact]
    public void Execute_rejects_unknown_pair_key()
    {
        var competition = CreateCompetition.Execute("Cup-C2-Unknown", _clock);
        var stage = CreateSemiStage(competition.Id);
        stage.ApplyResolvedEntry("SF1-A", EntryId.New(), _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF1-B", EntryId.New(), _clock, ResolutionProvenance.Unverified());

        EnsureCupMaterializeReady(stage);
        var act = () => MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["PX"],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.MaterializationFailure);
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("P1", "P1")]
    [InlineData("PPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPP")]
    public void Execute_rejects_an_invalid_pair_key_list_as_an_invalid_request(params string[] pairKeys)
    {
        var competition = CreateCompetition.Execute("Cup-C2-BadKey", _clock);
        var stage = CreateSemiStage(competition.Id);
        stage.ApplyResolvedEntry("SF1-A", EntryId.New(), _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF1-B", EntryId.New(), _clock, ResolutionProvenance.Unverified());

        EnsureCupMaterializeReady(stage);
        var act = () => MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            pairKeys,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.MaterializationPairKeyInvalid);
    }

    [Fact]
    public void Execute_rejects_when_stage_running()
    {
        var competition = CreateCompetition.Execute("Cup-C2-Run", _clock);
        var stage = CreateSemiStage(competition.Id);
        var a = EntryId.New();
        var b = EntryId.New();
        var c = EntryId.New();
        var d = EntryId.New();
        stage.ApplyResolvedEntry("SF1-A", a, _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF1-B", b, _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF2-A", c, _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF2-B", d, _clock, ResolutionProvenance.Unverified());
        EnsureCupMaterializeReady(stage);
        var semiMaterialized = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        StartStageTestSupport.ExecuteForLoadedMatches(stage, _clock, semiMaterialized.CreatedMatches);

        var act = () => MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["P1"],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void Execute_allows_when_competition_running_and_stage_draft()
    {
        var competition = CreateCompetition.Execute("Cup-C2-Late", _clock);
        competition.AddEntry(TeamId.New(), "A", _clock);
        competition.AddEntry(TeamId.New(), "Second", _clock);
        competition.AddStage(StageId.New(), _clock);
        competition.Prepare(_clock);
        competition.Start(_clock);

        var stage = CreateSemiStage(competition.Id);
        var a = EntryId.New();
        var b = EntryId.New();
        stage.ApplyResolvedEntry("SF1-A", a, _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF1-B", b, _clock, ResolutionProvenance.Unverified());

        EnsureCupMaterializeReady(stage);
        var result = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["P1"],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

        result.CreatedMatches.Should().HaveCount(1);
        result.AlreadyComplete.Should().BeFalse();
    }

    [Fact]
    public void Execute_rejects_when_competition_suspended()
    {
        var competition = CreateCompetition.Execute("Cup-C2-Susp", _clock);
        competition.AddEntry(TeamId.New(), "A", _clock);
        competition.AddEntry(TeamId.New(), "Second", _clock);
        competition.AddStage(StageId.New(), _clock);
        competition.Prepare(_clock);
        competition.Start(_clock);
        competition.Suspend(_clock);

        var stage = CreateSemiStage(competition.Id);
        stage.ApplyResolvedEntry("SF1-A", EntryId.New(), _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("SF1-B", EntryId.New(), _clock, ResolutionProvenance.Unverified());

        EnsureCupMaterializeReady(stage);
        var act = () => MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["P1"],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void Composition_progression_then_materialize_from_slots()
    {
        var competition = CreateCompetition.Execute("Cup-C2-Comp", _clock);
        var qf = Stage.Create(competition.Id, new StageName("QF"), SampleRegulations.Standard(), _clock);
        var sf = CreateSemiStage(competition.Id);
        var home = EntryId.New();
        var away = EntryId.New();
        var qfRound = qf.AddRound("Tour", new TieFormat(TieFormat.SingleLeg, false), _clock);
        qf.AddSlot("QF1-A");
        qf.AddSlot("QF1-B");
        qf.ReplaceBracketPairs([new BracketPair("P1", "QF1-A", "QF1-B")]);
        qf.ApplyResolvedEntry("QF1-A", home, _clock, ResolutionProvenance.Unverified());
        qf.ApplyResolvedEntry("QF1-B", away, _clock, ResolutionProvenance.Unverified());
        var qfFixture = qf.AddFixture(qfRound.Id, _clock, "QF1-A", "QF1-B", "P1");
        var qfMatch = Match.Create(competition.Id, qf.Id, home, away, _clock);
        qf.AttachMatch(qfFixture.Id, qfMatch.Id, 1, _clock);
        qfMatch.Start(_clock);
        qfMatch.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        CompetitionInboundFeeds.ReplaceProgressionRules(
            qf,
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    PathDestination.ForPopulation(sf.Id)),
                new ProgressionPath("P1",
                    ProgressionOutcome.Loser,
                    PathDestination.ForPopulation(sf.Id))
            ]),
            _clock,
            [qf]);

        ApplyProgressionOutcome.Execute(qf, qfFixture.Id, [qfMatch], [qf, sf], _clock);
        sf.CompositionEntries.Select(e => e.EntryId).Should().BeEquivalentTo([home, away]);
        sf.FindSlot("SF1-A")!.EntryId.Should().BeNull();
        sf.FindSlot("SF1-B")!.EntryId.Should().BeNull();
        sf.ApplyResolvedEntry("SF1-A", home, _clock, ResolutionProvenance.Unverified());
        sf.ApplyResolvedEntry("SF1-B", away, _clock, ResolutionProvenance.Unverified());

        EnsureCupMaterializeReady(sf);
        var result = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            sf,
            sf.DrawsOf(),
            ["P1"],
            [],
            _clock,
            [sf],
            new Dictionary<StageId, StageStandingPenalties>());

        result.CreatedMatches.Should().HaveCount(1);
        result.CreatedMatches[0].HomeEntryId.Should().Be(home);
        result.CreatedMatches[0].AwayEntryId.Should().Be(away);
        sf.Rounds[0].Fixtures.Should().ContainSingle().Which.BracketPairKey.Should().Be("P1");
    }

    private Stage CreateSemiStage(CompetitionId competitionId, TieFormat? tieFormat = null)
    {
        var stage = Stage.Create(competitionId, new StageName("SF"), SampleRegulations.Standard(), _clock);
        stage.AddRound("Semi-Finals", tieFormat, _clock);
        stage.AddSlot("SF1-A");
        stage.AddSlot("SF1-B");
        stage.AddSlot("SF2-A");
        stage.AddSlot("SF2-B");
        stage.SeedEntryRoundBracketPairs();
        return stage;
    }

    private void EnsureCupMaterializeReady(Stage stage)
    {
        if (stage.Status is StageStatus.Ready)
        {
            return;
        }

        stage.Prepare(_clock);
    }
}

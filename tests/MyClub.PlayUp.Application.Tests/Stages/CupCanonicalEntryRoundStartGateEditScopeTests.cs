// -----------------------------------------------------------------------
// <copyright file="CupCanonicalEntryRoundStartGateEditScopeTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

/// <summary>
/// Edit/read callers use stage-only or competition-scoped <see cref="CupCanonicalEntryRoundStartGate"/>;
/// Start readiness uses <see cref="CupEntryRoundStartRules"/> (not expanded here).
/// </summary>
public sealed class CupCanonicalEntryRoundStartGateEditScopeTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 7, 16, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Stage_only_gate_returns_false_when_no_canonical_pairs_explicit_topology()
    {
        var stage = CreateExplicitSemiFinalStage(CompetitionId.New(), true);

        CupCanonicalEntryRoundStartGate.TryGetCanonicalEntryRoundProgress(
                stage,
                out var canonical,
                out var incomplete)
            .Should()
            .BeFalse();
        canonical.Should().Be(0);
        incomplete.Should().Be(0);
        CupCanonicalEntryRoundStartGate.BlocksStart(stage, [stage]).Should().BeFalse();
    }

    [Fact]
    public void Competition_scoped_gate_returns_false_when_no_canonical_pairs_explicit_topology()
    {
        var (competition, source, destination) = CreateExplicitSemiFinalCompetition(false);

        CupCanonicalEntryRoundStartGate.BlocksStart(competition, destination, destination.DrawsOf(), [source, destination], new Dictionary<StageId, StageStandingPenalties>())
            .Should()
            .BeFalse();
    }

    [Fact]
    public void Operational_exit_guard_denies_edits_when_attached_matches_on_non_canonical_topology()
    {
        var destination = CreateExplicitSemiFinalStage(CompetitionId.New(), true);
        AttachScheduledMatch(destination);
        PrepareStage.Execute(destination, new[] { destination }.DrawsByStage(), [destination], _clock);

        StructureOperationalExitEditGuard.DenialCode(destination, true)
            .Should()
            .Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void Operational_exit_guard_allows_edits_via_has_undetermined_bracket_pairs_on_explicit_topology()
    {
        var destination = CreateExplicitSemiFinalStage(CompetitionId.New(), false);
        AttachScheduledMatch(destination);
        PrepareStage.Execute(destination, new[] { destination }.DrawsByStage(), [destination], _clock);

        CupCanonicalEntryRoundStartGate.BlocksStart(destination, [destination]).Should().BeTrue();
        StructureOperationalExitEditGuard.DenialCode(destination, true)
            .Should()
            .BeNull();
    }

    [Fact]
    public void Operational_exit_guard_allows_edits_when_attached_matches_on_canonical_incomplete_entry()
    {
        var competition = CreateCompetition.Execute("Cup-canonical-edit", _clock);
        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Cup(4), _clock, [], TestStageDraws.Empty).Stage;
        var entries = Enumerable.Range(0, 2)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        stage.ApplyResolvedEntry("S1", entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry("S2", entries[1], _clock, ResolutionProvenance.NonVerifiee());
        var pair = stage.BracketPairs[0];
        var fixture = stage.AddFixture(stage.Rounds[0].Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);
        var match = Match.Create(competition.Id, stage.Id, entries[0], entries[1], _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        CupCanonicalEntryRoundStartGate.BlocksStart(stage, [stage]).Should().BeTrue();
        StructureOperationalExitEditGuard.DenialCode(stage, true).Should().BeNull();
    }

    [Fact]
    public void Structure_ready_actions_exclude_slot_assign_when_attached_matches_on_non_canonical_topology()
    {
        var (competition, source, destination) = CreateExplicitSemiFinalCompetition(
            false,
            false);
        AttachScheduledMatch(destination);
        PrepareStage.Execute(destination, new[] { source, destination }.DrawsByStage(), [source, destination], _clock);

        var view = StructureViewAssembler.Assemble(competition, [source, destination], new[] { source, destination }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var hub = view.Stages.Should().ContainSingle(stage => stage.StageId == destination.Id.Value).Subject;

        hub.Actions.Should().Contain(StructureViewAssembler.ActionRenameStage);
        hub.Actions.Should().NotContain(StructureViewAssembler.ActionAssignEntryToSlot);
    }

    [Fact]
    public void TryGetDisabledReasonCode_prioritizes_incomplete_entry_round_before_unmaterialized()
    {
        var competition = CreateCompetition.Execute("Cup-priority", _clock);
        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Cup(4), _clock, [], TestStageDraws.Empty).Stage;
        _ = Enumerable.Range(0, 4)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock))
            .ToArray();
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        StageStartReadinessGuard.TryGetDisabledReasonCode(
                stage,
                stage.DrawsOf(),
                competition,
                [],
                [stage],
                new Dictionary<StageId, StageStandingPenalties>())
            .Should()
            .Be(StageStartReadinessGuard.DisabledIncompleteEntryRound);
    }

    private (Competition Competition, Stage Source, Stage Destination) CreateExplicitSemiFinalCompetition(
        bool bothSlotsFilled,
        bool prepareDestination = true)
    {
        var competition = CreateCompetition.Execute("Explicit-SF", _clock);
        var source = Stage.Create(competition.Id, new StageName("QF"), SampleRegulations.Standard(), _clock);
        competition.AddStage(source.Id, _clock);
        var sourceRound = source.AddRound("QF", null, _clock);
        source.AddSlot("KO-A");
        source.AddSlot("KO-B");
        source.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        source.AddFixture(sourceRound.Id, _clock, "KO-A", "KO-B", "P1");

        var destination = CreateExplicitSemiFinalStage(competition.Id, bothSlotsFilled);
        competition.AddStage(destination.Id, _clock);
        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    PathDestination.ForSlot(destination.Id, "SF1-B"))
            ]),
            _clock,
            [source, destination]);
        if (prepareDestination)
        {
            destination.Prepare(_clock);
        }

        return (competition, source, destination);
    }

    private Stage CreateExplicitSemiFinalStage(CompetitionId competitionId, bool bothSlotsFilled)
    {
        var destination = Stage.Create(competitionId, new StageName("SF"), SampleRegulations.Standard(), _clock);
        var destinationRound = destination.AddRound("SF", null, _clock);
        destination.AddSlot("SF1-A");
        destination.AddSlot("SF1-B");
        destination.ReplaceBracketPairs([new BracketPair("P1", "SF1-A", "SF1-B")]);
        destination.AddFixture(destinationRound.Id, _clock, "SF1-A", "SF1-B", "P1");
        var first = EntryId.New();
        var second = EntryId.New();
        destination.ReplaceAffectationAuthoring([first, second], _clock);
        destination.AssignEntryToSlot("SF1-A", first, CompetitionInboundFeeds.For(destination, [destination]), _clock);
        if (bothSlotsFilled)
        {
            destination.AssignEntryToSlot("SF1-B", second, CompetitionInboundFeeds.For(destination, [destination]), _clock);
        }

        return destination;
    }

    private void AttachScheduledMatch(Stage stage)
    {
        var fixture = stage.Rounds[0].Fixtures[0];
        var match = Match.Create(stage.CompetitionId, stage.Id, EntryId.New(), EntryId.New(), _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
    }
}

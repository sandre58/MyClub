// -----------------------------------------------------------------------
// <copyright file="DeletePlacedEntryTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Competitions;

public sealed class DeletePlacedEntryTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 28, 14, 0, 0, TimeSpan.Zero));
    private readonly RecordingMatchRepository _matches = new();

    private static void RefuseStart(Competition competition, Stage stage, IReadOnlyList<Match> matches)
    {
        var act = () => StageStartReadinessGuard.EnsureReadyToStart(
            stage,
            stage.DrawsOf(),
            competition,
            StageStartReadinessGuard.ToSummaryRows(matches),
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        act.Should().Throw<ApplicationFailureException>();
    }

    [Fact]
    public void DeleteEntry_on_draft_cup_clears_direct_slot_and_assignment()
    {
        var (competition, stage, entries) = CreatePlacedCup(4);
        var deleted = entries[0];
        var remainingSlots = stage.Slots
            .Where(slot => slot.EntryId is { } occupant && !occupant.Equals(deleted))
            .Select(slot => (slot.SlotKey, slot.EntryId))
            .ToArray();

        Delete(competition, deleted, [stage]);

        stage.Slots.Should().ContainSingle(slot => slot.EntryId == null);
        stage.Slots.Where(slot => slot.EntryId is not null)
            .Select(slot => (slot.SlotKey, slot.EntryId))
            .Should().Equal(remainingSlots);
        stage.DirectAssignments.Should().NotContain(assignment => assignment.EntryId.Equals(deleted));
        competition.Entries.Should().NotContain(entry => entry.Id.Equals(deleted));
    }

    [Fact]
    public void DeleteEntry_on_draft_cup_clears_applied_draw_slot()
    {
        var (competition, stage, _) = CreateDrawnCup(4);
        var deleted = stage.FindSlot("S1")!.EntryId!.Value;

        Delete(competition, deleted, [stage]);

        stage.FindSlot("S1")!.EntryId.Should().BeNull();
        stage.FindSlot("S1")!.ResolutionProvenance.Should().BeNull();
        stage.DirectAssignments.Should().BeEmpty();
        stage.Slots.Count(slot => slot.EntryId is not null).Should().Be(3);
    }

    [Fact]
    public void DeleteEntry_on_draft_multi_round_cup_clears_entry_round_slot()
    {
        var competition = CreateCompetition.Execute("Cup tree", _clock);
        var entries = AddTeams(competition, 4);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(2, 2, false),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        stage.ReplaceManualEntries(entries, _clock);
        PlaceAll(stage, entries);
        var deleted = stage.FindSlot("S1")!.EntryId!.Value;

        Delete(competition, deleted, [stage]);

        stage.FindSlot("S1")!.EntryId.Should().BeNull();
        stage.DirectAssignments.Should().NotContain(assignment => assignment.EntryId.Equals(deleted));
        stage.Slots.Where(slot => slot.EntryId is not null).Should().HaveCount(3);
    }

    [Fact]
    public void DeleteEntry_on_draft_swiss_clears_the_case()
    {
        var (competition, stage, entries) = CreatePlacedSwiss(4);
        var deleted = entries[0];
        var slotKey = stage.Slots.Single(slot => slot.EntryId is { } occupant && occupant.Equals(deleted)).SlotKey;

        Delete(competition, deleted, [stage]);

        stage.FindSlot(slotKey)!.EntryId.Should().BeNull();
        stage.DirectAssignments.Should().NotContain(assignment => assignment.EntryId.Equals(deleted));
        stage.SwissByeHistory.Should().BeEmpty();
    }

    [Fact]
    public void DeleteEntry_on_draft_odd_swiss_clears_the_bye_case()
    {
        var (competition, stage, entries) = CreatePlacedSwiss(5);
        var byeSlot = stage.Slots.Single(slot => slot.SlotKey == "S5");
        var deleted = byeSlot.EntryId!.Value;
        entries.Should().Contain(deleted);
        stage.SwissByeHistory.Should().BeEmpty();

        Delete(competition, deleted, [stage]);

        stage.FindSlot("S5")!.EntryId.Should().BeNull();
        stage.SwissByeHistory.Should().BeEmpty();
        stage.DirectAssignments.Should().NotContain(assignment => assignment.EntryId.Equals(deleted));
    }

    [Fact]
    public void DeleteEntry_clears_slot_when_team_left_manual_entries_in_draft()
    {
        var (competition, stage, entries) = CreatePlacedCup(4);
        var deleted = entries[0];
        stage.ReplaceManualEntries(entries.Where(id => !id.Equals(deleted)).ToArray(), _clock);
        stage.FindSlot("S1")!.EntryId.Should().Be(deleted);

        Delete(competition, deleted, [stage]);

        stage.FindSlot("S1")!.EntryId.Should().BeNull();
        stage.DirectAssignments.Should().NotContain(assignment => assignment.EntryId.Equals(deleted));
    }

    [Fact]
    public void DeleteEntry_is_refused_when_ready_stage_holds_team_only_in_slot()
    {
        var (competition, stage, entries) = CreatePlacedCup(4);
        var deleted = entries[0];
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        stage.ReplaceManualEntries(entries.Where(id => !id.Equals(deleted)).ToArray(), _clock);
        var slotOccupant = stage.FindSlot("S1")!.EntryId;

        var act = () => Delete(competition, deleted, [stage]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.StructureLocked);
        competition.Entries.Should().Contain(entry => entry.Id.Equals(deleted));
        stage.FindSlot("S1")!.EntryId.Should().Be(slotOccupant);
        stage.DirectAssignments.Should().Contain(assignment => assignment.EntryId.Equals(deleted));
        _matches.Removed.Should().BeEmpty();
    }

    [Fact]
    public void DeleteEntry_is_refused_when_ready_cup_with_matches_holds_team_in_slot()
    {
        var (competition, stage, entries) = CreatePlacedCup(4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        var created = MaterializeCup(competition, stage);
        var deleted = entries[0];
        var slotOccupant = stage.Slots.Single(slot => slot.EntryId is { } occupant && occupant.Equals(deleted)).EntryId;

        var act = () => Delete(competition, deleted, [stage], created);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.StructureLocked);
        stage.Slots.Should().Contain(slot => slot.EntryId == slotOccupant);
        created.Should().OnlyContain(match => match.Status == MatchStatus.Scheduled);
        _matches.Removed.Should().BeEmpty();
    }

    [Fact]
    public void DeleteEntry_is_refused_when_ready_swiss_with_matches_holds_team_in_slot()
    {
        var (competition, stage, entries) = CreatePlacedSwiss(4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        var created = SwissCaseRoundOne.Materialize(competition, stage, stage.DrawsOf(), _clock, [stage]);
        var deleted = entries[0];

        var act = () => Delete(competition, deleted, [stage], created);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.StructureLocked);
        stage.Slots.Should().Contain(slot => slot.EntryId == deleted);
        created.Should().HaveCount(2);
        _matches.Removed.Should().BeEmpty();
    }

    [Fact]
    public void DeleteEntries_on_draft_clears_both_placed_teams()
    {
        var (competition, stage, entries) = CreatePlacedCup(4);

        DeleteEntries.Execute(
            competition,
            [entries[0], entries[1]],
            [stage],
            [],
            new Dictionary<StageId, StageSchedule>(),
            _matches,
            _clock);

        competition.Entries.Should().HaveCount(2);
        stage.Slots.Count(slot => slot.EntryId is null).Should().Be(2);
        stage.DirectAssignments.Should().HaveCount(2);
        stage.DirectAssignments.Should().NotContain(assignment =>
            assignment.EntryId.Equals(entries[0]) || assignment.EntryId.Equals(entries[1]));
    }

    [Fact]
    public void DeleteEntries_is_refused_when_one_team_is_held_by_a_ready_stage()
    {
        var competition = CreateCompetition.Execute("Lot", _clock);
        var draftTeams = AddTeams(competition, 4);
        var readyTeams = AddTeams(competition, 2);
        var draftStage = CreateManualCup(competition, draftTeams, "Draft cup");
        var readyStage = CreateManualCup(competition, readyTeams, "Ready cup");
        PrepareStage.Execute(readyStage, new[] { draftStage, readyStage }.DrawsByStage(), [draftStage, readyStage], _clock);

        var act = () => DeleteEntries.Execute(
            competition,
            [draftTeams[0], readyTeams[0]],
            [draftStage, readyStage],
            [],
            new Dictionary<StageId, StageSchedule>(),
            _matches,
            _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.StructureLocked);
    }

    [Fact]
    public void DeleteEntry_on_draft_championship_and_groups_keeps_existing_composition_cleanup()
    {
        var championship = CreateCompetition.Execute("Champ", _clock);
        var championshipTeams = AddTeams(championship, 4);
        var championshipStage = ConfigureStructure.Execute(
            championship,
            null,
            StructureIntent.Championship(),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        championshipStage.ReplaceManualEntries(championshipTeams, _clock);

        Delete(championship, championshipTeams[0], [championshipStage]);

        championshipStage.CompositionEntries.Should().NotContain(entry => entry.EntryId.Equals(championshipTeams[0]));
        championshipStage.ManualEntries.Should().NotContain(entry => entry.EntryId.Equals(championshipTeams[0]));

        var groups = CreateCompetition.Execute("Groups", _clock);
        var groupTeams = AddTeams(groups, 4);
        var groupsStage = ConfigureStructure.Execute(
            groups,
            null,
            StructureIntent.Groups(2, 2),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        groupsStage.ReplaceManualEntries(groupTeams, _clock);
        groupsStage.AssignEntryToGroup(groupsStage.Groups[0].Id, groupTeams[0]);
        groupsStage.AssignEntryToGroup(groupsStage.Groups[0].Id, groupTeams[1]);
        groupsStage.AssignEntryToGroup(groupsStage.Groups[1].Id, groupTeams[2]);
        groupsStage.AssignEntryToGroup(groupsStage.Groups[1].Id, groupTeams[3]);

        Delete(groups, groupTeams[0], [groupsStage]);

        groupsStage.Groups[0].EntryIds.Should().NotContain(groupTeams[0]);
        groupsStage.CompositionEntries.Should().NotContain(entry => entry.EntryId.Equals(groupTeams[0]));
    }

    [Fact]
    public void After_draft_cup_delete_start_waits_until_the_freed_place_is_occupied()
    {
        var (competition, stage, entries) = CreatePlacedCup(4);
        var deleted = entries[0];
        var freed = stage.Slots.Single(slot => slot.EntryId is { } occupant && occupant.Equals(deleted)).SlotKey;
        Delete(competition, deleted, [stage]);

        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        var created = MaterializeCup(competition, stage).ToList();
        created.Should().OnlyContain(match =>
            match.HomeEntryId != deleted && match.AwayEntryId != deleted);
        RefuseStart(competition, stage, created);

        var replacement = AddEntry.Execute(competition, "Replacement", _clock);
        stage.ReplaceManualEntries([.. entries.Where(id => !id.Equals(deleted)), replacement.Id], _clock);
        AssignEntryToSlot.Execute(
            stage,
            stage.DrawsOf(),
            freed,
            replacement.Id,
            expectedEntryId: null,
            competition,
            [stage],
            _clock,
            created);
        StageStartReadinessGuard.EnsureReadyToStart(
            stage,
            stage.DrawsOf(),
            competition,
            StageStartReadinessGuard.ToSummaryRows(created),
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        StartStage.Execute(stage, _clock, MaterializedParticipantSnapshots.FromMatches(created));
        stage.Status.Should().Be(StageStatus.Running);
    }

    [Fact]
    public void After_draft_multi_round_cup_delete_start_waits_until_the_freed_place_is_occupied()
    {
        var competition = CreateCompetition.Execute("Cup tree start", _clock);
        var entries = AddTeams(competition, 4);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(2, 2, false),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        stage.ReplaceManualEntries(entries, _clock);
        PlaceAll(stage, entries);
        var deleted = entries[0];
        var freed = stage.Slots.Single(slot => slot.EntryId is { } occupant && occupant.Equals(deleted)).SlotKey;
        Delete(competition, deleted, [stage]);

        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        var created = MaterializeCup(competition, stage).ToList();
        created.Should().OnlyContain(match =>
            match.HomeEntryId != deleted && match.AwayEntryId != deleted);
        RefuseStart(competition, stage, created);

        var replacement = AddEntry.Execute(competition, "Replacement", _clock);
        stage.ReplaceManualEntries([.. entries.Where(id => !id.Equals(deleted)), replacement.Id], _clock);
        AssignEntryToSlot.Execute(
            stage,
            stage.DrawsOf(),
            freed,
            replacement.Id,
            expectedEntryId: null,
            competition,
            [stage],
            _clock,
            created);
        StageStartReadinessGuard.EnsureReadyToStart(
            stage,
            stage.DrawsOf(),
            competition,
            StageStartReadinessGuard.ToSummaryRows(created),
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        StartStage.Execute(stage, _clock, MaterializedParticipantSnapshots.FromMatches(created));
        stage.Status.Should().Be(StageStatus.Running);
    }

    [Fact]
    public void After_draft_swiss_pair_delete_start_waits_until_the_freed_case_is_occupied()
    {
        var (competition, stage, entries) = CreatePlacedSwiss(4);
        var deleted = entries[0];
        var freed = stage.Slots.Single(slot => slot.EntryId is { } occupant && occupant.Equals(deleted)).SlotKey;
        Delete(competition, deleted, [stage]);

        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        var created = SwissCaseRoundOne.Materialize(competition, stage, stage.DrawsOf(), _clock, [stage]).ToList();
        created.Should().OnlyContain(match =>
            match.HomeEntryId != deleted && match.AwayEntryId != deleted);
        created.Should().ContainSingle();
        RefuseStart(competition, stage, created);

        var replacement = AddEntry.Execute(competition, "Replacement", _clock);
        stage.ReplaceManualEntries([.. entries.Where(id => !id.Equals(deleted)), replacement.Id], _clock);
        stage.AssignEntryToSlot(freed, replacement.Id, CompetitionInboundFeeds.For(stage, stage), _clock);
        created.AddRange(SwissCaseRoundOne.Materialize(competition, stage, stage.DrawsOf(), _clock, [stage]));
        StageStartReadinessGuard.EnsureReadyToStart(
            stage,
            stage.DrawsOf(),
            competition,
            StageStartReadinessGuard.ToSummaryRows(created),
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        StartStage.Execute(stage, _clock, MaterializedParticipantSnapshots.FromMatches(created));
        stage.Status.Should().Be(StageStatus.Running);

        foreach (var match in created)
        {
            match.Start(_clock);
            match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        }

        competition.Prepare(_clock);
        competition.Start(_clock);
        var next = GenerateNextRound.Execute(
            competition,
            stage,
            created,
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        next.CreatedMatches.Should().NotBeEmpty();
        next.CreatedMatches.Should().OnlyContain(match =>
            match.HomeEntryId != deleted && match.AwayEntryId != deleted);
    }

    [Fact]
    public void After_draft_swiss_bye_delete_start_waits_until_the_bye_case_is_occupied()
    {
        var (competition, stage, entries) = CreatePlacedSwiss(5);
        var deleted = stage.FindSlot("S5")!.EntryId!.Value;
        Delete(competition, deleted, [stage]);

        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        var created = SwissCaseRoundOne.Materialize(competition, stage, stage.DrawsOf(), _clock, [stage]).ToList();
        created.Should().HaveCount(2);
        stage.SwissByeHistory.Should().BeEmpty();
        RefuseStart(competition, stage, created);

        var replacement = AddEntry.Execute(competition, "Replacement", _clock);
        stage.ReplaceManualEntries([.. entries.Where(id => !id.Equals(deleted)), replacement.Id], _clock);
        stage.AssignEntryToSlot("S5", replacement.Id, CompetitionInboundFeeds.For(stage, stage), _clock);
        StageStartReadinessGuard.EnsureReadyToStart(
            stage,
            stage.DrawsOf(),
            competition,
            StageStartReadinessGuard.ToSummaryRows(created),
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        StartStage.Execute(stage, _clock, MaterializedParticipantSnapshots.FromMatches(created));
        stage.Status.Should().Be(StageStatus.Running);
        stage.SwissByeHistory.Should().ContainSingle().Which.EntryId.Should().Be(replacement.Id);
    }

    [Fact]
    public void After_draft_groups_delete_materialize_waits_until_the_group_is_filled()
    {
        var competition = CreateCompetition.Execute("Groups start", _clock);
        var entries = AddTeams(competition, 4);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups(2, 2),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        stage.ReplaceManualEntries(entries, _clock);
        stage.AssignEntryToGroup(stage.Groups[0].Id, entries[0]);
        stage.AssignEntryToGroup(stage.Groups[0].Id, entries[1]);
        stage.AssignEntryToGroup(stage.Groups[1].Id, entries[2]);
        stage.AssignEntryToGroup(stage.Groups[1].Id, entries[3]);
        Delete(competition, entries[0], [stage]);

        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        var materialize = () => MaterializeMatches.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            [],
            _clock,
            [stage]);
        materialize.Should().Throw<Exception>();

        var replacement = AddEntry.Execute(competition, "Replacement", _clock);
        stage.ReplaceManualEntries([entries[1], entries[2], entries[3], replacement.Id], _clock);
        stage.AssignEntryToGroup(stage.Groups[0].Id, replacement.Id);
        var created = MaterializeMatches.Execute(competition, stage, stage.DrawsOf(), [], _clock, [stage]);
        created.CreatedMatches.Should().OnlyContain(match =>
            match.HomeEntryId != entries[0] && match.AwayEntryId != entries[0]);
        StageStartReadinessGuard.EnsureReadyToStart(
            stage,
            stage.DrawsOf(),
            competition,
            StageStartReadinessGuard.ToSummaryRows(created.CreatedMatches),
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        StartStage.Execute(stage, _clock, MaterializedParticipantSnapshots.FromMatches(created.CreatedMatches));
        stage.Status.Should().Be(StageStatus.Running);
    }

    [Fact]
    public void After_draft_championship_delete_remaining_teams_can_materialize_and_start()
    {
        var competition = CreateCompetition.Execute("Champ start", _clock);
        var entries = AddTeams(competition, 4);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Championship(),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        stage.ReplaceManualEntries(entries, _clock);
        Delete(competition, entries[0], [stage]);

        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        var created = MaterializeMatches.Execute(competition, stage, stage.DrawsOf(), [], _clock, [stage]);
        created.CreatedMatches.Should().HaveCount(3);
        created.CreatedMatches.Should().OnlyContain(match =>
            match.HomeEntryId != entries[0] && match.AwayEntryId != entries[0]);
        StageStartReadinessGuard.EnsureReadyToStart(
            stage,
            stage.DrawsOf(),
            competition,
            StageStartReadinessGuard.ToSummaryRows(created.CreatedMatches),
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        StartStage.Execute(stage, _clock, MaterializedParticipantSnapshots.FromMatches(created.CreatedMatches));
        stage.Status.Should().Be(StageStatus.Running);
    }

    [Fact]
    public void Applied_slot_draw_stays_applied_after_deleting_a_drawn_cup_team()
    {
        var (competition, stage, _) = CreateDrawnCup(4);
        var draw = stage.Draws.Single();
        var deleted = stage.FindSlot("S1")!.EntryId!.Value;
        DrawAppliedState.IsApplied(draw, stage).Should().BeTrue();

        Delete(competition, deleted, [stage]);

        DrawAppliedState.IsApplied(stage.GetDraw(draw.Id), stage).Should().BeTrue();
        DrawConsumptionConformance.IsObsoleteForConsumption(stage.GetDraw(draw.Id), stage).Should().BeFalse();
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        var created = MaterializeCup(competition, stage);
        created.Should().NotBeEmpty();
        created.Should().OnlyContain(match =>
            match.HomeEntryId != deleted && match.AwayEntryId != deleted);
        RefuseStart(competition, stage, created);
    }

    [Fact]
    public void Applied_slot_draw_stays_applied_after_deleting_a_drawn_swiss_team()
    {
        var (competition, stage, _) = CreateDrawnSwiss(4);
        var draw = stage.Draws.Single();
        var deleted = stage.FindSlot("S1")!.EntryId!.Value;
        DrawAppliedState.IsApplied(draw, stage).Should().BeTrue();

        Delete(competition, deleted, [stage]);

        DrawAppliedState.IsApplied(stage.GetDraw(draw.Id), stage).Should().BeTrue();
        DrawConsumptionConformance.IsObsoleteForConsumption(stage.GetDraw(draw.Id), stage).Should().BeFalse();
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        var created = SwissCaseRoundOne.Materialize(competition, stage, stage.DrawsOf(), _clock, [stage]);
        created.Should().ContainSingle();
        created.Should().OnlyContain(match =>
            match.HomeEntryId != deleted && match.AwayEntryId != deleted);
        RefuseStart(competition, stage, created);
    }

    [Fact]
    public void WithdrawEntry_keeps_cup_slots_and_composition()
    {
        var (competition, stage, entries) = CreatePlacedCup(2);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        var created = MaterializeCup(competition, stage);
        competition.Prepare(_clock);
        competition.Start(_clock);
        StartStage.Execute(stage, _clock, MaterializedParticipantSnapshots.FromMatches(created));
        var withdrawn = entries[0];
        var slotKey = stage.Slots.Single(slot => slot.EntryId is { } occupant && occupant.Equals(withdrawn)).SlotKey;
        var provenance = stage.FindSlot(slotKey)!.ResolutionProvenance;

        WithdrawEntry.Execute(competition, withdrawn, [stage], created, _clock);

        competition.GetEntry(withdrawn).Status.Should().Be(EntryStatus.Withdrawn);
        competition.Entries.Should().Contain(entry => entry.Id.Equals(withdrawn));
        stage.CompositionEntries.Should().Contain(entry => entry.EntryId.Equals(withdrawn));
        stage.ManualEntries.Should().Contain(entry => entry.EntryId.Equals(withdrawn));
        stage.FindSlot(slotKey)!.EntryId.Should().Be(withdrawn);
        stage.FindSlot(slotKey)!.ResolutionProvenance.Should().Be(provenance);
    }

    [Fact]
    public void WithdrawEntry_keeps_swiss_slots_and_recorded_bye()
    {
        var (competition, stage, entries) = CreatePlacedSwiss(5);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        var created = SwissCaseRoundOne.Materialize(competition, stage, stage.DrawsOf(), _clock, [stage]);
        competition.Prepare(_clock);
        competition.Start(_clock);
        StartStage.Execute(stage, _clock, MaterializedParticipantSnapshots.FromMatches(created));
        var bye = stage.SwissByeHistory.Should().ContainSingle().Subject;
        var withdrawn = entries[0];
        var slotKey = stage.Slots.Single(slot => slot.EntryId is { } occupant && occupant.Equals(withdrawn)).SlotKey;
        var provenance = stage.FindSlot(slotKey)!.ResolutionProvenance;
        var byeSlot = stage.Slots.Single(slot => slot.EntryId is { } occupant && occupant.Equals(bye.EntryId));
        var byeProvenance = byeSlot.ResolutionProvenance;

        WithdrawEntry.Execute(competition, withdrawn, [stage], created, _clock);

        competition.GetEntry(withdrawn).Status.Should().Be(EntryStatus.Withdrawn);
        stage.CompositionEntries.Should().Contain(entry => entry.EntryId.Equals(withdrawn));
        stage.ManualEntries.Should().Contain(entry => entry.EntryId.Equals(withdrawn));
        stage.FindSlot(slotKey)!.EntryId.Should().Be(withdrawn);
        stage.FindSlot(slotKey)!.ResolutionProvenance.Should().Be(provenance);
        stage.SwissByeHistory.Should().ContainSingle().Which.EntryId.Should().Be(bye.EntryId);
        byeSlot.EntryId.Should().Be(bye.EntryId);
        byeSlot.ResolutionProvenance.Should().Be(byeProvenance);
    }

    private void Delete(
        Competition competition,
        EntryId entryId,
        IReadOnlyList<Stage> stages,
        IReadOnlyList<Match>? matches = null) =>
        DeleteEntry.Execute(
            competition,
            entryId,
            stages,
            matches ?? [],
            new Dictionary<StageId, StageSchedule>(),
            _matches,
            _clock);

    private IReadOnlyList<Match> MaterializeCup(Competition competition, Stage stage) =>
        MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true).CreatedMatches;

    private (Competition Competition, Stage Stage, EntryId[] Entries) CreatePlacedCup(int teamCount)
    {
        var competition = CreateCompetition.Execute($"Cup {teamCount}", _clock);
        var entries = AddTeams(competition, teamCount);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Cup(entries.Length),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        stage.ReplaceManualEntries(entries, _clock);
        PlaceAll(stage, entries);
        return (competition, stage, entries);
    }

    private Stage CreateManualCup(Competition competition, EntryId[] entries, string name)
    {
        var stage = Stage.Create(competition.Id, new StageName(name), SampleRegulations.Standard(), _clock);
        competition.AddStage(stage.Id, _clock);
        stage.AddRound("Tour 1", _clock);
        for (var index = 0; index < entries.Length; index++)
        {
            stage.AddSlot($"S{index + 1}");
        }

        stage.SeedEntryRoundBracketPairs();
        stage.ReplaceManualEntries(entries, _clock);
        PlaceAll(stage, entries);
        return stage;
    }

    private (Competition Competition, Stage Stage, EntryId[] Entries) CreateDrawnCup(int teamCount)
    {
        var competition = CreateCompetition.Execute($"Drawn cup {teamCount}", _clock);
        var entries = AddTeams(competition, teamCount);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Cup(teamCount),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        ApplyDefaultSlotDraw(stage, entries);
        return (competition, stage, entries);
    }

    private (Competition Competition, Stage Stage, EntryId[] Entries) CreatePlacedSwiss(int teamCount)
    {
        var competition = CreateCompetition.Execute($"Swiss {teamCount}", _clock);
        var entries = AddTeams(competition, teamCount);
        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(3, teamCount), competition.Regulation.EntryRules);
        competition.AddStage(stage.Id, _clock);
        ChampionshipSwissPhasePlaces.FillCompositionToPlacesCapacity(competition, stage, [stage], _clock);
        stage.ReplaceManualEntries(entries, _clock);
        SwissCaseRoundOne.PlaceComposition(stage, [stage], _clock);
        return (competition, stage, entries);
    }

    private (Competition Competition, Stage Stage, EntryId[] Entries) CreateDrawnSwiss(int teamCount)
    {
        var competition = CreateCompetition.Execute($"Drawn swiss {teamCount}", _clock);
        var entries = AddTeams(competition, teamCount);
        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(3, teamCount), competition.Regulation.EntryRules);
        competition.AddStage(stage.Id, _clock);
        ApplyDefaultSlotDraw(stage, entries);
        return (competition, stage, entries);
    }

    private void ApplyDefaultSlotDraw(Stage stage, EntryId[] entries)
    {
        stage.ReplaceManualEntries(entries, _clock);
        ReplaceStageDrawRules.Execute(stage, stage.DrawsOf(), new DrawRules(DrawMode.Random), _clock);
        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Slot, _clock, [stage]);
        ConfigureDrawInputs.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            DrawInputsFactory.CreateDefault(stage, DrawResolutionKind.Slot),
            [stage]);
        GenerateDrawResolution.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            _clock,
            [stage],
            [.. stage.Slots.Select(slot => slot.SlotKey)],
            randomSource: new SeededRandomSource(11));
        PublishDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);
        ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);
    }

    private void PlaceAll(Stage stage, EntryId[] entries)
    {
        var inbound = CompetitionInboundFeeds.For(stage, stage);
        for (var index = 0; index < entries.Length; index++)
        {
            stage.AssignEntryToSlot(stage.Slots[index].SlotKey, entries[index], inbound, _clock);
        }
    }

    private EntryId[] AddTeams(Competition competition, int count) =>
        [.. Enumerable.Range(0, count).Select(index => AddEntry.Execute(competition, $"T{index}-{Guid.NewGuid():N}", _clock).Id)];

    private sealed class RecordingMatchRepository : IMatchRepository
    {
        public List<Match> Removed { get; } = [];

        public Task<Match?> GetByIdForUpdateAsync(MatchId id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CompetitionId?> GetCompetitionIdReadOnlyAsync(MatchId id,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Match?> GetByIdReadOnlyAsync(MatchId id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Match>> ListByStageForUpdateAsync(
            StageId stageId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<StageId, IReadOnlyList<Match>>> ListByStageIdsForUpdateAsync(
            IReadOnlyList<StageId> stageIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<StageId, IReadOnlyList<Match>>> ListByStageIdsReadOnlyAsync(
            IReadOnlyList<StageId> stageIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<MatchSummaryRow>> ListSummaryRowsByStageReadOnlyAsync(
            StageId stageId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>>
            ListSummaryRowsByStageIdsReadOnlyAsync(
                IReadOnlyList<StageId> stageIds,
                CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<StageId, IReadOnlyList<MatchAttentionSlice>>>
            ListAttentionSlicesByStageIdsReadOnlyAsync(
                IReadOnlyList<StageId> stageIds,
                CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<MatchSheetMemberRef>> ListSheetMemberRefsByCompetitionReadOnlyAsync(
            CompetitionId competitionId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public void Add(Match match) => throw new NotSupportedException();

        public void Remove(Match match) => Removed.Add(match);
    }
}

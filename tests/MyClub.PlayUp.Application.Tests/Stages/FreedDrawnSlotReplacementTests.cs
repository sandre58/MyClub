// -----------------------------------------------------------------------
// <copyright file="FreedDrawnSlotReplacementTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class FreedDrawnSlotReplacementTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 30, 8, 0, 0, TimeSpan.Zero));
    private readonly RecordingMatchRepository _matches = new();

    private static void AssertApplied(Fixture fixture)
    {
        var draw = fixture.Stage.Draws.Single(candidate => candidate.Status != DrawStatus.Cancelled);
        DrawAppliedState.IsApplied(draw, fixture.Stage).Should().BeTrue();
        DrawConsumptionConformance.IsObsoleteForConsumption(draw, fixture.Stage).Should().BeFalse();
    }

    private static StageOverviewDto Overview(Fixture fixture) =>
        StageOverviewAssembler.Assemble(fixture.Stage, fixture.Stage.DrawsOf(), fixture.Competition, [fixture.Stage]);

    private static IReadOnlyList<CompetitionFlowDiagnostic> FeedCodes(Fixture fixture) =>
        CompetitionFlowAnalyzer.AnalyzeFeeds([fixture.Stage], new[] { fixture.Stage }.DrawsByStage());

    private static FeedKind? SchematicOrigin(Fixture fixture, string slotKey) =>
        StageSchematicAssembler.Assemble(
                fixture.Stage,
                fixture.Stage.DrawsOf(),
                fixture.Competition,
                [fixture.Stage],
                new Dictionary<StageId, StageStandingPenalties>())
            .Cases.Single(item => item.FormPosition.SlotKey == slotKey)
            .FeedOrigin?.Kind;

    [Theory]
    [InlineData("Cup")]
    [InlineData("Swiss")]
    public void Replacement_journey_keeps_the_applied_draw_through_start(string format)
    {
        var fixture = CreateDrawn(format, 4);
        var deleted = fixture.Stage.FindSlot("S1")!.EntryId!.Value;
        Delete(fixture.Competition, deleted, fixture.Stage);
        AssertApplied(fixture);

        var replacement = AddReplacement(fixture, "E");
        AssertApplied(fixture);
        Place(fixture, "S1", replacement, expected: null);
        AssertApplied(fixture);

        PrepareStage.Execute(fixture.Stage, new[] { fixture.Stage }.DrawsByStage(), [fixture.Stage], _clock);
        var created = Materialize(fixture);
        created.Should().Contain(match =>
            match.HomeEntryId == replacement || match.AwayEntryId == replacement);
        StageStartReadinessGuard.EnsureReadyToStart(
            fixture.Stage,
            fixture.Stage.DrawsOf(),
            fixture.Competition,
            StageStartReadinessGuard.ToSummaryRows(created),
            [fixture.Stage],
            new Dictionary<StageId, StageStandingPenalties>());
        StartStage.Execute(fixture.Stage, _clock, MaterializedParticipantSnapshots.FromMatches(created));
        fixture.Stage.Status.Should().Be(StageStatus.Running);
        AssertApplied(fixture);
    }

    [Fact]
    public void Partial_draw_unplaced_team_can_fill_the_freed_slot()
    {
        var competition = CreateCompetition.Execute("Partial freed", _clock);
        var entries = AddTeams(competition, 4);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Cup(4),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        stage.ReplaceManualEntries(entries, _clock);
        ReplaceStageDrawRules.Execute(stage, stage.DrawsOf(), new DrawRules(DrawMode.Random), _clock);
        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Slot, _clock, [stage]);
        ConfigureDrawInputs.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            DrawInputs.ForSlot([entries[0], entries[1], entries[2]]),
            [stage]);
        GenerateDrawResolution.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            _clock,
            [stage],
            [stage.Slots[0].SlotKey, stage.Slots[1].SlotKey, stage.Slots[2].SlotKey],
            randomSource: new SeededRandomSource(11));
        PublishDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);
        ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        var unplaced = entries.Single(id => stage.Slots.All(slot => slot.EntryId != id));
        var drawnSlot = stage.Slots.First(slot => slot.EntryId is { } occupant && !occupant.Equals(unplaced));
        var deleted = drawnSlot.EntryId!.Value;
        Delete(competition, deleted, stage);

        Place(new Fixture(competition, stage, "Cup"), drawnSlot.SlotKey, unplaced, expected: null);
        DrawAppliedState.IsApplied(stage.GetDraw(draw.Id), stage).Should().BeTrue();
        DrawConsumptionConformance.IsObsoleteForConsumption(stage.GetDraw(draw.Id), stage).Should().BeFalse();
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
    }

    [Theory]
    [InlineData("Cup")]
    [InlineData("Swiss")]
    public void Other_drawn_slots_stay_protected(string format)
    {
        var fixture = CreateDrawn(format, 4);
        var deleted = fixture.Stage.FindSlot("S1")!.EntryId!.Value;
        Delete(fixture.Competition, deleted, fixture.Stage);
        var replacement = AddReplacement(fixture, "E");
        var occupied = fixture.Stage.Slots.First(slot => slot.SlotKey != "S1" && slot.EntryId is not null);

        var assign = () => Place(fixture, occupied.SlotKey, replacement, occupied.EntryId);
        assign.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.AppliedDrawSlotPlacementProtected);

        var clear = () => ClearSlotAssignment.Execute(
            fixture.Stage,
            fixture.Stage.DrawsOf(),
            occupied.SlotKey,
            occupied.EntryId,
            _clock);
        clear.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.AppliedDrawSlotPlacementProtected);
    }

    [Theory]
    [InlineData("Cup")]
    [InlineData("Swiss")]
    public void Pool_change_refuses_placed_or_cited_teams_and_changes_without_a_freed_slot(string format)
    {
        var fixture = CreateDrawn(format, 4);
        var remaining = fixture.Stage.ManualEntries.Select(entry => entry.EntryId).ToArray();
        var extra = AddEntry.Execute(fixture.Competition, "Late", _clock).Id;

        RefusePool(fixture, [.. remaining, extra]);

        var deleted = fixture.Stage.FindSlot("S1")!.EntryId!.Value;
        Delete(fixture.Competition, deleted, fixture.Stage);
        var afterDelete = fixture.Stage.ManualEntries.Select(entry => entry.EntryId).ToArray();
        var placed = fixture.Stage.FindSlot("S2")!.EntryId!.Value;

        RefusePool(fixture, afterDelete.Where(id => !id.Equals(placed)).ToArray());
        RefusePool(fixture, [.. afterDelete.Where(id => !id.Equals(placed)), extra]);
        RefusePool(fixture, afterDelete.Where(id => !id.Equals(placed)).ToArray());
    }

    [Fact]
    public void Applied_group_draw_still_blocks_pool_changes()
    {
        var competition = CreateCompetition.Execute("Groups freed", _clock);
        var ids = AddTeams(competition, 4);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups(2, 2),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        stage.ReplaceManualEntries(ids, _clock);
        ReplaceStageDrawRules.Execute(
            stage,
            stage.DrawsOf(),
            new DrawRules(DrawMode.Random, potRules: new PotRules(2)),
            _clock);
        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Group, _clock, [stage]);
        ConfigureDrawInputs.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            DrawInputsFactory.CreateDefault(stage, DrawResolutionKind.Group),
            [stage]);
        GenerateDrawResolution.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            _clock,
            [stage],
            groupTargets: [.. stage.Groups.Select(group => group.Id)],
            randomSource: new SeededRandomSource(4));
        PublishDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);
        ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);

        var act = () => ReplaceStageManualEntries.Execute(
            stage,
            stage.DrawsOf(),
            competition,
            [ids[0], ids[1], ids[2]],
            _clock,
            [stage],
            []);
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.AppliedDrawPoolChangeBlocked);
    }

    [Theory]
    [InlineData("Cup")]
    [InlineData("Swiss")]
    public void Mistaken_add_can_be_removed_then_replaced(string format)
    {
        var fixture = CreateDrawn(format, 4);
        Delete(fixture.Competition, fixture.Stage.FindSlot("S1")!.EntryId!.Value, fixture.Stage);
        var mistaken = AddReplacement(fixture, "E");
        var remaining = fixture.Stage.ManualEntries.Select(entry => entry.EntryId).Where(id => !id.Equals(mistaken)).ToArray();
        ReplaceStageManualEntries.Execute(
            fixture.Stage,
            fixture.Stage.DrawsOf(),
            fixture.Competition,
            remaining,
            _clock,
            [fixture.Stage],
            []);
        var replacement = AddReplacement(fixture, "F");
        Place(fixture, "S1", replacement, expected: null);
        PrepareStage.Execute(fixture.Stage, new[] { fixture.Stage }.DrawsByStage(), [fixture.Stage], _clock);
        fixture.Stage.FindSlot("S1")!.EntryId.Should().Be(replacement);
    }

    [Theory]
    [InlineData("Cup")]
    [InlineData("Swiss")]
    public void Overview_exposes_composition_edit_only_while_a_drawn_slot_is_freed(string format)
    {
        var fixture = CreateDrawn(format, 4);
        Overview(fixture).ManualEntriesAddAllowed.Should().BeNull();
        Overview(fixture).ManualEntriesRemovableIds.Should().BeNull();

        var deleted = fixture.Stage.FindSlot("S1")!.EntryId!.Value;
        Delete(fixture.Competition, deleted, fixture.Stage);
        Overview(fixture).ManualEntriesAddAllowed.Should().BeTrue();
        Overview(fixture).ManualEntriesRemovableIds.Should().BeEmpty();

        var replacement = AddReplacement(fixture, "E");
        Overview(fixture).ManualEntriesAddAllowed.Should().BeTrue();
        Overview(fixture).ManualEntriesRemovableIds.Should().Equal(replacement.Value);

        Place(fixture, "S1", replacement, expected: null);
        Overview(fixture).ManualEntriesAddAllowed.Should().BeTrue();
        Overview(fixture).ManualEntriesRemovableIds.Should().BeEmpty();
    }

    [Theory]
    [InlineData("Cup")]
    [InlineData("Swiss")]
    public void Last_drawn_team_deleted_after_replacement_makes_the_draw_obsolete_until_release(string format)
    {
        var fixture = CreateDrawn(format, 2);
        var first = fixture.Stage.FindSlot("S1")!.EntryId!.Value;
        var last = fixture.Stage.FindSlot("S2")!.EntryId!.Value;
        Delete(fixture.Competition, first, fixture.Stage);
        var replacement = AddReplacement(fixture, "E");
        Place(fixture, "S1", replacement, expected: null);
        Delete(fixture.Competition, last, fixture.Stage);

        var draw = fixture.Stage.Draws.Single();
        DrawAppliedState.IsApplied(draw, fixture.Stage).Should().BeFalse();
        DrawConsumptionConformance.IsObsoleteForConsumption(draw, fixture.Stage).Should().BeTrue();

        CancelDraw.Execute(fixture.Stage, fixture.Stage.DrawsOf(), draw.Id, _clock);
        ReleaseDrawAlignedPlacements.Execute(fixture.Stage, fixture.Stage.DrawsOf(), draw.Id, _clock, []);
        fixture.Stage.FindSlot("S1")!.EntryId.Should().Be(replacement);
        PrepareStage.Execute(fixture.Stage, new[] { fixture.Stage }.DrawsByStage(), [fixture.Stage], _clock);
    }

    [Theory]
    [InlineData("Cup")]
    [InlineData("Swiss")]
    public void Empty_freed_slot_reports_missing_feed_until_the_replacement_is_placed(string format)
    {
        var fixture = CreateDrawn(format, 4);
        Delete(fixture.Competition, fixture.Stage.FindSlot("S1")!.EntryId!.Value, fixture.Stage);

        FeedCodes(fixture).Should().Contain(row =>
            row.Code == CompetitionFlowAnalyzer.SlotFeedMissing && row.SlotKey == "S1");
        FeedCodes(fixture).Should().NotContain(row =>
            row.Code == CompetitionFlowAnalyzer.SlotFeedMultiple && row.SlotKey == "S1");

        var replacement = AddReplacement(fixture, "E");
        Place(fixture, "S1", replacement, expected: null);
        FeedCodes(fixture).Should().NotContain(row => row.SlotKey == "S1");
        SchematicOrigin(fixture, "S1").Should().Be(FeedKind.Direct);
    }

    [Fact]
    public void Ordinary_redo_keeps_the_replacement_and_fixed_slot_redo_stays_blocked()
    {
        var ordinary = CreateDrawn("Cup", 4);
        Delete(ordinary.Competition, ordinary.Stage.FindSlot("S1")!.EntryId!.Value, ordinary.Stage);
        var replacement = AddReplacement(ordinary, "E");
        Place(ordinary, "S1", replacement, expected: null);

        var redo = RedoDraw.Execute(ordinary.Stage, ordinary.Stage.DrawsOf(), ordinary.Stage.Draws.Single().Id, _clock, [ordinary.Stage]);
        redo.IsResolved.Should().BeTrue();
        ordinary.Stage.FindSlot("S1")!.EntryId.Should().Be(replacement);

        var fixedDraw = CreateDrawnCupWithFixedSlot();
        var drawnOccupant = fixedDraw.Stage.Slots.First(slot =>
            slot.EntryId is { } occupant
            && !fixedDraw.Stage.DirectAssignments.Any(assignment => assignment.EntryId.Equals(occupant)));
        Delete(fixedDraw.Competition, drawnOccupant.EntryId!.Value, fixedDraw.Stage);
        var other = AddReplacement(fixedDraw, "E");
        var freed = fixedDraw.Stage.Slots.Single(slot => slot.EntryId is null).SlotKey;
        Place(fixedDraw, freed, other, expected: null);
        DrawActionEvaluator.Evaluate(
                DrawActionEvaluator.ForRedo(fixedDraw.Stage, fixedDraw.Stage.DrawsOf(), [fixedDraw.Stage], null),
                fixedDraw.Stage.Draws.Single(draw => draw.Status == DrawStatus.Published))
            .Redo.BlockCode.Should().Be(ApplicationErrorCodes.DrawLaunchDirectAssignmentPresent);
    }

    [Fact]
    public void Cancel_then_release_keeps_the_replacement()
    {
        var fixture = CreateDrawn("Cup", 4);
        Delete(fixture.Competition, fixture.Stage.FindSlot("S1")!.EntryId!.Value, fixture.Stage);
        var replacement = AddReplacement(fixture, "E");
        Place(fixture, "S1", replacement, expected: null);
        var drawId = fixture.Stage.Draws.Single().Id;
        CancelDraw.Execute(fixture.Stage, fixture.Stage.DrawsOf(), drawId, _clock);
        ReleaseDrawAlignedPlacements.Execute(fixture.Stage, fixture.Stage.DrawsOf(), drawId, _clock, []);
        fixture.Stage.FindSlot("S1")!.EntryId.Should().Be(replacement);
    }

    [Fact]
    public void Published_unapplied_draw_keeps_state_and_feeds_after_deletions()
    {
        var competition = CreateCompetition.Execute("Published only", _clock);
        var entries = AddTeams(competition, 4);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Cup(4),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        ApplyDefaultSlotDraw(stage, entries, apply: false);
        var draw = stage.Draws.Single();
        var appliedBefore = DrawAppliedState.IsApplied(draw, stage);
        var feedsBefore = SlotFeedSnapshotAssembler.Assemble(stage, stage.DrawsOf(), [stage]).Feeds
            .Select(feed => (feed.SlotKey.Value, feed.Source.Kind))
            .ToArray();

        Delete(competition, entries[0], stage);
        DrawAppliedState.IsApplied(stage.GetDraw(draw.Id), stage).Should().Be(appliedBefore);
        SlotFeedSnapshotAssembler.Assemble(stage, stage.DrawsOf(), [stage]).Feeds
            .Select(feed => (feed.SlotKey.Value, feed.Source.Kind))
            .Should().Equal(feedsBefore);

        foreach (var remaining in entries.Skip(1))
        {
            Delete(competition, remaining, stage);
        }

        SlotFeedSnapshotAssembler.Assemble(stage, stage.DrawsOf(), [stage]).Feeds
            .Where(feed => feed.Source.Kind == FeedKind.Draw)
            .Should().HaveCount(4);
    }

    [Theory]
    [InlineData("Cup")]
    [InlineData("Swiss")]
    public void Ready_with_matches_keeps_composition_and_placement_while_the_freed_slot_is_empty(string format)
    {
        var fixture = CreateDrawn(format, 4);
        Delete(fixture.Competition, fixture.Stage.FindSlot("S1")!.EntryId!.Value, fixture.Stage);
        PrepareStage.Execute(fixture.Stage, new[] { fixture.Stage }.DrawsByStage(), [fixture.Stage], _clock);
        var created = Materialize(fixture);

        var view = StructureViewAssembler.Assemble(
            fixture.Competition,
            [fixture.Stage],
            new[] { fixture.Stage }.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>());
        var hub = view.Stages.Single();
        hub.Actions.Should().Contain(StructureViewAssembler.ActionReplaceManualEntries);
        hub.Actions.Should().Contain(StructureViewAssembler.ActionAssignEntryToSlot);

        var replacement = AddReplacement(fixture, "E");
        Place(fixture, "S1", replacement, expected: null, matches: created);
        fixture.Stage.FindSlot("S1")!.EntryId.Should().Be(replacement);
    }

    [Theory]
    [InlineData("Cup")]
    [InlineData("Swiss")]
    public void Replacement_slot_can_be_cleared_replaced_or_deleted(string format)
    {
        var fixture = CreateDrawn(format, 4);
        Delete(fixture.Competition, fixture.Stage.FindSlot("S1")!.EntryId!.Value, fixture.Stage);
        var first = AddReplacement(fixture, "E");
        Place(fixture, "S1", first, expected: null);

        ClearSlotAssignment.Execute(fixture.Stage, fixture.Stage.DrawsOf(), "S1", first, _clock);
        fixture.Stage.FindSlot("S1")!.EntryId.Should().BeNull();
        FreedDrawnSlot.IsFreed(fixture.Stage, fixture.Stage.DrawsOf(), "S1").Should().BeTrue();

        Place(fixture, "S1", first, expected: null);
        var second = AddEntry.Execute(fixture.Competition, "F", _clock).Id;
        ReplaceStageManualEntries.Execute(
            fixture.Stage,
            fixture.Stage.DrawsOf(),
            fixture.Competition,
            [.. fixture.Stage.ManualEntries.Select(entry => entry.EntryId), second],
            _clock,
            [fixture.Stage],
            []);
        Place(fixture, "S1", second, first);
        fixture.Stage.FindSlot("S1")!.EntryId.Should().Be(second);

        Delete(fixture.Competition, second, fixture.Stage);
        fixture.Stage.FindSlot("S1")!.EntryId.Should().BeNull();
        FreedDrawnSlot.IsFreed(fixture.Stage, fixture.Stage.DrawsOf(), "S1").Should().BeTrue();
        Place(fixture, "S1", first, expected: null);
        AssertApplied(fixture);
    }

    [Theory]
    [InlineData("Cup")]
    [InlineData("Swiss")]
    public void Ready_placement_fills_the_empty_neighbour_match(string format)
    {
        var fixture = CreateDrawn(format, 4);
        Delete(fixture.Competition, fixture.Stage.FindSlot("S1")!.EntryId!.Value, fixture.Stage);
        PrepareStage.Execute(fixture.Stage, new[] { fixture.Stage }.DrawsByStage(), [fixture.Stage], _clock);
        var replacement = AddReplacement(fixture, "E");
        Place(fixture, "S1", replacement, expected: null);
        fixture.Stage.FindSlot("S1")!.EntryId.Should().Be(replacement);

        var created = Materialize(fixture);
        Place(fixture, "S1", replacement, expected: replacement, matches: created);
        created.Should().Contain(match =>
            match.HomeEntryId == replacement || match.AwayEntryId == replacement);
    }

    [Fact]
    public void Multi_round_cup_entry_slot_accepts_the_replacement()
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
        ApplyDefaultSlotDraw(stage, entries, slotTargets: [.. stage.PlaceableSlotKeys]);
        var entrySlot = stage.Slots.First(slot => stage.IsPlaceableSlot(slot.SlotKey) && slot.EntryId is not null);
        Delete(competition, entrySlot.EntryId!.Value, stage);
        var replacement = AddEntry.Execute(competition, "E", _clock).Id;
        ReplaceStageManualEntries.Execute(
            stage,
            stage.DrawsOf(),
            competition,
            [.. stage.ManualEntries.Select(entry => entry.EntryId), replacement],
            _clock,
            [stage],
            []);
        AssignEntryToSlot.Execute(
            stage,
            stage.DrawsOf(),
            entrySlot.SlotKey,
            replacement,
            null,
            competition,
            [stage],
            _clock);
        stage.FindSlot(entrySlot.SlotKey)!.EntryId.Should().Be(replacement);
        DrawAppliedState.IsApplied(stage.Draws.Single(), stage).Should().BeTrue();
    }

    [Fact]
    public void Swiss_bye_case_accepts_the_replacement()
    {
        var fixture = CreateDrawn("Swiss", 5);
        var byeSlot = fixture.Stage.Slots.Single(slot => slot.SlotKey == "S5");
        var byeEntry = byeSlot.EntryId!.Value;
        Delete(fixture.Competition, byeEntry, fixture.Stage);
        fixture.Stage.FindSlot(byeSlot.SlotKey)!.EntryId.Should().BeNull();
        var replacement = AddReplacement(fixture, "E");
        Place(fixture, byeSlot.SlotKey, replacement, expected: null);
        fixture.Stage.FindSlot(byeSlot.SlotKey)!.EntryId.Should().Be(replacement);
        AssertApplied(fixture);
    }

    [Fact]
    public void Batch_delete_of_a_drawn_team_frees_the_slot()
    {
        var fixture = CreateDrawn("Cup", 4);
        var deleted = fixture.Stage.FindSlot("S1")!.EntryId!.Value;
        DeleteEntries.Execute(
            fixture.Competition,
            [deleted],
            [fixture.Stage],
            [],
            new Dictionary<StageId, StageSchedule>(),
            _matches,
            _clock);
        FreedDrawnSlot.IsFreed(fixture.Stage, fixture.Stage.DrawsOf(), "S1").Should().BeTrue();
        var replacement = AddReplacement(fixture, "E");
        Place(fixture, "S1", replacement, expected: null);
        AssertApplied(fixture);
    }

    [Theory]
    [InlineData("Cup")]
    [InlineData("Swiss")]
    public void Deleting_every_drawn_team_keeps_the_current_refusal(string format)
    {
        var fixture = CreateDrawn(format, 4);
        foreach (var entryId in fixture.Entries)
        {
            Delete(fixture.Competition, entryId, fixture.Stage);
        }

        fixture.Stage.Slots.Should().OnlyContain(slot => slot.EntryId == null);
        DrawAppliedState.IsApplied(fixture.Stage.Draws.Single(), fixture.Stage).Should().BeTrue();
        Overview(fixture).ManualEntriesAddAllowed.Should().BeNull();

        var replacement = AddEntry.Execute(fixture.Competition, "E", _clock).Id;
        var add = () => ReplaceStageManualEntries.Execute(
            fixture.Stage,
            fixture.Stage.DrawsOf(),
            fixture.Competition,
            [replacement],
            _clock,
            [fixture.Stage],
            []);
        add.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.AppliedDrawPoolChangeBlocked);
    }

    [Theory]
    [InlineData("Cup")]
    [InlineData("Swiss")]
    public void Freed_slot_feed_origin_is_empty_then_direct(string format)
    {
        var fixture = CreateDrawn(format, 4);
        Delete(fixture.Competition, fixture.Stage.FindSlot("S1")!.EntryId!.Value, fixture.Stage);
        SchematicOrigin(fixture, "S1").Should().BeNull();
        var replacement = AddReplacement(fixture, "E");
        Place(fixture, "S1", replacement, expected: null);
        SchematicOrigin(fixture, "S1").Should().Be(FeedKind.Direct);
        SchematicOrigin(fixture, "S2").Should().Be(FeedKind.Draw);
    }

    private Fixture CreateDrawn(string format, int teamCount) =>
        format == "Swiss" ? CreateDrawnSwiss(teamCount) : CreateDrawnCup(teamCount);

    private Fixture CreateDrawnCup(int teamCount)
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
        return new Fixture(competition, stage, "Cup", entries);
    }

    private Fixture CreateDrawnSwiss(int teamCount)
    {
        var competition = CreateCompetition.Execute($"Drawn swiss {teamCount}", _clock);
        var entries = AddTeams(competition, teamCount);
        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(3, teamCount), competition.Regulation.EntryRules);
        competition.AddStage(stage.Id, _clock);
        ApplyDefaultSlotDraw(stage, entries);
        return new Fixture(competition, stage, "Swiss", entries);
    }

    private Fixture CreateDrawnCupWithFixedSlot()
    {
        var competition = CreateCompetition.Execute("Fixed cup", _clock);
        var entries = AddTeams(competition, 4);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Cup(4),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        ApplyDefaultSlotDraw(stage, entries);
        var older = stage.Draws.Single();
        CancelDraw.Execute(stage, stage.DrawsOf(), older.Id, _clock);
        var draw = CreateDraw.Execute(stage, stage.DrawsOf(), DrawResolutionKind.Slot, _clock, [stage]);
        ConfigureDrawInputs.Execute(
            stage,
            stage.DrawsOf(),
            draw.Id,
            DrawInputsFactory.CreateDefault(stage, DrawResolutionKind.Slot),
            [stage]);
        stage.GetDraw(draw.Id).Inputs!.FixedSlots.Count.Should().BeGreaterThan(0);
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
        return new Fixture(competition, stage, "Cup", entries);
    }

    private void ApplyDefaultSlotDraw(
        Stage stage,
        EntryId[] entries,
        bool apply = true,
        IReadOnlyList<string>? slotTargets = null)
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
            slotTargets ?? [.. stage.Slots.Select(slot => slot.SlotKey)],
            randomSource: new SeededRandomSource(11));
        PublishDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);
        if (apply)
        {
            ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);
        }
    }

    private EntryId AddReplacement(Fixture fixture, string name)
    {
        var replacement = AddEntry.Execute(fixture.Competition, name, _clock).Id;
        ReplaceStageManualEntries.Execute(
            fixture.Stage,
            fixture.Stage.DrawsOf(),
            fixture.Competition,
            [.. fixture.Stage.ManualEntries.Select(entry => entry.EntryId), replacement],
            _clock,
            [fixture.Stage],
            []);
        return replacement;
    }

    private void Place(
        Fixture fixture,
        string slotKey,
        EntryId entryId,
        EntryId? expected,
        IReadOnlyList<Match>? matches = null) =>
        AssignEntryToSlot.Execute(
            fixture.Stage,
            fixture.Stage.DrawsOf(),
            slotKey,
            entryId,
            expected,
            fixture.Competition,
            [fixture.Stage],
            _clock,
            matches);

    private void RefusePool(Fixture fixture, EntryId[] proposed)
    {
        var act = () => ReplaceStageManualEntries.Execute(
            fixture.Stage,
            fixture.Stage.DrawsOf(),
            fixture.Competition,
            proposed,
            _clock,
            [fixture.Stage],
            []);
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.AppliedDrawPoolChangeBlocked);
    }

    private void Delete(Competition competition, EntryId entryId, Stage stage) =>
        DeleteEntry.Execute(
            competition,
            entryId,
            [stage],
            [],
            new Dictionary<StageId, StageSchedule>(),
            _matches,
            _clock);

    private IReadOnlyList<Match> Materialize(Fixture fixture) =>
        fixture.Format == "Swiss"
            ? SwissCaseRoundOne.Materialize(fixture.Competition, fixture.Stage, fixture.Stage.DrawsOf(), _clock, [fixture.Stage])
            : MaterializeCupFromOccupiedSlots.Execute(
                fixture.Competition,
                fixture.Stage,
                fixture.Stage.DrawsOf(),
                null,
                [],
                _clock,
                [fixture.Stage],
                new Dictionary<StageId, StageStandingPenalties>(),
                planEntireRound: true).CreatedMatches;

    private EntryId[] AddTeams(Competition competition, int count) =>
        [.. Enumerable.Range(0, count).Select(index => AddEntry.Execute(competition, $"T{index}-{Guid.NewGuid():N}", _clock).Id)];

    private sealed record Fixture(
        Competition Competition,
        Stage Stage,
        string Format,
        EntryId[]? SeedEntries = null)
    {
        public EntryId[] Entries => SeedEntries ?? [.. Stage.ManualEntries.Select(entry => entry.EntryId)];
    }

    private sealed class RecordingMatchRepository : IMatchRepository
    {
        public Task<Match?> GetByIdForUpdateAsync(MatchId id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<CompetitionId?> GetCompetitionIdReadOnlyAsync(MatchId id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Match?> GetByIdReadOnlyAsync(MatchId id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Match>> ListByStageForUpdateAsync(StageId stageId, CancellationToken cancellationToken = default) =>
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

        public Task<IReadOnlyDictionary<StageId, IReadOnlyList<MatchSummaryRow>>> ListSummaryRowsByStageIdsReadOnlyAsync(
            IReadOnlyList<StageId> stageIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyDictionary<StageId, IReadOnlyList<MatchAttentionSlice>>> ListAttentionSlicesByStageIdsReadOnlyAsync(
            IReadOnlyList<StageId> stageIds,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<MatchSheetMemberRef>> ListSheetMemberRefsByCompetitionReadOnlyAsync(
            CompetitionId competitionId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public void Add(Match match) => throw new NotSupportedException();

        public void Remove(Match match)
        {
        }
    }
}

// -----------------------------------------------------------------------
// <copyright file="StageSlotAndGroupRefusalParityTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

public sealed class StageSlotAndGroupRefusalParityTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero));

    private static string? Capture(Action command)
    {
        try
        {
            command();
            return null;
        }
        catch (DomainException exception)
        {
            return exception.Code;
        }
    }

    private static void AssertGroupAssignParity(
        Stage stage,
        GroupId groupId,
        EntryId entryId,
        IReadOnlyList<MatchParticipantSnapshot>? snapshots)
    {
        var query = stage.EvaluateGroupAssign(groupId, entryId, GroupAssignMode.Manual, snapshots)?.Code;
        stage.FindManualAssignRefusal(groupId, entryId, snapshots).Should().Be(query);
        var command = Capture(() => stage.AssignManualEntryToGroup(groupId, entryId, snapshots));
        command.Should().Be(query);
    }

    private void AssertSlotAssignParity(Stage stage, string slotKey, EntryId entryId, InboundFeeds feeds)
    {
        var query = stage.EvaluateSlotAssign(slotKey, entryId, feeds)?.Code;
        var command = Capture(() => stage.AssignEntryToSlot(slotKey, entryId, feeds, _clock));
        command.Should().Be(query);
    }

    [Theory]
    [InlineData(StageStatus.Draft)]
    [InlineData(StageStatus.Ready)]
    [InlineData(StageStatus.Running)]
    public void Group_assign_command_and_query_share_the_lifecycle_refusal(StageStatus status)
    {
        var (stage, group, entry, _) = GroupsReadyToAssign();
        MoveTo(stage, status);

        AssertGroupAssignParity(stage, group.Id, entry, snapshots: null);
        if (status == StageStatus.Running)
        {
            stage.EvaluateGroupAssign(group.Id, entry, GroupAssignMode.Manual)!
                .Code.Should().Be(StageErrorCodes.StructureLocked);
        }
    }

    [Theory]
    [InlineData(StageStatus.Draft)]
    [InlineData(StageStatus.Ready)]
    [InlineData(StageStatus.Running)]
    public void Group_assign_same_occupant_is_a_noop_until_lifecycle_locks(StageStatus status)
    {
        var (stage, group, entry, _) = GroupsReadyToAssign();
        stage.AssignManualEntryToGroup(group.Id, entry);
        MoveTo(stage, status);

        AssertGroupAssignParity(stage, group.Id, entry, snapshots: null);
        if (status != StageStatus.Running)
        {
            stage.EvaluateGroupAssign(group.Id, entry, GroupAssignMode.Manual).Should().BeNull();
            group.EntryIds.Should().Contain(entry);
        }
    }

    [Theory]
    [InlineData(StageStatus.Draft)]
    [InlineData(StageStatus.Ready)]
    public void Group_assign_command_and_query_share_composition_duplicate_and_capacity_refusals(StageStatus status)
    {
        var stage = CreateGroupsStage();
        var groupA = stage.AddGroup("A", 2, _clock);
        var groupB = stage.AddGroup("B", 2, _clock);
        var inComposition = EntryId.New();
        var outsider = EntryId.New();
        var second = EntryId.New();
        var third = EntryId.New();
        stage.ReplaceAffectationAuthoring([inComposition, second, third], _clock);
        MoveTo(stage, status);

        AssertGroupAssignParity(stage, groupA.Id, outsider, snapshots: null);
        stage.EvaluateGroupAssign(groupA.Id, outsider, GroupAssignMode.Manual)!
            .Code.Should().Be(StageErrorCodes.GroupAssignmentEntryNotInComposition);

        stage.AssignManualEntryToGroup(groupB.Id, inComposition);
        AssertGroupAssignParity(stage, groupA.Id, inComposition, snapshots: null);
        stage.EvaluateGroupAssign(groupA.Id, inComposition, GroupAssignMode.Manual)!
            .Code.Should().Be(StageErrorCodes.DuplicateEntry);

        stage.AssignManualEntryToGroup(groupA.Id, second);
        stage.AssignManualEntryToGroup(groupA.Id, third);
        var overflow = EntryId.New();
        stage.ReplaceAffectationAuthoring([inComposition, second, third, overflow], _clock);
        AssertGroupAssignParity(stage, groupA.Id, overflow, snapshots: null);
        stage.EvaluateGroupAssign(groupA.Id, overflow, GroupAssignMode.Manual)!
            .Code.Should().Be(StageErrorCodes.GroupFull);
    }

    [Theory]
    [InlineData(StageStatus.Draft)]
    [InlineData(StageStatus.Ready)]
    [InlineData(StageStatus.Running)]
    public void Group_assign_multi_infraction_reports_lifecycle_before_composition(StageStatus status)
    {
        var stage = CreateGroupsStage();
        var group = stage.AddGroup("A", _clock);
        stage.AddMatchday(1, _clock);
        MoveTo(stage, status);
        var outsider = EntryId.New();

        AssertGroupAssignParity(stage, group.Id, outsider, snapshots: null);
        var expected = status == StageStatus.Running
            ? StageErrorCodes.StructureLocked
            : StageErrorCodes.GroupAssignmentEntryNotInComposition;
        stage.EvaluateGroupAssign(group.Id, outsider, GroupAssignMode.Manual)!.Code.Should().Be(expected);
    }

    [Theory]
    [InlineData(StageStatus.Draft)]
    [InlineData(StageStatus.Ready)]
    public void Group_assign_command_and_query_share_the_target_group_match_refusal(StageStatus status)
    {
        var stage = CreateGroupsStage();
        var group = stage.AddGroup("A", _clock);
        var home = EntryId.New();
        var away = EntryId.New();
        var newcomer = EntryId.New();
        stage.ReplaceAffectationAuthoring([home, away, newcomer], _clock);
        stage.AssignManualEntryToGroup(group.Id, home);
        stage.AssignManualEntryToGroup(group.Id, away);
        var matchday = stage.AddMatchday(1, _clock);
        var fixture = stage.AddFixture(matchday.Id, _clock);
        var match = Match.Create(stage.CompetitionId, stage.Id, home, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        var snapshots = new[] { new MatchParticipantSnapshot(match.Id, home, away) };
        MoveTo(stage, status);

        AssertGroupAssignParity(stage, group.Id, newcomer, snapshots);
        stage.EvaluateGroupAssign(group.Id, newcomer, GroupAssignMode.Manual, snapshots)!
            .Code.Should().Be(StageErrorCodes.GroupAssignLockedByGroupMatches);
    }

    [Theory]
    [InlineData(StageStatus.Draft)]
    [InlineData(StageStatus.Ready)]
    [InlineData(StageStatus.Running)]
    public void Group_clear_command_and_query_share_the_same_refusal(StageStatus status)
    {
        var (stage, group, entry, _) = GroupsReadyToAssign();
        stage.AssignManualEntryToGroup(group.Id, entry);
        MoveTo(stage, status);

        var query = stage.EvaluateGroupClear(group.Id, entry)?.Code;
        var command = Capture(() => stage.RemoveEntryFromGroup(group.Id, entry));
        command.Should().Be(query);
        if (status == StageStatus.Running)
        {
            query.Should().Be(StageErrorCodes.StructureLocked);
        }
    }

    [Theory]
    [InlineData(StageStatus.Draft)]
    [InlineData(StageStatus.Ready)]
    [InlineData(StageStatus.Running)]
    public void Group_replace_same_occupant_and_command_share_the_query_code(StageStatus status)
    {
        var (stage, group, entry, replacement) = GroupsReadyToAssign();
        stage.AssignManualEntryToGroup(group.Id, entry);
        MoveTo(stage, status);

        var sameQuery = stage.EvaluateGroupReplace(group.Id, entry, entry)?.Code;
        var same = Capture(() => stage.ReplaceManualEntryInGroup(group.Id, entry, entry));
        same.Should().Be(sameQuery);

        var query = stage.EvaluateGroupReplace(group.Id, entry, replacement)?.Code;
        var command = Capture(() => stage.ReplaceManualEntryInGroup(group.Id, entry, replacement));
        command.Should().Be(query);
        if (status == StageStatus.Running)
        {
            same.Should().Be(StageErrorCodes.StructureLocked);
            command.Should().Be(StageErrorCodes.StructureLocked);
        }
    }

    [Theory]
    [InlineData("cup")]
    [InlineData("cup-tree")]
    [InlineData("swiss")]
    public void Slot_assign_command_and_query_share_refusals_across_topologies(string topology)
    {
        foreach (var status in new[] { StageStatus.Draft, StageStatus.Ready, StageStatus.Running })
        {
            var stage = CreateSlotStage(topology);
            var occupant = EntryId.New();
            var challenger = EntryId.New();
            var outsider = EntryId.New();
            stage.ReplaceAffectationAuthoring([occupant, challenger], _clock);
            var feeds = CompetitionStructureFixture.For(stage, [stage]);
            stage.AssignEntryToSlot("S1", occupant, feeds, _clock);
            MoveSlotStage(stage, status, topology);

            AssertSlotAssignParity(stage, "S1", occupant, feeds);
            AssertSlotAssignParity(stage, "S2", occupant, feeds);
            AssertSlotAssignParity(stage, "S2", outsider, feeds);
            AssertSlotAssignParity(stage, "S2", challenger, feeds);

            if (status == StageStatus.Running)
            {
                stage.EvaluateSlotAssign("S2", challenger, feeds)!.Code.Should().Be(StageErrorCodes.StructureLocked);
            }
            else
            {
                stage.EvaluateSlotAssign("S2", occupant, feeds)!.Code.Should().Be(StageErrorCodes.DuplicateEntry);
                stage.EvaluateSlotAssign("S2", outsider, feeds)!.Code.Should().Be(StageErrorCodes.EntryNotInPopulation);
                stage.EvaluateSlotAssign("S1", occupant, feeds).Should().BeNull();
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Slot_assign_command_and_query_share_inbound_feed_refusals(bool swiss)
    {
        var destination = swiss ? CreateSwiss() : CreateOneRoundCup();
        var entry = EntryId.New();
        destination.ReplaceAffectationAuthoring([entry], _clock);
        var qualification = FeedByQualification(destination, "S1");
        var progression = FeedByProgression(destination, "S2");
        var feeds = CompetitionStructureFixture.For(destination, [destination, qualification, progression]);

        AssertSlotAssignParity(destination, "S1", entry, feeds);
        destination.EvaluateSlotAssign("S1", entry, feeds)!.Code.Should().Be(StageErrorCodes.SlotFeedConflict);
        AssertSlotAssignParity(destination, "S2", entry, feeds);
        destination.EvaluateSlotAssign("S2", entry, feeds)!.Code.Should().Be(StageErrorCodes.SlotFeedConflict);
    }

    [Theory]
    [InlineData(StageStatus.Draft)]
    [InlineData(StageStatus.Ready)]
    [InlineData(StageStatus.Running)]
    public void Slot_clear_command_and_query_share_the_same_refusal(StageStatus status)
    {
        var stage = CreateOneRoundCup();
        var entry = EntryId.New();
        stage.ReplaceAffectationAuthoring([entry], _clock);
        var feeds = CompetitionStructureFixture.For(stage, [stage]);
        stage.AssignEntryToSlot("S1", entry, feeds, _clock);
        MoveSlotStage(stage, status, "cup");

        var query = stage.EvaluateSlotClear("S1")?.Code;
        var command = Capture(() => stage.ClearSlotAssignment("S1", _clock));
        command.Should().Be(query);
        if (status == StageStatus.Running)
        {
            command.Should().Be(StageErrorCodes.StructureLocked);
        }
    }

    private (Stage Stage, Group Group, EntryId Entry, EntryId Replacement) GroupsReadyToAssign()
    {
        var stage = CreateGroupsStage();
        var group = stage.AddGroup("A", _clock);
        var entry = EntryId.New();
        var replacement = EntryId.New();
        stage.ReplaceAffectationAuthoring([entry, replacement], _clock);
        stage.AddMatchday(1, _clock);
        return (stage, group, entry, replacement);
    }

    private Stage CreateGroupsStage() =>
        Stage.Create(CompetitionId.New(), new StageName("Poules"), SampleRegulations.Standard(), _clock);

    private Stage CreateSlotStage(string topology) =>
        topology switch
        {
            "swiss" => CreateSwiss(),
            "cup-tree" => CreateMultiRoundCup(),
            _ => CreateOneRoundCup(),
        };

    private Stage CreateOneRoundCup()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
        stage.AddSlot("S1");
        stage.AddSlot("S2");
        stage.SeedEntryRoundBracketPairs();
        return stage;
    }

    private Stage CreateMultiRoundCup()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
        CompetitionStructureFixture.MaterializeCupTree(stage, CupShape.Create(2, 2, false), _clock, [stage]);
        return stage;
    }

    private Stage CreateSwiss()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(3, 4));
        return stage;
    }

    private void MoveTo(Stage stage, StageStatus status)
    {
        if (status == StageStatus.Draft)
        {
            return;
        }

        if (stage.Matchdays.Count == 0)
        {
            stage.AddMatchday(1, _clock);
        }

        stage.Prepare(_clock);
        if (status == StageStatus.Ready)
        {
            return;
        }

        stage.Start(_clock, []);
    }

    private void MoveSlotStage(Stage stage, StageStatus status, string topology)
    {
        if (status == StageStatus.Draft)
        {
            return;
        }

        if (topology != "swiss" && stage.Rounds.Count == 0)
        {
            stage.AddRound("Final", _clock);
        }

        stage.Prepare(_clock);
        if (status == StageStatus.Ready)
        {
            return;
        }

        FillEmptyPlaceableSlots(stage);
        IReadOnlyList<MatchParticipantSnapshot> snapshots =
            topology == "swiss" ? MaterializeSwissEntryMatches(stage) : [];
        stage.Start(_clock, snapshots);
    }

    private List<MatchParticipantSnapshot> MaterializeSwissEntryMatches(Stage stage)
    {
        var snapshots = new List<MatchParticipantSnapshot>();
        var matchday = stage.Matchdays.Count == 0 ? stage.AddMatchday(1, _clock) : stage.Matchdays[0];
        foreach (var pair in stage.BracketPairs)
        {
            if (stage.FindFixtureByBracketPairKey(pair.PairKey) is not null)
            {
                continue;
            }

            var home = stage.FindSlot(pair.SlotAKey)!.EntryId!.Value;
            var away = stage.FindSlot(pair.SlotBKey)!.EntryId!.Value;
            var fixture = stage.AddFixture(matchday.Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);
            var match = Match.Create(stage.CompetitionId, stage.Id, home, away, _clock);
            stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
            snapshots.Add(new MatchParticipantSnapshot(match.Id, home, away));
        }

        return snapshots;
    }

    private void FillEmptyPlaceableSlots(Stage stage)
    {
        var feeds = CompetitionStructureFixture.For(stage, [stage]);
        var extras = new List<EntryId>();
        foreach (var slotKey in stage.PlaceableSlotKeys)
        {
            if (stage.FindSlot(slotKey)!.EntryId is not null)
            {
                continue;
            }

            var entry = EntryId.New();
            extras.Add(entry);
        }

        if (extras.Count == 0)
        {
            return;
        }

        stage.ReplaceAffectationAuthoring(
            [.. stage.AffectationAuthoring.Select(item => item.EntryId), .. extras],
            _clock);
        var index = 0;
        foreach (var slotKey in stage.PlaceableSlotKeys)
        {
            if (stage.FindSlot(slotKey)!.EntryId is not null)
            {
                continue;
            }

            stage.AssignEntryToSlot(slotKey, extras[index], feeds, _clock);
            index++;
        }
    }

    private Stage FeedByQualification(Stage destination, string slotKey)
    {
        var source = Stage.Create(
            destination.CompetitionId,
            new StageName("Groups"),
            SampleRegulations.Standard(),
            _clock);
        var group = source.AddGroup("A", _clock);
        source.ReplaceQualificationRules(
            new MyClub.PlayUp.Domain.Rules.QualificationRules(
            [
                new MyClub.PlayUp.Domain.Rules.QualificationPath(
                    1,
                    MyClub.PlayUp.Domain.Rules.QualificationSource.FromGroup(group.Id),
                    new MyClub.PlayUp.Domain.Rules.QualificationSelection(
                        MyClub.PlayUp.Domain.Rules.SelectionMode.Top,
                        1),
                    MyClub.PlayUp.Domain.Rules.PathDestination.ForSlot(destination.Id, slotKey))
            ]),
            _clock);
        return source;
    }

    private Stage FeedByProgression(Stage destination, string slotKey)
    {
        var source = Stage.Create(
            destination.CompetitionId,
            new StageName("Cup"),
            SampleRegulations.Standard(),
            _clock);
        source.AddSlot("A");
        source.AddSlot("B");
        source.AddRound("Final", _clock);
        source.SeedEntryRoundBracketPairs();
        var pair = source.BracketPairs.Single();
        CompetitionStructureFixture.ReplaceProgressionRules(
            source,
            new MyClub.PlayUp.Domain.Rules.ProgressionRules(
            [
                new MyClub.PlayUp.Domain.Rules.ProgressionPath(
                    pair.PairKey,
                    MyClub.PlayUp.Domain.Rules.ProgressionOutcome.Winner,
                    MyClub.PlayUp.Domain.Rules.PathDestination.ForSlot(destination.Id, slotKey))
            ]),
            _clock,
            [source, destination]);
        return source;
    }
}

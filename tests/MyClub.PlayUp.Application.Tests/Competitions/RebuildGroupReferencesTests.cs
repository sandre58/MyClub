// -----------------------------------------------------------------------
// <copyright file="RebuildGroupReferencesTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Competitions;

public sealed class RebuildGroupReferencesTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void Rebuild_keeps_the_groups_that_stay_by_position(int groupCount)
    {
        var (competition, groups, cup) = GroupsThenCup(2);
        var before = groups.Groups.Select(group => group.Id).ToArray();

        var impact = Rebuild(competition, groups, cup, groupCount, capacity: 3);

        groups.Groups.Should().HaveCount(groupCount);
        groups.Groups.Take(2).Select(group => group.Id).Should().Equal(before);
        groups.Groups.Should().OnlyContain(group => group.Capacity == 3 && group.EntryIds.Count == 0);
        impact.RemovedQualificationPaths.Should().Be(0);
    }

    [Fact]
    public void Rebuild_removes_only_the_rules_of_a_removed_source_group()
    {
        var (competition, groups, cup) = GroupsThenCup(3);
        SetRules(
            groups,
            SingleGroup(1, groups.Groups[0].Id, cup, cup.Slots[0].SlotKey),
            SingleGroup(2, groups.Groups[2].Id, cup, cup.Slots[1].SlotKey));

        var impact = Rebuild(competition, groups, cup, 2);

        impact.RemovedQualificationPaths.Should().Be(1);
        groups.Regulation.QualificationRules!.Paths.Should().ContainSingle()
            .Which.Source.GroupId.Should().Be(groups.Groups[0].Id);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void Rebuild_expands_an_each_group_population_rule_again(int groupCount)
    {
        var (competition, groups, cup) = GroupsThenCup(3);
        SetRules(groups, new QualificationIntent(IntentId.New(), 1, QualificationIntentSourceKind.EachGroup, 1, 1, cup.Id));

        Rebuild(competition, groups, cup, groupCount);

        groups.Regulation.QualificationRules!.Paths.Select(path => path.Source.GroupId)
            .Should().Equal(groups.Groups.Select(group => (GroupId?)group.Id));
    }

    [Fact]
    public void Rebuild_removes_an_each_group_slot_rule_whose_slot_count_no_longer_matches()
    {
        var (competition, groups, cup) = GroupsThenCup(2);
        SetRules(
            groups,
            new QualificationIntent(
                IntentId.New(),
                1,
                QualificationIntentSourceKind.EachGroup,
                1,
                1,
                cup.Id,
                destinationSlotKeys: [cup.Slots[0].SlotKey, cup.Slots[1].SlotKey]));

        var impact = Rebuild(competition, groups, cup, 3);

        groups.Regulation.QualificationRules.Should().BeNull();
        impact.RemovedQualificationPaths.Should().Be(2);
    }

    [Fact]
    public void Rebuild_removes_peer_rules_that_target_a_removed_group()
    {
        var (competition, league, groups) = LeagueThenGroups(3);
        SetRules(
            league,
            new QualificationIntent(
                IntentId.New(),
                1,
                QualificationIntentSourceKind.Overall,
                1,
                1,
                groups.Id,
                destinationGroupIds: [groups.Groups[2].Id]));

        var impact = Rebuild(competition, groups, league, 2);

        league.Regulation.QualificationRules.Should().BeNull();
        impact.RemovedQualificationPaths.Should().Be(1);
    }

    [Fact]
    public void Rebuild_is_refused_when_a_removed_group_is_targeted_by_a_stage_that_is_not_draft()
    {
        var (competition, league, groups) = LeagueThenGroups(3);
        SetRules(
            league,
            new QualificationIntent(
                IntentId.New(),
                1,
                QualificationIntentSourceKind.Overall,
                1,
                1,
                groups.Id,
                destinationGroupIds: [groups.Groups[2].Id]));
        league.Prepare(_clock);

        var act = () => Rebuild(competition, groups, league, 2);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
        groups.Groups.Should().HaveCount(3);
        league.Regulation.QualificationRules!.Paths.Should().ContainSingle();
    }

    [Fact]
    public void Rebuild_leaves_peer_rules_that_do_not_target_a_removed_group()
    {
        var (competition, league, groups) = LeagueThenGroups(3);
        SetRules(
            league,
            ToGroup(1, 1, groups.Id, groups.Groups[0].Id),
            ToGroup(2, 2, groups.Id, groups.Groups[2].Id));

        var impact = Rebuild(competition, groups, league, 2);

        impact.RemovedQualificationPaths.Should().Be(1);
        league.Regulation.QualificationRules!.Intents.Should().ContainSingle().Which.PositionFrom.Should().Be(1);
        league.Regulation.QualificationRules.Paths.Should().ContainSingle()
            .Which.Destination.GroupId.Should().Be(groups.Groups[0].Id);
    }

    private static QualificationIntent ToGroup(int order, int position, StageId destinationId, GroupId groupId) =>
        new(
            IntentId.New(),
            order,
            QualificationIntentSourceKind.Overall,
            position,
            position,
            destinationId,
            destinationGroupIds: [groupId]);

    [Fact]
    public void Rebuild_is_refused_when_it_would_break_the_feed_of_a_ready_stage()
    {
        var (competition, groups, league) = GroupsThenLeague(3);
        SetRules(groups, new QualificationIntent(IntentId.New(), 1, QualificationIntentSourceKind.EachGroup, 1, 1, league.Id));
        league.ReplaceManualEntries([EntryId.New(), EntryId.New(), EntryId.New()], _clock);
        league.Prepare(_clock);

        var act = () => Rebuild(competition, groups, league, 2);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ReadyConsumerWouldBreak);
        groups.Groups.Should().HaveCount(3);
        groups.Regulation.QualificationRules!.Paths.Should().HaveCount(3);
    }

    [Fact]
    public void Dangling_source_group_is_reported_and_refused_by_prepare()
    {
        var (competition, groups, cup) = GroupsThenCup(2);
        SetRules(groups, SingleGroup(1, GroupId.New(), cup, cup.Slots[0].SlotKey));

        CompetitionFlowAnalyzer.AnalyzeTopology([groups, cup], new[] { groups, cup }.DrawsByStage())
            .Should().Contain(diagnostic =>
                diagnostic.Code == CompetitionFlowAnalyzer.MissingQualificationSourceGroup
                && diagnostic.StageId == groups.Id.Value);

        var act = () => PrepareStage.Execute(groups, new[] { groups, cup }.DrawsByStage(), [groups, cup], _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.QualificationGroupNotFound);
        NeedsAttentionAssembler.Assemble(
                competition,
                [groups, cup],
                new[] { groups, cup }.DrawsByStage(),
                new Dictionary<StageId, IReadOnlyList<MyClub.PlayUp.Domain.Matches.Match>>(),
                new Dictionary<StageId, StageStandingPenalties>())
            .Items.Should().Contain(item => item.Source == CompetitionFlowAnalyzer.MissingQualificationSourceGroup);
    }

    [Fact]
    public void Authoring_refuses_an_unknown_source_group()
    {
        var (_, groups, cup) = GroupsThenCup(2);

        var act = () => ReplaceStageQualificationRules.Execute(
            groups,
            groups.DrawsOf(),
            [
                new QualificationIntentSpec(
                    Guid.CreateVersion7(),
                    1,
                    QualificationIntentSourceKind.SingleGroup,
                    1,
                    1,
                    cup.Id.Value,
                    GroupId: Guid.CreateVersion7())
            ],
            _clock,
            [groups, cup]);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.QualificationGroupNotFound);
    }

    private static QualificationIntent SingleGroup(int order, GroupId groupId, Stage destination, string slotKey) =>
        new(
            IntentId.New(),
            order,
            QualificationIntentSourceKind.SingleGroup,
            1,
            1,
            destination.Id,
            groupId: groupId,
            destinationSlotKeys: [slotKey]);

    private void SetRules(Stage source, params QualificationIntent[] intents) =>
        source.ReplaceQualificationRules(
            QualificationRules.FromIntents(intents, [.. source.Groups.Select(group => group.Id)]),
            _clock);

    private StructureRebuildImpact Rebuild(Competition competition, Stage groups, Stage peer, int groupCount, int capacity = 2) =>
        RebuildStageStructure.Execute(
            competition,
            groups,
            groups.DrawsOf(),
            StructureIntent.Groups([.. Enumerable.Repeat(capacity, groupCount)], "Groups"),
            _clock,
            [groups, peer]);

    private (Competition Competition, Stage Groups, Stage Cup) GroupsThenCup(int groupCount)
    {
        var competition = CreateCompetition.Execute("Group references", _clock);
        var groups = ConfigureStructure.Execute(
                competition,
                null,
                StructureIntent.Groups([.. Enumerable.Repeat(2, groupCount)], "Groups"),
                _clock,
                [],
                TestStageDraws.Empty)
            .Stage;
        var cup = AddCompetitionStage.Execute(competition, StructureIntent.Cup(4, "Cup"), _clock);
        return (competition, groups, cup);
    }

    private (Competition Competition, Stage Groups, Stage League) GroupsThenLeague(int groupCount)
    {
        var (competition, groups, _) = GroupsThenCup(groupCount);
        var league = AddCompetitionStage.Execute(competition, StructureIntent.Championship("League"), _clock);
        return (competition, groups, league);
    }

    private (Competition Competition, Stage League, Stage Groups) LeagueThenGroups(int groupCount)
    {
        var competition = CreateCompetition.Execute("Peer references", _clock);
        var league = ConfigureStructure.Execute(
                competition,
                null,
                StructureIntent.Championship("League"),
                _clock,
                [],
                TestStageDraws.Empty)
            .Stage;
        var groups = AddCompetitionStage.Execute(
            competition,
            StructureIntent.Groups([.. Enumerable.Repeat(2, groupCount)], "Groups"),
            _clock);
        return (competition, league, groups);
    }
}

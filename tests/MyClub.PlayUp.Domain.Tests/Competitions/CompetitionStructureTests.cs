// -----------------------------------------------------------------------
// <copyright file="CompetitionStructureTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Competitions;

public sealed class CompetitionStructureTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 22, 8, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Create_throws_when_a_competition_stage_is_missing()
    {
        var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
        var source = CreateCup(competition.Id);
        var downstream = CreateCup(competition.Id);
        competition.AddStage(source.Id, _clock);
        competition.AddStage(downstream.Id, _clock);

        var act = () => CompetitionStructure.Create(competition, [downstream]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.CompetitionContextIncomplete);
    }

    [Fact]
    public void GetInboundFeedsFor_separates_progression_and_qualification_slot_keys()
    {
        var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
        var progressionSource = CreateSingleRoundCup(competition.Id);
        var qualificationSource = CreateGroups(competition.Id);
        var downstream = CreateCup(competition.Id);
        downstream.AddSlot("SF1-A");
        downstream.AddSlot("SF1-B");
        competition.AddStage(progressionSource.Id, _clock);
        competition.AddStage(qualificationSource.Id, _clock);
        competition.AddStage(downstream.Id, _clock);

        CompetitionStructureFixture.ReplaceProgressionRules(
            progressionSource,
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [progressionSource, qualificationSource, downstream]);
        qualificationSource.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.FromGroup(qualificationSource.Groups[0].Id),
                    new QualificationSelection(SelectionMode.Top, 1),
                    PathDestination.ForSlot(downstream.Id, " SF1-B "))
            ]),
            _clock);

        var feeds = CompetitionStructure.Create(
                competition,
                [progressionSource, qualificationSource, downstream])
            .GetInboundFeedsFor(downstream.Id);

        feeds.TargetStageId.Should().Be(downstream.Id);
        feeds.ProgressionSlotKeys.Should().BeEquivalentTo("SF1-A");
        feeds.QualificationSlotKeys.Should().BeEquivalentTo("SF1-B");
        feeds.IsFedByProgression("SF1-A").Should().BeTrue();
        feeds.IsFedByQualification("SF1-B").Should().BeTrue();
        feeds.IsFedByProgression("SF1-B").Should().BeFalse();
        feeds.IsFedByQualification("SF1-A").Should().BeFalse();
    }

    [Fact]
    public void GetInboundFeedsFor_omits_qualification_slots_when_source_is_completed()
    {
        var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
        var qualificationSource = CreateGroups(competition.Id);
        var downstream = CreateCup(competition.Id);
        downstream.AddSlot("SF1-B");
        competition.AddStage(qualificationSource.Id, _clock);
        competition.AddStage(downstream.Id, _clock);
        qualificationSource.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.FromGroup(qualificationSource.Groups[0].Id),
                    new QualificationSelection(SelectionMode.Top, 1),
                    PathDestination.ForSlot(downstream.Id, "SF1-B"))
            ]),
            _clock);
        qualificationSource.AddMatchday(1, _clock);
        qualificationSource.Prepare(_clock);
        qualificationSource.Start(_clock, []);
        qualificationSource.Complete(_clock);

        var feeds = CompetitionStructure.Create(
                competition,
                [qualificationSource, downstream])
            .GetInboundFeedsFor(downstream.Id);

        feeds.QualificationSlotKeys.Should().BeEmpty();
        feeds.IsFedByQualification("SF1-B").Should().BeFalse();

        var entry = EntryId.New();
        downstream.ReplaceAffectationAuthoring([entry], _clock);
        downstream.AssignEntryToSlot("SF1-B", entry, feeds, _clock);
        downstream.FindSlot("SF1-B")!.EntryId.Should().Be(entry);
    }

    [Fact]
    public void Create_accepts_read_only_loaded_stages()
    {
        var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
        var source = CreateSingleRoundCup(competition.Id);
        var downstream = CreateCup(competition.Id);
        downstream.AddSlot("SF1-A");
        competition.AddStage(source.Id, _clock);
        competition.AddStage(downstream.Id, _clock);
        CompetitionStructureFixture.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [source, downstream]);

        IReadOnlyList<Stage> readOnlyStages = [source, downstream];
        var feeds = CompetitionStructure.Create(competition, readOnlyStages).GetInboundFeedsFor(downstream.Id);

        feeds.IsFedByProgression("SF1-A").Should().BeTrue();
        var entry = EntryId.New();
        downstream.ReplaceAffectationAuthoring([entry], _clock);
        var act = () => downstream.AssignEntryToSlot("SF1-A", entry, feeds, _clock);
        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SlotFeedConflict);
    }

    [Fact]
    public void ReplaceProgressionRules_rejects_missing_destination_slot()
    {
        var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
        var source = CreateSingleRoundCup(competition.Id);
        var downstream = CreateCup(competition.Id);
        competition.AddStage(source.Id, _clock);
        competition.AddStage(downstream.Id, _clock);

        var act = () => CompetitionStructure.Create(competition, [source, downstream])
            .ReplaceProgressionRules(
                source,
                new ProgressionRules(
                [
                    new ProgressionPath(
                        "P1",
                        ProgressionOutcome.Winner,
                        new PathDestination(downstream.Id, "SF1-A"))
                ]),
                _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.SlotNotFound);
        source.Regulation.ProgressionRules.Should().BeNull();
    }

    [Fact]
    public void MaterializeCupTree_refusal_when_peer_is_running_leaves_aggregates_unchanged()
    {
        var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
        var source = CreateSingleRoundCup(competition.Id);
        var downstream = CreateCup(competition.Id);
        downstream.AddSlot("SF1-A");
        downstream.AddSlot("SF1-B");
        competition.AddStage(source.Id, _clock);
        competition.AddStage(downstream.Id, _clock);
        var structure = CompetitionStructure.Create(competition, [source, downstream]);
        structure.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(downstream.Id, "SF1-A"))
            ]),
            _clock);

        var home = EntryId.New();
        var away = EntryId.New();
        source.ReplaceAffectationAuthoring([home, away], _clock);
        source.AssignEntryToSlot("KO-A", home, structure.GetInboundFeedsFor(source.Id), _clock);
        source.AssignEntryToSlot("KO-B", away, structure.GetInboundFeedsFor(source.Id), _clock);
        source.Prepare(_clock);
        source.Start(_clock, []);

        var sourceRules = source.Regulation.ProgressionRules;
        var downstreamSlots = downstream.Slots.Select(slot => slot.SlotKey).ToArray();

        var act = () => structure.MaterializeCupTree(downstream, CupShape.Create(2, 2, false), _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.StructureLocked);
        source.Regulation.ProgressionRules.Should().Be(sourceRules);
        downstream.Slots.Select(slot => slot.SlotKey).Should().Equal(downstreamSlots);
        downstream.CupShape.Should().BeNull();
    }

    [Fact]
    public void MaterializeCupTree_recomputes_inbound_feeds_after_clearing_peers()
    {
        var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
        var source = CreateSingleRoundCup(competition.Id);
        var downstream = CreateCup(competition.Id);
        downstream.AddSlot("Legacy-A");
        downstream.AddSlot("Legacy-B");
        competition.AddStage(source.Id, _clock);
        competition.AddStage(downstream.Id, _clock);
        var structure = CompetitionStructure.Create(competition, [source, downstream]);
        structure.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(downstream.Id, "Legacy-A"))
            ]),
            _clock);

        structure.GetInboundFeedsFor(downstream.Id).IsFedByProgression("Legacy-A").Should().BeTrue();

        structure.MaterializeCupTree(downstream, CupShape.Create(2, 2, false), _clock);

        source.Regulation.ProgressionRules.Should().BeNull();
        structure.GetInboundFeedsFor(downstream.Id).ProgressionSlotKeys.Should().BeEmpty();
        downstream.FindSlot("Legacy-A").Should().BeNull();
        downstream.CupShape.Should().NotBeNull();
    }

    [Fact]
    public void Stage_methods_do_not_take_competition_stage_lists()
    {
        var leaking = typeof(Stage)
            .GetMethods()
            .Where(method => method.GetParameters().Any(parameter =>
                parameter.ParameterType == typeof(IReadOnlyList<Stage>)))
            .Select(method => method.Name)
            .ToArray();

        leaking.Should().BeEmpty();
    }

    private Stage CreateCup(CompetitionId competitionId) =>
        Stage.Create(competitionId, new StageName("Cup"), SampleRegulations.Standard(), _clock);

    private Stage CreateSingleRoundCup(CompetitionId competitionId)
    {
        var stage = CreateCup(competitionId);
        var round = stage.AddRound("QF", _clock);
        stage.AddSlot("KO-A");
        stage.AddSlot("KO-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        stage.AddFixture(round.Id, _clock, "KO-A", "KO-B", "P1");
        return stage;
    }

    private Stage CreateGroups(CompetitionId competitionId)
    {
        var stage = Stage.Create(competitionId, new StageName("Groups"), SampleRegulations.Standard(), _clock);
        stage.AddGroup("A", _clock);
        return stage;
    }
}

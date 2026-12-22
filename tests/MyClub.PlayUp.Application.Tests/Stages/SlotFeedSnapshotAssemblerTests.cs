// -----------------------------------------------------------------------
// <copyright file="SlotFeedSnapshotAssemblerTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class SlotFeedSnapshotAssemblerTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 9, 19, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Assemble_emits_qualification_place_as_slot_feed()
    {
        var competitionId = CompetitionId.New();
        var source = Stage.Create(competitionId, new StageName("Groups"), SampleRegulations.Standard(), _clock);
        var target = Stage.Create(competitionId, new StageName("Knockout"), SampleRegulations.Standard(), _clock);
        target.AddRound("QF", _clock);
        target.AddSlot("SF1-A");

        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForSlot(target.Id, "SF1-A"))
            ]),
            _clock);

        var snapshot = SlotFeedSnapshotAssembler.Assemble(target, target.DrawsOf(), [source, target]);

        QualificationFeeds(snapshot).Should().ContainSingle();
        QualificationFeeds(snapshot)[0].Source.SourceStageId.Should().Be(source.Id);
        QualificationFeeds(snapshot)[0].SlotKey.Should().Be("SF1-A");
        QualificationFeeds(snapshot)[0].Source.PathOrder.Should().Be(1);
        SlotFeedResolver.Resolve(snapshot, "SF1-A").Status.Should().Be(FeedResolutionStatus.Unique);
    }

    [Fact]
    public void Assemble_Qual_place_plus_Direct_is_MultipleFeeds()
    {
        var competitionId = CompetitionId.New();
        var source = Stage.Create(competitionId, new StageName("Groups"), SampleRegulations.Standard(), _clock);
        var target = Stage.Create(competitionId, new StageName("Knockout"), SampleRegulations.Standard(), _clock);
        target.AddRound("QF", _clock);
        target.AddSlot("SF1-A");
        var directEntry = EntryId.New();
        target.ReplaceAffectationAuthoring([directEntry], _clock);
        target.AssignEntryToSlot("SF1-A", directEntry, CompetitionInboundFeeds.For(target, [target]), _clock);

        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForSlot(target.Id, "SF1-A"))
            ]),
            _clock);

        var snapshot = SlotFeedSnapshotAssembler.Assemble(target, target.DrawsOf(), [source, target]);
        SlotFeedResolver.Resolve(snapshot, "SF1-A").Status.Should().Be(FeedResolutionStatus.MultipleFeeds);
    }

    [Fact]
    public void Assemble_does_not_emit_qualification_population_as_slot_feeds()
    {
        var competitionId = CompetitionId.New();
        var source = Stage.Create(competitionId, new StageName("Groups"), SampleRegulations.Standard(), _clock);
        var target = Stage.Create(competitionId, new StageName("Knockout"), SampleRegulations.Standard(), _clock);
        target.AddRound("QF", _clock);
        target.AddSlot("SF1-A");

        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Top, 1),
                    PathDestination.ForPopulation(target.Id))
            ]),
            _clock);

        var snapshot = SlotFeedSnapshotAssembler.Assemble(target, target.DrawsOf(), [source, target]);

        QualificationFeeds(snapshot).Should().BeEmpty();
        DrawFeeds(snapshot).Should().BeEmpty();
    }

    [Fact]
    public void Assemble_ignores_conditional_qualification_population_paths()
    {
        var competitionId = CompetitionId.New();
        var source = Stage.Create(competitionId, new StageName("Groups"), SampleRegulations.Standard(), _clock);
        var target = Stage.Create(competitionId, new StageName("Knockout"), SampleRegulations.Standard(), _clock);
        target.AddRound("QF", _clock);
        target.AddSlot("SF1-A");

        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 3),
                    PathDestination.ForPopulation(target.Id),
                    QualificationCondition.PointsAtLeast(40))
            ]),
            _clock);

        var snapshot = SlotFeedSnapshotAssembler.Assemble(target, target.DrawsOf(), [source, target]);

        QualificationFeeds(snapshot).Should().BeEmpty();
    }

    [Fact]
    public void Assemble_emits_progression_WhoFeeds_on_PairKey_without_fixtures()
    {
        var competitionId = CompetitionId.New();
        var source = Stage.Create(competitionId, new StageName("QF"), SampleRegulations.Standard(), _clock);
        var target = Stage.Create(competitionId, new StageName("SF"), SampleRegulations.Standard(), _clock);
        source.AddRound("Tour", new TieFormat(TieFormat.SingleLeg, false), _clock);
        source.AddSlot("S1");
        source.AddSlot("S2");
        source.AddSlot("S3");
        source.AddSlot("S4");
        source.SeedEntryRoundBracketPairs();
        source.Rounds[0].Fixtures.Should().BeEmpty();
        target.AddRound("SF", _clock);
        target.AddSlot("SF1-A");
        target.AddSlot("SF1-B");

        ReplaceStageProgressionRules.Execute(
            source,
            [
                new ProgressionIntentSpec(
                    null,
                    1,
                    source.Rounds[0].Id,
                    ProgressionOutcome.Winner,
                    target.Id,
                    ["SF1-A", "SF1-B"])
            ],
            _clock,
            CompetitionInboundFeeds.CompetitionOwning(_clock, [source, target]),
            [source, target],
            new[] { source, target }.DrawsByStage());

        var snapshot = SlotFeedSnapshotAssembler.Assemble(target, target.DrawsOf(), [source, target]);

        ProgressionFeeds(snapshot).Should().HaveCount(2);
        ProgressionFeeds(snapshot).Select(p => p.Source.SourcePairKey).Should().Equal("P1", "P2");
        SlotFeedResolver.Resolve(snapshot, "SF1-A").Source.Should().BeOfType<ProgressionFeedSource>()
            .Which.SourcePairKey.Should().Be("P1");
        SlotFeedResolver.Resolve(snapshot, "SF1-B").Source.Should().BeOfType<ProgressionFeedSource>()
            .Which.SourcePairKey.Should().Be("P2");
    }

    [Fact]
    public void Assemble_ignores_cross_stage_population_progression()
    {
        var competitionId = CompetitionId.New();
        var source = Stage.Create(competitionId, new StageName("QF"), SampleRegulations.Standard(), _clock);
        var target = Stage.Create(competitionId, new StageName("SF"), SampleRegulations.Standard(), _clock);
        var round = source.AddRound("QF", _clock);
        source.AddSlot("KO-A");
        source.AddSlot("KO-B");
        source.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        _ = source.AddFixture(round.Id, _clock, "KO-A", "KO-B", "P1");
        target.AddRound("SF", _clock);
        target.AddSlot("SF1-A");

        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    PathDestination.ForPopulation(target.Id))
            ]),
            _clock,
            [source, target]);

        var snapshot = SlotFeedSnapshotAssembler.Assemble(target, target.DrawsOf(), [source, target]);

        ProgressionFeeds(snapshot).Should().BeEmpty();
        DrawFeeds(snapshot).Should().BeEmpty();
    }

    [Fact]
    public void Assemble_rejects_dangling_same_stage_progression_slot_target()
    {
        var competitionId = CompetitionId.New();
        var stage = Stage.Create(competitionId, new StageName("KO"), SampleRegulations.Standard(), _clock);
        var round = stage.AddRound("R1", _clock);
        stage.AddSlot("KO-A");
        stage.AddSlot("KO-B");
        stage.AddSlot("SF1-A");
        stage.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        _ = stage.AddFixture(round.Id, _clock, "KO-A", "KO-B", "P1");

        var act = () => CompetitionInboundFeeds.ReplaceProgressionRules(
            stage,
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(stage.Id, "SF1-A"))
            ]),
            _clock,
            [stage]);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(RulesErrorCodes.ProgressionSameStageDestination);
    }

    [Fact]
    public void ReplaceProgressionRules_rejects_dangling_cross_stage_progression_slot_target()
    {
        var competitionId = CompetitionId.New();
        var source = Stage.Create(competitionId, new StageName("KO"), SampleRegulations.Standard(), _clock);
        var downstream = Stage.Create(competitionId, new StageName("SF"), SampleRegulations.Standard(), _clock);
        var round = source.AddRound("R1", _clock);
        source.AddSlot("KO-A");
        source.AddSlot("KO-B");
        downstream.AddRound("SF", _clock);
        source.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        _ = source.AddFixture(round.Id, _clock, "KO-A", "KO-B", "P1");

        var act = () => CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(downstream.Id, "Missing"))
            ]),
            _clock,
            [source, downstream]);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.SlotNotFound);
    }

    [Fact]
    public void ReplaceProgressionRules_rejects_rewrite_to_same_stage_after_cross_stage_rule_persisted()
    {
        var competitionId = CompetitionId.New();
        var source = Stage.Create(competitionId, new StageName("KO"), SampleRegulations.Standard(), _clock);
        var downstream = Stage.Create(competitionId, new StageName("SF"), SampleRegulations.Standard(), _clock);
        var round = source.AddRound("R1", _clock);
        source.AddSlot("KO-A");
        source.AddSlot("KO-B");
        downstream.AddSlot("SF1-A");
        source.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        _ = source.AddFixture(round.Id, _clock, "KO-A", "KO-B", "P1");
        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [source, downstream]);

        var readBack = source.Regulation.ProgressionRules!.Paths;
        readBack.Should().ContainSingle()
            .Which.Destination.StageId.Should().Be(downstream.Id);

        var act = () => CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(source.Id, "SF1-A"))
            ]),
            _clock,
            [source, downstream]);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(RulesErrorCodes.ProgressionSameStageDestination);
    }

    [Fact]
    public void Assemble_rejects_target_not_in_list()
    {
        var competitionId = CompetitionId.New();
        var other = Stage.Create(competitionId, new StageName("A"), SampleRegulations.Standard(), _clock);
        var target = Stage.Create(competitionId, new StageName("B"), SampleRegulations.Standard(), _clock);
        target.AddRound("QF", _clock);
        target.AddSlot("SF1-A");

        var act = () => SlotFeedSnapshotAssembler.Assemble(target, target.DrawsOf(), [other]);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StageNotInCompetition);
    }

    [Fact]
    public void Assemble_exposes_DrawTargets_only_after_Publish_Slot_draw()
    {
        var competitionId = CompetitionId.New();
        var stage = Stage.Create(competitionId, new StageName("Knockout"), SampleRegulations.Standard(), _clock);
        stage.AddSlot("SF1-A");
        var entry = EntryId.New();
        var draw = stage.CreateDraw(DrawResolutionKind.Slot, _clock);
        stage.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot([entry]));
        stage.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedSlots([new SlotDrawPlacement(entry, "SF1-A")]),
            _clock);

        DrawFeeds(SlotFeedSnapshotAssembler.Assemble(stage, stage.DrawsOf(), [stage])).Should().BeEmpty();

        stage.PublishDraw(draw.Id, _clock);

        var snapshot = SlotFeedSnapshotAssembler.Assemble(stage, stage.DrawsOf(), [stage]);
        DrawFeeds(snapshot).Should().ContainSingle();
        DrawFeeds(snapshot)[0].Source.DrawId.Should().Be(draw.Id);
        DrawFeeds(snapshot)[0].SlotKey.Should().Be("SF1-A");
    }

    [Fact]
    public void Assemble_Direct_plus_published_Draw_is_MultipleFeeds_for_resolver()
    {
        var competitionId = CompetitionId.New();
        var stage = Stage.Create(competitionId, new StageName("Knockout"), SampleRegulations.Standard(), _clock);
        stage.AddSlot("SF1-A");
        var directEntry = EntryId.New();
        stage.ReplaceAffectationAuthoring([directEntry], _clock);
        stage.AssignEntryToSlot("SF1-A", directEntry, CompetitionInboundFeeds.For(stage, [stage]), _clock);
        var drawEntry = EntryId.New();
        var draw = stage.CreateDraw(DrawResolutionKind.Slot, _clock);
        stage.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot([drawEntry]));
        stage.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedSlots([new SlotDrawPlacement(drawEntry, "SF1-A")]),
            _clock);
        stage.PublishDraw(draw.Id, _clock);

        var snapshot = SlotFeedSnapshotAssembler.Assemble(stage, stage.DrawsOf(), [stage]);
        SlotFeedResolver.Resolve(snapshot, "SF1-A").Status.Should().Be(FeedResolutionStatus.MultipleFeeds);
    }

    [Fact]
    public void Assemble_from_CompetitionStructure_matches_inbound_progression_topology()
    {
        var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
        var source = Stage.Create(competition.Id, new StageName("QF"), SampleRegulations.Standard(), _clock);
        var target = Stage.Create(competition.Id, new StageName("SF"), SampleRegulations.Standard(), _clock);
        var round = source.AddRound("QF", _clock);
        source.AddSlot("KO-A");
        source.AddSlot("KO-B");
        source.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        _ = source.AddFixture(round.Id, _clock, "KO-A", "KO-B", "P1");
        target.AddRound("SF", _clock);
        target.AddSlot("SF1-A");
        competition.AddStage(source.Id, _clock);
        competition.AddStage(target.Id, _clock);
        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath("P1", ProgressionOutcome.Winner, new PathDestination(target.Id, "SF1-A"))
            ]),
            _clock,
            [source, target]);

        var structure = CompetitionStructure.Create(competition, [source, target]);
        var snapshot = SlotFeedSnapshotAssembler.Assemble(target, target.DrawsOf(), structure);

        ProgressionFeeds(snapshot).Should().ContainSingle()
            .Which.SlotKey.Should().Be("SF1-A");
        structure.GetInboundFeedsFor(target.Id).ProgressionSlotKeys.Should().BeEquivalentTo("SF1-A");
        ProgressionFeeds(snapshot).Select(feed => feed.SlotKey)
            .Should()
            .BeEquivalentTo(structure.GetInboundFeedsFor(target.Id).ProgressionSlotKeys);
    }

    private static List<(string SlotKey, QualificationFeedSource Source)> QualificationFeeds(SlotFeedSnapshot snapshot) =>
        snapshot.Feeds
            .Where(feed => feed.Source is QualificationFeedSource)
            .Select(feed => (feed.SlotKey.Value, (QualificationFeedSource)feed.Source))
            .ToList();

    private static List<(string SlotKey, ProgressionFeedSource Source)> ProgressionFeeds(SlotFeedSnapshot snapshot) =>
        snapshot.Feeds
            .Where(feed => feed.Source is ProgressionFeedSource)
            .Select(feed => (feed.SlotKey.Value, (ProgressionFeedSource)feed.Source))
            .ToList();

    private static List<(string SlotKey, DrawFeedSource Source)> DrawFeeds(SlotFeedSnapshot snapshot) =>
        snapshot.Feeds
            .Where(feed => feed.Source is DrawFeedSource)
            .Select(feed => (feed.SlotKey.Value, (DrawFeedSource)feed.Source))
            .ToList();
}

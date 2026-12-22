// -----------------------------------------------------------------------
// <copyright file="PrepareStageTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class PrepareStageTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 9, 19, 30, 0, TimeSpan.Zero));

    [Fact]
    public void Execute_prepares_stage_without_slots_without_whofeeds()
    {
        var stage = Stage.Create(
            CompetitionId.New(),
            new StageName("Cup"),
            SampleRegulations.Standard(),
            _clock);
        stage.AddRound("QF", _clock);

        var resolutions = PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        resolutions.Should().BeEmpty();
        stage.Status.Should().Be(StageStatus.Ready);
    }

    [Fact]
    public void Execute_prepares_when_all_slots_have_unique_feeds()
    {
        var competitionId = CompetitionId.New();
        var target = Stage.Create(competitionId, new StageName("Knockout"), SampleRegulations.Standard(), _clock);
        target.AddRound("QF", _clock);
        target.AddSlot("SF1-A");
        target.AddSlot("SF1-B");
        var a = EntryId.New();
        var b = EntryId.New();
        target.ReplaceAffectationAuthoring([a, b], _clock);
        target.AssignEntryToSlot("SF1-A", a, CompetitionInboundFeeds.For(target, [target]), _clock);
        target.AssignEntryToSlot("SF1-B", b, CompetitionInboundFeeds.For(target, [target]), _clock);

        var resolutions = PrepareStage.Execute(target, new[] { target }.DrawsByStage(), [target], _clock);

        resolutions.Should().HaveCount(2);
        resolutions.Should().OnlyContain(r => r.Status == FeedResolutionStatus.Unique);
        target.Status.Should().Be(StageStatus.Ready);
    }

    [Fact]
    public void Execute_prepares_when_slot_feed_configuration_is_missing()
    {
        var stage = Stage.Create(
            CompetitionId.New(),
            new StageName("Knockout"),
            SampleRegulations.Standard(),
            _clock);
        stage.AddRound("QF", _clock);
        stage.AddSlot("SF1-A");

        var resolutions = PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        resolutions.Should().ContainSingle(r => r.Status == FeedResolutionStatus.Missing);
        stage.Status.Should().Be(StageStatus.Ready);
    }

    [Fact]
    public void Execute_rejects_multiple_feeds()
    {
        var competitionId = CompetitionId.New();
        var target = Stage.Create(competitionId, new StageName("Knockout"), SampleRegulations.Standard(), _clock);
        target.AddRound("QF", _clock);
        target.AddSlot("SF1-A");
        var directEntry = EntryId.New();
        target.ReplaceAffectationAuthoring([directEntry], _clock);
        target.AssignEntryToSlot("SF1-A", directEntry, CompetitionInboundFeeds.For(target, [target]), _clock);
        var drawEntry = EntryId.New();
        var draw = target.CreateDraw(DrawResolutionKind.Slot, _clock);
        target.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot([drawEntry]));
        target.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedSlots([new SlotDrawPlacement(drawEntry, "SF1-A")]),
            _clock);
        target.PublishDraw(draw.Id, _clock);

        var act = () => PrepareStage.Execute(target, new[] { target }.DrawsByStage(), [target], _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.SlotFeedsInvalid);
        target.Status.Should().Be(StageStatus.Draft);
    }

    [Fact]
    public void Execute_rejects_when_necessary_progression_confrontation_cannot_decide_draw()
    {
        var competitionId = CompetitionId.New();
        var stage = Stage.Create(
            competitionId,
            new StageName("Cup"),
            SampleRegulations.Standard(),
            _clock);
        var downstream = Stage.Create(competitionId, new StageName("SemiFinal"), SampleRegulations.Standard(), _clock);
        downstream.AddRound("SF", _clock);
        downstream.AddSlot("SF1-A");
        var round = stage.AddRound("QuarterFinal", null, _clock);
        stage.AddFixture(round.Id, _clock);
        stage.AddSlot("KO-A");
        stage.AddSlot("KO-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        var a = EntryId.New();
        var b = EntryId.New();
        stage.ReplaceAffectationAuthoring([a, b], _clock);
        stage.AssignEntryToSlot("KO-A", a, CompetitionInboundFeeds.For(stage, [stage]), _clock);
        stage.AssignEntryToSlot("KO-B", b, CompetitionInboundFeeds.For(stage, [stage]), _clock);
        CompetitionInboundFeeds.ReplaceProgressionRules(
            stage,
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [stage, downstream]);

        var act = () => PrepareStage.Execute(stage, new[] { stage, downstream }.DrawsByStage(), [stage, downstream], _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ConfrontationUndecidable);
        stage.Status.Should().Be(StageStatus.Draft);
        round.TieFormat.Should().BeNull();
    }

    [Fact]
    public void Execute_prepares_when_necessary_progression_has_penalty_shootout()
    {
        var competitionId = CompetitionId.New();
        var stage = Stage.Create(
            competitionId,
            new StageName("Cup"),
            SampleRegulations.Standard(),
            _clock);
        var downstream = Stage.Create(competitionId, new StageName("SemiFinal"), SampleRegulations.Standard(), _clock);
        downstream.AddRound("SF", _clock);
        downstream.AddSlot("SF1-A");
        var tie = new TieFormat(
            TieFormat.SingleLeg,
            false,
            penaltyShootoutRule: new PenaltyShootoutRule());
        var round = stage.AddRound("QuarterFinal", tie, _clock);
        stage.AddFixture(round.Id, _clock);
        stage.AddSlot("KO-A");
        stage.AddSlot("KO-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        var a = EntryId.New();
        var b = EntryId.New();
        stage.ReplaceAffectationAuthoring([a, b], _clock);
        stage.AssignEntryToSlot("KO-A", a, CompetitionInboundFeeds.For(stage, [stage]), _clock);
        stage.AssignEntryToSlot("KO-B", b, CompetitionInboundFeeds.For(stage, [stage]), _clock);
        CompetitionInboundFeeds.ReplaceProgressionRules(
            stage,
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [stage, downstream]);

        PrepareStage.Execute(stage, new[] { stage, downstream }.DrawsByStage(), [stage, downstream], _clock);

        stage.Status.Should().Be(StageStatus.Ready);
        round.TieFormat!.CanAlwaysDecideDraw().Should().BeTrue();
    }

    [Fact]
    public void Execute_prepares_when_necessary_confrontation_has_extra_time_and_penalty_shootout()
    {
        var stage = Stage.Create(
            CompetitionId.New(),
            new StageName("Cup"),
            SampleRegulations.Standard(),
            _clock);
        var tie = new TieFormat(
            TieFormat.SingleLeg,
            false,
            extraTimeRule: new ExtraTimeRule(),
            penaltyShootoutRule: new PenaltyShootoutRule());
        var round = stage.AddRound("Final", tie, _clock);
        stage.AddFixture(round.Id, _clock);
        stage.AddSlot("F-A");
        stage.AddSlot("F-B");
        stage.ReplaceBracketPairs([new BracketPair("FINAL", "F-A", "F-B")]);
        var a = EntryId.New();
        var b = EntryId.New();
        stage.ReplaceAffectationAuthoring([a, b], _clock);
        stage.AssignEntryToSlot("F-A", a, CompetitionInboundFeeds.For(stage, [stage]), _clock);
        stage.AssignEntryToSlot("F-B", b, CompetitionInboundFeeds.For(stage, [stage]), _clock);
        stage.ReplacePlacementAwardRules(
            new PlacementAwardRules(
            [
                new PlacementAwardPath("FINAL", ProgressionOutcome.Winner, 1),
                new PlacementAwardPath("FINAL", ProgressionOutcome.Loser, 2)
            ]),
            _clock);

        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        stage.Status.Should().Be(StageStatus.Ready);
    }

    [Fact]
    public void Execute_does_not_apply_exec001_when_confrontation_is_ornamental()
    {
        var stage = Stage.Create(
            CompetitionId.New(),
            new StageName("Cup"),
            SampleRegulations.Standard(),
            _clock);
        var round = stage.AddRound("QuarterFinal", null, _clock);
        stage.AddFixture(round.Id, _clock);
        stage.AddSlot("KO-A");
        stage.AddSlot("KO-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        var a = EntryId.New();
        var b = EntryId.New();
        stage.ReplaceAffectationAuthoring([a, b], _clock);
        stage.AssignEntryToSlot("KO-A", a, CompetitionInboundFeeds.For(stage, [stage]), _clock);
        stage.AssignEntryToSlot("KO-B", b, CompetitionInboundFeeds.For(stage, [stage]), _clock);

        CompetitionFlowAnalyzer.AnalyzeExecution([stage]).Should().BeEmpty();

        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        stage.Status.Should().Be(StageStatus.Ready);
    }

    [Fact]
    public void Execute_prepares_when_progression_references_round_with_tie_format()
    {
        var competitionId = CompetitionId.New();
        var stage = Stage.Create(
            competitionId,
            new StageName("Cup"),
            SampleRegulations.Standard(),
            _clock);
        var downstream = Stage.Create(competitionId, new StageName("SemiFinal"), SampleRegulations.Standard(), _clock);
        downstream.AddRound("SF", _clock);
        downstream.AddSlot("SF1-A");
        var round = stage.AddRound(
            "QuarterFinal",
            new TieFormat(
                TieFormat.SingleLeg,
                false,
                penaltyShootoutRule: new PenaltyShootoutRule()),
            _clock);
        stage.AddFixture(round.Id, _clock);
        stage.AddSlot("KO-A");
        stage.AddSlot("KO-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        var a = EntryId.New();
        var b = EntryId.New();
        stage.ReplaceAffectationAuthoring([a, b], _clock);
        stage.AssignEntryToSlot("KO-A", a, CompetitionInboundFeeds.For(stage, [stage]), _clock);
        stage.AssignEntryToSlot("KO-B", b, CompetitionInboundFeeds.For(stage, [stage]), _clock);
        CompetitionInboundFeeds.ReplaceProgressionRules(
            stage,
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(downstream.Id, "SF1-A"))
            ]),
            _clock,
            [stage, downstream]);

        PrepareStage.Execute(stage, new[] { stage, downstream }.DrawsByStage(), [stage, downstream], _clock);

        stage.Status.Should().Be(StageStatus.Ready);
    }

    [Fact]
    public void Execute_prepares_when_round_has_no_tie_format_and_no_progression()
    {
        var stage = Stage.Create(
            CompetitionId.New(),
            new StageName("Cup"),
            SampleRegulations.Standard(),
            _clock);
        var round = stage.AddRound("QuarterFinal", null, _clock);
        stage.AddFixture(round.Id, _clock);

        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        stage.Status.Should().Be(StageStatus.Ready);
        round.TieFormat.Should().BeNull();
    }

    [Fact]
    public void ReplaceProgressionRules_allows_cross_stage_place_destination()
    {
        var competitionId = CompetitionId.New();
        var source = Stage.Create(competitionId, new StageName("QF"), SampleRegulations.Standard(), _clock);
        var semi = Stage.Create(competitionId, new StageName("SemiFinal"), SampleRegulations.Standard(), _clock);
        var round = source.AddRound(
            "QuarterFinal",
            new TieFormat(TieFormat.SingleLeg, false),
            _clock);
        source.AddFixture(round.Id, _clock);
        source.AddSlot("KO-A");
        source.AddSlot("KO-B");
        source.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        semi.AddRound("SF", _clock);
        semi.AddSlot("SF1-A");
        semi.AddSlot("SF1-B");

        var act = () => CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(semi.Id, "SF1-B"))
            ]),
            _clock,
            [source, semi]);

        act.Should().NotThrow();
        source.Regulation.ProgressionRules!.Paths.Should().ContainSingle()
            .Which.Destination.Should().Be(new PathDestination(semi.Id, "SF1-B"));
    }

    [Fact]
    public void ReplaceProgressionRules_rejects_population_destination_on_source_stage()
    {
        var competitionId = CompetitionId.New();
        var stage = Stage.Create(competitionId, new StageName("QF"), SampleRegulations.Standard(), _clock);
        stage.AddRound("QF", _clock);
        stage.AddSlot("KO-A");
        stage.AddSlot("KO-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);

        var act = () => CompetitionInboundFeeds.ReplaceProgressionRules(
            stage,
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    PathDestination.ForPopulation(stage.Id))
            ]),
            _clock,
            [stage]);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(RulesErrorCodes.ProgressionSameStageDestination);
    }

    [Fact]
    public void ReplaceProgressionRules_rejects_group_destination_on_source_stage()
    {
        var competitionId = CompetitionId.New();
        var stage = Stage.Create(competitionId, new StageName("QF"), SampleRegulations.Standard(), _clock);
        var round = stage.AddRound("QF", _clock);
        stage.AddSlot("KO-A");
        stage.AddSlot("KO-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        stage.AddFixture(round.Id, _clock, "KO-A", "KO-B", "P1");

        var act = () => CompetitionInboundFeeds.ReplaceProgressionRules(
            stage,
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    PathDestination.ForGroup(stage.Id, GroupId.New()))
            ]),
            _clock,
            [stage]);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(RulesErrorCodes.ProgressionSameStageDestination);
    }

    [Fact]
    public void ReplaceQualificationRules_rejects_population_destination_targeting_self()
    {
        var competitionId = CompetitionId.New();
        var groups = Stage.Create(competitionId, new StageName("Groups"), SampleRegulations.Standard(), _clock);
        var group = groups.AddGroup("A", _clock);
        groups.AssignEntryToGroup(group.Id, EntryId.New());
        groups.AddMatchday(1, _clock);

        var act = () => groups.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForPopulation(groups.Id))
            ]),
            _clock);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Execute_rejects_progression_outbound_when_destination_stage_missing()
    {
        var competitionId = CompetitionId.New();
        var groupStage = Stage.Create(competitionId, new StageName("Groups"), SampleRegulations.Standard(), _clock);
        var semi = Stage.Create(competitionId, new StageName("SemiFinal"), SampleRegulations.Standard(), _clock);
        var final = Stage.Create(competitionId, new StageName("Final"), SampleRegulations.Standard(), _clock);
        var superFinalId = StageId.New();

        var round = final.AddRound(
            "Final",
            new TieFormat(TieFormat.SingleLeg, false),
            _clock);
        final.AddFixture(round.Id, _clock);
        final.AddSlot("KO-A");
        final.AddSlot("KO-B");
        final.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        var a = EntryId.New();
        var b = EntryId.New();
        final.ReplaceAffectationAuthoring([a, b], _clock);
        final.AssignEntryToSlot("KO-A", a, CompetitionInboundFeeds.For(final, [final]), _clock);
        final.AssignEntryToSlot("KO-B", b, CompetitionInboundFeeds.For(final, [final]), _clock);
        CompetitionInboundFeeds.ReplaceProgressionRules(
            final,
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    PathDestination.ForPopulation(superFinalId))
            ]),
            _clock,
            [final]);

        var act = () => PrepareStage.Execute(final, new[] { groupStage, semi, final }.DrawsByStage(), [groupStage, semi, final], _clock);

        var ex = act.Should().Throw<ApplicationFailureException>().Which;
        ex.Code.Should().Be(ApplicationErrorCodes.StageNotInCompetition);
        ex.Message.Should().Contain(superFinalId.ToString());
        final.Status.Should().Be(StageStatus.Draft);
    }

    [Fact]
    public void Execute_rejects_qualification_outbound_when_destination_stage_missing()
    {
        var competitionId = CompetitionId.New();
        var groups = Stage.Create(competitionId, new StageName("Groups"), SampleRegulations.Standard(), _clock);
        var semi = Stage.Create(competitionId, new StageName("Semi"), SampleRegulations.Standard(), _clock);
        var ghostId = StageId.New();
        var group = groups.AddGroup("A", _clock);
        groups.AssignEntryToGroup(group.Id, EntryId.New());
        groups.AddMatchday(1, _clock);
        groups.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForPopulation(ghostId))
            ]),
            _clock);

        var act = () => PrepareStage.Execute(groups, new[] { groups, semi }.DrawsByStage(), [groups, semi], _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StageNotInCompetition);
        groups.Status.Should().Be(StageStatus.Draft);
    }

    [Fact]
    public void Execute_prepares_when_progression_outbound_destination_is_valid()
    {
        var competitionId = CompetitionId.New();
        var source = Stage.Create(competitionId, new StageName("QF"), SampleRegulations.Standard(), _clock);
        var semi = Stage.Create(competitionId, new StageName("SemiFinal"), SampleRegulations.Standard(), _clock);
        var round = source.AddRound(
            "QuarterFinal",
            new TieFormat(
                TieFormat.SingleLeg,
                false,
                penaltyShootoutRule: new PenaltyShootoutRule()),
            _clock);
        source.AddFixture(round.Id, _clock);
        source.AddSlot("KO-A");
        source.AddSlot("KO-B");
        source.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        var a = EntryId.New();
        var b = EntryId.New();
        source.ReplaceAffectationAuthoring([a, b], _clock);
        source.AssignEntryToSlot("KO-A", a, CompetitionInboundFeeds.For(source, [source]), _clock);
        source.AssignEntryToSlot("KO-B", b, CompetitionInboundFeeds.For(source, [source]), _clock);
        semi.AddRound("SF", _clock);
        semi.AddSlot("SF1-A");
        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    PathDestination.ForPopulation(semi.Id))
            ]),
            _clock,
            [source, semi]);

        PrepareStage.Execute(source, new[] { source, semi }.DrawsByStage(), [source, semi], _clock);

        source.Status.Should().Be(StageStatus.Ready);
    }

    [Fact]
    public void Execute_prepares_when_qualification_outbound_destination_is_valid()
    {
        var competitionId = CompetitionId.New();
        var groups = Stage.Create(competitionId, new StageName("Groups"), SampleRegulations.Standard(), _clock);
        var semi = Stage.Create(competitionId, new StageName("SemiFinal"), SampleRegulations.Standard(), _clock);
        var group = groups.AddGroup("A", _clock);
        groups.AssignEntryToGroup(group.Id, EntryId.New());
        groups.AddMatchday(1, _clock);
        semi.AddRound("SF", _clock);
        semi.AddSlot("SF1-A");
        groups.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForPopulation(semi.Id))
            ]),
            _clock);

        PrepareStage.Execute(groups, new[] { groups, semi }.DrawsByStage(), [groups, semi], _clock);

        groups.Status.Should().Be(StageStatus.Ready);
    }

    [Fact]
    public void Execute_rejects_dangling_cross_stage_progression_slot_after_downstream_slot_removed()
    {
        var competitionId = CompetitionId.New();
        var source = Stage.Create(competitionId, new StageName("QF"), SampleRegulations.Standard(), _clock);
        var downstream = Stage.Create(competitionId, new StageName("SemiFinal"), SampleRegulations.Standard(), _clock);
        var round = source.AddRound("QuarterFinal", _clock);
        source.AddSlot("KO-A");
        source.AddSlot("KO-B");
        source.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        source.AddFixture(round.Id, _clock, "KO-A", "KO-B", "P1");
        downstream.AddRound("SF", _clock);
        downstream.AddSlot("SF1-A");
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
        var act = () => downstream.RemoveSlot("SF1-A", CompetitionInboundFeeds.For(downstream, [source, downstream]));

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.SlotReferenced);
    }

    [Fact]
    public void Execute_rejects_dangling_progression_group_target_at_prepare()
    {
        var competitionId = CompetitionId.New();
        var source = Stage.Create(competitionId, new StageName("QF"), SampleRegulations.Standard(), _clock);
        var downstream = Stage.Create(competitionId, new StageName("Groups"), SampleRegulations.Standard(), _clock);
        var round = source.AddRound("QuarterFinal", _clock);
        source.AddSlot("KO-A");
        source.AddSlot("KO-B");
        source.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        source.AddFixture(round.Id, _clock, "KO-A", "KO-B", "P1");
        _ = downstream.AddGroup("A", _clock);
        var ghostGroup = GroupId.New();
        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    PathDestination.ForGroup(downstream.Id, ghostGroup))
            ]),
            _clock,
            [source, downstream]);

        var act = () => PrepareStage.Execute(source, new[] { source, downstream }.DrawsByStage(), [source, downstream], _clock);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.DanglingFeedTarget);
    }
}

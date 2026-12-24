// -----------------------------------------------------------------------
// <copyright file="StructureViewAssemblerIssuesTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Reads;

public sealed class StructureViewAssemblerIssuesTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 9, 30, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Assemble_projects_dangling_qualification_and_StructureGraphInvalid()
    {
        var competition = CreateCompetition.Execute("Graph invalid", _clock);
        competition.AddEntry(TeamId.New(), "A", _clock);
        competition.AddEntry(TeamId.New(), "B", _clock);

        var source = Stage.Create(
            competition.Id,
            new StageName("Poules"),
            StageRegulation.MaterializeFrom(competition.Regulation),
            _clock);
        competition.AddStage(source.Id, _clock);
        source.AddGroup("A", _clock);
        source.AddMatchday(1, _clock);

        var ghostStageId = StageId.New();
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForPopulation(ghostStageId))
            ]),
            _clock);

        var view = StructureViewAssembler.Assemble(competition, [source], new[] { source }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());

        view.Stages.Should().ContainSingle()
            .Which.StructureIssues.Should().Contain(StructureViewAssembler.IssueDanglingQualificationTarget);
        view.Readiness.Blockers.Should().Contain(StructureViewAssembler.BlockerStructureGraphInvalid);
        view.Readiness.ReadyForNextSlice.Should().BeFalse();
    }

    [Fact]
    public void Assemble_projects_SlotFeedMissing_without_StructureGraphInvalid()
    {
        var competition = CreateCompetition.Execute("Feeds missing", _clock);
        competition.AddEntry(TeamId.New(), "A", _clock);
        competition.AddEntry(TeamId.New(), "B", _clock);

        var source = Stage.Create(
            competition.Id,
            new StageName("Poules"),
            StageRegulation.MaterializeFrom(competition.Regulation),
            _clock);
        competition.AddStage(source.Id, _clock);
        source.AddGroup("A", _clock);
        source.AddMatchday(1, _clock);

        var target = Stage.Create(
            competition.Id,
            new StageName("KO"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        competition.AddStage(target.Id, _clock);
        target.AddRound("QF", _clock);
        target.AddSlot("SF1-A");
        target.AddSlot("SF1-B");

        var view = StructureViewAssembler.Assemble(competition, [source, target], new[] { source, target }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var targetHub = view.Stages.Single(hub => hub.StageId == target.Id.Value);

        targetHub.StructureIssues.Should().Contain(StructureViewAssembler.IssueSlotFeedMissing);
        targetHub.StructureIssues.Should().NotContain(StructureViewAssembler.IssueSlotFeedInvalid);
        targetHub.StructureIssues.Should().NotContain(StructureViewAssembler.IssueSlotFeedMultiple);
        view.Readiness.Blockers.Should().NotContain(StructureViewAssembler.BlockerStructureGraphInvalid);
    }

    [Fact]
    public void Assemble_projects_SlotFeedMultiple_as_StructureGraphInvalid()
    {
        var competition = CreateCompetition.Execute("Feeds conflict", _clock);
        competition.AddEntry(TeamId.New(), "A", _clock);
        competition.AddEntry(TeamId.New(), "B", _clock);

        var source = Stage.Create(
            competition.Id,
            new StageName("Poules"),
            StageRegulation.MaterializeFrom(competition.Regulation),
            _clock);
        competition.AddStage(source.Id, _clock);
        source.AddGroup("A", _clock);
        source.AddMatchday(1, _clock);

        var target = Stage.Create(
            competition.Id,
            new StageName("KO"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        competition.AddStage(target.Id, _clock);
        target.AddRound("QF", _clock);
        target.AddSlot("SF1-A");
        target.AddSlot("SF1-B");

        var directEntry = EntryId.New();
        target.ReplaceManualEntries([directEntry], _clock);
        target.AssignEntryToSlot("SF1-A", directEntry, CompetitionInboundFeeds.For(target, target), _clock);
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

        var conflict = StructureViewAssembler.Assemble(competition, [source, target], new[] { source, target }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        conflict.Stages.Single(hub => hub.StageId == target.Id.Value)
            .StructureIssues.Should().Contain(StructureViewAssembler.IssueSlotFeedMultiple);
        conflict.Readiness.Blockers.Should().Contain(StructureViewAssembler.BlockerStructureGraphInvalid);
    }

    [Fact]
    public void Assemble_projects_ConfrontationUndecidable_without_StructureGraphInvalid()
    {
        var competition = CreateCompetition.Execute("Exec undecidable", _clock);
        competition.AddEntry(TeamId.New(), "A", _clock);
        competition.AddEntry(TeamId.New(), "B", _clock);

        var stage = Stage.Create(
            competition.Id,
            new StageName("KO"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        competition.AddStage(stage.Id, _clock);
        var round = stage.AddRound("QF", null, _clock);
        stage.AddFixture(round.Id, _clock);
        var downstream = Stage.Create(
            competition.Id,
            new StageName("SF"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        competition.AddStage(downstream.Id, _clock);
        downstream.AddRound("SF", _clock);
        downstream.AddSlot("SF1-A");
        stage.AddSlot("KO-A");
        stage.AddSlot("KO-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        var a = competition.Entries[0].Id;
        var b = competition.Entries[1].Id;
        stage.ReplaceManualEntries([a, b], _clock);
        stage.AssignEntryToSlot("KO-A", a, CompetitionInboundFeeds.For(stage, stage), _clock);
        stage.AssignEntryToSlot("KO-B", b, CompetitionInboundFeeds.For(stage, stage), _clock);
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

        var view = StructureViewAssembler.Assemble(competition, [stage, downstream], new[] { stage, downstream }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var hub = view.Stages.Single(h => h.StageId == stage.Id.Value);

        hub.StructureIssues.Should().Contain(StructureViewAssembler.IssueConfrontationUndecidable);
        view.Readiness.Blockers.Should().Contain(StructureViewAssembler.BlockerConfrontationUndecidable);
        view.Readiness.Blockers.Should().NotContain(StructureViewAssembler.BlockerStructureGraphInvalid);
    }

    [Fact]
    public void AnalyzeFeeds_emits_one_diagnostic_per_non_unique_slot()
    {
        var competition = CreateCompetition.Execute("Feed analyzer", _clock);
        var target = Stage.Create(
            competition.Id,
            new StageName("KO"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        competition.AddStage(target.Id, _clock);
        target.AddRound("QF", _clock);
        target.AddSlot("S1");
        target.AddSlot("S2");

        var feeds = CompetitionFlowAnalyzer.AnalyzeFeeds([target], new[] { target }.DrawsByStage());

        feeds.Should().HaveCount(2);
        feeds.Should().OnlyContain(d => d.Code == CompetitionFlowAnalyzer.SlotFeedMissing);
        feeds.Select(d => d.SlotKey).Should().BeEquivalentTo("S1", "S2");
    }

    [Fact]
    public void Assemble_emits_DuplicateProgressionRoundOutcome_only_for_persisted_intent_duplicates()
    {
        var competition = CreateCompetition.Execute("Prog duplicate intents", _clock);
        var source = Stage.Create(
            competition.Id,
            new StageName("Demi-finales"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        var destination = Stage.Create(
            competition.Id,
            new StageName("Finale"),
            StageRegulation.MaterializeFrom(competition.Regulation, false),
            _clock);
        competition.AddStage(source.Id, _clock);
        competition.AddStage(destination.Id, _clock);

        var round = source.AddRound("Tour principal", SampleRegulations.KnockoutTieDecidable(), _clock);
        source.AddSlot("SF-A");
        source.AddSlot("SF-B");
        source.ReplaceBracketPairs([new BracketPair("P1", "SF-A", "SF-B")]);
        source.AddFixture(round.Id, _clock, "SF-A", "SF-B", "P1");

        var duplicated = ProgressionRules.FromPersisted(
            [
                new ProgressionIntent(
                    IntentId.New(),
                    1,
                    round.Id,
                    ProgressionOutcome.Winner,
                    destination.Id),
                new ProgressionIntent(
                    IntentId.New(),
                    2,
                    round.Id,
                    ProgressionOutcome.Winner,
                    destination.Id)
            ],
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    PathDestination.ForPopulation(destination.Id))
            ]);
        CompetitionInboundFeeds.ReplaceProgressionRules(source, duplicated, _clock, [source, destination]);

        var view = StructureViewAssembler.Assemble(competition, [source, destination], new[] { source, destination }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        var hub = view.Stages.Single(stage => stage.StageId == source.Id.Value);

        hub.ProgressionIntents.Should().HaveCount(2);
        hub.StructureIssues.Should().Contain(StructureViewAssembler.IssueDuplicateProgressionRoundOutcome);
        hub.PresentedIssueCodes.Should().Contain(StructureViewAssembler.IssueDuplicateProgressionRoundOutcome);
        view.Readiness.Blockers.Should().Contain(StructureViewAssembler.BlockerStructureGraphInvalid);

        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    PathDestination.ForPopulation(destination.Id))
            ]),
            _clock,
            [source, destination]);

        var pathListHub = StructureViewAssembler.Assemble(competition, [source, destination], new[] { source, destination }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>())
            .Stages.Single(stage => stage.StageId == source.Id.Value);
        pathListHub.StructureIssues.Should().NotContain(StructureViewAssembler.IssueDuplicateProgressionRoundOutcome);
        pathListHub.PresentedIssueCodes.Should()
            .NotContain(StructureViewAssembler.IssueDuplicateProgressionRoundOutcome);
    }
}

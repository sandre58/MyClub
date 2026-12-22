// -----------------------------------------------------------------------
// <copyright file="ReplaceStageQualificationRulesGOpsTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

/// <summary>
/// <see cref="ReplaceStageQualificationRules"/> on Ready upstream, including downstream consumer feeds.
/// </summary>
public sealed class ReplaceStageQualificationRulesGOpsTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 10, 15, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void ReplaceQualificationRules_refuses_when_ready_upstream_has_attached_matches_D2()
    {
        var competition = CreateCompetition.Execute("G-OPS-D2-qual", _clock);
        var stage = Stage.Create(
            competition.Id,
            new StageName("Cup"),
            SampleRegulations.Standard(),
            _clock);
        var round = stage.AddRound("QF", null, _clock);
        stage.AddFixture(round.Id, _clock);
        stage.AddSlot("KO-A");
        stage.AddSlot("KO-B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "KO-A", "KO-B")]);
        var a = EntryId.New();
        var b = EntryId.New();
        stage.ReplaceAffectationAuthoring([a, b], _clock);
        stage.AssignEntryToSlot("KO-A", a, CompetitionInboundFeeds.For(stage, [stage]), _clock);
        stage.AssignEntryToSlot("KO-B", b, CompetitionInboundFeeds.For(stage, [stage]), _clock);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);

        var materialize = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["P1"],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        materialize.CreatedMatches.Should().NotBeEmpty();
        var attached = materialize.CreatedMatches.ToList();

        var act = () => ReplaceStageQualificationRules.Execute(
            stage,
            stage.DrawsOf(),
            (IReadOnlyList<QualificationIntentSpec>?)null,
            _clock,
            [stage],
            attached);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    [Fact]
    public void ReplaceQualificationRules_R_D1a_allows_top2_to_top1_when_downstream_draft()
    {
        var (upstream, downstream, stages) = CreateQualFeedTopology(false);
        PrepareStage.Execute(upstream, stages.DrawsByStage(), stages, _clock);
        upstream.Status.Should().Be(StageStatus.Ready);
        downstream.Status.Should().Be(StageStatus.Draft);

        var act = () => ReplaceWithTopOne(upstream, downstream, stages);

        act.Should().NotThrow();
        upstream.Regulation.QualificationRules!.Paths.Should().ContainSingle()
            .Which.Selection.Value.Should().Be(1);
    }

    [Fact]
    public void ReplaceQualificationRules_R_D1b_refuses_top2_to_top1_when_ready_consumer_w3()
    {
        var (upstream, downstream, stages) = CreateQualFeedTopology(true);
        PrepareStage.Execute(upstream, stages.DrawsByStage(), stages, _clock);
        PrepareStage.Execute(downstream, stages.DrawsByStage(), stages, _clock);
        upstream.Status.Should().Be(StageStatus.Ready);
        downstream.Status.Should().Be(StageStatus.Ready);
        downstream.CompositionEntries.Should().HaveCount(2);

        var rulesBefore = upstream.Regulation.QualificationRules;
        var downstreamStatusBefore = downstream.Status;

        var act = () => ReplaceWithTopOne(upstream, downstream, stages);

        var ex = act.Should().Throw<ApplicationFailureException>().Which;
        ex.Code.Should().Be(ApplicationErrorCodes.ReadyConsumerWouldBreak);
        ex.Reasons.Should().Contain(downstream.Id.Value.ToString());

        upstream.Regulation.QualificationRules.Should().BeEquivalentTo(rulesBefore);
        downstream.Status.Should().Be(downstreamStatusBefore);
        downstream.CompositionEntries.Should().HaveCount(2);
    }

    [Fact]
    public void ReplaceQualificationRules_R_D1b_refuses_clear_qual_when_ready_consumer_has_placed_entries()
    {
        var (upstream, downstream, stages) = CreateQualFeedTopology(true);
        PrepareStage.Execute(upstream, stages.DrawsByStage(), stages, _clock);
        PrepareStage.Execute(downstream, stages.DrawsByStage(), stages, _clock);

        var rulesBefore = upstream.Regulation.QualificationRules;

        var act = () => ReplaceStageQualificationRules.Execute(
            upstream,
            upstream.DrawsOf(),
            (IReadOnlyList<QualificationIntentSpec>?)null,
            _clock,
            stages,
            []);

        var ex = act.Should().Throw<ApplicationFailureException>().Which;
        ex.Code.Should().Be(ApplicationErrorCodes.ReadyConsumerWouldBreak);
        ex.Reasons.Should().Contain(downstream.Id.Value.ToString());
        upstream.Regulation.QualificationRules.Should().BeEquivalentTo(rulesBefore);
    }

    [Fact]
    public void ReplaceQualificationRules_R_D1b_refuses_when_intents_cleared_on_ready_consumer()
    {
        var (upstream, downstream, stages) = CreateQualFeedTopology(true);
        upstream.Prepare(_clock);
        downstream.Prepare(_clock);

        var act = () => ReplaceStageQualificationRules.Execute(
            upstream,
            upstream.DrawsOf(),
            (IReadOnlyList<QualificationIntentSpec>?)null,
            _clock,
            stages,
            []);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ReadyConsumerWouldBreak);
    }

    private void ReplaceWithTopOne(Stage upstream, Stage downstream, IReadOnlyList<Stage> stages) =>
        ReplaceStageQualificationRules.Execute(
            upstream,
            upstream.DrawsOf(),
            [
                new QualificationIntentSpec(Guid.NewGuid(), 1, QualificationIntentSourceKind.Overall, 1, 1, downstream.Id.Value)
            ],
            _clock,
            stages,
            []);

    private (Stage Upstream, Stage Downstream, List<Stage> Stages) CreateQualFeedTopology(bool applyQualification)
    {
        var competitionId = CompetitionId.New();
        var upstream = Stage.Create(
            competitionId,
            new StageName("Poules"),
            SampleRegulations.Standard(),
            _clock);
        upstream.AddMatchday(1, _clock);

        var downstream = Stage.Create(
            competitionId,
            new StageName("Phase suivante"),
            SampleRegulations.Standard(),
            _clock);
        downstream.AddMatchday(1, _clock);

        var stages = new List<Stage> { upstream, downstream };
        var entries = Enumerable.Range(0, 4).Select(_ => EntryId.New()).ToArray();

        foreach (var entryId in entries)
        {
            upstream.AddResolvedPopulationEntry(entryId, _clock, ResolutionProvenance.NonVerifiee());
        }

        if (applyQualification)
        {
            upstream.ReplaceQualificationRules(
                new QualificationRules(
                [
                    new QualificationPath(
                        1,
                        QualificationSource.Overall(),
                        new QualificationSelection(SelectionMode.Top, 2),
                        PathDestination.ForPopulation(downstream.Id))
                ]),
                _clock);
            foreach (var entryId in entries.Take(2))
            {
                downstream.AddResolvedPopulationEntry(entryId, _clock, ResolutionProvenance.NonVerifiee());
            }

            downstream.CompositionEntries.Should().HaveCount(2);
        }
        else
        {
            ReplaceStageQualificationRules.Execute(
                upstream,
                upstream.DrawsOf(),
                [
                    new QualificationIntentSpec(Guid.NewGuid(), 1, QualificationIntentSourceKind.Overall, 1, 2, downstream.Id.Value)
                ],
                _clock,
                [upstream]);
        }

        return (upstream, downstream, stages);
    }
}

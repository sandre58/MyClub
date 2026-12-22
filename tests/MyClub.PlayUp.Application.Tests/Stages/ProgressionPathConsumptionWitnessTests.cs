// -----------------------------------------------------------------------
// <copyright file="ProgressionPathConsumptionWitnessTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Stages.ProgressionImpact;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class ProgressionPathConsumptionWitnessTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 10, 16, 18, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Wc1_satisfied_path_removed_yields_consumed_loss()
    {
        var (source, destination, _, _, _, fixtureId, match, summaries) = CreateAppliedPopulationScenario();
        ApplyProgressionOutcome.Execute(source, fixtureId, [match], [source, destination], _clock);

        var diff = ProgressionRulesPathDiff.Compare(source.Regulation.ProgressionRules, null);
        diff.Touched.Should().ContainSingle();

        var verdict = ProgressionPathConsumptionWitness.EvaluateTouchedPath(
            diff.Touched[0],
            null,
            source,
            destination,
            summaries);

        verdict.Should().Be(ProgressionPathConsumptionWitness.Verdict.ConsumedLoss);
    }

    [Fact]
    public void Wc1_undecided_fixture_yields_ambiguous()
    {
        var (source, destination, _, _, _, fixtureId, match, _) = CreateAppliedPopulationScenario();
        ApplyProgressionOutcome.Execute(source, fixtureId, [match], [source, destination], _clock);

        var diff = ProgressionRulesPathDiff.Compare(source.Regulation.ProgressionRules, null);

        var verdict = ProgressionPathConsumptionWitness.EvaluateTouchedPath(
            diff.Touched[0],
            null,
            source,
            destination,
            new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>());

        verdict.Should().Be(ProgressionPathConsumptionWitness.Verdict.ConsumedAmbiguous);
    }

    [Fact]
    public void Wc1_destination_change_on_consumed_path_yields_consumed_loss()
    {
        var competitionId = CompetitionId.New();
        var source = CreateKnockoutStage(competitionId, "QF", ["QF-A", "QF-B"]);
        source.ReplaceBracketPairs([new BracketPair("P1", "QF-A", "QF-B")]);
        var sf = Stage.Create(competitionId, new StageName("SF"), SampleRegulations.Standard(), _clock);
        var final = Stage.Create(competitionId, new StageName("Final"), SampleRegulations.Standard(), _clock);
        var pathBefore = new ProgressionPath(
            "P1",
            ProgressionOutcome.Winner,
            PathDestination.ForPopulation(sf.Id));
        CompetitionInboundFeeds.ReplaceProgressionRules(source, new ProgressionRules([pathBefore]), _clock, [source, sf]);

        var home = EntryId.New();
        var away = EntryId.New();
        var (fixtureId, match) = AttachFinishedMatch(source, "P1", "QF-A", "QF-B", home, away);
        var summaries = BuildSummaries(source, match);
        ApplyProgressionOutcome.Execute(source, fixtureId, [match], [source, sf], _clock);

        var pathAfter = new ProgressionPath(
            "P1",
            ProgressionOutcome.Winner,
            PathDestination.ForPopulation(final.Id));
        var afterRules = new ProgressionRules([pathAfter]);
        var diff = ProgressionRulesPathDiff.Compare(source.Regulation.ProgressionRules, afterRules);

        var verdict = ProgressionPathConsumptionWitness.EvaluateTouchedPath(
            diff.Touched[0],
            afterRules,
            source,
            sf,
            summaries);

        verdict.Should().Be(ProgressionPathConsumptionWitness.Verdict.ConsumedLoss);
    }

    [Fact]
    public void Wc1_add_only_diff_does_not_touch_consumed_sibling()
    {
        var competitionId = CompetitionId.New();
        var source = CreateKnockoutStage(competitionId, "QF", ["P1-A", "P1-B", "P2-A", "P2-B"]);
        source.ReplaceBracketPairs(
        [
            new BracketPair("P1", "P1-A", "P1-B"),
            new BracketPair("P2", "P2-A", "P2-B")
        ]);
        var destination = Stage.Create(competitionId, new StageName("SF"), SampleRegulations.Standard(), _clock);
        var pathP1 = new ProgressionPath(
            "P1",
            ProgressionOutcome.Winner,
            PathDestination.ForPopulation(destination.Id));
        var pathP2 = new ProgressionPath(
            "P2",
            ProgressionOutcome.Winner,
            PathDestination.ForPopulation(destination.Id));
        CompetitionInboundFeeds.ReplaceProgressionRules(source, new ProgressionRules([pathP1, pathP2]), _clock, [source, destination]);

        var (fixtureP1, matchP1) = AttachFinishedMatch(source, "P1", "P1-A", "P1-B", EntryId.New(), EntryId.New());
        ApplyProgressionOutcome.Execute(source, fixtureP1, [matchP1], [source, destination], _clock);

        var after = new ProgressionRules(
        [
            pathP1,
            pathP2,
            new ProgressionPath("P3", ProgressionOutcome.Winner, PathDestination.ForPopulation(destination.Id))
        ]);
        var diff = ProgressionRulesPathDiff.Compare(source.Regulation.ProgressionRules, after);
        diff.Touched.Should().BeEmpty();

        var summaries = BuildSummaries(source, matchP1);
        ProgressionPathConsumptionWitness.EvaluateTouchedPaths(
                diff.Touched,
                after,
                source,
                new Dictionary<StageId, Stage> { [destination.Id] = destination },
                summaries)
            .Should()
            .Be(ProgressionPathConsumptionWitness.Verdict.NotConsumed);
    }

    [Fact]
    public void Wc1_no_op_rules_yields_not_consumed()
    {
        var (source, destination, _, _, _, fixtureId, match, _) = CreateAppliedPopulationScenario();
        ApplyProgressionOutcome.Execute(source, fixtureId, [match], [source, destination], _clock);

        var before = source.Regulation.ProgressionRules!;
        var after = before;
        var diff = ProgressionRulesPathDiff.Compare(before, after);
        diff.Touched.Should().BeEmpty();
    }

    [Fact]
    public void Wc1_path_not_applied_yields_not_consumed_on_removal()
    {
        var (source, destination, _, _, _, _, _, summaries) = CreateAppliedPopulationScenario();
        var before = source.Regulation.ProgressionRules;

        var diff = ProgressionRulesPathDiff.Compare(before, null);
        var verdict = ProgressionPathConsumptionWitness.EvaluateTouchedPath(
            diff.Touched[0],
            null,
            source,
            destination,
            summaries);

        verdict.Should().Be(ProgressionPathConsumptionWitness.Verdict.NotConsumed);
    }

    private static Dictionary<StageId, IReadOnlyList<MatchSummaryRow>> BuildSummaries(Stage source, Match match) =>
        new()
        {
            [source.Id] =
            [
                new MatchSummaryRow(
                    match.Id,
                    source.Id,
                    match.Status,
                    match.HomeEntryId,
                    match.AwayEntryId,
                    match.Result)
            ]
        };

    private (
        Stage Source,
        Stage Destination,
        ProgressionPath Path,
        EntryId Home,
        EntryId Away,
        FixtureId FixtureId,
        Match Match,
        Dictionary<StageId, IReadOnlyList<MatchSummaryRow>> Summaries)
        CreateAppliedPopulationScenario()
    {
        var competitionId = CompetitionId.New();
        var source = CreateKnockoutStage(competitionId, "QF", ["QF-A", "QF-B"]);
        source.ReplaceBracketPairs([new BracketPair("P1", "QF-A", "QF-B")]);
        var destination = Stage.Create(competitionId, new StageName("SF"), SampleRegulations.Standard(), _clock);
        var path = new ProgressionPath(
            "P1",
            ProgressionOutcome.Winner,
            PathDestination.ForPopulation(destination.Id));
        CompetitionInboundFeeds.ReplaceProgressionRules(source, new ProgressionRules([path]), _clock, [source, destination]);
        var home = EntryId.New();
        var away = EntryId.New();
        var (fixtureId, match) = AttachFinishedMatch(source, "P1", "QF-A", "QF-B", home, away);
        var summaries = BuildSummaries(source, match);
        return (source, destination, path, home, away, fixtureId, match, summaries);
    }

    private (FixtureId FixtureId, Match Match) AttachFinishedMatch(
        Stage stage,
        string pairKey,
        string slotA,
        string slotB,
        EntryId home,
        EntryId away)
    {
        var fixture = stage.AddFixture(stage.Rounds[0].Id, _clock, slotA, slotB, pairKey);
        var match = Match.Create(stage.CompetitionId, stage.Id, home, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        return (fixture.Id, match);
    }

    private Stage CreateKnockoutStage(CompetitionId competitionId, string name, string[] slotKeys)
    {
        var stage = Stage.Create(competitionId, new StageName(name), SampleRegulations.Standard(), _clock);
        stage.AddRound("R1", new TieFormat(TieFormat.SingleLeg, false), _clock);
        foreach (var key in slotKeys)
        {
            stage.AddSlot(key);
        }

        return stage;
    }
}

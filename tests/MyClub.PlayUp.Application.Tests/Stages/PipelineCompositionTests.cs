// -----------------------------------------------------------------------
// <copyright file="PipelineCompositionTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

/// <summary>
/// Cross-mechanism composition (7.0.8.2): Host orchestrates Qualification/Progression/Draw without Domain fusion.
/// Host must supply Draw entry pools from progressed/qualified populations (Domain does not enforce ⊆).
/// </summary>
public sealed class PipelineCompositionTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 11, 16, 0, 0, TimeSpan.Zero));

    private static string PathKey(Fixture fixture) =>
        fixture.BracketPairKey ?? throw new InvalidOperationException("missing BracketPairKey");

    private static string PathKey(Stage stage, FixtureId fixtureId) =>
        PathKey(stage.GetFixture(fixtureId));

    [Fact]
    public void Progression_then_Draw_Apply_uses_progressed_entries_as_host_pool()
    {
        var competitionId = CompetitionId.New();
        var qf = CreateKnockout(competitionId, "QF", ["QF1-A", "QF1-B", "QF2-A", "QF2-B"]);
        var bridge = CreateKnockout(competitionId, "Winners", ["W1", "W2"]);
        var sf = CreateKnockout(competitionId, "SF", ["SF1-A", "SF1-B"]);

        var a = EntryId.New();
        var b = EntryId.New();
        var c = EntryId.New();
        var d = EntryId.New();
        var (fx1, m1) = AttachFinishedMatch(qf, a, b, 2, 0);
        var (fx2, m2) = AttachFinishedMatch(qf, c, d, 0, 1);

        CompetitionInboundFeeds.ReplaceProgressionRules(
            qf,
            new ProgressionRules(
            [
                new ProgressionPath(
                    PathKey(qf, fx1),
                    ProgressionOutcome.Winner,
                    PathDestination.ForPopulation(bridge.Id)),
                new ProgressionPath(
                    PathKey(qf, fx2),
                    ProgressionOutcome.Winner,
                    PathDestination.ForPopulation(bridge.Id))
            ]),
            _clock,
            [qf, bridge]);

        ApplyProgressionOutcome.Execute(qf, fx1, [m1], [qf, bridge], _clock);
        ApplyProgressionOutcome.Execute(qf, fx2, [m2], [qf, bridge], _clock);

        var pool = bridge.CompositionEntries.Select(e => e.EntryId).ToArray();
        pool.Should().BeEquivalentTo([a, d]);
        bridge.FindSlot("W1")!.EntryId.Should().BeNull();
        bridge.FindSlot("W2")!.EntryId.Should().BeNull();

        var draw = sf.CreateDraw(DrawResolutionKind.Slot, _clock);
        sf.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot(pool));
        sf.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedSlots(
            [
                new SlotDrawPlacement(pool[0], "SF1-A"),
                new SlotDrawPlacement(pool[1], "SF1-B")
            ]),
            _clock);
        DrawTestPoolSync.EnsureEffectivePool(sf, pool, _clock);
        sf.PublishDraw(draw.Id, _clock);

        ApplyDraw.Execute(sf, sf.DrawsOf(), draw.Id, _clock);

        sf.FindSlot("SF1-A")!.EntryId.Should().Be(pool[0]);
        sf.FindSlot("SF1-B")!.EntryId.Should().Be(pool[1]);
        bridge.CompositionEntries.Select(e => e.EntryId).Should().BeEquivalentTo(pool);
        draw.Inputs!.Entries.Should().BeEquivalentTo(pool);
        sf.DirectAssignments.Should().BeEmpty();
    }

    [Fact]
    public void Slot_Draw_Materialize_Match_Outcome_then_Progression_keeps_boundaries()
    {
        var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
        var stage = CreateKnockout(competition.Id, "KO", ["KO-A", "KO-B"]);
        var sfStage = CreateKnockout(competition.Id, "SF", ["SF1-A", "Consolante"]);
        var home = EntryId.New();
        var away = EntryId.New();

        DrawTestPoolSync.EnsureEffectivePool(stage, [home, away], _clock);
        var draw = stage.CreateDraw(DrawResolutionKind.Slot, _clock);
        stage.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot([home, away]));
        stage.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedSlots(
            [
                new SlotDrawPlacement(home, "KO-A"),
                new SlotDrawPlacement(away, "KO-B")
            ]),
            _clock);
        stage.PublishDraw(draw.Id, _clock);
        ApplyDraw.Execute(stage, stage.DrawsOf(), draw.Id, _clock);
        CompetitionInboundFeeds.ReplaceProgressionRules(
            stage,
            new ProgressionRules(
            [
                new ProgressionPath("P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(sfStage.Id, "SF1-A")),
                new ProgressionPath("P1",
                    ProgressionOutcome.Loser,
                    new PathDestination(sfStage.Id, "Consolante"))
            ]),
            _clock,
            [stage, sfStage]);
        stage.Prepare(_clock);

        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            ["P1"],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        materialized.CreatedMatches.Should().ContainSingle();
        var match = materialized.CreatedMatches[0];
        var fixture = stage.Rounds[0].Fixtures.Should().ContainSingle().Subject;
        StartStageTestSupport.ExecuteForLoadedMatches(stage, _clock, materialized.CreatedMatches);
        Finish(match, 3, 1);

        ApplyProgressionOutcome.Execute(stage, fixture.Id, [match], [stage, sfStage], _clock);

        sfStage.FindSlot("SF1-A")!.EntryId.Should().Be(home);
        sfStage.FindSlot("Consolante")!.EntryId.Should().Be(away);
        draw.Status.Should().Be(DrawStatus.Published);
        draw.Resolution.State.Should().Be(DrawResolutionState.Resolved);
        fixture.MatchIds.Should().ContainSingle().Which.Should().Be(match.Id);
    }

    [Fact]
    public void Qualification_population_then_slot_place_then_Progression_composes()
    {
        var competitionId = CompetitionId.New();
        var league = Stage.Create(competitionId, new StageName("League"), SampleRegulations.Standard(), _clock);
        var qf = CreateKnockout(competitionId, "QF", ["QF1-A", "QF1-B"]);
        var sf = CreateKnockout(competitionId, "SF", ["SF1-A"]);
        var entries = new[] { EntryId.New(), EntryId.New() };
        var rr = Match.Create(competitionId, league.Id, entries[0], entries[1], _clock);
        Finish(rr, 3, 0);
        var standing = CalculateStanding.Execute(
            entries,
            [rr],
            league.Regulation.StandingRules.OrThrow(),
            []);

        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForPopulation(qf.Id)),
                new QualificationPath(
                    2,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 2),
                    PathDestination.ForPopulation(qf.Id))
            ]),
            _clock);
        ApplyQualification.Execute(league, standing, [league, qf], new Dictionary<StageId, StageStandingPenalties>(), _clock);

        var pool = qf.CompositionEntries.Select(e => e.EntryId).ToArray();
        pool.Should().HaveCount(2);
        qf.FindSlot("QF1-A")!.EntryId.Should().BeNull();
        qf.AssignEntryToSlot("QF1-A", pool[0], CompetitionInboundFeeds.For(qf, qf), _clock);
        qf.AssignEntryToSlot("QF1-B", pool[1], CompetitionInboundFeeds.For(qf, qf), _clock);

        var home = pool[0];
        var away = pool[1];
        var (fixtureId, match) = AttachFinishedMatch(qf, home, away, 2, 1);
        CompetitionInboundFeeds.ReplaceProgressionRules(
            qf,
            new ProgressionRules(
            [
                new ProgressionPath(PathKey(qf, fixtureId),
                    ProgressionOutcome.Winner,
                    PathDestination.ForPopulation(sf.Id))
            ]),
            _clock,
            [qf, sf]);
        ApplyProgressionOutcome.Execute(qf, fixtureId, [match], [qf, sf], _clock);

        sf.CompositionEntries.Select(e => e.EntryId).Should().Equal(home);
        sf.FindSlot("SF1-A")!.EntryId.Should().BeNull();
        league.Draws.Should().BeEmpty();
        qf.Draws.Should().BeEmpty();
        sf.Draws.Should().BeEmpty();
        sf.DirectAssignments.Should().BeEmpty();
    }

    [Fact]
    public void Group_Draw_Apply_then_Qualification_keeps_boundaries()
    {
        var competitionId = CompetitionId.New();
        var groups = Stage.Create(competitionId, new StageName("Groups"), SampleRegulations.Standard(), _clock);
        var groupA = groups.AddGroup("A", _clock);
        var groupB = groups.AddGroup("B", _clock);
        groups.AddMatchday(1, _clock);
        var a = EntryId.New();
        var b = EntryId.New();
        var c = EntryId.New();
        var d = EntryId.New();
        DrawTestPoolSync.EnsureEffectivePool(groups, [a, b, c, d], _clock);
        var draw = groups.CreateDraw(DrawResolutionKind.Group, _clock);
        groups.ConfigureDrawInputs(draw.Id, DrawInputs.ForGroup([a, b, c, d]));
        groups.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedGroups(
            [
                new GroupDrawPlacement(a, groupA.Id),
                new GroupDrawPlacement(b, groupA.Id),
                new GroupDrawPlacement(c, groupB.Id),
                new GroupDrawPlacement(d, groupB.Id)
            ]),
            _clock);
        groups.PublishDraw(draw.Id, _clock);
        ApplyDraw.Execute(groups, groups.DrawsOf(), draw.Id, _clock);

        groupA.EntryIds.Should().BeEquivalentTo([a, b]);
        groupB.EntryIds.Should().BeEquivalentTo([c, d]);

        var terminal = CreateKnockout(competitionId, "Terminal", ["Champ"]);
        var m1 = Match.Create(competitionId, groups.Id, a, b, _clock);
        Finish(m1, 2, 0);
        var m2 = Match.Create(competitionId, groups.Id, c, d, _clock);
        Finish(m2, 1, 0);
        var standing = CalculateStanding.Execute(
            [a, b, c, d],
            [m1, m2],
            groups.Regulation.StandingRules.OrThrow(),
            []);
        groups.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForPopulation(terminal.Id))
            ]),
            _clock);
        ApplyQualification.Execute(groups, standing, [groups, terminal], new Dictionary<StageId, StageStandingPenalties>(), _clock);

        terminal.CompositionEntries.Should().NotBeEmpty();
        terminal.FindSlot("Champ")!.EntryId.Should().BeNull();
        draw.Status.Should().Be(DrawStatus.Published);
        draw.Kind.Should().Be(DrawResolutionKind.Group);
        groups.DirectAssignments.Should().BeEmpty();
        terminal.Draws.Should().BeEmpty();
    }

    [Fact]
    public void Two_phase_Draw_then_Progression_then_Draw_composes()
    {
        var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
        var qf = CreateKnockout(competition.Id, "QF", ["QF1-A", "QF1-B", "QF2-A", "QF2-B"]);
        var bridge = CreateKnockout(competition.Id, "Bridge", ["W1", "W2"]);
        var sf = CreateKnockout(competition.Id, "SF", ["SF1-A", "SF1-B"]);

        var a = EntryId.New();
        var b = EntryId.New();
        var c = EntryId.New();
        var d = EntryId.New();

        var drawQf = PublishSlotDraw(
            qf,
            [a, b, c, d],
            [
                new SlotDrawPlacement(a, "QF1-A"),
                new SlotDrawPlacement(b, "QF1-B"),
                new SlotDrawPlacement(c, "QF2-A"),
                new SlotDrawPlacement(d, "QF2-B")
            ]);
        ApplyDraw.Execute(qf, qf.DrawsOf(), drawQf.Id, _clock);
        CompetitionInboundFeeds.ReplaceProgressionRules(
            qf,
            new ProgressionRules(
            [
                new ProgressionPath("P1", ProgressionOutcome.Winner, PathDestination.ForPopulation(bridge.Id)),
                new ProgressionPath("P2", ProgressionOutcome.Winner, PathDestination.ForPopulation(bridge.Id))
            ]),
            _clock,
            [qf, bridge]);
        qf.Prepare(_clock);

        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            qf,
            qf.DrawsOf(),
            ["P1", "P2"],
            [],
            _clock,
            [qf],
            new Dictionary<StageId, StageStandingPenalties>());
        var m1 = materialized.CreatedMatches[0];
        var m2 = materialized.CreatedMatches[1];
        var fxQf1 = qf.Rounds[0].Fixtures[0];
        var fxQf2 = qf.Rounds[0].Fixtures[1];
        StartStageTestSupport.ExecuteForLoadedMatches(qf, _clock, materialized.CreatedMatches);
        Finish(m1, 2, 0);
        Finish(m2, 0, 1);

        ApplyProgressionOutcome.Execute(qf, fxQf1.Id, [m1], [qf, bridge], _clock);
        ApplyProgressionOutcome.Execute(qf, fxQf2.Id, [m2], [qf, bridge], _clock);

        var pool = bridge.CompositionEntries.Select(e => e.EntryId).ToArray();
        pool.Should().BeEquivalentTo([a, d]);
        bridge.FindSlot("W1")!.EntryId.Should().BeNull();
        bridge.FindSlot("W2")!.EntryId.Should().BeNull();

        var drawSf = sf.CreateDraw(DrawResolutionKind.Slot, _clock);
        sf.ConfigureDrawInputs(drawSf.Id, DrawInputs.ForSlot(pool));
        sf.RecordDrawResolution(
            drawSf.Id,
            DrawResolution.ResolvedSlots(
            [
                new SlotDrawPlacement(pool[0], "SF1-A"),
                new SlotDrawPlacement(pool[1], "SF1-B")
            ]),
            _clock);
        DrawTestPoolSync.EnsureEffectivePool(sf, pool, _clock);
        sf.PublishDraw(drawSf.Id, _clock);
        ApplyDraw.Execute(sf, sf.DrawsOf(), drawSf.Id, _clock);

        sf.FindSlot("SF1-A")!.EntryId.Should().Be(pool[0]);
        sf.FindSlot("SF1-B")!.EntryId.Should().Be(pool[1]);
        drawQf.Id.Should().NotBe(drawSf.Id);
        drawQf.Status.Should().Be(DrawStatus.Published);
        drawSf.Status.Should().Be(DrawStatus.Published);
        drawQf.Resolution.SlotResults.Should().HaveCount(4);
        drawSf.Resolution.SlotResults.Should().HaveCount(2);
    }

    private Draw PublishSlotDraw(
        Stage stage,
        EntryId[] pool,
        IReadOnlyList<SlotDrawPlacement> placements)
    {
        DrawTestPoolSync.EnsureEffectivePool(stage, pool, _clock);
        var draw = stage.CreateDraw(DrawResolutionKind.Slot, _clock);
        stage.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot(pool));
        stage.RecordDrawResolution(draw.Id, DrawResolution.ResolvedSlots(placements), _clock);
        stage.PublishDraw(draw.Id, _clock);
        return draw;
    }

    private Stage CreateKnockout(CompetitionId competitionId, string name, string[] slotKeys)
    {
        var stage = Stage.Create(competitionId, new StageName(name), SampleRegulations.Standard(), _clock);
        stage.AddRound("R1", SampleRegulations.KnockoutTieDecidable(), _clock);
        foreach (var key in slotKeys)
        {
            stage.AddSlot(key);
        }

        if (slotKeys.Length > 0 && slotKeys.Length % 2 == 0)
        {
            stage.SeedEntryRoundBracketPairs();
        }

        return stage;
    }

    private (FixtureId FixtureId, Match Match) AttachFinishedMatch(
        Stage stage,
        EntryId home,
        EntryId away,
        int homeGoals,
        int awayGoals)
    {
        var fixture = AddCupFixture(stage);
        var match = Match.Create(stage.CompetitionId, stage.Id, home, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        Finish(match, homeGoals, awayGoals);
        return (fixture.Id, match);
    }

    private Fixture AddCupFixture(Stage stage)
    {
        var roundId = stage.Rounds[0].Id;
        if (stage.BracketPairs.Count == 0)
        {
            return stage.AddFixture(roundId, _clock);
        }

        var pair = stage.BracketPairs.FirstOrDefault(p => stage.FindFixtureByBracketPairKey(p.PairKey) is null)
                   ?? throw new InvalidOperationException("No free BracketPair for fixture.");
        return stage.AddFixture(roundId, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);
    }

    private void Finish(Match match, int homeGoals, int awayGoals)
    {
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(homeGoals, awayGoals)), _clock);
    }
}

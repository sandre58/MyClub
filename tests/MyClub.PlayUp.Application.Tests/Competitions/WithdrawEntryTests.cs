// -----------------------------------------------------------------------
// <copyright file="WithdrawEntryTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Globalization;
using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Competitions;

public sealed class WithdrawEntryTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 9, 5, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public void WithdrawEntry_finishes_scheduled_match_as_forfeit_then_withdraws()
    {
        var (competition, stage, home, away, match) = CreateRunningWithMatch();

        WithdrawEntry.Execute(competition, home.Id, [stage], [match], _clock);

        competition.GetEntry(home.Id).Status.Should().Be(EntryStatus.Withdrawn);
        match.Status.Should().Be(MatchStatus.Finished);
        match.Result!.Type.Should().Be(ResultType.Forfeit);
        match.Result.Score.HomeGoals.Should().Be(0);
        match.Result.Score.AwayGoals.Should().Be(3);
        competition.GetEntry(away.Id).Status.Should().Be(EntryStatus.Active);
    }

    [Fact]
    public void WithdrawEntry_preserves_already_finished_match()
    {
        var (competition, stage, home, _, match) = CreateRunningWithMatch();
        match.Finish(new MatchResult(ResultType.Played, new Score(2, 1)), _clock);

        WithdrawEntry.Execute(competition, home.Id, [stage], [match], _clock);

        competition.GetEntry(home.Id).Status.Should().Be(EntryStatus.Withdrawn);
        match.Result!.Type.Should().Be(ResultType.Played);
        match.Result.Score.HomeGoals.Should().Be(2);
        match.Result.Score.AwayGoals.Should().Be(1);
    }

    [Fact]
    public void WithdrawEntry_on_swiss_ready_round_one_keeps_the_case_and_allows_start()
    {
        var (competition, stage, matches) = CreateReadySwissWithRoundOne();
        var entry = matches[0].HomeEntryId!.Value;
        var slotKey = stage.Slots.Single(slot => slot.EntryId is { } id && id.Equals(entry)).SlotKey;

        WithdrawEntry.Execute(competition, entry, [stage], matches, _clock);

        competition.GetEntry(entry).Status.Should().Be(EntryStatus.Withdrawn);
        stage.FindSlot(slotKey)!.EntryId.Should().Be(entry);
        StageStartReadinessGuard.EnsureReadyToStart(
            stage,
            stage.DrawsOf(),
            competition,
            StageStartReadinessGuard.ToSummaryRows(matches),
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        stage.Start(_clock, MaterializedParticipantSnapshots.FromMatches(matches));
        stage.Status.Should().Be(StageStatus.Running);
    }

    [Fact]
    public void WithdrawEntry_on_cup_ready_round_one_keeps_the_case_and_allows_start()
    {
        var competition = CreateCompetition.Execute("Coupe forfeit", _clock);
        var home = AddEntry.Execute(competition, "Home", _clock);
        var away = AddEntry.Execute(competition, "Away", _clock);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Cup(2),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        stage.ReplaceAffectationAuthoring([home.Id, away.Id], _clock);
        stage.AssignEntryToSlot("S1", home.Id, CompetitionInboundFeeds.For(stage, [stage]), _clock);
        stage.AssignEntryToSlot("S2", away.Id, CompetitionInboundFeeds.For(stage, [stage]), _clock);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        var created = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        competition.Prepare(_clock);
        competition.Start(_clock);

        WithdrawEntry.Execute(competition, home.Id, [stage], created.CreatedMatches, _clock);

        competition.GetEntry(home.Id).Status.Should().Be(EntryStatus.Withdrawn);
        stage.FindSlot("S1")!.EntryId.Should().Be(home.Id);
        StageStartReadinessGuard.EnsureReadyToStart(
            stage,
            stage.DrawsOf(),
            competition,
            StageStartReadinessGuard.ToSummaryRows(created.CreatedMatches),
            [stage],
            new Dictionary<StageId, StageStandingPenalties>());
        stage.Start(_clock, MaterializedParticipantSnapshots.FromMatches(created.CreatedMatches));
        stage.Status.Should().Be(StageStatus.Running);
    }

    [Fact]
    public void WithdrawEntries_forfeits_remaining_for_each_active_entry()
    {
        var (competition, stage, home, away, match) = CreateRunningWithMatch();

        WithdrawEntries.Execute(competition, [home.Id, away.Id], [stage], [match], _clock);

        competition.GetEntry(home.Id).Status.Should().Be(EntryStatus.Withdrawn);
        competition.GetEntry(away.Id).Status.Should().Be(EntryStatus.Withdrawn);
        match.Status.Should().Be(MatchStatus.Finished);
        match.Result!.Type.Should().Be(ResultType.Forfeit);
    }

    private (Competition Competition, Stage Stage, IReadOnlyList<Match> Matches) CreateReadySwissWithRoundOne()
    {
        var competition = CreateCompetition.Execute("Swiss withdraw", _clock);
        for (var i = 0; i < 4; i++)
        {
            AddEntry.Execute(competition, $"T{i}", _clock);
        }

        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(2, 4), competition.Regulation.EntryRules);
        competition.AddStage(stage.Id, _clock);
        ChampionshipSwissPhasePlaces.FillCompositionToPlacesCapacity(competition, stage, [stage], _clock);
        var entries = stage.CompositionEntries.Select(entry => entry.EntryId).ToArray();
        var slots = stage.Slots
            .OrderBy(slot => int.Parse(slot.SlotKey[1..], CultureInfo.InvariantCulture))
            .ToArray();
        for (var index = 0; index < entries.Length; index++)
        {
            stage.AssignEntryToSlot(slots[index].SlotKey, entries[index], CompetitionInboundFeeds.For(stage, [stage]), _clock);
        }

        stage.Prepare(_clock);
        var created = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            null,
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        competition.Prepare(_clock);
        competition.Start(_clock);
        return (competition, stage, created.CreatedMatches);
    }

    private (
        Competition Competition,
        Stage Stage,
        CompetitionEntry Home,
        CompetitionEntry Away,
        Match Match) CreateRunningWithMatch()
    {
        var competition = CreateCompetition.Execute("Forfeit Cup", _clock);
        var home = AddEntry.Execute(competition, "Home", _clock);
        var away = AddEntry.Execute(competition, "Away", _clock);
        var stage = Stage.Create(competition.Id, new StageName("Main"), competition.Regulation, _clock);
        competition.AddStage(stage.Id, _clock);
        competition.Prepare(_clock);
        competition.Start(_clock);
        var match = Match.Create(competition.Id, stage.Id, home.Id, away.Id, _clock);
        return (competition, stage, home, away, match);
    }
}

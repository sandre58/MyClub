// -----------------------------------------------------------------------
// <copyright file="CupEntryRoundStartGateTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

public sealed class CupEntryRoundStartGateTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 7, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Start_succeeds_when_mono_round_entry_slots_filled_even_without_materialized_matches()
    {
        var stage = CreateMonoRoundCup(4);
        FillAllEntrySlots(stage);
        stage.Prepare(_clock);

        var act = () => stage.Start(_clock, []);

        act.Should().NotThrow();
        stage.Status.Should().Be(StageStatus.Running);
    }

    [Fact]
    public void Start_rejects_when_materialized_entry_match_lacks_home_participant()
    {
        var (stage, match, snapshots) = CreateMonoRoundWithPartialMatch();
        stage.Prepare(_clock);

        var act = () => stage.Start(_clock, snapshots);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.NotReady);
        match.HomeEntryId.Should().BeNull();
        match.AwayEntryId.Should().NotBeNull();
    }

    [Fact]
    public void Start_succeeds_when_materialized_entry_match_has_both_participants()
    {
        var (stage, match, _) = CreateMonoRoundWithPartialMatch();
        var pair = stage.BracketPairs[0];
        match.ResolveParticipant(Side.Home, stage.FindSlot(pair.SlotAKey)!.EntryId!.Value, _clock);
        var snapshots = new[] { new MatchParticipantSnapshot(match.Id, match.HomeEntryId, match.AwayEntryId) };
        stage.Prepare(_clock);

        stage.Start(_clock, snapshots);

        stage.Status.Should().Be(StageStatus.Running);
    }

    private Stage CreateMonoRoundCup(int bracketSize)
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
        stage.AddRound("R1", _clock);
        for (var index = 1; index <= bracketSize; index++)
        {
            stage.AddSlot($"S{index}");
        }

        stage.SeedEntryRoundBracketPairs();
        return stage;
    }

    private void FillAllEntrySlots(Stage stage)
    {
        var index = 0;
        foreach (var slot in stage.Slots.OrderBy(slot => slot.SlotKey, StringComparer.Ordinal))
        {
            stage.ApplyResolvedEntry(slot.SlotKey, EntryId.New(), _clock);
            index++;
        }

        index.Should().Be(stage.Slots.Count);
    }

    private (Stage Stage, Match Match, IReadOnlyList<MatchParticipantSnapshot> Snapshots) CreateMonoRoundWithPartialMatch()
    {
        var competitionId = CompetitionId.New();
        var stage = CreateMonoRoundCup(4);
        FillAllEntrySlots(stage);
        var pair = stage.BracketPairs[0];
        var fixture = stage.AddFixture(stage.Rounds[0].Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);
        var away = stage.FindSlot(pair.SlotBKey)!.EntryId!.Value;
        var match = Match.Create(competitionId, stage.Id, null, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, legIndex: 1, _clock);
        var snapshots = new[] { new MatchParticipantSnapshot(match.Id, null, away) };
        return (stage, match, snapshots);
    }
}

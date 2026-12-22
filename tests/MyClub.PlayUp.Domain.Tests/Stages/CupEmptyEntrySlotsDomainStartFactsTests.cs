// -----------------------------------------------------------------------
// <copyright file="CupEmptyEntrySlotsDomainStartFactsTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

/// <summary>
/// Facts: domain <see cref="Stage.Start"/> vs empty Cup entry places (mono-round vs cup tree).
/// </summary>
public sealed class CupEmptyEntrySlotsDomainStartFactsTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 6, 9, 0, 0, TimeSpan.Zero));

    private static bool HasSlottedFixtures(Stage stage) =>
        stage.Rounds
            .SelectMany(round => round.Fixtures)
            .Any(fixture => fixture.SlotAKey is not null || fixture.SlotBKey is not null);

    private static IEnumerable<string> EntryRoundSlotKeys(Stage stage)
    {
        var pairs = stage.CupShape is not null
            ? stage.BracketPairs.Where(pair => pair is { RoundNumber: 1, IsThirdPlace: false })
            : stage.BracketPairs;
        foreach (var pair in pairs)
        {
            yield return pair.SlotAKey;
            yield return pair.SlotBKey;
        }
    }

    [Fact]
    public void Domain_Start_mono_round_cup_without_slotted_fixtures_rejects_all_empty_entry_slots()
    {
        var stage = CreateMonoRoundCupWithoutSlottedFixtures(8);
        EntryRoundSlotKeys(stage).Should().OnlyContain(key => stage.FindSlot(key)!.EntryId == null);

        stage.Prepare(_clock);
        var act = () => stage.Start(_clock, []);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.NotReady);
    }

    [Fact]
    public void Domain_Start_mono_round_cup_rejects_when_only_one_entry_pair_is_filled()
    {
        var stage = CreateMonoRoundCupWithoutSlottedFixtures(8);
        var pair = stage.BracketPairs[0];
        var entryA = EntryId.New();
        var entryB = EntryId.New();
        stage.ApplyResolvedEntry(pair.SlotAKey, entryA, _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry(pair.SlotBKey, entryB, _clock, ResolutionProvenance.NonVerifiee());
        _ = stage.AddFixture(stage.Rounds[0].Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);

        stage.Prepare(_clock);
        var act = () => stage.Start(_clock, []);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.NotReady);
    }

    [Fact]
    public void Domain_Start_cup_tree_without_slotted_fixtures_rejects_all_empty_entry_slots()
    {
        var stage = CreateCupTree(4, 1);
        stage.HasCupShape.Should().BeTrue();
        HasSlottedFixtures(stage).Should().BeFalse();
        EntryRoundSlotKeys(stage).Should().OnlyContain(key => stage.FindSlot(key)!.EntryId == null);

        stage.Prepare(_clock);
        var act = () => stage.Start(_clock, []);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.NotReady);
    }

    [Fact]
    public void Domain_Start_cup_tree_multi_round_without_slotted_fixtures_rejects_all_empty_entry_slots()
    {
        var stage = CreateCupTree(4, 2);
        stage.CupShape!.RoundCount.Should().Be(2);
        HasSlottedFixtures(stage).Should().BeFalse();
        EntryRoundSlotKeys(stage).Should().OnlyContain(key => stage.FindSlot(key)!.EntryId == null);

        stage.Prepare(_clock);
        var act = () => stage.Start(_clock, []);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.NotReady);
    }

    [Fact]
    public void Domain_Start_cup_tree_with_slotted_entry_fixtures_rejects_all_empty_entry_slots()
    {
        var stage = CreateCupTree(4, 1);
        AddEntryRoundSlottedFixtures(stage);
        HasSlottedFixtures(stage).Should().BeTrue();
        EntryRoundSlotKeys(stage).Should().OnlyContain(key => stage.FindSlot(key)!.EntryId == null);

        stage.Prepare(_clock);
        var act = () => stage.Start(_clock, []);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.NotReady);
    }

    private Stage CreateMonoRoundCupWithoutSlottedFixtures(int bracketSize)
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
        stage.AddRound("Tour principal", _clock);
        for (var index = 1; index <= bracketSize; index++)
        {
            stage.AddSlot($"S{index}");
        }

        stage.SeedEntryRoundBracketPairs();
        stage.Rounds[0].Fixtures.Should().BeEmpty();
        return stage;
    }

    private Stage CreateCupTree(int firstRoundConfrontations, int roundCount)
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Arbre"), SampleRegulations.Standard(), _clock);
        var shape = CupShape.Create(firstRoundConfrontations, roundCount, false);
        CompetitionStructureFixture.MaterializeCupTree(stage, shape, _clock, [stage]);
        return stage;
    }

    private void AddEntryRoundSlottedFixtures(Stage stage)
    {
        var entryRound = stage.Rounds.Single(round => round.CupTreeRoundNumber == 1);
        foreach (var pair in stage.BracketPairs.Where(item => item is { RoundNumber: 1, IsThirdPlace: false }))
        {
            _ = stage.AddFixture(entryRound.Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);
        }

        HasSlottedFixtures(stage).Should().BeTrue();
    }
}

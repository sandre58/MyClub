// -----------------------------------------------------------------------
// <copyright file="CupEmptyEntrySlotsDomainStartFactsTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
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
            ? stage.BracketPairs.Where(pair => pair.RoundNumber == 1 && !pair.IsThirdPlace)
            : stage.BracketPairs;
        foreach (var pair in pairs)
        {
            yield return pair.SlotAKey;
            yield return pair.SlotBKey;
        }
    }

    [Fact]
    public void Domain_Start_mono_round_cup_without_slotted_fixtures_KnownDefect_allows_all_empty_entry_slots()
    {
        // Défaut connu, correctif séparé à venir.
        // Cible : refuser le démarrage tant qu'aucune paire du tour d'entrée n'est jouable
        // (aligné sur la garde CupShape / StageStartReadinessGuard applicatif).
        var stage = CreateMonoRoundCupWithoutSlottedFixtures(bracketSize: 8);
        EntryRoundSlotKeys(stage).Should().OnlyContain(key => stage.FindSlot(key)!.EntryId == null);

        stage.Prepare(_clock);
        var act = () => stage.Start(_clock);

        act.Should().NotThrow();
        stage.Status.Should().Be(StageStatus.Running);
    }

    [Fact]
    public void Domain_Start_mono_round_cup_with_slotted_fixtures_allows_start_when_only_one_pair_is_playable()
    {
        var stage = CreateMonoRoundCupWithoutSlottedFixtures(bracketSize: 8);
        var pair = stage.BracketPairs[0];
        var entryA = EntryId.New();
        var entryB = EntryId.New();
        stage.ApplyResolvedEntry(pair.SlotAKey, entryA, _clock);
        stage.ApplyResolvedEntry(pair.SlotBKey, entryB, _clock);
        _ = stage.AddFixture(stage.Rounds[0].Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);

        stage.Prepare(_clock);
        stage.Start(_clock);

        stage.Status.Should().Be(StageStatus.Running);
    }

    [Fact]
    public void Domain_Start_cup_tree_without_slotted_fixtures_KnownDefect_allows_all_empty_entry_slots()
    {
        // Défaut connu, correctif séparé à venir.
        // Cible : appliquer la règle CupShape même sans fixture positionnelle matérialisée.
        var stage = CreateCupTree(firstRoundConfrontations: 4, roundCount: 1);
        stage.HasCupShape.Should().BeTrue();
        HasSlottedFixtures(stage).Should().BeFalse();
        EntryRoundSlotKeys(stage).Should().OnlyContain(key => stage.FindSlot(key)!.EntryId == null);

        stage.Prepare(_clock);
        var act = () => stage.Start(_clock);

        act.Should().NotThrow();
        stage.Status.Should().Be(StageStatus.Running);
    }

    [Fact]
    public void Domain_Start_cup_tree_multi_round_without_slotted_fixtures_KnownDefect_allows_all_empty_entry_slots()
    {
        // Défaut connu, correctif séparé à venir.
        // Cible : appliquer la règle CupShape même sans fixture positionnelle (indépendamment du nombre de tours).
        var stage = CreateCupTree(firstRoundConfrontations: 4, roundCount: 2);
        stage.CupShape!.RoundCount.Should().Be(2);
        HasSlottedFixtures(stage).Should().BeFalse();
        EntryRoundSlotKeys(stage).Should().OnlyContain(key => stage.FindSlot(key)!.EntryId == null);

        stage.Prepare(_clock);
        var act = () => stage.Start(_clock);

        act.Should().NotThrow();
        stage.Status.Should().Be(StageStatus.Running);
    }

    [Fact]
    public void Domain_Start_cup_tree_with_slotted_entry_fixtures_rejects_all_empty_entry_slots()
    {
        var stage = CreateCupTree(firstRoundConfrontations: 4, roundCount: 1);
        AddEntryRoundSlottedFixtures(stage);
        HasSlottedFixtures(stage).Should().BeTrue();
        EntryRoundSlotKeys(stage).Should().OnlyContain(key => stage.FindSlot(key)!.EntryId == null);

        stage.Prepare(_clock);
        var act = () => stage.Start(_clock);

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
        var shape = CupShape.Create(firstRoundConfrontations, roundCount, thirdPlaceEnabled: false);
        stage.MaterializeCupTree(shape, _clock, [stage]);
        return stage;
    }

    private void AddEntryRoundSlottedFixtures(Stage stage)
    {
        var entryRound = stage.Rounds.Single(round => round.CupTreeRoundNumber == 1);
        foreach (var pair in stage.BracketPairs.Where(item => item.RoundNumber == 1 && !item.IsThirdPlace))
        {
            _ = stage.AddFixture(entryRound.Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);
        }

        HasSlottedFixtures(stage).Should().BeTrue();
    }
}

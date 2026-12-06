// -----------------------------------------------------------------------
// <copyright file="CupEmptyEntrySlotsApplicationFactsTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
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
/// Facts: application Start guard, manual placement vs draw on deferred matches, Running mutability.
/// </summary>
public sealed class CupEmptyEntrySlotsApplicationFactsTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 6, 9, 30, 0, TimeSpan.Zero));

    private static IReadOnlyList<BracketPair> EntryRoundPairs(Stage stage)
    {
        if (stage.CupShape is not null)
        {
            return
            [
                .. stage.BracketPairs.Where(pair => pair.RoundNumber == 1 && !pair.IsThirdPlace)
            ];
        }

        return stage.BracketPairs;
    }

    private static IEnumerable<string> EntryRoundSlotKeys(Stage stage)
    {
        foreach (var pair in EntryRoundPairs(stage))
        {
            yield return pair.SlotAKey;
            yield return pair.SlotBKey;
        }
    }

    [Fact]
    public void Application_EnsureReadyToStart_mono_round_all_empty_slots_blocks_incomplete_entry_round()
    {
        var situation = TestCompetition.Create("Cup-mono-empty", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.Cup(8));
        var stage = situation.RequirePrimaryStage();
        situation.PreparePrimaryStage();

        EntryRoundPairs(stage).Should().NotBeEmpty();
        EntryRoundSlotKeys(stage).Should().OnlyContain(key => stage.FindSlot(key)!.EntryId == null);

        var act = () => StageStartReadinessGuard.EnsureReadyToStart(
            stage,
            situation.Competition,
            [],
            situation.Stages);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StartBlockedIncompleteEntryRound);
    }

    [Fact]
    public void Application_EnsureReadyToStart_cup_tree_all_empty_slots_blocks_incomplete_entry_round()
    {
        var situation = TestCompetition.Create("Cup-tree-empty", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.CupTree(4, roundCount: 1, thirdPlaceEnabled: false, "Finale"));
        var stage = situation.RequirePrimaryStage();
        situation.PreparePrimaryStage();

        EntryRoundSlotKeys(stage).Should().OnlyContain(key => stage.FindSlot(key)!.EntryId == null);

        var act = () => StageStartReadinessGuard.EnsureReadyToStart(
            stage,
            situation.Competition,
            [],
            situation.Stages);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StartBlockedIncompleteEntryRound);
    }

    [Fact]
    public void Manual_assign_after_deferred_materialize_KnownDefect_does_not_fill_match_participants()
    {
        // Défaut connu, correctif séparé à venir.
        // Cible : AssignEntryToSlot propage l'entrée vers les matchs matérialisés (comme ApplyDraw + DeferredMatchParticipantFill).
        var (stage, deferredMatch, slotA, slotB, entryA, entryB) = SeedDeferredSemiFinalPair();
        var matches = new List<Match> { deferredMatch };

        AssignEntryToSlot.Execute(stage, slotA, entryA, expectedEntryId: null, [stage], matches);
        AssignEntryToSlot.Execute(stage, slotB, entryB, expectedEntryId: null, [stage], matches);

        stage.FindSlot(slotA)!.EntryId.Should().Be(entryA);
        stage.FindSlot(slotB)!.EntryId.Should().Be(entryB);
        deferredMatch.HomeEntryId.Should().BeNull();
        deferredMatch.AwayEntryId.Should().BeNull();
        deferredMatch.ParticipantsResolved.Should().BeFalse();
    }

    [Fact]
    public void Apply_draw_after_deferred_materialize_fills_both_match_participants()
    {
        var competition = CreateCompetition.Execute("Cup-draw-fill", _clock);
        var stage = CreateDeferredSemiFinalStage(competition);
        var entries = Enumerable.Range(0, 4)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        ReplaceStageAffectationAuthoring.Execute(stage, competition, entries, _clock, [stage]);
        ReplaceStageDrawRules.Execute(stage, new DrawRules(DrawMode.Random), _clock);
        stage.ApplyResolvedEntry("SF1-A", entries[0], _clock);
        stage.ApplyResolvedEntry("SF1-B", entries[1], _clock);
        PrepareStage.Execute(stage, [stage], _clock);

        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            null,
            [],
            _clock,
            [stage],
            planEntireRound: true);
        var deferred = materialized.CreatedMatches.Should().ContainSingle(match => !match.ParticipantsResolved).Subject;
        var vacantSlots = stage.Slots
            .Where(slot => slot.EntryId is null)
            .Select(slot => slot.SlotKey)
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToArray();
        vacantSlots.Should().HaveCount(2);
        var drawEntries = new[] { entries[2], entries[3] };

        var draw = CreateDraw.Execute(stage, DrawResolutionKind.Slot, _clock, [stage]);
        ConfigureDrawInputs.Execute(stage, draw.Id, DrawInputs.ForSlot(drawEntries), [stage]);
        var placements = new[]
        {
            new SlotDrawPlacement(drawEntries[0], vacantSlots[0]),
            new SlotDrawPlacement(drawEntries[1], vacantSlots[1])
        };
        stage.RecordDrawResolution(draw.Id, DrawResolution.ResolvedSlots(placements), _clock);
        PublishDraw.Execute(stage, draw.Id, _clock);
        ApplyDraw.Execute(stage, draw.Id, _clock, materialized.CreatedMatches);

        deferred.HomeEntryId.Should().NotBeNull();
        deferred.AwayEntryId.Should().NotBeNull();
        deferred.ParticipantsResolved.Should().BeTrue();
    }

    [Fact]
    public void Running_cup_rejects_manual_placement_and_draw_apply()
    {
        var (stage, entries, draw) = SeedRunningCupWithOneFilledPair();

        var vacantSlot = stage.BracketPairs
            .SelectMany(pair => new[] { pair.SlotAKey, pair.SlotBKey })
            .First(key => stage.FindSlot(key)!.EntryId is null);
        var actAssign = () => AssignEntryToSlot.Execute(
            stage,
            vacantSlot,
            entries[2],
            expectedEntryId: null,
            [stage],
            null);
        actAssign.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);

        var actDraw = () => ApplyDraw.Execute(stage, draw.Id, _clock);
        actDraw.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StructureNotMutable);
    }

    private (Stage Stage, Match DeferredMatch, string SlotA, string SlotB, EntryId EntryA, EntryId EntryB)
        SeedDeferredSemiFinalPair()
    {
        var competition = CreateCompetition.Execute("Cup-manual-deferred", _clock);
        var stage = CreateDeferredSemiFinalStage(competition);
        var entries = Enumerable.Range(0, 4)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        ReplaceStageAffectationAuthoring.Execute(stage, competition, entries, _clock, [stage]);
        stage.ApplyResolvedEntry("SF1-A", entries[0], _clock);
        stage.ApplyResolvedEntry("SF1-B", entries[1], _clock);
        stage.Prepare(_clock);

        var result = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            null,
            [],
            _clock,
            [stage],
            planEntireRound: true);
        var deferred = result.CreatedMatches.Should().ContainSingle(match => !match.ParticipantsResolved).Subject;
        stage.FindSlot("SF2-A")!.EntryId.Should().BeNull();
        stage.FindSlot("SF2-B")!.EntryId.Should().BeNull();
        return (stage, deferred, "SF2-A", "SF2-B", entries[2], entries[3]);
    }

    [Fact]
    public void StartStage_execute_is_unguarded_primitive_allows_empty_entry_bracket()
    {
        // Fait : StartStage.Execute appelle uniquement Stage.Start — la garde vit dans UseCaseExecutor.StartStageAsync.
        var situation = TestCompetition.Create("Cup-seed-path", _clock)
            .WithTeams(8)
            .WithStructure(StructureIntent.Cup(8));
        var stage = situation.RequirePrimaryStage();
        situation.PreparePrimaryStage();
        EntryRoundSlotKeys(stage).Should().OnlyContain(key => stage.FindSlot(key)!.EntryId == null);

        StartStage.Execute(stage, _clock);

        stage.Status.Should().Be(StageStatus.Running);
    }

    private (Stage Stage, EntryId[] Entries, Draw Draw) SeedRunningCupWithOneFilledPair()
    {
        var competition = CreateCompetition.Execute("Cup-running-mutable", _clock);
        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Cup(4), _clock, []).Stage;
        var entries = Enumerable.Range(0, 4)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        ReplaceStageAffectationAuthoring.Execute(stage, competition, entries, _clock, [stage]);
        var pair = stage.BracketPairs[0];
        stage.ApplyResolvedEntry(pair.SlotAKey, entries[0], _clock);
        stage.ApplyResolvedEntry(pair.SlotBKey, entries[1], _clock);
        _ = stage.AddFixture(stage.Rounds[0].Id, _clock, pair.SlotAKey, pair.SlotBKey, pair.PairKey);
        var (draw, _) = PublishVacantSlotDraw(stage, entries);
        PrepareStage.Execute(stage, [stage], _clock);
        StartStage.Execute(stage, _clock);
        stage.Status.Should().Be(StageStatus.Running);
        return (stage, entries, draw);
    }

    private (Draw Draw, DrawId DrawId) PublishVacantSlotDraw(Stage stage, EntryId[] entries)
    {
        var vacantSlots = stage.Slots
            .Where(slot => slot.EntryId is null)
            .Select(slot => slot.SlotKey)
            .ToArray();
        ReplaceStageDrawRules.Execute(stage, new DrawRules(DrawMode.Random), _clock);
        var draw = CreateDraw.Execute(stage, DrawResolutionKind.Slot, _clock, [stage]);
        ConfigureDrawInputs.Execute(stage, draw.Id, DrawInputs.ForSlot(entries), [stage]);
        var placements = vacantSlots
            .Select((slot, index) => new SlotDrawPlacement(entries[entries.Length - vacantSlots.Length + index], slot))
            .ToArray();
        stage.RecordDrawResolution(draw.Id, DrawResolution.ResolvedSlots(placements), _clock);
        PublishDraw.Execute(stage, draw.Id, _clock);
        return (draw, draw.Id);
    }

    private Stage CreateDeferredSemiFinalStage(Competition competition)
    {
        var stage = Stage.Create(competition.Id, new StageName("SF"), SampleRegulations.Standard(), _clock);
        competition.AddStage(stage.Id, _clock);
        stage.AddRound("Semi-Finals", _clock);
        stage.AddSlot("SF1-A");
        stage.AddSlot("SF1-B");
        stage.AddSlot("SF2-A");
        stage.AddSlot("SF2-B");
        stage.SeedEntryRoundBracketPairs();
        return stage;
    }
}

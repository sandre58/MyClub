// -----------------------------------------------------------------------
// <copyright file="CupUniformParityLot6Tests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Reflection;
using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

/// <summary>
/// PR 6 — uniform cup parity (legacy bracketSize vs shaped tree) on start-read motifs.
/// </summary>
public sealed class CupUniformParityLot6Tests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData("legacy")]
    [InlineData("mono-tree")]
    [InlineData("multi-tree")]
    public void Creatable_round_and_gauge_remain_available_before_entry_materialization(string form)
    {
        var (competition, stage) = CreateCupForm(form, 8);
        SeedEntrySlots(competition, stage, 8);
        stage.Prepare(_clock);

        CupCreatableRoundRead.TryResolveCreatableRound(stage).Should().NotBeNull();

        var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
        hub.Materialize!.CreatableRoundRemainingMatchSlots.Should().BeGreaterThan(0);
        hub.MatchProductionPresentation!.PrimaryGauge.Capacity.Should()
            .BeGreaterThan(hub.MatchProductionPresentation.PrimaryGauge.Current);
    }

    [Fact]
    public void Primary_gauge_values_match_across_cup_forms_before_entry_materialization()
    {
        var gauges = new[] { "legacy", "mono-tree", "multi-tree" }
            .Select(form =>
            {
                var (competition, stage) = CreateCupForm(form, 8);
                SeedEntrySlots(competition, stage, 8);
                stage.Prepare(_clock);
                var hub = StructureViewAssembler.Assemble(competition, [stage], new[] { stage }.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>()).Stages.Single();
                return hub.MatchProductionPresentation!.PrimaryGauge;
            })
            .ToArray();

        gauges[0].Capacity.Should().Be(gauges[1].Capacity, "legacy and mono-tree entry scope stay aligned");
        gauges[0].Current.Should().Be(gauges[1].Current);
        gauges[2].Capacity.Should().Be(8, "multi-round tree counts every planned match slot");
        gauges[2].Current.Should().Be(0);
        gauges[2].Capacity.Should().BeGreaterThan(gauges[0].Capacity);
    }

    [Theory]
    [InlineData("legacy")]
    [InlineData("mono-tree")]
    [InlineData("multi-tree")]
    public void Partial_entry_placement_before_start_shares_start_disabled_reason(string form)
    {
        var (competition, stage) = CreateCupForm(form, 4);
        var entries = competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ReplaceAffectationAuthoring(entries, _clock);
        var pairs = CupEntryRoundStartRules.ResolveEntryRoundPairs(stage);
        stage.ApplyResolvedEntry(pairs[0].SlotAKey, entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry(pairs[0].SlotBKey, entries[1], _clock, ResolutionProvenance.NonVerifiee());
        stage.Prepare(_clock);

        StageStartReadinessGuard.TryGetDisabledReasonCode(
                stage,
                stage.DrawsOf(),
                competition,
                [],
                [stage],
                new Dictionary<StageId, StageStandingPenalties>())
            .Should()
            .Be(StageStartReadinessGuard.DisabledIncompleteEntryRound);
    }

    /// <summary>
    /// Entry slots are filled and entry-round materialization is complete, but one pair no longer has
    /// two distinct occupants. Domain placement APIs refuse assigning one <see cref="EntryId"/> to both
    /// slots; reflection simulates the corrupt occupancy so <see cref="StageStartReadinessGuard.IsInitialRoundPlayable"/>
    /// is reached.
    /// </summary>
    [Theory]
    [InlineData("legacy")]
    [InlineData("mono-tree")]
    [InlineData("multi-tree")]
    public void Non_distinct_entry_pair_surfaces_initial_round_not_playable_on_all_forms(
        string form)
    {
        var (competition, stage, summaries) = SeedReadyCupWithDuplicateEntryOnOnePair(form);

        CupEntryRoundStartRules.HasIncompletePlacement(stage).Should().BeFalse();
        StageStartReadinessGuard.TryGetDisabledReasonCode(
                stage,
                stage.DrawsOf(),
                competition,
                summaries,
                [stage],
                new Dictionary<StageId, StageStandingPenalties>())
            .Should()
            .Be(StructureStageLifecycleAssembler.DisabledInitialRoundNotPlayable);
    }

    private (Competition Competition, Stage Stage, IReadOnlyList<MatchSummaryRow> Summaries)
        SeedReadyCupWithDuplicateEntryOnOnePair(string form)
    {
        var teamCount = form == "multi-tree" ? 8 : 4;
        var (competition, stage) = CreateCupForm(form, teamCount);
        var entries = competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ReplaceAffectationAuthoring(entries, _clock);

        var pairs = CupEntryRoundStartRules.ResolveEntryRoundPairs(stage);
        pairs.Should().HaveCountGreaterThan(1);

        var first = pairs[0];
        stage.ApplyResolvedEntry(first.SlotAKey, entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry(first.SlotBKey, entries[1], _clock, ResolutionProvenance.NonVerifiee());

        if (form == "multi-tree")
        {
            for (var index = 0; index < pairs.Count; index++)
            {
                var pair = pairs[index];
                var home = entries[index * 2];
                var away = entries[(index * 2) + 1];
                stage.ApplyResolvedEntry(pair.SlotAKey, home, _clock, ResolutionProvenance.NonVerifiee());
                stage.ApplyResolvedEntry(pair.SlotBKey, away, _clock, ResolutionProvenance.NonVerifiee());
            }
        }
        else
        {
            var second = pairs[1];
            stage.ApplyResolvedEntry(second.SlotAKey, entries[2], _clock, ResolutionProvenance.NonVerifiee());
            stage.ApplyResolvedEntry(second.SlotBKey, entries[3], _clock, ResolutionProvenance.NonVerifiee());
        }

        stage.Prepare(_clock);

        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            stage.DrawsOf(),
            [],
            [],
            _clock,
            [stage],
            new Dictionary<StageId, StageStandingPenalties>(),
            planEntireRound: true);
        materialized.CreatedMatches.Should().NotBeEmpty();

        var collapsePair = pairs[1];
        var collapsedEntryId = stage.FindSlot(collapsePair.SlotAKey)!.EntryId
                               ?? throw new InvalidOperationException("Expected slot A to be filled.");
        var collapsedSlotB = stage.FindSlot(collapsePair.SlotBKey)!;
        typeof(Slot).GetMethod(
                "SetEntry",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.InvokeMethod)!
            .Invoke(collapsedSlotB, [collapsedEntryId, null]);

        var summaries = StageStartReadinessGuard.ToSummaryRows(materialized.CreatedMatches);
        return (competition, stage, summaries);
    }

    private (Competition Competition, Stage Stage) CreateCupForm(string form, int teamCount) =>
        form switch
        {
            "legacy" => CreateLegacyCup(teamCount),
            "mono-tree" => CreateMonoTreeCup(teamCount),
            _ => CreateMultiTreeCup(teamCount)
        };

    private (Competition Competition, Stage Stage) CreateLegacyCup(int teamCount)
    {
        var situation = TestCompetition.Create("Legacy parity", _clock)
            .WithTeams(teamCount)
            .WithStructure(StructureIntent.Cup(teamCount));
        return (situation.Competition, situation.RequirePrimaryStage());
    }

    private (Competition Competition, Stage Stage) CreateMonoTreeCup(int teamCount)
    {
        var competition = CreateCompetition.Execute("Mono tree parity", _clock);
        for (var i = 0; i < teamCount; i++)
        {
            competition.AddEntry(TeamId.New(), $"T{i}", _clock);
        }

        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(teamCount / 2, 1, false),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        return (competition, stage);
    }

    private (Competition Competition, Stage Stage) CreateMultiTreeCup(int teamCount)
    {
        var competition = CreateCompetition.Execute("Multi tree parity", _clock);
        for (var i = 0; i < teamCount; i++)
        {
            competition.AddEntry(TeamId.New(), $"T{i}", _clock);
        }

        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(4, 3, true),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        return (competition, stage);
    }

    private void SeedEntrySlots(Competition competition, Stage stage, int count)
    {
        var entries = competition.Entries.Take(count).Select(entry => entry.Id).ToArray();
        stage.ReplaceAffectationAuthoring(entries, _clock);
        for (var i = 0; i < count; i++)
        {
            stage.ApplyResolvedEntry($"S{i + 1}", entries[i], _clock, ResolutionProvenance.NonVerifiee());
        }
    }
}

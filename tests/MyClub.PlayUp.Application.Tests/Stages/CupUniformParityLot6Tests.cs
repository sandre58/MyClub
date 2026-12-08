// -----------------------------------------------------------------------
// <copyright file="CupUniformParityLot6Tests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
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
        var (competition, stage) = CreateCupForm(form, teamCount: 8);
        SeedEntrySlots(competition, stage, 8);
        stage.Prepare(_clock);

        CupCreatableRoundRead.TryResolveCreatableRound(stage).Should().NotBeNull();

        var hub = StructureViewAssembler.Assemble(competition, [stage]).Stages.Single();
        hub.Materialize!.CreatableRoundRemainingMatchSlots.Should().BeGreaterThan(0);
        hub.MatchProductionPresentation!.PrimaryGauge.Capacity.Should()
            .BeGreaterThan(hub.MatchProductionPresentation.PrimaryGauge.Current);
    }

    [Theory]
    [InlineData("legacy")]
    [InlineData("mono-tree")]
    public void Partial_entry_placement_before_start_shares_start_disabled_reason(
        string form)
    {
        var (competition, stage) = CreateCupForm(form, teamCount: 4);
        var entries = competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ReplaceAffectationAuthoring(entries, _clock);
        var pairs = CupEntryRoundStartRules.ResolveEntryRoundPairs(stage);
        stage.ApplyResolvedEntry(pairs[0].SlotAKey, entries[0], _clock);
        stage.ApplyResolvedEntry(pairs[0].SlotBKey, entries[1], _clock);
        stage.Prepare(_clock);

        StageStartReadinessGuard.TryGetDisabledReasonCode(
                stage,
                competition,
                [],
                [stage])
            .Should()
            .Be(StageStartReadinessGuard.DisabledIncompleteEntryRound);
    }

    [Fact]
    public void Initial_round_not_playable_read_motif_aligns_legacy_with_single_round_tree()
    {
        var legacy = CreateLegacyCup(4);
        var mono = CreateMonoTreeCup(4);
        SeedPartialSlottedEntryFixture(legacy.Competition, legacy.Stage);
        SeedPartialSlottedEntryFixture(mono.Competition, mono.Stage);

        var legacyReason = StageStartReadinessGuard.TryGetDisabledReasonCode(
            legacy.Stage,
            legacy.Competition,
            [],
            [legacy.Stage]);
        var monoReason = StageStartReadinessGuard.TryGetDisabledReasonCode(
            mono.Stage,
            mono.Competition,
            [],
            [mono.Stage]);

        legacyReason.Should().Be(monoReason);
        legacyReason.Should().BeOneOf(
            StageStartReadinessGuard.DisabledIncompleteEntryRound,
            StructureStageLifecycleAssembler.DisabledInitialRoundNotPlayable,
            StructureStageLifecycleAssembler.DisabledUnmaterializedConfrontations);
    }

    private void SeedPartialSlottedEntryFixture(Competition competition, Stage stage)
    {
        var entries = competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ReplaceAffectationAuthoring(entries, _clock);
        var pair = CupEntryRoundStartRules.ResolveEntryRoundPairs(stage)[0];
        stage.ApplyResolvedEntry(pair.SlotAKey, entries[0], _clock);
        stage.ApplyResolvedEntry(pair.SlotBKey, entries[1], _clock);
        stage.Prepare(_clock);
        _ = MaterializeCupFromOccupiedSlots.Execute(
            competition,
            stage,
            [pair.PairKey],
            [],
            _clock,
            [stage]);
    }

    private (Competition Competition, Stage Stage) CreateCupForm(string form, int teamCount) =>
        form switch
        {
            "legacy" => CreateLegacyCup(teamCount),
            "mono-tree" => CreateMonoTreeCup(teamCount),
            _ => CreateMultiTreeCup(teamCount),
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
            StructureIntent.CupTree(teamCount / 2, roundCount: 1, thirdPlaceEnabled: false),
            _clock,
            []).Stage;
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
            StructureIntent.CupTree(4, roundCount: 3, thirdPlaceEnabled: true),
            _clock,
            []).Stage;
        return (competition, stage);
    }

    private void SeedEntrySlots(Competition competition, Stage stage, int count)
    {
        var entries = competition.Entries.Take(count).Select(entry => entry.Id).ToArray();
        stage.ReplaceAffectationAuthoring(entries, _clock);
        for (var i = 0; i < count; i++)
        {
            stage.ApplyResolvedEntry($"S{i + 1}", entries[i], _clock);
        }
    }
}

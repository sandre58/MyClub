// -----------------------------------------------------------------------
// <copyright file="CupUniformReadLot4Tests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Application.Tests.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Reads;

/// <summary>
/// PR 4 — uniform cup read (entry pairs, placeable wire, creatable-round gauges, exploitation signal).
/// </summary>
public sealed class CupUniformReadLot4Tests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData("legacy")]
    [InlineData("mono-tree")]
    [InlineData("multi-tree")]
    public void Entry_round_pair_gauge_uses_shared_entry_round_rules(string form)
    {
        var (competition, stage) = CreateCupForm(form, teamCount: 8);
        SeedEntrySlots(competition, stage, 8);

        var pairs = CupEntryRoundStartRules.ResolveEntryRoundPairs(stage);
        pairs.Should().NotBeEmpty();

        CupEntryRoundPairPlacementGauge.TryGetCanonicalEntryRoundDisplayProgress(
                competition,
                stage,
                [stage],
                out var canonical,
                out _)
            .Should()
            .BeTrue();
        canonical.Should().Be(pairs.Count);
    }

    [Theory]
    [InlineData("legacy", true)]
    [InlineData("mono-tree", true)]
    [InlineData("multi-tree", false)]
    public void Schematic_emits_placeable_wire_on_non_entry_slots(string form, bool entryPlaceable)
    {
        var (competition, stage) = CreateCupForm(form, teamCount: 8);
        var schematic = StageSchematicAssembler.Assemble(stage, competition, [stage]);
        var cupSlots = schematic.Cases
            .Where(c => c.FormPosition.Kind == StageSchematicAssembler.FormKindCupSlot)
            .ToArray();
        cupSlots.Should().NotBeEmpty();
        if (entryPlaceable)
        {
            cupSlots.Where(c => c.FormPosition.RoundOrder == 0)
                .Should()
                .OnlyContain(c => c.Placeable == null);
        }
        else
        {
            cupSlots.Where(c => c.FormPosition.RoundOrder > 0).Should().OnlyContain(c => c.Placeable == false);
        }
    }

    [Fact]
    public void Creatable_round_after_round_one_materialized_targets_semis_for_tree()
    {
        var (competition, stage) = CreateCupForm("multi-tree", 8);
        SeedEntrySlots(competition, stage, 8);
        stage.Prepare(_clock);
        MaterializeCupFromOccupiedSlots.Execute(competition, stage, [], [], _clock, [stage], planEntireRound: true);

        var scope = CupCreatableRoundRead.TryResolveCreatableRound(stage);
        scope.Should().NotBeNull();
        scope!.Value.CupTreeRoundNumber.Should().Be(2);
        scope.Value.Pairs.Should().HaveCount(2);

        var hub = StructureViewAssembler.Assemble(competition, [stage]).Stages.Single();
        hub.Materialize!.CreatableRoundRemainingMatchSlots.Should().Be(2);
        hub.MatchProductionPresentation!.PrimaryGauge.Capacity.Should().Be(2);
        hub.MatchProductionPresentation.PrimaryGauge.Current.Should().Be(0);
    }

    [Fact]
    public void Ready_cup_does_not_emit_exploitation_entry_integrity()
    {
        var situation = TestCompetition.Create("Cup ready", _clock)
            .WithTeams("A", "B", "C", "D")
            .WithStructure(StructureIntent.Cup(4));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry("S1", entries[0], _clock);
        stage.Prepare(_clock);

        var hub = StructureViewAssembler.Assemble(situation.Competition, [stage]).Stages.Single();
        hub.Lifecycle!.CupExploitationEntryIntegrity.Should().BeNull();
        hub.PresentedIssueCodes.Should().NotContain(CupExploitationEntryIntegrityRead.PresentedCode);
    }

    [Fact]
    public void Running_complete_cup_does_not_emit_exploitation_entry_integrity()
    {
        var situation = TestCompetition.Create("Cup run", _clock)
            .WithTeams("A", "B")
            .WithStructure(StructureIntent.Cup(2));
        var stage = situation.RequirePrimaryStage();
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        stage.ApplyResolvedEntry(stage.Slots[0].SlotKey, entries[0], _clock);
        stage.ApplyResolvedEntry(stage.Slots[1].SlotKey, entries[1], _clock);
        stage.Prepare(_clock);
        var materialized = MaterializeCupFromOccupiedSlots.Execute(
            situation.Competition,
            stage,
            [],
            [],
            _clock,
            [stage],
            planEntireRound: true);
        var snapshots = materialized.CreatedMatches
            .Select(match => new MatchParticipantSnapshot(match.Id, match.HomeEntryId, match.AwayEntryId))
            .ToArray();
        stage.Start(_clock, snapshots);

        var summaries = StageStartReadinessGuard.ToSummaryRows(materialized.CreatedMatches);
        var hub = StructureViewAssembler.Assemble(
            situation.Competition,
            [stage],
            matchSummariesByStage: new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
            {
                [stage.Id] = summaries
            }).Stages.Single();

        hub.Lifecycle!.CupExploitationEntryIntegrity.Should().BeNull();
    }

    private (Competition Competition, Stage Stage) CreateCupForm(string form, int teamCount)
    {
        return form switch
        {
            "legacy" => CreateLegacyCup(teamCount),
            "mono-tree" => CreateMonoTreeCup(teamCount),
            _ => CreateMultiTreeCup(teamCount)
        };
    }

    private (Competition Competition, Stage Stage) CreateLegacyCup(int teamCount)
    {
        var situation = TestCompetition.Create("Legacy", _clock)
            .WithTeams(teamCount)
            .WithStructure(StructureIntent.Cup(teamCount));
        return (situation.Competition, situation.RequirePrimaryStage());
    }

    private (Competition Competition, Stage Stage) CreateMonoTreeCup(int teamCount)
    {
        var competition = CreateCompetition.Execute("Mono tree", _clock);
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
        var competition = CreateCompetition.Execute("Multi tree", _clock);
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

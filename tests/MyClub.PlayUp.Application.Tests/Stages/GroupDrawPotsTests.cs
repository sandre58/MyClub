// -----------------------------------------------------------------------
// <copyright file="GroupDrawPotsTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class GroupDrawPotsTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 11, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Compute_fills_eight_entries_across_four_pots_in_composition_order()
    {
        var ids = Enumerable.Range(0, 8).Select(_ => EntryId.New()).ToArray();

        var pots = GroupDrawPots.Compute(ids, [4, 4]);

        ids.Select(id => pots[id]).Should().Equal(1, 1, 2, 2, 3, 3, 4, 4);
    }

    [Fact]
    public void Compute_degressive_pots_for_four_four_three()
    {
        var ids = Enumerable.Range(0, 11).Select(_ => EntryId.New()).ToArray();

        var pots = GroupDrawPots.Compute(ids, [4, 4, 3]);

        GroupDrawPots.PotSizes([4, 4, 3]).Should().Equal(3, 3, 3, 2);
        ids.Select(id => pots[id]).Should().Equal(1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4);
    }

    [Fact]
    public void Compute_degressive_pots_for_four_four_five()
    {
        var ids = Enumerable.Range(0, 13).Select(_ => EntryId.New()).ToArray();

        var pots = GroupDrawPots.Compute(ids, [4, 4, 5]);

        GroupDrawPots.PotSizes([4, 4, 5]).Should().Equal(3, 3, 3, 3, 1);
        ids.Select(id => pots[id]).Should().Equal(1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 4, 5);
    }

    [Fact]
    public void Compute_uniform_four_four_four_matches_equal_pots()
    {
        var ids = Enumerable.Range(0, 12).Select(_ => EntryId.New()).ToArray();

        var pots = GroupDrawPots.Compute(ids, [4, 4, 4]);

        GroupDrawPots.PotSizes([4, 4, 4]).Should().Equal(3, 3, 3, 3);
        ids.Select(id => pots[id]).Should().Equal(1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 4);
    }

    [Fact]
    public void Compute_rejects_a_count_that_does_not_match_the_degressive_total()
    {
        var ids = Enumerable.Range(0, 8).Select(_ => EntryId.New()).ToArray();

        var act = () => GroupDrawPots.Compute(ids, [4, 4, 3]);

        var failure = act.Should().Throw<ApplicationFailureException>().Which;
        failure.Code.Should().Be(ApplicationErrorCodes.DrawGenerationFailure);
        failure.Message.Should().Be("Entry pool count (8) must equal the degressive pot total (11).");
    }

    [Fact]
    public void TryRead_returns_null_without_draw_rules_pot_rules_composition_or_a_matching_shape()
    {
        var withoutRules = GroupsStage(8);
        GroupDrawPots.TryRead(withoutRules).Should().BeNull();

        var withoutPots = GroupsStage(8);
        ReplaceStageDrawRules.Execute(withoutPots, withoutPots.DrawsOf(), new DrawRules(DrawMode.Random), _clock);
        GroupDrawPots.TryRead(withoutPots).Should().BeNull();

        var empty = GroupsStage(0);
        ReplaceStageDrawRules.Execute(
            empty,
            empty.DrawsOf(),
            new DrawRules(DrawMode.Random, potRules: new PotRules(2)),
            _clock);
        GroupDrawPots.TryRead(empty).Should().BeNull();

        var mismatch = GroupsStage(8);
        ReplaceStageDrawRules.Execute(
            mismatch,
            mismatch.DrawsOf(),
            new DrawRules(DrawMode.Random, potRules: new PotRules(3)),
            _clock);
        GroupDrawPots.TryRead(mismatch).Should().BeNull();
    }

    [Fact]
    public void CreateDefault_group_pot_membership_matches_the_shared_function()
    {
        var stage = GroupsStage(4);
        ReplaceStageDrawRules.Execute(
            stage,
            stage.DrawsOf(),
            new DrawRules(DrawMode.Random, potRules: new PotRules(2)),
            _clock);
        var ids = stage.CompositionEntries.Select(entry => entry.EntryId).ToArray();

        var inputs = DrawInputsFactory.CreateDefault(stage, DrawResolutionKind.Group);

        inputs.PotMembership.Should().NotBeNull();
        inputs.PotMembership!.Pots.Should().BeEquivalentTo(GroupDrawPots.Compute(ids, [2, 2]));
        ids.Select(id => inputs.PotMembership.Pots[id]).Should().Equal(1, 1, 2, 2);
    }

    [Fact]
    public void CreateDefault_group_without_pot_rules_keeps_the_factory_message()
    {
        var stage = GroupsStage(4);
        ReplaceStageDrawRules.Execute(stage, stage.DrawsOf(), new DrawRules(DrawMode.Random), _clock);

        var act = () => DrawInputsFactory.CreateDefault(stage, DrawResolutionKind.Group);

        var failure = act.Should().Throw<ApplicationFailureException>().Which;
        failure.Code.Should().Be(ApplicationErrorCodes.DrawGenerationFailure);
        failure.Message.Should().Be("Group draw requires PotRules on the stage regulation.");
    }

    private Stage GroupsStage(int compositionCount)
    {
        var competition = CreateCompetition.Execute($"Pots {compositionCount} {_clock.UtcNow.Ticks}", _clock);
        var ids = new List<EntryId>();
        for (var index = 0; index < Math.Max(compositionCount, 2); index++)
        {
            ids.Add(AddEntry.Execute(competition, $"T{index}", _clock).Id);
        }

        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.Groups(2, 2),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        if (compositionCount > 0)
        {
            stage.ReplaceAffectationAuthoring([.. ids.Take(compositionCount)], _clock);
        }

        return stage;
    }
}

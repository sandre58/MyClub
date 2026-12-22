// -----------------------------------------------------------------------
// <copyright file="ApplyResolvedEntryCupTreeUniquenessTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class ApplyResolvedEntryCupTreeUniquenessTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 30, 20, 0, 0, TimeSpan.Zero));

    [Fact]
    public void ApplyResolvedEntry_refuses_second_slot_same_round_on_cup_tree()
    {
        var competition = CreateCompetition.Execute("Tree", _clock);
        var stage = ConfigureStructure.Execute(
            competition,
            null,
            StructureIntent.CupTree(4, 2, false),
            _clock,
            [],
            TestStageDraws.Empty).Stage;
        var entries = Enumerable.Range(0, 4)
            .Select(_ => competition.AddEntry(TeamId.New(), "T", _clock).Id)
            .ToArray();
        stage.ReplaceAffectationAuthoring(entries, _clock);
        stage.ApplyResolvedEntry("S1", entries[0], _clock, ResolutionProvenance.NonVerifiee());
        stage.ApplyResolvedEntry("S2", entries[1], _clock, ResolutionProvenance.NonVerifiee());

        var act = () => stage.ApplyResolvedEntry("S2", entries[0], _clock, ResolutionProvenance.NonVerifiee());

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.DuplicateEntry);
    }

    [Fact]
    public void ApplyResolvedEntry_refuses_a_second_slot_when_no_cup_tree_shape()
    {
        var competition = CreateCompetition.Execute("Mono", _clock);
        var stage = ConfigureStructure.Execute(competition, null, StructureIntent.Cup(4), _clock, [], TestStageDraws.Empty).Stage;
        var entry = competition.AddEntry(TeamId.New(), "A", _clock).Id;
        stage.ReplaceAffectationAuthoring([entry], _clock);
        stage.ApplyResolvedEntry("S1", entry, _clock, ResolutionProvenance.NonVerifiee());

        var act = () => stage.ApplyResolvedEntry("S2", entry, _clock, ResolutionProvenance.NonVerifiee());

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.DuplicateEntry);
        stage.FindSlot("S1")!.EntryId.Should().Be(entry);
        stage.FindSlot("S2")!.EntryId.Should().BeNull();
    }
}

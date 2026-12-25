// -----------------------------------------------------------------------
// <copyright file="CompetitionStructureUnfedStageTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Competitions;

public sealed class CompetitionStructureUnfedStageTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 25, 8, 0, 0, TimeSpan.Zero));

    [Fact]
    public void CreateForUnfedStage_materializes_a_cup_tree_on_a_stage_without_slots()
    {
        var stage = CreateStage();
        var structure = CompetitionStructure.CreateForUnfedStage(stage);

        structure.MaterializeCupTree(stage, CupShape.Create(2, 2, false), _clock);

        structure.Stages.Should().Equal(stage);
        stage.Slots.Should().HaveCount(6);
    }

    [Fact]
    public void CreateForUnfedStage_refuses_a_stage_with_slots()
    {
        var stage = CreateStage();
        stage.AddSlot("S1");

        var act = () => CompetitionStructure.CreateForUnfedStage(stage);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.CompetitionContextIncomplete);
    }

    private Stage CreateStage() =>
        Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
}

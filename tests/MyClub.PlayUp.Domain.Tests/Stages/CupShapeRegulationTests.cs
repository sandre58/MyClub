// -----------------------------------------------------------------------
// <copyright file="CupShapeRegulationTests.cs" company="Stéphane ANDRE">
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

public sealed class CupShapeRegulationTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 29, 21, 0, 0, TimeSpan.Zero));

    [Fact]
    public void ReplaceProgressionRules_rejects_exit_from_third_place_confrontation()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
        var shape = CupShape.Create(8, 4, thirdPlaceEnabled: true);
        stage.MaterializeCupTree(shape, _clock);

        var act = () => stage.ReplaceProgressionRules(
            new ProgressionRules(
            [
                new ProgressionPath("PF-P1",
                    ProgressionOutcome.Winner,
                    ProgressionDestination.ForPopulation(StageId.New()))
            ]),
            _clock);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(RulesErrorCodes.ProgressionThirdPlaceExitForbidden);
    }

    [Fact]
    public void AssignEntryToSlot_rejects_non_entry_round_on_cup_tree()
    {
        var stage = Stage.Create(CompetitionId.New(), new StageName("Cup"), SampleRegulations.Standard(), _clock);
        stage.MaterializeCupTree(CupShape.Create(4, 2, thirdPlaceEnabled: false), _clock);
        var entry = EntryId.New();
        stage.ReplaceAffectationAuthoring([entry], _clock);

        var act = () => stage.AssignEntryToSlot("T2-S1", entry);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(StageErrorCodes.CupBeyondEntryRoundSlot);
    }
}

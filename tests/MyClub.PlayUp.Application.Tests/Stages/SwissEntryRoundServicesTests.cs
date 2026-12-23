// -----------------------------------------------------------------------
// <copyright file="SwissEntryRoundServicesTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class SwissEntryRoundServicesTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(5, "S5")]
    [InlineData(7, "S7")]
    public void Odd_team_count_services_accept_the_entry_round(int teamCount, string orphan)
    {
        var competition = CreateCompetition.Execute("Swiss", _clock);
        for (var index = 0; index < teamCount; index++)
        {
            AddEntry.Execute(competition, $"T{index}", _clock);
        }

        var stage = Stage.Create(competition.Id, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        stage.SetSwissSettings(new SwissSettings(3, teamCount), competition.Regulation.EntryRules);
        competition.AddStage(stage.Id, _clock);
        var stages = new[] { stage };

        var prepare = () => CupCanonicalBracketTopologyGate.EnsureBeforePrepare(stage);
        prepare.Should().NotThrow();
        var materializeGate = () => CupCanonicalBracketTopologyGate.EnsureBeforeMaterialize(stage);
        materializeGate.Should().NotThrow();

        CupCanonicalEntryRoundStartGate.BlocksStart(competition, stage, stage.DrawsOf(), stages, new Dictionary<StageId, StageStandingPenalties>()).Should().BeTrue();
        var measure = () => CupEntryRoundPairPlacementGauge.TryMeasure(competition, stage, stage.DrawsOf(), stages, new Dictionary<StageId, StageStandingPenalties>());
        measure.Should().NotThrow();

        var pair = stage.BracketPairs[0];
        var evaluation = CupPairEvaluation.Evaluate(
            new CupPairEvaluationInput(competition, stage, stage.DrawsOf(), pair, stages, null, true, new Dictionary<StageId, StageStandingPenalties>()));
        evaluation.MaterializeBlockReasons.Should().NotBeNull();

        var scope = SlotPartialDrawPlanner.Compose(stage, stage.DrawsOf(), stages);
        scope.VacantSlotKeys.Should().Contain(orphan);
        var drawable = () => SlotPartialDrawPlanner.EnsureDrawable(scope);
        drawable.Should().Throw<ApplicationFailureException>();

        var draw = stage.CreateDraw(DrawResolutionKind.Slot, _clock);
        DrawConsumptionConformance.IsObsoleteForConsumption(draw, stage).Should().BeFalse();

        var coherent = () => MaterializedOpponentCoherenceValidator.EnsureCupPairsCoherent(
            stage,
            MaterializedOpponentCoherenceValidator.CopySlotOccupants(stage),
            []);
        coherent.Should().NotThrow();
    }
}

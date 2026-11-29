// -----------------------------------------------------------------------
// <copyright file="ApplyStageTieFormatEditsTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Stages.ApplyStageTieFormatEdits;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Stages.Events;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class ApplyStageTieFormatEditsTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 27, 20, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Execute_from_Ready_applies_no_effect_edits_without_RevertToDraft()
    {
        var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
        var stageRegulation = new StageRegulation(
            SampleRegulations.Standard().MatchRules,
            standingRules: null,
            new TieFormat(TieFormat.SingleLeg, aggregateScoring: false));
        var stage = Stage.Create(competition.Id, new StageName("Cup"), stageRegulation, _clock);
        competition.AddStage(stage.Id, _clock);
        var round = stage.AddRound("QF", _clock);
        stage.Prepare(_clock);
        stage.Status.Should().Be(StageStatus.Ready);

        var sameDefault = new TieFormat(TieFormat.SingleLeg, aggregateScoring: false);

        ApplyStageTieFormatEdits.Execute(
            stage,
            competition,
            sameDefault,
            replaceDefault: true,
            [],
            stageMatches: [],
            _clock);

        stage.Status.Should().Be(StageStatus.Ready);
        stage.Regulation.TieFormat.Should().Be(sameDefault);
        round.TieFormat.Should().BeNull();
        stage.DomainEvents.OfType<StageRevertedToDraft>().Should().BeEmpty();
    }

    [Fact]
    public void Execute_rolls_back_all_edits_when_second_round_edit_fails()
    {
        var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
        var stage = Stage.Create(competition.Id, new StageName("Cup"), SampleRegulations.Standard(), _clock);
        competition.AddStage(stage.Id, _clock);
        var round = stage.AddRound("QF", _clock);
        var originalDefault = stage.Regulation.TieFormat;

        var act = () => ApplyStageTieFormatEdits.Execute(
            stage,
            competition,
            new TieFormat(TieFormat.TwoLegs, aggregateScoring: true),
            replaceDefault: true,
            [
                new StageTieFormatRoundEdit(round.Id, new TieFormat(TieFormat.SingleLeg, aggregateScoring: false)),
                new StageTieFormatRoundEdit(RoundId.New(), new TieFormat(TieFormat.SingleLeg, aggregateScoring: false)),
            ],
            stageMatches: [],
            _clock);

        act.Should().Throw<DomainException>();
        stage.Regulation.TieFormat.Should().Be(originalDefault);
        round.TieFormat.Should().BeNull();
    }
}

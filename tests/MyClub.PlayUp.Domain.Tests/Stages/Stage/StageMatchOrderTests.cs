// -----------------------------------------------------------------------
// <copyright file="StageMatchOrderTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

public sealed class StageMatchOrderTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 1, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public void League_matchdays_are_not_ordered()
    {
        var stage = CreateStage();
        AddMatch(stage, stage.AddMatchday(1, _clock).Id);
        AddMatch(stage, stage.AddMatchday(2, _clock).Id);

        StageMatchOrder.Sequences(stage).Should().BeEmpty();
    }

    [Fact]
    public void Swiss_matchdays_are_ordered_by_number()
    {
        var stage = CreateStage();
        stage.SetSwissSettings(new SwissSettings(3, 4));
        var second = AddMatch(stage, stage.AddMatchday(2, _clock).Id);
        var first = AddMatch(stage, stage.AddMatchday(1, _clock).Id);

        var sequence = StageMatchOrder.Sequences(stage).Should().ContainSingle().Which;

        sequence.Should().HaveCount(2);
        sequence[0].Should().Equal(first);
        sequence[1].Should().Equal(second);
    }

    [Fact]
    public void Legs_and_rounds_are_ordered()
    {
        var stage = CreateStage();
        var semi = stage.AddRound("Semi-finals", _clock);
        var final = stage.AddRound("Final", _clock);
        var fixture = stage.AddFixture(semi.Id, _clock);
        var secondLeg = MatchId.New();
        var firstLeg = MatchId.New();
        stage.AttachMatch(fixture.Id, secondLeg, 2, _clock);
        stage.AttachMatch(fixture.Id, firstLeg, 1, _clock);
        var finalMatch = MatchId.New();
        stage.AttachMatch(stage.AddFixture(final.Id, _clock).Id, finalMatch, 1, _clock);

        var sequences = StageMatchOrder.Sequences(stage);

        sequences.Should().HaveCount(2);
        sequences[0].SelectMany(step => step).Should().Equal(firstLeg, secondLeg);
        sequences[1][0].Should().BeEquivalentTo([firstLeg, secondLeg]);
        sequences[1][1].Should().Equal(finalMatch);
        StageMatchOrder.Positions(stage)[secondLeg].Should().Be((0, 2));
    }

    private Stage CreateStage() =>
        Stage.Create(CompetitionId.New(), new StageName("Phase"), SampleRegulations.Standard(), _clock);

    private MatchId AddMatch(Stage stage, MatchdayId matchdayId)
    {
        var matchId = MatchId.New();
        stage.AttachMatch(stage.AddFixture(matchdayId, _clock).Id, matchId, 1, _clock);
        return matchId;
    }
}

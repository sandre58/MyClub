// -----------------------------------------------------------------------
// <copyright file="TieFormatEtTabEntryGuardTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Matches;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Matches;

public sealed class TieFormatEtTabEntryGuardTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void EnsureAllowed_rejects_extra_time_when_tie_format_forbids_it()
    {
        var (stage, match) = CreateSingleLegCup(withExtraTime: false, withShootout: false);
        match.Start(_clock);
        var result = new MatchResult(ResultType.Played, new Score(1, 1), extraTimePlayed: true);

        var act = () => NonFinalLegEtTabEntryGuard.EnsureAllowed(stage, match.Id, result);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ExtraTimeNotAllowedByTieFormat);
    }

    [Fact]
    public void EnsureAllowed_rejects_shootout_when_tie_format_forbids_it()
    {
        var (stage, match) = CreateSingleLegCup(withExtraTime: false, withShootout: false);
        match.Start(_clock);
        var result = new MatchResult(
            ResultType.Played,
            new Score(1, 1),
            penaltyShootoutScore: new PenaltyShootoutScore(5, 4));

        var act = () => NonFinalLegEtTabEntryGuard.EnsureAllowed(stage, match.Id, result);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.PenaltyShootoutNotAllowedByTieFormat);
    }

    [Fact]
    public void EnsureAllowed_allows_extra_time_when_tie_format_allows_it()
    {
        var (stage, match) = CreateSingleLegCup(withExtraTime: true, withShootout: false);
        match.Start(_clock);
        var result = new MatchResult(ResultType.Played, new Score(1, 1), extraTimePlayed: true);

        var act = () => NonFinalLegEtTabEntryGuard.EnsureAllowed(stage, match.Id, result);

        act.Should().NotThrow();
    }

    [Fact]
    public void EnsureAllowed_allows_shootout_without_extra_time_when_tie_format_allows_shootout_only()
    {
        var (stage, match) = CreateSingleLegCup(withExtraTime: false, withShootout: true);
        match.Start(_clock);
        var result = new MatchResult(
            ResultType.Played,
            new Score(1, 1),
            penaltyShootoutScore: new PenaltyShootoutScore(5, 4));

        var act = () => NonFinalLegEtTabEntryGuard.EnsureAllowed(stage, match.Id, result);

        act.Should().NotThrow();
    }

    [Fact]
    public void EnsureAllowed_allows_et_and_shootout_when_tie_format_allows_both_on_final_leg()
    {
        var (stage, _, second) = CreateTwoLegCup(withExtraTime: true, withShootout: true);
        second.Start(_clock);
        var result = new MatchResult(
            ResultType.Played,
            new Score(0, 0),
            extraTimePlayed: true,
            penaltyShootoutScore: new PenaltyShootoutScore(5, 4));

        var act = () => NonFinalLegEtTabEntryGuard.EnsureAllowed(stage, second.Id, result);

        act.Should().NotThrow();
    }

    private (Stage Stage, Match Match) CreateSingleLegCup(bool withExtraTime, bool withShootout)
    {
        var stage = Stage.Create(
            CompetitionId.New(),
            new StageName("Cup"),
            SampleRegulations.Standard(),
            _clock);
        var tieFormat = new TieFormat(
            TieFormat.SingleLeg,
            aggregateScoring: false,
            extraTimeRule: withExtraTime ? new ExtraTimeRule() : null,
            penaltyShootoutRule: withShootout ? new PenaltyShootoutRule() : null);
        var round = stage.AddRound("Final", tieFormat, _clock);
        stage.AddSlot("A");
        stage.AddSlot("B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "A", "B")]);
        var fixture = stage.AddFixture(round.Id, _clock, "A", "B", "P1");
        var match = Match.Create(stage.CompetitionId, stage.Id, EntryId.New(), EntryId.New(), _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        return (stage, match);
    }

    private (Stage Stage, Match First, Match Second) CreateTwoLegCup(bool withExtraTime, bool withShootout)
    {
        var stage = Stage.Create(
            CompetitionId.New(),
            new StageName("Cup"),
            SampleRegulations.Standard(),
            _clock);
        var tieFormat = new TieFormat(
            TieFormat.TwoLegs,
            aggregateScoring: true,
            extraTimeRule: withExtraTime ? new ExtraTimeRule() : null,
            penaltyShootoutRule: withShootout ? new PenaltyShootoutRule() : null);
        stage.AddRound("R1", tieFormat, _clock);
        stage.AddSlot("A");
        stage.AddSlot("B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "A", "B")]);
        var fixture = stage.AddFixture(stage.Rounds[0].Id, _clock, "A", "B", "P1");
        var home = EntryId.New();
        var away = EntryId.New();
        var first = Match.Create(stage.CompetitionId, stage.Id, home, away, _clock);
        var second = Match.Create(stage.CompetitionId, stage.Id, away, home, _clock);
        stage.AttachMatch(fixture.Id, first.Id, 1, _clock);
        stage.AttachMatch(fixture.Id, second.Id, 2, _clock);
        return (stage, first, second);
    }
}

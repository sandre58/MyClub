// -----------------------------------------------------------------------
// <copyright file="CascadeReplaceVersionTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Stages.CascadeReplace;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class CascadeReplaceVersionTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 29, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Compute_differs_when_shootout_inverts_with_same_play_score()
    {
        var stages = MinimalStages();
        var matchBefore = PlayedMatch(new Score(1, 1), extraTime: true, new PenaltyShootoutScore(5, 4));
        var matchAfter = PlayedMatch(new Score(1, 1), extraTime: true, new PenaltyShootoutScore(4, 5));

        var tokenBefore = CascadeReplaceVersion.Compute(stages, [matchBefore]);
        var tokenAfter = CascadeReplaceVersion.Compute(stages, [matchAfter]);

        tokenBefore.Should().NotBe(tokenAfter);
    }

    [Fact]
    public void Compute_is_stable_when_result_unchanged()
    {
        var stages = MinimalStages();
        var match = PlayedMatch(new Score(2, 2), extraTime: true, new PenaltyShootoutScore(5, 4));

        var first = CascadeReplaceVersion.Compute(stages, [match]);
        var second = CascadeReplaceVersion.Compute(stages, [match]);

        first.Should().Be(second);
    }

    [Fact]
    public void Compute_differs_when_only_extra_time_played_changes_on_equal_score()
    {
        var stages = MinimalStages();
        var withoutEt = PlayedMatch(new Score(0, 0));
        var withEt = PlayedMatch(new Score(0, 0), extraTime: true);

        CascadeReplaceVersion.Compute(stages, [withoutEt])
            .Should()
            .NotBe(CascadeReplaceVersion.Compute(stages, [withEt]));
    }

    private Match PlayedMatch(
        Score score,
        bool extraTime = false,
        PenaltyShootoutScore? shootout = null)
    {
        var home = EntryId.New();
        var away = EntryId.New();
        var match = Match.Create(CompetitionId.New(), StageId.New(), home, away, _clock);
        match.Start(_clock);
        match.Finish(
            new MatchResult(ResultType.Played, score, extraTime, shootout),
            _clock);
        return match;
    }

    private IReadOnlyList<Stage> MinimalStages() =>
    [
        Stage.Create(CompetitionId.New(), new StageName("S"), SampleRegulations.Standard(), _clock)
    ];
}

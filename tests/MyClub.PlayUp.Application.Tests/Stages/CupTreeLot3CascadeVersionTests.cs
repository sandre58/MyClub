// -----------------------------------------------------------------------
// <copyright file="CupTreeLot3CascadeVersionTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Stages.CascadeReplace;
using MyClub.PlayUp.Application.Tests;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class CupTreeLot3CascadeVersionTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 30, 20, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Compute_differs_when_tree_terminal_slot_occupancy_changes()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 4, 2, false);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        var first = competition.Entries[0].Id;
        var second = competition.Entries[1].Id;
        var stages = new List<Stage> { stage };

        var tokenEmpty = CascadeReplaceVersion.Compute(stages, [], stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        stage.ApplyResolvedEntry("T2-S1", first, _clock, ResolutionProvenance.Unverified());
        var tokenFirst = CascadeReplaceVersion.Compute(stages, [], stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        stage.ApplyResolvedEntry("T2-S1", second, _clock, ResolutionProvenance.Unverified());
        var tokenSecond = CascadeReplaceVersion.Compute(stages, [], stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());

        tokenEmpty.Should().NotBe(tokenFirst);
        tokenFirst.Should().NotBe(tokenSecond);
    }

    [Fact]
    public void Compute_differs_when_third_place_slot_occupancy_changes()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 8, 4, true);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 8);
        var first = competition.Entries[0].Id;
        var second = competition.Entries[1].Id;
        stage.ApplyResolvedEntry("PF-S1", first, _clock, ResolutionProvenance.Unverified());

        var stages = new List<Stage> { stage };
        var tokenBefore = CascadeReplaceVersion.Compute(stages, [], stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        stage.ApplyResolvedEntry("PF-S1", second, _clock, ResolutionProvenance.Unverified());
        var tokenAfter = CascadeReplaceVersion.Compute(stages, [], stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());

        tokenBefore.Should().NotBe(tokenAfter);
    }

    [Fact]
    public void Compute_differs_when_shootout_flips_on_cup_tree_match()
    {
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureCupTree(_clock, 2, 2, false);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 2);
        var home = stage.FindSlot("S1")!.EntryId!;
        var away = stage.FindSlot("S2")!.EntryId!;
        var match = Match.Create(competition.Id, stage.Id, home, away, _clock);
        match.Start(_clock);
        match.Finish(
            new MatchResult(
                ResultType.Played,
                new Score(1, 1),
                true,
                new PenaltyShootoutScore(5, 4)),
            _clock);

        var stages = new List<Stage> { stage };
        var before = CascadeReplaceVersion.Compute(stages, [match], stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        match.CorrectMatchResult(
            new MatchResult(
                ResultType.Played,
                new Score(1, 1),
                true,
                new PenaltyShootoutScore(4, 5)),
            _clock);
        var after = CascadeReplaceVersion.Compute(stages, [match], stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());

        before.Should().NotBe(after);
    }
}

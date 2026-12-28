// -----------------------------------------------------------------------
// <copyright file="StructureViewProgressionPathCountTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Reads;

public sealed class StructureViewProgressionPathCountTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 30, 16, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(3, ProgressionOutcome.Winner, false, 1)]
    [InlineData(3, ProgressionOutcome.Loser, false, 1)]
    [InlineData(2, ProgressionOutcome.Loser, false, 2)]
    [InlineData(1, ProgressionOutcome.Loser, false, 4)]
    [InlineData(3, ProgressionOutcome.Winner, true, 1)]
    [InlineData(1, ProgressionOutcome.Loser, true, 4)]
    public void Assemble_counts_only_the_paths_of_the_intent_round(
        int cupTreeRoundNumber,
        ProgressionOutcome outcome,
        bool thirdPlace,
        int expected)
    {
        var competition = CreateCompetition.Execute("Path count", _clock);
        var cup = Stage.Create(competition.Id, new StageName("Cup"), SampleRegulations.Standard(), _clock);
        var peer = Stage.Create(competition.Id, new StageName("Peer"), SampleRegulations.Standard(), _clock);
        competition.AddStage(cup.Id, _clock);
        competition.AddStage(peer.Id, _clock);
        CompetitionInboundFeeds.MaterializeCupTree(cup, CupShape.Create(4, 3, thirdPlace), _clock, [cup, peer]);
        var round = cup.Rounds.Single(r => r.CupTreeRoundNumber == cupTreeRoundNumber);

        ReplaceStageProgressionRules.Execute(
            cup,
            [new ProgressionIntentSpec(null, 1, round.Id, outcome, peer.Id)],
            _clock,
            CompetitionInboundFeeds.CompetitionOwning(_clock, cup, peer),
            [cup, peer],
            new[] { cup, peer }.DrawsByStage());

        var view = StructureViewAssembler.Assemble(
            competition,
            [cup, peer],
            new[] { cup, peer }.DrawsByStage(),
            new Dictionary<StageId, StageStandingPenalties>());

        var intent = view.Stages.Single(s => s.StageId == cup.Id.Value).ProgressionIntents!.Single();
        intent.ExpandedPathCount.Should().Be(expected);
        view.Stages.Single(stage => stage.StageId == peer.Id.Value).InboundPopulationCount.Should().Be(expected);
    }
}

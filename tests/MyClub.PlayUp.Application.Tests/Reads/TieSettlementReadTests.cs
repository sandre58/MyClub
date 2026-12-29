// -----------------------------------------------------------------------
// <copyright file="TieSettlementReadTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Tests.Pipeline;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;
using MyClub.PlayUp.TestKit;
using Xunit;
using DomainMatch = MyClub.PlayUp.Domain.Matches.Match;

namespace MyClub.PlayUp.Application.Tests.Reads;

public sealed class TieSettlementReadTests
{
    private static readonly TieFormat ShootoutCup = new(
        TieFormat.SingleLeg,
        aggregateScoring: false,
        extraTimeRule: new ExtraTimeRule(),
        penaltyShootoutRule: new PenaltyShootoutRule());

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Detail_of_a_single_leg_tie_offers_extra_time_and_a_shootout_on_a_draw()
    {
        var cup = CreateCup(ShootoutCup);

        var detail = MatchReadAssembler.AssembleDetail(cup.Matches[0], cup.Competition, cup.Stage, null, cup.Matches);

        detail.ResultEntry.Should().Be(
            new MatchResultEntryOptionsDto(true, true, new MatchShootoutConditionDto(0, null)));
        detail.CanCorrectResult.Should().BeFalse("the match is not finished");
    }

    [Fact]
    public void Detail_of_a_two_leg_tie_offers_nothing_on_the_first_leg_and_the_aggregate_on_the_second()
    {
        var cup = CreateCup(new TieFormat(
            TieFormat.TwoLegs,
            aggregateScoring: true,
            penaltyShootoutRule: new PenaltyShootoutRule()));
        Finish(cup.Matches[0], 2, 0);

        var first = MatchReadAssembler.AssembleDetail(cup.Matches[0], cup.Competition, cup.Stage, null, cup.Matches);
        var second = MatchReadAssembler.AssembleDetail(cup.Matches[1], cup.Competition, cup.Stage, null, cup.Matches);

        first.ResultEntry.Should().BeNull();
        first.CanCorrectResult.Should().BeTrue();
        second.ResultEntry!.ShootoutWhen.Should().Be(new MatchShootoutConditionDto(2, null));
    }

    [Fact]
    public void Attention_reports_a_drawn_tie_that_has_no_progression()
    {
        var cup = CreateCup(ShootoutCup);
        Finish(cup.Matches[0], 1, 1);

        var item = Attention(cup).Should().ContainSingle(i => i.Source == "TieUndecided").Subject;

        item.TargetType.Should().Be("Match");
        item.TargetId.Should().Be(cup.Matches[0].Id.Value.ToString());
        item.Severity.Should().Be("Blocking");
    }

    [Fact]
    public void Attention_drops_the_tie_once_a_correction_settles_it()
    {
        var cup = CreateCup(ShootoutCup);
        Finish(cup.Matches[0], 1, 1);

        cup.Matches[0].CorrectMatchResult(
            new MatchResult(
                ResultType.Played,
                new Score(1, 1),
                extraTimePlayed: true,
                penaltyShootoutScore: new PenaltyShootoutScore(5, 4)),
            _clock);

        Attention(cup).Should().NotContain(i => i.Source == "TieUndecided");
    }

    [Fact]
    public void Attention_ignores_a_tie_that_both_sides_forfeited()
    {
        var cup = CreateCup(ShootoutCup);
        cup.Matches[0].Start(_clock);
        cup.Matches[0].Finish(new MatchResult(ResultType.Forfeit, new Score(0, 0)), _clock);

        Attention(cup).Should().NotContain(i => i.Source == "TieUndecided");
    }

    [Fact]
    public void An_undecided_tie_does_not_hold_back_completion()
    {
        var cup = CreateCup(ShootoutCup);
        Finish(cup.Matches[0], 1, 1);

        var completion = CompletionAnalyzer.Analyze(
            cup.Competition,
            [cup.Stage],
            new Dictionary<StageId, StageDraws>(),
            new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
            {
                [cup.Stage.Id] =
                [
                    .. cup.Matches.Select(m => new MatchSummaryRow(
                        m.Id, m.StageId, m.Status, m.HomeEntryId, m.AwayEntryId, m.Result))
                ]
            },
            new Dictionary<StageId, StageStandingPenalties>());

        completion.CanCompleteNormally.Should().BeFalse();
        completion.Reasons.Should().Contain(reason => reason.Code == CompletionAnalyzer.ReasonTieUndecided);
    }

    private static IReadOnlyList<NeedsAttentionItemDto> Attention(CupSetup cup) =>
        NeedsAttentionAssembler.Assemble(
            cup.Competition,
            [cup.Stage],
            new Dictionary<StageId, StageDraws>(),
            new Dictionary<StageId, IReadOnlyList<DomainMatch>> { [cup.Stage.Id] = cup.Matches },
            new Dictionary<StageId, StageStandingPenalties>()).Items;

    private void Finish(DomainMatch match, int home, int away)
    {
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(home, away)), _clock);
    }

    private CupSetup CreateCup(TieFormat tieFormat)
    {
        var competition = Competition.Create(new CompetitionName("Cup"), SampleRegulations.Standard(), _clock);
        var stage = Stage.Create(competition.Id, new StageName("Final"), SampleRegulations.Standard(), _clock);
        competition.AddStage(stage.Id, _clock);
        stage.AddRound("Final", tieFormat, _clock);
        stage.AddSlot("A");
        stage.AddSlot("B");
        stage.ReplaceBracketPairs([new BracketPair("P1", "A", "B")]);
        var home = competition.AddEntry(TeamId.New(), "Home", _clock).Id;
        var away = competition.AddEntry(TeamId.New(), "Away", _clock).Id;
        var fixture = stage.AddFixture(stage.Rounds[0].Id, _clock, "A", "B", "P1");
        stage.AddResolvedPopulationEntry(home, _clock, ResolutionProvenance.Unverified());
        stage.AddResolvedPopulationEntry(away, _clock, ResolutionProvenance.Unverified());
        stage.AssignEntryToSlot("A", home, CompetitionInboundFeeds.For(stage, stage), _clock);
        stage.AssignEntryToSlot("B", away, CompetitionInboundFeeds.For(stage, stage), _clock);
        List<DomainMatch> matches = [DomainMatch.Create(competition.Id, stage.Id, home, away, _clock)];
        if (tieFormat.NumberOfLegs == TieFormat.TwoLegs)
        {
            matches.Add(DomainMatch.Create(competition.Id, stage.Id, away, home, _clock));
        }

        for (var leg = 0; leg < matches.Count; leg++)
        {
            stage.AttachMatch(fixture.Id, matches[leg].Id, leg + 1, _clock);
        }

        stage.Prepare(_clock);
        StartStageTestSupport.ExecuteForLoadedMatches(stage, _clock, matches);
        competition.Prepare(_clock);
        competition.Start(_clock);
        return new CupSetup(competition, stage, matches);
    }

    private sealed record CupSetup(Competition Competition, Stage Stage, List<DomainMatch> Matches);
}

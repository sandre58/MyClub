// -----------------------------------------------------------------------
// <copyright file="CompleteStageUnfillableMatchTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;
using Match = MyClub.PlayUp.Domain.Matches.Match;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class CompleteStageUnfillableMatchTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 23, 20, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Double_forfeit_semi_final_cancels_the_final_and_third_place_matchesAsync()
    {
        var cup = await CreateCupAsync().ConfigureAwait(false);
        cup.WithdrawBothSidesOf("P1");
        await cup.PlayAndProgressAsync("P2").ConfigureAwait(false);

        await cup.Executor.CompleteStageAsync(cup.Stage.Id);

        cup.Stage.Status.Should().Be(StageStatus.Completed);
        cup.MatchOf("T2-P1").Status.Should().Be(MatchStatus.Cancelled);
        cup.MatchOf("PF-P1").Status.Should().Be(MatchStatus.Cancelled);
        cup.MatchOf("P1").Status.Should().Be(MatchStatus.Finished);
    }

    [Fact]
    public async Task Two_double_forfeits_cancel_matches_with_both_sides_unknownAsync()
    {
        var cup = await CreateCupAsync().ConfigureAwait(false);
        cup.WithdrawBothSidesOf("P1");
        cup.WithdrawBothSidesOf("P2");

        await cup.Executor.CompleteStageAsync(cup.Stage.Id);

        cup.MatchOf("T2-P1").Status.Should().Be(MatchStatus.Cancelled);
        cup.MatchOf("PF-P1").Status.Should().Be(MatchStatus.Cancelled);
    }

    [Fact]
    public async Task A_cancelled_confrontation_cancels_the_next_one_in_turnAsync()
    {
        var cup = await CreateCupAsync(confrontations: 4, rounds: 3, thirdPlace: false).ConfigureAwait(false);
        cup.WithdrawBothSidesOf("P1");
        await cup.PlayAndProgressAsync("P2").ConfigureAwait(false);
        await cup.PlayAndProgressAsync("P3").ConfigureAwait(false);
        await cup.PlayAndProgressAsync("P4").ConfigureAwait(false);
        await cup.PlayAndProgressAsync("T2-P2").ConfigureAwait(false);

        await cup.Executor.CompleteStageAsync(cup.Stage.Id);

        cup.MatchOf("T2-P1").Status.Should().Be(MatchStatus.Cancelled);
        cup.MatchOf("T3-P1").Status.Should().Be(MatchStatus.Cancelled);
    }

    [Fact]
    public async Task One_forfeit_on_each_leg_cancels_every_leg_of_the_next_matchesAsync()
    {
        var cup = await CreateCupAsync(legs: 2).ConfigureAwait(false);
        var legs = cup.LegsOf("P1");
        legs[0].Finish(new MatchResult(ResultType.Forfeit, new Score(0, 3)), _clock);
        legs[1].Finish(new MatchResult(ResultType.Forfeit, new Score(0, 3)), _clock);
        foreach (var leg in cup.LegsOf("P2"))
        {
            leg.Finish(new MatchResult(ResultType.Played, new Score(leg == cup.LegsOf("P2")[0] ? 2 : 0, 0)), _clock);
        }

        await cup.ProgressAsync("P2").ConfigureAwait(false);

        await cup.Executor.CompleteStageAsync(cup.Stage.Id);

        cup.LegsOf("T2-P1").Concat(cup.LegsOf("PF-P1")).Should()
            .HaveCount(4)
            .And.OnlyContain(match => match.Status == MatchStatus.Cancelled);
    }

    [Fact]
    public async Task A_progression_left_to_apply_still_blocks_completionAsync()
    {
        var cup = await CreateCupAsync().ConfigureAwait(false);
        cup.WithdrawBothSidesOf("P1");
        cup.MatchOf("P2").Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);

        await AssertBlockedAsync(cup).ConfigureAwait(false);
    }

    [Fact]
    public async Task A_level_tie_without_decider_still_blocks_completionAsync()
    {
        var cup = await CreateCupAsync().ConfigureAwait(false);
        cup.MatchOf("P1").Finish(new MatchResult(ResultType.Played, new Score(1, 1)), _clock);
        await cup.PlayAndProgressAsync("P2").ConfigureAwait(false);

        await AssertBlockedAsync(cup).ConfigureAwait(false);
    }

    [Theory]
    [InlineData(StageStatus.Running)]
    [InlineData(StageStatus.Completed)]
    public void A_double_forfeit_in_another_phase_cancels_the_waiting_match(StageStatus sourceStatus)
    {
        var scenario = CreateTwoPhaseCup(new MatchResult(ResultType.Forfeit, new Score(0, 0)), sourceStatus);

        CompleteStage.Execute(
            scenario.Destination,
            [scenario.Opening, scenario.Waiting],
            _clock,
            [scenario.Source, scenario.Destination],
            [scenario.Played]);

        scenario.Waiting.Status.Should().Be(MatchStatus.Cancelled);
        scenario.Destination.Status.Should().Be(StageStatus.Completed);
    }

    [Fact]
    public void A_decided_tie_of_a_completed_phase_still_blocks_until_progression_is_applied()
    {
        var scenario = CreateTwoPhaseCup(
            new MatchResult(ResultType.Played, new Score(2, 0)),
            StageStatus.Completed);

        AssertBlocked(scenario, [scenario.Played]);
    }

    [Fact]
    public void A_forfeit_that_leaves_a_winner_still_blocks_until_progression_is_applied()
    {
        var scenario = CreateTwoPhaseCup(
            new MatchResult(ResultType.Forfeit, new Score(3, 0)),
            StageStatus.Completed);

        AssertBlocked(scenario, [scenario.Played]);
    }

    [Fact]
    public void A_two_leg_tie_with_a_forfeit_and_a_leg_left_to_play_still_blocks()
    {
        var scenario = CreateTwoPhaseCup(
            new MatchResult(ResultType.Forfeit, new Score(0, 0)),
            StageStatus.Running,
            legs: 2);

        AssertBlocked(scenario, [scenario.Played, scenario.ReturnLeg!]);
    }

    [Fact]
    public void A_confrontation_cancelled_in_another_phase_cancels_the_waiting_match()
    {
        var scenario = CreateTwoPhaseCup(null, StageStatus.Completed);

        CompleteStage.Execute(
            scenario.Destination,
            [scenario.Opening, scenario.Waiting],
            _clock,
            [scenario.Source, scenario.Destination],
            [scenario.Played]);

        scenario.Waiting.Status.Should().Be(MatchStatus.Cancelled);
    }

    [Fact]
    public void A_place_fed_by_qualification_is_never_considered_lost()
    {
        var situation = TestCompetition.Create("Qualification fed", _clock).WithTeams("A", "B", "C", "D", "E");
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        var league = situation.AddBareStage("League");
        league.AddMatchday(1, _clock);
        var final = situation.AddKnockoutStage("Final", "R1", ["E-A", "E-B"], seedBracketPairs: false);
        var opening = AddOpeningMatch(situation, final, entries[0], entries[1]);
        var lastRound = AddLastRound(final);
        var semi = situation.AddKnockoutStage("SF", "R1", ["SF-A", "SF-B"], seedBracketPairs: false);
        semi.ReplaceBracketPairs([new BracketPair("P1", "SF-A", "SF-B")]);
        var semiFixture = semi.AddFixture(semi.Rounds[0].Id, _clock, "SF-A", "SF-B", "P1");
        var lost = Match.Create(situation.Competition.Id, semi.Id, entries[3], entries[4], _clock);
        semi.AttachMatch(semiFixture.Id, lost.Id, 1, _clock);
        lost.Finish(new MatchResult(ResultType.Forfeit, new Score(0, 0)), _clock);
        situation.WithProgressionPaths(
            semi,
            new ProgressionPathSpec("P1", ProgressionOutcome.Winner, final.Id, "F-A"));
        situation.WithQualificationIntents(
            league,
            new QualificationIntentSpec(
                Guid.NewGuid(), 1, QualificationIntentSourceKind.Overall, 1, 1, final.Id.Value, DestinationSlotKeys: ["F-A"]));
        var fixture = final.AddFixture(lastRound.Id, _clock, "F-A", "F-B");
        var waiting = Match.Create(situation.Competition.Id, final.Id, null, entries[2], _clock);
        final.AttachMatch(fixture.Id, waiting.Id, 1, _clock);
        final.ApplyResolvedEntry("F-B", entries[2], _clock, ResolutionProvenance.Unverified());
        final.Prepare(_clock);
        final.Start(_clock, MaterializedParticipantSnapshots.FromMatches([opening]));

        var act = () => CompleteStage.Execute(final, [opening, waiting], _clock, [league, semi, final], [lost]);

        act.Should().Throw<ApplicationFailureException>();
        waiting.Status.Should().Be(MatchStatus.Scheduled);
    }

    [Fact]
    public async Task Lifecycle_read_allows_completion_when_only_unfillable_matches_are_openAsync()
    {
        var cup = await CreateCupAsync().ConfigureAwait(false);
        cup.WithdrawBothSidesOf("P1");
        await cup.PlayAndProgressAsync("P2").ConfigureAwait(false);

        var lifecycle = StructureStageLifecycleAssembler.Assemble(
            new StructureStageLifecycleInput(
                cup.Competition,
                cup.Stage,
                [cup.Stage],
                new[] { cup.Stage }.DrawsByStage(),
                null,
                StageStartReadinessGuard.ToSummaryRows(cup.Matches),
                StructureFormatKind.Cup,
                false,
                false,
                false,
                true,
                4,
                4,
                4,
                null,
                null,
                new Dictionary<StageId, StageStandingPenalties>()));

        lifecycle.Transition.Code.Should().Be(OverviewAssembler.ActionCompleteStage);
        lifecycle.Transition.Enabled.Should().BeTrue();
        lifecycle.MatchProgress!.CanComplete.Should().BeTrue();
        lifecycle.MatchProgress.Open.Should().Be(2);
    }

    private static async Task AssertBlockedAsync(Cup cup)
    {
        var act = async () => await cup.Executor.CompleteStageAsync(cup.Stage.Id);

        (await act.Should().ThrowAsync<ApplicationFailureException>())
            .Which.Code.Should().Be(ApplicationErrorCodes.StageCompletionBlocked);
        cup.Stage.Status.Should().Be(StageStatus.Running);
        cup.Matches.Should().NotContain(match => match.Status == MatchStatus.Cancelled);
    }

    private void AssertBlocked(TwoPhaseCup scenario, IReadOnlyList<Match> sourceMatches)
    {
        var act = () => CompleteStage.Execute(
            scenario.Destination,
            [scenario.Opening, scenario.Waiting],
            _clock,
            [scenario.Source, scenario.Destination],
            sourceMatches);

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.StageCompletionBlocked);
        scenario.Waiting.Status.Should().Be(MatchStatus.Scheduled);
        scenario.Destination.Status.Should().Be(StageStatus.Running);
    }

    // A null result cancels the source match.
    private TwoPhaseCup CreateTwoPhaseCup(MatchResult? sourceResult, StageStatus sourceStatus, int legs = 1)
    {
        var situation = TestCompetition.Create("Two phases", _clock).WithTeams("Home", "Away", "Waiting", "D", "E");
        var entries = situation.Competition.Entries.Select(entry => entry.Id).ToArray();
        var source = situation.AddKnockoutStage("SF", "R1", ["SF-A", "SF-B"], seedBracketPairs: false);
        var destination = situation.AddKnockoutStage("Final", "R1", ["E-A", "E-B"], seedBracketPairs: false);
        var opening = AddOpeningMatch(situation, destination, entries[3], entries[4]);
        var lastRound = AddLastRound(destination);

        source.ReplaceBracketPairs([new BracketPair("P1", "SF-A", "SF-B")]);
        source.ApplyResolvedEntry("SF-A", entries[0], _clock, ResolutionProvenance.Unverified());
        source.ApplyResolvedEntry("SF-B", entries[1], _clock, ResolutionProvenance.Unverified());
        var sourceFixture = source.AddFixture(source.Rounds[0].Id, _clock, "SF-A", "SF-B", "P1");
        var played = Match.Create(situation.Competition.Id, source.Id, entries[0], entries[1], _clock);
        source.AttachMatch(sourceFixture.Id, played.Id, 1, _clock);
        if (sourceResult is null)
        {
            played.Cancel(_clock);
        }
        else
        {
            played.Finish(sourceResult, _clock);
        }

        Match? returnLeg = null;
        if (legs == 2)
        {
            source.ReplaceRoundTieFormat(source.Rounds[0].Id, new TieFormat(legs, true), _clock);
            returnLeg = Match.Create(situation.Competition.Id, source.Id, entries[1], entries[0], _clock);
            source.AttachMatch(sourceFixture.Id, returnLeg.Id, 2, _clock);
        }

        situation.WithProgressionPaths(
            source,
            new ProgressionPathSpec("P1", ProgressionOutcome.Winner, destination.Id, "F-A"));

        destination.ApplyResolvedEntry("F-B", entries[2], _clock, ResolutionProvenance.Unverified());
        var fixture = destination.AddFixture(lastRound.Id, _clock, "F-A", "F-B");
        var waiting = Match.Create(situation.Competition.Id, destination.Id, null, entries[2], _clock);
        destination.AttachMatch(fixture.Id, waiting.Id, 1, _clock);

        source.Prepare(_clock);
        source.Start(
            _clock,
            MaterializedParticipantSnapshots.FromMatches(returnLeg is null ? [played] : [played, returnLeg]));
        if (sourceStatus == StageStatus.Completed)
        {
            source.Complete(_clock);
        }

        destination.Prepare(_clock);
        destination.Start(_clock, MaterializedParticipantSnapshots.FromMatches([opening]));
        return new TwoPhaseCup(source, destination, opening, played, waiting, returnLeg);
    }

    // A later round can only be open in a running phase once the opening one is complete.
    private Match AddOpeningMatch(TestCompetition situation, Stage stage, EntryId home, EntryId away)
    {
        stage.ApplyResolvedEntry("E-A", home, _clock, ResolutionProvenance.Unverified());
        stage.ApplyResolvedEntry("E-B", away, _clock, ResolutionProvenance.Unverified());
        var fixture = stage.AddFixture(stage.Rounds[0].Id, _clock, "E-A", "E-B");
        var match = Match.Create(situation.Competition.Id, stage.Id, home, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        return match;
    }

    private Round AddLastRound(Stage stage)
    {
        var round = stage.AddRound("R2", _clock);
        stage.AddSlot("F-A");
        stage.AddSlot("F-B");
        return round;
    }

    private async Task<Cup> CreateCupAsync(int confrontations = 2, int rounds = 2, bool thirdPlace = true, int legs = 1)
    {
        var competition = CreateCompetition.Execute("Unfillable", _clock);
        var ids = Enumerable.Range(0, confrontations * 2)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        var stage = ConfigureStructure
            .Execute(competition, null, StructureIntent.CupTree(confrontations, rounds, thirdPlace), _clock, [], TestStageDraws.Empty)
            .Stage;
        if (legs != 1)
        {
            foreach (var round in stage.Rounds)
            {
                stage.ReplaceRoundTieFormat(round.Id, new TieFormat(legs, true), _clock);
            }
        }

        stage.ReplaceManualEntries(ids, _clock);
        for (var index = 0; index < ids.Length; index++)
        {
            stage.AssignEntryToSlot($"S{index + 1}", ids[index], CompetitionInboundFeeds.For(stage, stage), _clock);
        }

        stage.Prepare(_clock);
        var cup = new Cup(competition, stage, _clock);
        await cup.Executor.MaterializeCupFromOccupiedSlotsAsync(stage.Id, null, true);
        for (var round = 2; round <= rounds; round++)
        {
            var keys = stage.BracketPairs
                .Where(pair => pair.RoundNumber == round || (thirdPlace && round == rounds && pair.IsThirdPlace))
                .Select(pair => pair.PairKey)
                .ToArray();
            await cup.Executor.MaterializeCupFromOccupiedSlotsAsync(stage.Id, keys);
        }

        competition.Prepare(_clock);
        competition.Start(_clock);
        stage.Start(_clock, MaterializedParticipantSnapshots.FromMatches(cup.Matches));
        cup.Persisted();
        return cup;
    }

    private sealed record TwoPhaseCup(
        Stage Source,
        Stage Destination,
        Match Opening,
        Match Played,
        Match Waiting,
        Match? ReturnLeg);

    private sealed class Cup
    {
        private readonly FakeClock _clock;

        public Cup(Competition competition, Stage stage, FakeClock clock)
        {
            _clock = clock;
            Competition = competition;
            Stage = stage;

            var stages = new Mock<IStageRepository>().WithDraws();
            var matches = new Mock<IMatchRepository>();
            var competitions = new Mock<ICompetitionRepository>();
            var unitOfWork = new Mock<IUnitOfWork>();

            stages.Setup(r => r.GetCompetitionIdReadOnlyAsync(stage.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(competition.Id);
            stages.Setup(r => r.GetByIdForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(stage);
            stages.Setup(r => r.GetByIdsForUpdateAsync(It.IsAny<IReadOnlyList<StageId>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync([stage]);
            stages.Setup(r => r.GetStandingPenaltiesReadOnlyAsync(It.IsAny<IReadOnlyCollection<StageId>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new Dictionary<StageId, StageStandingPenalties>());
            competitions.Setup(r => r.GetByIdForUpdateAsync(competition.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(competition);
            matches.Setup(r => r.Add(It.IsAny<Match>())).Callback((Match match) => Matches.Add(match));
            matches.Setup(r => r.ListByStageForUpdateAsync(stage.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => [.. Matches]);
            matches.Setup(r => r.ListSummaryRowsByStageIdsReadOnlyAsync(It.IsAny<IReadOnlyList<StageId>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
                {
                    [stage.Id] = StageStartReadinessGuard.ToSummaryRows(Matches)
                });
            unitOfWork.Setup(u => u.ExecuteExclusiveAsync(competition.Id, It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
                .Returns((CompetitionId _, Func<CancellationToken, Task> write, CancellationToken token) => write(token));

            Executor = new UseCaseExecutor(
                stages.Object,
                matches.Object,
                competitions.Object,
                unitOfWork.Object,
                clock,
                AlwaysExistingMedia.Instance,
                VersionSevenIdentityGenerator.Instance,
                new SystemRandomSource(),
                NullLogger<UseCaseExecutor>.Instance);
        }

        public Competition Competition { get; }

        public Stage Stage { get; }

        public List<Match> Matches { get; } = [];

        public UseCaseExecutor Executor { get; }

        public Match[] LegsOf(string pairKey) =>
        [
            .. FixtureOf(pairKey).Attachments
                .OrderBy(attachment => attachment.LegIndex)
                .Select(attachment => Matches.Single(match => match.Id.Equals(attachment.MatchId)))
        ];

        public Match MatchOf(string pairKey) => LegsOf(pairKey)[0];

        // Both teams of the confrontation withdraw, which leaves it without a winner.
        public void WithdrawBothSidesOf(string pairKey)
        {
            var match = MatchOf(pairKey);
            EntryId[] sides = [match.HomeEntryId!.Value, match.AwayEntryId!.Value];
            foreach (var side in sides)
            {
                WithdrawEntry.Execute(Competition, side, [Stage], Matches, _clock);
            }

            Persisted();
        }

        // Aggregates reloaded for the next operation carry no pending events.
        public void Persisted()
        {
            foreach (var match in Matches)
            {
                match.ClearDomainEvents();
            }
        }

        public async Task PlayAndProgressAsync(string pairKey)
        {
            MatchOf(pairKey).Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
            await ProgressAsync(pairKey).ConfigureAwait(false);
        }

        public Task ProgressAsync(string pairKey) =>
            Executor.ApplyProgressionOutcomeAsync(Stage.Id, FixtureOf(pairKey).Id);

        private Fixture FixtureOf(string pairKey) => Stage.FindFixtureByBracketPairKey(pairKey)!;
    }
}

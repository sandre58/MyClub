// -----------------------------------------------------------------------
// <copyright file="WithdrawalDeferredOpponentTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Pipeline;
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

namespace MyClub.PlayUp.Application.Tests.Competitions;

public sealed class WithdrawalDeferredOpponentTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Withdrawal_with_unknown_opponent_succeeds_and_forfeits_once_opponent_progressesAsync(bool batch)
    {
        var cup = await CreateCupAsync().ConfigureAwait(false);
        var finalist = await cup.PlayAndProgressAsync("P1").ConfigureAwait(false);

        if (batch)
        {
            WithdrawEntries.Execute(cup.Competition, [finalist], [cup.Stage], cup.Matches, _clock);
        }
        else
        {
            WithdrawEntry.Execute(cup.Competition, finalist, [cup.Stage], cup.Matches, _clock);
        }

        var final = cup.MatchOf("T2-P1");
        final.Status.Should().Be(MatchStatus.Scheduled);
        cup.Competition.GetEntry(finalist).Status.Should().Be(EntryStatus.Withdrawn);

        cup.Persisted();
        var opponent = await cup.PlayAndProgressAsync("P2").ConfigureAwait(false);

        AssertForfeit(final, finalist, opponent);
    }

    [Fact]
    public async Task Withdrawn_semi_final_loser_forfeits_the_third_place_matchAsync()
    {
        var cup = await CreateCupAsync().ConfigureAwait(false);
        var withdrawn = cup.MatchOf("P1").HomeEntryId!.Value;
        WithdrawEntry.Execute(cup.Competition, withdrawn, [cup.Stage], cup.Matches, _clock);
        cup.Persisted();

        await cup.ProgressAsync("P1").ConfigureAwait(false);
        var thirdPlace = cup.MatchOf("PF-P1");
        thirdPlace.Status.Should().Be(MatchStatus.Scheduled);
        cup.Persisted();
        await cup.PlayAndProgressAsync("P2").ConfigureAwait(false);

        var opponent = thirdPlace.HomeEntryId == withdrawn
            ? thirdPlace.AwayEntryId!.Value
            : thirdPlace.HomeEntryId!.Value;
        AssertForfeit(thirdPlace, withdrawn, opponent);
        cup.MatchOf("T2-P1").Status.Should().Be(MatchStatus.Scheduled);
    }

    [Fact]
    public async Task Both_withdrawn_finalists_get_a_nil_nil_forfeitAsync()
    {
        var cup = await CreateCupAsync().ConfigureAwait(false);
        var first = await cup.PlayAndProgressAsync("P1").ConfigureAwait(false);
        WithdrawEntry.Execute(cup.Competition, first, [cup.Stage], cup.Matches, _clock);
        var second = cup.MatchOf("P2").HomeEntryId!.Value;
        cup.MatchOf("P2").Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        WithdrawEntry.Execute(cup.Competition, second, [cup.Stage], cup.Matches, _clock);
        cup.Persisted();

        await cup.ProgressAsync("P2").ConfigureAwait(false);

        var final = cup.MatchOf("T2-P1");
        final.Result!.Type.Should().Be(ResultType.Forfeit);
        final.Result.Score.Should().Be(new Score(0, 0));
    }

    [Fact]
    public async Task Materialization_after_withdrawal_records_the_forfeitAsync()
    {
        var cup = await CreateCupAsync(materialize: false).ConfigureAwait(false);
        var withdrawn = cup.Stage.FindSlot("S1")!.EntryId!.Value;
        WithdrawEntry.Execute(cup.Competition, withdrawn, [cup.Stage], cup.Matches, _clock);

        await cup.Executor.MaterializeCupFromOccupiedSlotsAsync(cup.Stage.Id, null, true);

        var semi = cup.Matches.Single(match => match.Involves(withdrawn));
        semi.Status.Should().Be(MatchStatus.Finished);
        semi.Result!.Type.Should().Be(ResultType.Forfeit);
        cup.Matches.Where(match => match != semi).Should().OnlyContain(match => match.Status == MatchStatus.Scheduled);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Manual_placement_against_a_withdrawn_entry_records_the_forfeit_on_every_legAsync(int legs)
    {
        var cup = await CreateCupAsync(started: false, legs: legs).ConfigureAwait(false);
        var withdrawn = cup.Stage.FindSlot("S1")!.EntryId!.Value;
        var opponent = cup.Stage.FindSlot("S2")!.EntryId!.Value;

        // An entry-round side left to be determined: the case is emptied and the legs follow.
        DeferredMatchParticipantFill.ClearSlot(cup.Stage, "S2", cup.Matches, _clock);
        cup.Stage.ClearSlotAssignment("S2", _clock, MaterializedParticipantSnapshots.FromMatches(cup.Matches));
        WithdrawEntry.Execute(cup.Competition, withdrawn, [cup.Stage], cup.Matches, _clock);
        cup.Persisted();

        await cup.Executor.AssignEntryToSlotAsync(cup.Stage.Id, "S2", opponent, null);

        var tie = cup.Matches.Where(match => match.Involves(withdrawn)).ToArray();
        tie.Should().HaveCount(legs);
        foreach (var leg in tie)
        {
            AssertForfeit(leg, withdrawn, opponent);
        }
    }

    [Fact]
    public async Task Cascade_replacement_of_the_opponent_records_the_forfeit_againAsync()
    {
        var cup = await CreateCupAsync().ConfigureAwait(false);
        var finalist = await cup.PlayAndProgressAsync("P1").ConfigureAwait(false);
        WithdrawEntry.Execute(cup.Competition, finalist, [cup.Stage], cup.Matches, _clock);
        cup.Persisted();
        var firstOpponent = await cup.PlayAndProgressAsync("P2").ConfigureAwait(false);
        var semi = cup.MatchOf("P2");
        semi.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 1)), _clock);
        var newOpponent = semi.AwayEntryId!.Value;
        cup.Persisted();
        var final = cup.MatchOf("T2-P1");
        var slotKey = final.HomeEntryId == firstOpponent
            ? cup.FixtureOf("T2-P1").SlotAKey
            : cup.FixtureOf("T2-P1").SlotBKey;

        await cup.Executor.ConfirmCascadeReplaceAsync(
            cup.Stage.Id,
            new CascadeReplaceTarget(StructureResolutionOccupantTarget.Slot, firstOpponent.Value, slotKey, null),
            CascadeReplaceVersion.Compute(
                [cup.Stage],
                cup.Matches,
                new[] { cup.Stage }.DrawsByStage(),
                new Dictionary<StageId, StageStandingPenalties>()));

        AssertForfeit(final, finalist, newOpponent);
    }

    [Fact]
    public async Task Draw_apply_against_a_withdrawn_entry_records_the_forfeitAsync()
    {
        var competition = CreateCompetition.Execute("Deferred draw", _clock);
        var withdrawn = AddEntry.Execute(competition, "Home", _clock).Id;
        var opponent = AddEntry.Execute(competition, "Away", _clock).Id;
        var stage = Stage.Create(competition.Id, new StageName("Final"), competition.Regulation, _clock);
        competition.AddStage(stage.Id, _clock);
        var round = stage.AddRound("R1", new TieFormat(TieFormat.SingleLeg, false), _clock);
        stage.AddSlot("A");
        stage.AddSlot("B");
        stage.ReplaceManualEntries([withdrawn, opponent], _clock);
        stage.ApplyResolvedEntry("A", withdrawn, _clock, ResolutionProvenance.Unverified());
        var fixture = stage.AddFixture(round.Id, _clock, "A", "B");
        var match = Match.Create(competition.Id, stage.Id, withdrawn, null, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        var draw = stage.CreateDraw(DrawResolutionKind.Slot, _clock);
        stage.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot([opponent]));
        stage.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedSlots([new SlotDrawPlacement(opponent, "B")]),
            _clock);
        stage.PublishDraw(draw.Id, _clock);
        competition.Prepare(_clock);
        competition.Start(_clock);
        var cup = new Cup(competition, stage, _clock);
        cup.Matches.Add(match);
        WithdrawEntry.Execute(competition, withdrawn, [stage], cup.Matches, _clock);
        cup.Persisted();

        await cup.Executor.ApplyDrawAsync(stage.Id, draw.Id);

        AssertForfeit(match, withdrawn, opponent);
    }

    [Fact]
    public async Task An_already_placed_match_is_left_as_it_isAsync()
    {
        var cup = await CreateCupAsync().ConfigureAwait(false);
        var withdrawn = cup.MatchOf("P1").HomeEntryId!.Value;
        cup.Competition.WithdrawEntry(withdrawn, _clock);

        await cup.PlayAndProgressAsync("P2").ConfigureAwait(false);

        cup.MatchOf("P1").Status.Should().Be(MatchStatus.Scheduled);
    }

    private static void AssertForfeit(Match match, EntryId withdrawn, EntryId opponent)
    {
        match.Status.Should().Be(MatchStatus.Finished);
        match.Result!.Type.Should().Be(ResultType.Forfeit);
        match.Result.Score.Should().Be(match.HomeEntryId == withdrawn ? new Score(0, 3) : new Score(3, 0));
        match.Involves(opponent).Should().BeTrue();
    }

    /// <summary>
    /// Four-team cup with a final and a third-place match, driven through the executor.
    /// </summary>
    private async Task<Cup> CreateCupAsync(bool materialize = true, bool started = true, int legs = 1)
    {
        var competition = CreateCompetition.Execute("Deferred opponent", _clock);
        var ids = Enumerable.Range(0, 4)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        var stage = ConfigureStructure
            .Execute(competition, null, StructureIntent.CupTree(2, 2, true), _clock, [], TestStageDraws.Empty)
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
        if (materialize)
        {
            await cup.Executor.MaterializeCupFromOccupiedSlotsAsync(stage.Id, null, true);
            await cup.Executor.MaterializeCupFromOccupiedSlotsAsync(stage.Id, ["T2-P1", "PF-P1"]);
        }

        competition.Prepare(_clock);
        competition.Start(_clock);
        if (started)
        {
            stage.Start(_clock, MaterializedParticipantSnapshots.FromMatches(cup.Matches));
        }

        cup.Persisted();
        return cup;
    }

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
            matches.Setup(r => r.ListByStageIdsForUpdateAsync(It.IsAny<IReadOnlyList<StageId>>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => new Dictionary<StageId, IReadOnlyList<Match>> { [stage.Id] = [.. Matches] });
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

        public Fixture FixtureOf(string pairKey) => Stage.FindFixtureByBracketPairKey(pairKey)!;

        public Match MatchOf(string pairKey) =>
            Matches.Single(match => match.Id.Equals(FixtureOf(pairKey).Attachments[0].MatchId));

        // Aggregates reloaded for the next operation carry no pending events.
        public void Persisted()
        {
            foreach (var match in Matches)
            {
                match.ClearDomainEvents();
            }
        }

        public async Task<EntryId> PlayAndProgressAsync(string pairKey)
        {
            var match = MatchOf(pairKey);
            match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
            await ProgressAsync(pairKey).ConfigureAwait(false);
            return match.HomeEntryId!.Value;
        }

        public Task ProgressAsync(string pairKey) =>
            Executor.ApplyProgressionOutcomeAsync(Stage.Id, FixtureOf(pairKey).Id);
    }
}

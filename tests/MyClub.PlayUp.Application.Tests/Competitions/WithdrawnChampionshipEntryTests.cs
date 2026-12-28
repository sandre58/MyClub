// -----------------------------------------------------------------------
// <copyright file="WithdrawnChampionshipEntryTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;
using Match = MyClub.PlayUp.Domain.Matches.Match;

namespace MyClub.PlayUp.Application.Tests.Competitions;

/// <summary>
/// A withdrawn entry composed in a Championship phase keeps its place and loses its matches by forfeit.
/// </summary>
public sealed class WithdrawnChampionshipEntryTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 23, 18, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(MatchGenerationFormat.SingleRoundRobin, 6, 3)]
    [InlineData(MatchGenerationFormat.DoubleRoundRobin, 12, 6)]
    public void Phase_generates_and_starts_after_a_withdrawal(
        MatchGenerationFormat format,
        int matchCount,
        int forfeitCount)
    {
        var (competition, stage) = CreateRunningChampionship(format);
        var withdrawn = competition.Entries[0].Id;
        WithdrawEntry.Execute(competition, withdrawn, [stage], [], _clock);

        var read = MaterializeRead(competition, stage);
        var matches = Materialize(competition, stage);

        read.CommandEnabled.Should().BeTrue();
        read.DeterminedCount.Should().Be(matchCount);
        matches.Should().HaveCount(matchCount);
        var forfeited = matches.Where(match => match.Involves(withdrawn)).ToArray();
        forfeited.Should().HaveCount(forfeitCount).And.OnlyContain(match => match.Status == MatchStatus.Finished);
        forfeited.Should().OnlyContain(match => match.Result!.Type == ResultType.Forfeit);
        matches.Except(forfeited).Should().OnlyContain(match => match.Status == MatchStatus.Scheduled);
        DisabledStartReason(competition, stage, matches).Should().BeNull();
    }

    [Fact]
    public void Phase_starts_after_a_withdrawal_following_generation()
    {
        var (competition, stage) = CreateRunningChampionship();
        var matches = Materialize(competition, stage);

        WithdrawEntry.Execute(competition, competition.Entries[0].Id, [stage], matches, _clock);

        DisabledStartReason(competition, stage, matches).Should().BeNull();
        PhaseRosterPresentationClassifier.Classify(
                competition,
                stage,
                stage.DrawsOf(),
                [stage],
                new Dictionary<StageId, StageStandingPenalties>())
            .Should().Be(PhaseRosterPresentationKind.Complete);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void Phase_starts_and_two_withdrawn_entries_draw_a_nil_nil_forfeit(int withdrawnCount)
    {
        var (competition, stage) = CreateRunningChampionship();
        var withdrawn = competition.Entries.Take(withdrawnCount).Select(entry => entry.Id).ToArray();
        foreach (var entryId in withdrawn)
        {
            WithdrawEntry.Execute(competition, entryId, [stage], [], _clock);
        }

        var matches = Materialize(competition, stage);

        var between = matches.Single(match => match.Involves(withdrawn[0]) && match.Involves(withdrawn[1]));
        between.Result!.Type.Should().Be(ResultType.Forfeit);
        between.Result.Score.Should().Be(new Score(0, 0));
        DisabledStartReason(competition, stage, matches).Should().BeNull();
    }

    [Fact]
    public void Qualification_fed_phase_generates_and_starts_after_a_withdrawal()
    {
        var competition = CreateCompetition.Execute("Withdrawal-Qual", _clock);
        foreach (var index in Enumerable.Range(0, 4))
        {
            AddEntry.Execute(competition, $"T{index}", _clock);
        }

        var league = AddCompetitionStage.Execute(competition, StructureIntent.Groups(2, 2), _clock, []);
        var final = AddCompetitionStage.Execute(competition, StructureIntent.Championship("Final"), _clock, [league]);
        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                .. Enumerable.Range(1, 3).Select(position => new QualificationPath(
                    position,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, position),
                    PathDestination.ForPopulation(final.Id)))
            ]),
            _clock);
        foreach (var entry in competition.Entries.Take(3))
        {
            final.AddResolvedPopulationEntry(entry.Id, _clock, ResolutionProvenance.Unverified());
        }

        final.Prepare(_clock);
        GoLive(competition);
        var withdrawn = competition.Entries[0].Id;
        WithdrawEntry.Execute(competition, withdrawn, [league, final], [], _clock);

        var matches = Materialize(competition, final, [league, final]);

        matches.Should().HaveCount(3);
        matches.Count(match => match.Involves(withdrawn) && match.Status == MatchStatus.Finished).Should().Be(2);
        DisabledStartReason(competition, final, matches, [league, final]).Should().BeNull();
    }

    private static string? DisabledStartReason(
        Competition competition,
        Stage stage,
        IReadOnlyList<Match> matches,
        IReadOnlyList<Stage>? stages = null) =>
        StageStartReadinessGuard.TryGetDisabledReasonCode(
            stage,
            stage.DrawsOf(),
            competition,
            StageStartReadinessGuard.ToSummaryRows(matches),
            stages ?? [stage],
            new Dictionary<StageId, StageStandingPenalties>());

    private static StructureMaterializeDto MaterializeRead(
        Competition competition,
        Stage stage) =>
        StructureViewAssembler.Assemble(
                competition,
                [stage],
                new[] { stage }.DrawsByStage(),
                new Dictionary<StageId, StageStandingPenalties>())
            .Stages.Single().Materialize!;

    private (Competition Competition, Stage Stage) CreateRunningChampionship(
        MatchGenerationFormat format = MatchGenerationFormat.SingleRoundRobin)
    {
        var (competition, stage) = CreateChampionship(format);
        GoLive(competition);
        return (competition, stage);
    }

    private (Competition Competition, Stage Stage) CreateChampionship(
        MatchGenerationFormat format = MatchGenerationFormat.SingleRoundRobin)
    {
        var competition = CreateCompetition.Execute("Withdrawal", _clock);
        var ids = Enumerable.Range(0, 4)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        var stage = ConfigureStructure
            .Execute(competition, null, StructureIntent.Championship(), _clock, [], TestStageDraws.Empty)
            .Stage;
        stage.SetMatchGenerationFormat(format);
        stage.ReplaceManualEntries(ids, _clock);
        stage.Prepare(_clock);
        return (competition, stage);
    }

    private void GoLive(Competition competition)
    {
        competition.Prepare(_clock);
        competition.Start(_clock);
    }

    private IReadOnlyList<Match> Materialize(
        Competition competition,
        Stage stage,
        IReadOnlyList<Stage>? stages = null)
    {
        var created = MaterializeMatches
            .Execute(competition, stage, stage.DrawsOf(), [], _clock, stages ?? [stage])
            .CreatedMatches;
        WithdrawnEntryForfeit.SettlePlacedMatches(competition, [stage], created, _clock);
        return created;
    }
}

// -----------------------------------------------------------------------
// <copyright file="SwissFormPathReapplyBatchTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

/// <summary>
/// Reapplying Swiss form paths replaces teams as one batch, whatever the order of the paths.
/// </summary>
public sealed class SwissFormPathReapplyBatchTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 23, 10, 0, 0, TimeSpan.Zero));
    private readonly CompetitionId _competitionId = CompetitionId.New();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Swapped_ranks_keep_both_teams_in_one_apply_and_a_second_apply_changes_nothing(bool reversedPaths)
    {
        var (source, swiss) = QualificationIntoSwiss(2, reversedPaths);
        var (first, second) = (EntryId.New(), EntryId.New());
        Apply(source, swiss, first, second);

        Apply(source, swiss, second, first);

        Composition(swiss).Should().BeEquivalentTo([first, second]);
        WitnessFor(source, swiss, position: 1).Should().Be(second);
        WitnessFor(source, swiss, position: 2).Should().Be(first);
        var witnesses = swiss.FormPathResolutions.ToArray();

        Apply(source, swiss, second, first);

        Composition(swiss).Should().BeEquivalentTo([first, second]);
        swiss.FormPathResolutions.Should().BeEquivalentTo(witnesses);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Rotated_ranks_keep_every_team(bool reversedPaths)
    {
        var (source, swiss) = QualificationIntoSwiss(3, reversedPaths);
        var (a, b, c) = (EntryId.New(), EntryId.New(), EntryId.New());
        Apply(source, swiss, a, b, c);

        Apply(source, swiss, b, c, a);

        Composition(swiss).Should().BeEquivalentTo([a, b, c]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Shifted_ranks_remove_only_the_team_that_no_path_supplies(bool reversedPaths)
    {
        var (source, swiss) = QualificationIntoSwiss(2, reversedPaths);
        var (a, b, c) = (EntryId.New(), EntryId.New(), EntryId.New());
        Apply(source, swiss, a, b);

        Apply(source, swiss, b, c);

        Composition(swiss).Should().BeEquivalentTo([b, c]);
    }

    [Fact]
    public void Swapped_teams_that_both_occupy_a_case_keep_their_cases()
    {
        var (source, swiss) = QualificationIntoSwiss(2, reversedPaths: false);
        var (first, second) = (EntryId.New(), EntryId.New());
        Apply(source, swiss, first, second);
        swiss.AssignEntryToSlot("S1", first, CompetitionInboundFeeds.For(swiss, source, swiss), _clock);
        swiss.AssignEntryToSlot("S2", second, CompetitionInboundFeeds.For(swiss, source, swiss), _clock);

        Apply(source, swiss, second, first);

        Composition(swiss).Should().BeEquivalentTo([first, second]);
        swiss.FindSlot("S1")!.EntryId.Should().Be(first);
        swiss.FindSlot("S2")!.EntryId.Should().Be(second);
    }

    [Fact]
    public void A_departing_team_in_a_case_is_refused_before_any_path_is_written()
    {
        var (source, swiss) = QualificationIntoSwiss(2, reversedPaths: false);
        var (a, b, c, d) = (EntryId.New(), EntryId.New(), EntryId.New(), EntryId.New());
        Apply(source, swiss, a, b);
        swiss.AssignEntryToSlot("S2", b, CompetitionInboundFeeds.For(swiss, source, swiss), _clock);
        var witnesses = swiss.FormPathResolutions.ToArray();

        var act = () => Apply(source, swiss, c, d);

        act.Should().Throw<ApplicationFailureException>().Which.Code.Should()
            .Be(ApplicationErrorCodes.SwissFormPathOccupiesSlot);
        Composition(swiss).Should().BeEquivalentTo([a, b]);
        swiss.FormPathResolutions.Should().BeEquivalentTo(witnesses);
    }

    [Fact]
    public void One_apply_repairs_a_composition_that_lost_a_team()
    {
        var (source, swiss) = QualificationIntoSwiss(2, reversedPaths: false);
        var (first, second) = (EntryId.New(), EntryId.New());
        Apply(source, swiss, first, second);
        swiss.RemoveResolvedPopulationEntry(second, _clock);

        Apply(source, swiss, first, second);

        Composition(swiss).Should().BeEquivalentTo([first, second]);
    }

    [Fact]
    public void A_team_that_moves_to_another_swiss_phase_leaves_the_previous_one()
    {
        var source = Stage.Create(_competitionId, new StageName("League"), SampleRegulations.Standard(), _clock);
        var (upper, lower) = (Swiss(), Swiss());
        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForForm(upper.Id)),
                new QualificationPath(
                    2,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 2),
                    PathDestination.ForForm(lower.Id))
            ]),
            _clock);
        var (first, second) = (EntryId.New(), EntryId.New());
        ApplyQualification.Execute(source, StandingOf(first, second), [source, upper, lower], NoPenalties(), _clock);

        ApplyQualification.Execute(source, StandingOf(second, first), [source, upper, lower], NoPenalties(), _clock);

        Composition(upper).Should().Equal(second);
        Composition(lower).Should().Equal(first);
    }

    [Fact]
    public void Reversed_fixture_outcome_keeps_winner_and_loser_in_the_swiss_phase()
    {
        var (source, swiss, winnerPath, loserPath, fixture, match, home, away) = FinishedTieIntoSwiss();

        // State left by an earlier apply that had the opposite winner.
        SeedResolution(source, swiss, winnerPath, away);
        SeedResolution(source, swiss, loserPath, home);

        ApplyProgressionOutcome.Execute(source, fixture, [match], [source, swiss], _clock);

        Composition(swiss).Should().BeEquivalentTo([home, away]);
        swiss.FormPathResolutions.Single(row => row.PathFingerprint == Fingerprint(source, winnerPath))
            .EntryId.Should().Be(home);
        swiss.FormPathResolutions.Single(row => row.PathFingerprint == Fingerprint(source, loserPath))
            .EntryId.Should().Be(away);
        var witnesses = swiss.FormPathResolutions.ToArray();

        ApplyProgressionOutcome.Execute(source, fixture, [match], [source, swiss], _clock);

        Composition(swiss).Should().BeEquivalentTo([home, away]);
        swiss.FormPathResolutions.Should().BeEquivalentTo(witnesses);
    }

    [Fact]
    public void Progression_refuses_a_departing_team_in_a_case_before_any_path_is_written()
    {
        var (source, swiss, winnerPath, loserPath, fixture, match, home, _) = FinishedTieIntoSwiss();
        var departing = EntryId.New();
        SeedResolution(source, swiss, winnerPath, home);
        SeedResolution(source, swiss, loserPath, departing);
        swiss.AssignEntryToSlot("S1", departing, CompetitionInboundFeeds.For(swiss, source, swiss), _clock);
        var witnesses = swiss.FormPathResolutions.ToArray();

        var act = () => ApplyProgressionOutcome.Execute(source, fixture, [match], [source, swiss], _clock);

        act.Should().Throw<ApplicationFailureException>().Which.Code.Should()
            .Be(ApplicationErrorCodes.SwissFormPathOccupiesSlot);
        Composition(swiss).Should().BeEquivalentTo([home, departing]);
        swiss.FormPathResolutions.Should().BeEquivalentTo(witnesses);
    }

    private static IEnumerable<EntryId> Composition(Stage stage) =>
        stage.CompositionEntries.Select(entry => entry.EntryId);

    private static string Fingerprint(Stage source, ProgressionPath path) =>
        FormPathResolutionKey.FromProgression(source.Id, path);

    private static EntryId WitnessFor(Stage source, Stage swiss, int position)
    {
        var path = source.Regulation.QualificationRules!.Paths.Single(candidate => candidate.Selection.Value == position);
        var fingerprint = FormPathResolutionKey.FromQualification(source.Id, path);
        return swiss.FormPathResolutions.Single(row => row.PathFingerprint == fingerprint).EntryId;
    }

    private static Dictionary<StageId, StageStandingPenalties> NoPenalties() => [];

    private static Standing StandingOf(params EntryId[] ranking) =>
        new([
            .. ranking
                .Select((entry, index) => new StandingRow(entry, index + 1, 0, 0, 0, 0, 0, 0, ranking.Length - index))
        ]);

    private void SeedResolution(Stage source, Stage swiss, ProgressionPath path, EntryId entry)
    {
        swiss.AddResolvedPopulationEntry(entry, _clock, ResolutionProvenance.Unverified());
        swiss.RecordFormPathResolution(Fingerprint(source, path), entry);
    }

    private (Stage Source, Stage Swiss, ProgressionPath WinnerPath, ProgressionPath LoserPath, FixtureId Fixture,
        Match Match, EntryId Home, EntryId Away) FinishedTieIntoSwiss()
    {
        var source = Stage.Create(_competitionId, new StageName("QF"), SampleRegulations.Standard(), _clock);
        source.AddRound("QF", SampleRegulations.KnockoutTieDecidable(), _clock);
        source.AddSlot("QF-A");
        source.AddSlot("QF-B");
        source.ReplaceBracketPairs([new BracketPair("P1", "QF-A", "QF-B")]);
        var swiss = Swiss();
        var winnerPath = new ProgressionPath("P1", ProgressionOutcome.Winner, PathDestination.ForForm(swiss.Id));
        var loserPath = new ProgressionPath("P1", ProgressionOutcome.Loser, PathDestination.ForForm(swiss.Id));
        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules([winnerPath, loserPath]),
            _clock,
            [source, swiss]);
        var (home, away) = (EntryId.New(), EntryId.New());
        source.ApplyResolvedEntry("QF-A", home, _clock, ResolutionProvenance.Unverified());
        source.ApplyResolvedEntry("QF-B", away, _clock, ResolutionProvenance.Unverified());
        var fixture = source.AddFixture(source.Rounds[0].Id, _clock, "QF-A", "QF-B", "P1");
        var match = Match.Create(source.CompetitionId, source.Id, home, away, _clock);
        source.AttachMatch(fixture.Id, match.Id, 1, _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        return (source, swiss, winnerPath, loserPath, fixture.Id, match, home, away);
    }

    private Stage Swiss()
    {
        var swiss = Stage.Create(_competitionId, new StageName("Swiss"), SampleRegulations.Standard(), _clock);
        swiss.SetSwissSettings(new SwissSettings(3, 4));
        return swiss;
    }

    private (Stage Source, Stage Swiss) QualificationIntoSwiss(int places, bool reversedPaths)
    {
        var source = Stage.Create(_competitionId, new StageName("League"), SampleRegulations.Standard(), _clock);
        var swiss = Swiss();
        var positions = Enumerable.Range(1, places);
        if (reversedPaths)
        {
            positions = positions.Reverse();
        }

        source.ReplaceQualificationRules(
            new QualificationRules(
            [
                .. positions.Select((position, index) => new QualificationPath(
                    index + 1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, position),
                    PathDestination.ForForm(swiss.Id)))
            ]),
            _clock);
        return (source, swiss);
    }

    private void Apply(Stage source, Stage swiss, params EntryId[] ranking) =>
        ApplyQualification.Execute(source, StandingOf(ranking), [source, swiss], NoPenalties(), _clock);
}

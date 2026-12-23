// -----------------------------------------------------------------------
// <copyright file="ReleaseResolutionTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Stages.CascadeReplace;
using MyClub.PlayUp.Application.Stages.ReleaseResolution;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Application.Tests;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class ReleaseResolutionTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 11, 16, 0, 0, TimeSpan.Zero));

    private static ResolutionReleaseTarget SlotTarget(EntryId entry) =>
        new(StructureResolutionOccupantTarget.Slot, entry.Value, "Champ", null);

    private static Dictionary<StageId, IReadOnlyList<MatchSummaryRow>> Summaries(
        Stage stage,
        Match match) =>
        new()
        {
            [stage.Id] =
            [
                new MatchSummaryRow(
                    match.Id,
                    match.StageId,
                    match.Status,
                    match.HomeEntryId,
                    match.AwayEntryId,
                    match.Result,
                    match.HasObservedLive)
            ]
        };

    private static Dictionary<StageId, IReadOnlyList<MatchSummaryRow>> Summaries(
        Match first,
        Match second) =>
        new() { [first.StageId] = [Row(first)], [second.StageId] = [Row(second)] };

    private static MatchSummaryRow Row(Match match) =>
        new(
            match.Id,
            match.StageId,
            match.Status,
            match.HomeEntryId,
            match.AwayEntryId,
            match.Result,
            match.HasObservedLive);

    [Fact]
    public void Preview_writes_nothing_and_confirmation_clears_an_empty_selection()
    {
        var (competition, league, terminal, entries, match) = Pair();
        StampSlot(league, terminal, entries[0], 9);
        var stages = new List<Stage> { league, terminal };
        var matches = new List<Match> { match };
        var target = SlotTarget(entries[0]);

        var planned = ReleaseResolution.Plan(competition, terminal.Id, target, stages, stages.DrawsByStage(), matches, _clock, new Dictionary<StageId, StageStandingPenalties>());

        terminal.FindSlot("Champ")!.EntryId.Should().Be(entries[0]);
        planned.Releases.Should().Contain(row =>
            row.Target == StructureResolutionOccupantTarget.Slot && row.EntryId == entries[0].Value);
        planned.Releases.Should().Contain(row =>
            row.Target == StructureResolutionOccupantTarget.Population
            && row.EntryId == entries[0].Value
            && row.EntryName == "Nord");
        planned.DetachedMatches.Should().BeEmpty();

        var result = ReleaseResolution.Execute(competition, terminal.Id, target, stages, stages.DrawsByStage(), matches, _clock, new Dictionary<StageId, StageStandingPenalties>());

        result.VersionToken.Should().Be(planned.VersionToken);
        terminal.FindSlot("Champ")!.EntryId.Should().BeNull();
        terminal.FindSlot("Champ")!.ResolutionProvenance.Should().BeNull();
        terminal.CompositionEntries.Should().NotContain(entry => entry.EntryId.Equals(entries[0]));
        var again = () => ReleaseResolution.Plan(competition, terminal.Id, target, stages, stages.DrawsByStage(), matches, _clock, new Dictionary<StageId, StageStandingPenalties>());
        again.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseOccupantNotFound);
    }

    [Theory]
    [InlineData(StageStatus.Draft)]
    [InlineData(StageStatus.Ready)]
    [InlineData(StageStatus.Running)]
    [InlineData(StageStatus.Suspended)]
    public void An_unconfirmed_slot_can_be_released_from_an_open_phase(StageStatus status)
    {
        var (competition, league, terminal, entries, match) = Pair();
        StampSlot(league, terminal, entries[0], 9);
        Move(terminal, status);

        ReleaseResolution.Execute(
            competition,
            terminal.Id,
            SlotTarget(entries[0]),
            [league, terminal],
            new[] { league, terminal }.DrawsByStage(),
            [match],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        terminal.FindSlot("Champ")!.EntryId.Should().BeNull();
        terminal.Status.Should().Be(status);
    }

    [Fact]
    public void A_completed_phase_refuses_the_release()
    {
        var (competition, league, terminal, entries, match) = Pair();
        StampSlot(league, terminal, entries[0], 9);
        Move(terminal, StageStatus.Completed);

        var act = () => ReleaseResolution.Plan(
            competition,
            terminal.Id,
            SlotTarget(entries[0]),
            [league, terminal],
            new[] { league, terminal }.DrawsByStage(),
            [match],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseCompleted);
        terminal.FindSlot("Champ")!.EntryId.Should().Be(entries[0]);
    }

    [Fact]
    public void A_completed_downstream_phase_does_not_block_the_released_place()
    {
        var (competition, league, terminal, entries, match) = Pair();
        StampSlot(league, terminal, entries[0], 9);
        var downstream = Stage.Create(competition.Id, new StageName("Aval"), SampleRegulations.Standard(), _clock);
        downstream.AddMatchday(1, _clock);
        competition.AddStage(downstream.Id, _clock);
        Move(downstream, StageStatus.Completed);

        ReleaseResolution.Execute(
            competition,
            terminal.Id,
            SlotTarget(entries[0]),
            [league, terminal, downstream],
            new[] { league, terminal, downstream }.DrawsByStage(),
            [match],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        terminal.FindSlot("Champ")!.EntryId.Should().BeNull();
    }

    [Fact]
    public void A_current_place_is_not_indeterminate_and_a_direct_assignment_is_not_released()
    {
        var (competition, league, terminal, entries, match) = Pair();
        StampSlot(league, terminal, entries[0], 1);
        var stages = new List<Stage> { league, terminal };
        var matches = new List<Match> { match };

        var current = () => ReleaseResolution.Plan(
            competition, terminal.Id, SlotTarget(entries[0]), stages, stages.DrawsByStage(), matches, _clock, new Dictionary<StageId, StageStandingPenalties>());
        current.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseNotIndeterminate);

        var direct = Stage.Create(competition.Id, new StageName("Direct"), SampleRegulations.Standard(), _clock);
        direct.AddSlot("Fixe");
        competition.AddStage(direct.Id, _clock);
        direct.AddResolvedPopulationEntry(entries[1], _clock, ResolutionProvenance.Unverified());
        direct.AssignEntryToSlot("Fixe", entries[1], CompetitionInboundFeeds.For(direct, direct), _clock);
        var held = () => ReleaseResolution.Plan(
            competition,
            direct.Id,
            new ResolutionReleaseTarget(StructureResolutionOccupantTarget.Slot, entries[1].Value, "Fixe", null),
            [league, terminal, direct],
            new[] { league, terminal, direct }.DrawsByStage(),
            matches,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());
        held.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseDirectAssignment);
    }

    [Fact]
    public void Confirmation_rechecks_the_state_when_the_token_is_unchanged()
    {
        var (competition, league, terminal, entries, match) = Pair();
        StampSlot(league, terminal, entries[0], 1, minimumPoints: 100);
        var stages = new List<Stage> { league, terminal };
        var matches = new List<Match> { match };
        var target = SlotTarget(entries[0]);
        var preview = ReleaseResolution.Plan(competition, terminal.Id, target, stages, stages.DrawsByStage(), matches, _clock, new Dictionary<StageId, StageStandingPenalties>());

        league.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.Overall(),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForSlot(terminal.Id, "Champ"))
            ]),
            _clock);

        var token = CascadeReplaceVersion.Compute(stages, matches, stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
        token.Should().NotBe(preview.VersionToken);
        var act = () => ReleaseResolution.Execute(competition, terminal.Id, target, stages, stages.DrawsByStage(), matches, _clock, new Dictionary<StageId, StageStandingPenalties>());
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseNotIndeterminate);
        terminal.FindSlot("Champ")!.EntryId.Should().Be(entries[0]);
    }

    [Fact]
    public void A_configuration_exception_cannot_be_released()
    {
        var competition = CreateCompetition.Execute("Config", _clock);
        var entry = AddEntry.Execute(competition, "Nord", _clock).Id;
        var source = Stage.Create(competition.Id, new StageName("Tableau"), SampleRegulations.Standard(), _clock);
        source.AddRound("Tour", new TieFormat(TieFormat.SingleLeg, false), _clock);
        competition.AddStage(source.Id, _clock);
        var terminal = Stage.Create(competition.Id, new StageName("Suite"), SampleRegulations.Standard(), _clock);
        terminal.AddSlot("Champ");
        competition.AddStage(terminal.Id, _clock);
        var path = new QualificationPath(
            1,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, 1),
            PathDestination.ForSlot(terminal.Id, "Champ"));
        source.ReplaceQualificationRules(new QualificationRules([path]), _clock);
        var provenance = new ResolutionProvenance(
            ResolutionProvenanceKind.Qualification,
            ResolutionPathIdentifier.ForQualification(source.Id, path),
            "seed");
        terminal.AddResolvedPopulationEntry(entry, _clock, provenance);
        terminal.ApplyResolvedEntry("Champ", entry, _clock, provenance);

        var occupants = ResolutionFreshnessDetector.Evaluate(competition, [source, terminal], new[] { source, terminal }.DrawsByStage(), null, new Dictionary<StageId, StageStandingPenalties>())
            .SelectMany(pair => pair.Value);
        occupants.Should().Contain(occupant =>
            occupant.SlotKey == "Champ"
            && occupant.IndeterminacyCause == StructureResolutionIndeterminacyCause.ConfigurationInvalide
            && !occupant.Releasable);
        var act = () => ReleaseResolution.Plan(
            competition,
            terminal.Id,
            SlotTarget(entry),
            [source, terminal],
            new[] { source, terminal }.DrawsByStage(),
            [],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseNotReleasable);
    }

    [Fact]
    public void A_population_still_referenced_by_a_group_is_refused()
    {
        var (competition, league, terminal, entries, match) = Pair();
        var path = PopulationPath(league, terminal, 9);
        var provenance = new ResolutionProvenance(
            ResolutionProvenanceKind.Qualification,
            ResolutionPathIdentifier.ForQualification(league.Id, path),
            "seed");
        var group = terminal.AddGroup("A", _clock);
        terminal.AddResolvedPopulationEntry(entries[0], _clock, provenance);
        terminal.ApplyResolvedGroupEntry(group.Id, entries[0], provenance);
        var occupants = ResolutionFreshnessDetector.Evaluate(competition, [league, terminal], new[] { league, terminal }.DrawsByStage(), Summaries(league, match), new Dictionary<StageId, StageStandingPenalties>())
            .SelectMany(pair => pair.Value);
        occupants.Should().Contain(occupant =>
            occupant.Target == StructureResolutionOccupantTarget.Population && !occupant.Releasable);

        var act = () => ReleaseResolution.Plan(
            competition,
            terminal.Id,
            new ResolutionReleaseTarget(StructureResolutionOccupantTarget.Population, entries[0].Value, null, null),
            [league, terminal],
            new[] { league, terminal }.DrawsByStage(),
            [match],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseNotReleasable);
        terminal.CompositionEntries.Should().Contain(entry => entry.EntryId.Equals(entries[0]));
    }

    /// <summary>
    /// MYC-84 lot C prerequisite: after withdrawal, non-root population occupant stays Perime (Q5 without release).
    /// </summary>
    [Fact]
    public void Withdrawn_club_in_non_root_phase_population_is_stale_not_releasable()
    {
        var (competition, league, terminal, entries, match) = Pair();
        var path = PopulationPath(league, terminal, 1);
        var winner = entries[0];
        var provenance = new ResolutionProvenance(
            ResolutionProvenanceKind.Qualification,
            ResolutionPathIdentifier.ForQualification(league.Id, path),
            "seed");
        terminal.AddResolvedPopulationEntry(winner, _clock, provenance);
        terminal.RecordFormPathResolution(
            FormPathResolutionKey.FromQualification(league.Id, path),
            winner);
        competition.Prepare(_clock);
        competition.Start(_clock);
        WithdrawEntry.Execute(competition, winner, [league, terminal], [match], _clock);

        var occupants = ResolutionFreshnessDetector.Evaluate(
                competition,
                [league, terminal],
                new[] { league, terminal }.DrawsByStage(),
                Summaries(league, match),
                new Dictionary<StageId, StageStandingPenalties>())
            .SelectMany(pair => pair.Value)
            .Where(occupant =>
                occupant.Target == StructureResolutionOccupantTarget.Population
                && occupant.EntryId == winner.Value)
            .ToArray();

        occupants.Should().ContainSingle();
        var occupant = occupants[0];
        occupant.State.Should().Be(StructureResolutionFreshness.Perime);
        occupant.Releasable.Should().BeFalse();
        var subject = new ResolutionReleaseSubject(
            occupant.Target,
            occupant.EntryId,
            occupant.ProvenanceKind,
            occupant.State,
            occupant.IndeterminacyCause,
            occupant.SlotKey,
            occupant.GroupId);
        ResolutionReleaseRules.Refusal(terminal, terminal.DrawsOf(), subject, [])
            .Should().Be(ApplicationErrorCodes.ResolutionReleaseNotIndeterminate);
    }

    [Fact]
    public void Releasing_a_population_removes_the_witness_and_a_later_apply_writes_it_again()
    {
        var (competition, league, terminal, entries, match) = Pair();
        var path = PopulationPath(league, terminal, 9);
        var winner = entries[0];
        var provenance = new ResolutionProvenance(
            ResolutionProvenanceKind.Qualification,
            ResolutionPathIdentifier.ForQualification(league.Id, path),
            "seed");
        terminal.AddResolvedPopulationEntry(winner, _clock, provenance);
        terminal.RecordFormPathResolution(
            FormPathResolutionKey.FromQualification(league.Id, path),
            winner);
        var stages = new List<Stage> { league, terminal };
        var matches = new List<Match> { match };
        ResolutionFreshnessDetector.Evaluate(competition, stages, stages.DrawsByStage(), Summaries(league, match), new Dictionary<StageId, StageStandingPenalties>())
            .SelectMany(pair => pair.Value)
            .Should().Contain(occupant =>
                occupant.Target == StructureResolutionOccupantTarget.Population
                && occupant.State == StructureResolutionFreshness.Indetermine
                && occupant.Releasable);

        ReleaseResolution.Execute(
            competition,
            terminal.Id,
            new ResolutionReleaseTarget(StructureResolutionOccupantTarget.Population, winner.Value, null, null),
            stages,
            stages.DrawsByStage(),
            matches,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        terminal.FormPathResolutions.Should().NotContain(resolution => resolution.EntryId.Equals(winner));
        terminal.CompositionEntries.Should().NotContain(entry => entry.EntryId.Equals(winner));
        DestinationSatisfaction.EvaluateQualification(terminal, league.Id, path, winner)
            .Should().Be(DestinationSatisfaction.Kind.Pending);
        InboundFeedSeatResolver.ResolveQualificationEntry(path, terminal, league, Summaries(league, match), new Dictionary<StageId, StageStandingPenalties>())
            .Should().BeNull();
        CupInboundSlotEntryResolver.TryResolve(terminal, "Champ", stages, Summaries(league, match), new Dictionary<StageId, StageStandingPenalties>())
            .Should().BeNull();

        var resolved = new QualificationPath(
            1,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, 1),
            PathDestination.ForPopulation(terminal.Id));
        league.ReplaceQualificationRules(new QualificationRules([resolved]), _clock);
        var standing = CalculateStanding.Execute(entries, matches, league.Regulation.StandingRules!, []);
        ApplyQualification.Execute(league, standing, stages, new Dictionary<StageId, StageStandingPenalties>(), _clock);

        terminal.FormPathResolutions.Should().Contain(resolution => resolution.EntryId.Equals(winner));
        DestinationSatisfaction.EvaluateQualification(terminal, league.Id, resolved, winner)
            .Should().Be(DestinationSatisfaction.Kind.Satisfied);
    }

    [Fact]
    public void Releasing_a_progression_slot_lets_a_later_apply_fill_it_again()
    {
        var (competition, source, destination, match, fixture, winner) = Progression();
        ApplyProgressionOutcome.Execute(source, fixture.Id, [match], [source, destination], _clock);
        destination.FindSlot("Jouer")!.EntryId.Should().Be(winner);
        match.InvalidateFinishedResult(_clock);

        ReleaseResolution.Execute(
            competition,
            destination.Id,
            new ResolutionReleaseTarget(StructureResolutionOccupantTarget.Slot, winner.Value, "Jouer", null),
            [source, destination],
            new[] { source, destination }.DrawsByStage(),
            [match],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());
        destination.FindSlot("Jouer")!.EntryId.Should().BeNull();

        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        ApplyProgressionOutcome.Execute(source, fixture.Id, [match], [source, destination], _clock);

        destination.FindSlot("Jouer")!.EntryId.Should().Be(winner);
    }

    [Fact]
    public void A_two_leg_bracket_clears_the_team_side_on_each_leg()
    {
        var (competition, league, terminal, entries, sourceMatch) = Pair();
        var opponent = entries[1];
        var team = entries[0];
        terminal.AddSlot("B");
        terminal.AddRound("Finale", new TieFormat(TieFormat.TwoLegs, true), _clock);
        terminal.ReplaceBracketPairs([new BracketPair("P1", "Champ", "B")]);
        var fixture = terminal.AddFixture(terminal.Rounds[0].Id, _clock, "Champ", "B", "P1");
        StampSlot(league, terminal, opponent, 1, "B");
        StampSlot(league, terminal, team, 9);
        var leg1 = Match.Create(competition.Id, terminal.Id, team, opponent, _clock);
        var leg2 = Match.Create(competition.Id, terminal.Id, opponent, team, _clock);
        terminal.AttachMatch(fixture.Id, leg1.Id, 1, _clock);
        terminal.AttachMatch(fixture.Id, leg2.Id, 2, _clock);

        var result = ReleaseResolution.Execute(
            competition,
            terminal.Id,
            SlotTarget(team),
            [league, terminal],
            new[] { league, terminal }.DrawsByStage(),
            [sourceMatch, leg1, leg2],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        leg1.HomeEntryId.Should().BeNull();
        leg1.AwayEntryId.Should().Be(opponent);
        leg2.HomeEntryId.Should().Be(opponent);
        leg2.AwayEntryId.Should().BeNull();
        result.DetachedMatches.Should().HaveCount(2);
        result.DetachedMatches.Should().Contain(row => row.LegIndex == 1 && row.Side == Side.Home);
        result.DetachedMatches.Should().Contain(row => row.LegIndex == 2 && row.Side == Side.Away);
        terminal.FindSlot("Champ")!.EntryId.Should().BeNull();
        terminal.FindSlot("B")!.EntryId.Should().Be(opponent);
    }

    [Fact]
    public void A_non_bracket_place_with_an_attached_match_is_refused()
    {
        var (competition, league, terminal, entries, match) = Pair();
        StampSlot(league, terminal, entries[0], 9);
        var matchday = terminal.AddMatchday(1, _clock);
        var fixture = terminal.AddFixture(matchday.Id, _clock);
        var attached = Match.Create(competition.Id, terminal.Id, entries[0], entries[1], _clock);
        terminal.AttachMatch(fixture.Id, attached.Id, 1, _clock);

        var draft = () => ReleaseResolution.Plan(
            competition,
            terminal.Id,
            SlotTarget(entries[0]),
            [league, terminal],
            new[] { league, terminal }.DrawsByStage(),
            [match, attached],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());
        draft.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseBlockedByMatches);

        Move(terminal, StageStatus.Running);
        var running = () => ReleaseResolution.Plan(
            competition,
            terminal.Id,
            SlotTarget(entries[0]),
            [league, terminal],
            new[] { league, terminal }.DrawsByStage(),
            [match, attached],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());
        running.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseBlockedByMatchesRunning);
        terminal.FindSlot("Champ")!.EntryId.Should().Be(entries[0]);
    }

    [Fact]
    public void A_live_or_finished_match_on_the_phase_blocks_the_release()
    {
        var (competition, league, terminal, entries, match) = Pair();
        StampSlot(league, terminal, entries[0], 9);
        var played = Match.Create(competition.Id, terminal.Id, entries[0], entries[1], _clock);
        played.Start(_clock);
        played.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);

        var act = () => ReleaseResolution.Plan(
            competition,
            terminal.Id,
            SlotTarget(entries[0]),
            [league, terminal],
            new[] { league, terminal }.DrawsByStage(),
            [match, played],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseBlockedByPlayedMatch);
    }

    [Fact]
    public void A_cancelled_match_on_the_phase_blocks_the_release_before_detachment()
    {
        var (competition, league, terminal, entries, match) = Pair();
        StampSlot(league, terminal, entries[0], 9);
        var cancelled = Match.Create(competition.Id, terminal.Id, entries[0], entries[1], _clock);
        cancelled.Cancel(_clock);

        var act = () => ReleaseResolution.Plan(
            competition,
            terminal.Id,
            SlotTarget(entries[0]),
            [league, terminal],
            new[] { league, terminal }.DrawsByStage(),
            [match, cancelled],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseBlockedByCancelledMatch);
        terminal.FindSlot("Champ")!.EntryId.Should().Be(entries[0]);
        cancelled.HomeEntryId.Should().Be(entries[0]);
    }

    [Theory]
    [InlineData(StageStatus.Draft, ApplicationErrorCodes.ResolutionReleaseBlockedByMatches)]
    [InlineData(StageStatus.Running, ApplicationErrorCodes.ResolutionReleaseBlockedByMatchesRunning)]
    public void A_group_with_a_cancelled_match_keeps_the_attached_match_code(StageStatus status, string code)
    {
        var (competition, league, terminal, entries, match) = Pair();
        var group = terminal.AddGroup("A", _clock);
        var path = new QualificationPath(
            1,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, 9),
            PathDestination.ForGroup(terminal.Id, group.Id));
        league.ReplaceQualificationRules(new QualificationRules([path]), _clock);
        var provenance = new ResolutionProvenance(
            ResolutionProvenanceKind.Qualification,
            ResolutionPathIdentifier.ForQualification(league.Id, path),
            "seed");
        terminal.AddResolvedPopulationEntry(entries[0], _clock, provenance);
        terminal.ApplyResolvedGroupEntry(group.Id, entries[0], provenance);
        var matchday = terminal.AddMatchday(1, _clock);
        var fixture = terminal.AddFixture(matchday.Id, _clock);
        var attached = Match.Create(competition.Id, terminal.Id, entries[0], entries[1], _clock);
        terminal.AttachMatch(fixture.Id, attached.Id, 1, _clock);
        attached.Cancel(_clock);
        if (status != StageStatus.Draft)
        {
            Move(terminal, status);
        }

        var act = () => ReleaseResolution.Plan(
            competition,
            terminal.Id,
            new ResolutionReleaseTarget(
                StructureResolutionOccupantTarget.Group,
                entries[0].Value,
                null,
                group.Id.Value),
            [league, terminal],
            new[] { league, terminal }.DrawsByStage(),
            [match, attached],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>().Which.Code.Should().Be(code);
        terminal.Groups.Single().EntryIds.Should().Contain(entries[0]);
    }

    [Fact]
    public void A_team_held_by_a_published_or_cancelled_draw_cannot_be_released()
    {
        var (competition, league, terminal, entries, match) = Pair();
        StampSlot(league, terminal, entries[0], 9);
        var draw = terminal.CreateDraw(DrawResolutionKind.Slot, _clock);
        terminal.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot([entries[0]]));
        terminal.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedSlots([new SlotDrawPlacement(entries[0], "Champ")]),
            _clock);
        terminal.PublishDraw(draw.Id, _clock);
        var stages = new List<Stage> { league, terminal };
        var matches = new List<Match> { match };

        var published = () => ReleaseResolution.Plan(
            competition, terminal.Id, SlotTarget(entries[0]), stages, stages.DrawsByStage(), matches, _clock, new Dictionary<StageId, StageStandingPenalties>());
        published.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseBlockedByDraw);

        terminal.CancelDraw(draw.Id, _clock);
        var cancelled = () => ReleaseResolution.Plan(
            competition, terminal.Id, SlotTarget(entries[0]), stages, stages.DrawsByStage(), matches, _clock, new Dictionary<StageId, StageStandingPenalties>());
        cancelled.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseBlockedByDraw);
    }

    [Fact]
    public void A_draft_draw_does_not_block_the_release()
    {
        var (competition, league, terminal, entries, match) = Pair();
        StampSlot(league, terminal, entries[0], 9);
        var draw = terminal.CreateDraw(DrawResolutionKind.Slot, _clock);
        terminal.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot([entries[0]]));

        ReleaseResolution.Execute(
            competition,
            terminal.Id,
            SlotTarget(entries[0]),
            [league, terminal],
            new[] { league, terminal }.DrawsByStage(),
            [match],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        terminal.FindSlot("Champ")!.EntryId.Should().BeNull();
        draw.Status.Should().Be(DrawStatus.Draft);
    }

    [Fact]
    public void Releasing_a_slot_drops_the_team_from_the_composition_unless_another_place_holds_it()
    {
        var (competition, league, terminal, entries, match) = Pair();
        var group = terminal.AddGroup("A", _clock);
        var slotPath = new QualificationPath(
            1,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, 9),
            PathDestination.ForSlot(terminal.Id, "Champ"));
        var groupPath = new QualificationPath(
            2,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, 2),
            PathDestination.ForGroup(terminal.Id, group.Id));
        league.ReplaceQualificationRules(new QualificationRules([slotPath, groupPath]), _clock);
        var slotProvenance = new ResolutionProvenance(
            ResolutionProvenanceKind.Qualification,
            ResolutionPathIdentifier.ForQualification(league.Id, slotPath),
            "seed");
        var groupProvenance = new ResolutionProvenance(
            ResolutionProvenanceKind.Qualification,
            ResolutionPathIdentifier.ForQualification(league.Id, groupPath),
            "seed");
        var kept = new QualificationPath(
            3,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, 1),
            PathDestination.ForPopulation(terminal.Id));
        terminal.AddResolvedPopulationEntry(entries[0], _clock, slotProvenance);
        terminal.ApplyResolvedEntry("Champ", entries[0], _clock, slotProvenance);
        terminal.ApplyResolvedGroupEntry(group.Id, entries[0], groupProvenance);
        terminal.RecordFormPathResolution(FormPathResolutionKey.FromQualification(league.Id, kept), entries[0]);

        var result = ReleaseResolution.Execute(
            competition,
            terminal.Id,
            SlotTarget(entries[0]),
            [league, terminal],
            new[] { league, terminal }.DrawsByStage(),
            [match],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        terminal.FindSlot("Champ")!.EntryId.Should().BeNull();
        terminal.CompositionEntries.Should().Contain(entry => entry.EntryId.Equals(entries[0]));
        result.Releases.Should().NotContain(row => row.Target == StructureResolutionOccupantTarget.Population);
        terminal.FormPathResolutions.Should().Contain(resolution => resolution.EntryId.Equals(entries[0]));
    }

    [Fact]
    public void A_downstream_place_changes_state_when_the_released_team_leaves()
    {
        var (competition, league, mid, entries, match) = Pair();
        match.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 2)), _clock);
        var est = AddEntry.Execute(competition, "Est", _clock).Id;
        var nord = entries[0];
        var sud = entries[1];
        var populationPath = new QualificationPath(
            1,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, 1),
            PathDestination.ForPopulation(mid.Id));
        var slotPath = new QualificationPath(
            2,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, 9),
            PathDestination.ForSlot(mid.Id, "Champ"));
        league.ReplaceQualificationRules(new QualificationRules([populationPath, slotPath]), _clock);
        var stalePopulation = new ResolutionProvenance(
            ResolutionProvenanceKind.Qualification,
            ResolutionPathIdentifier.ForQualification(league.Id, populationPath),
            "seed");
        var emptySlot = new ResolutionProvenance(
            ResolutionProvenanceKind.Qualification,
            ResolutionPathIdentifier.ForQualification(league.Id, slotPath),
            "seed");
        mid.AddResolvedPopulationEntry(nord, _clock, stalePopulation);
        mid.ApplyResolvedEntry("Champ", nord, _clock, emptySlot);
        var midMatch = Match.Create(competition.Id, mid.Id, sud, est, _clock);
        midMatch.Start(_clock);
        midMatch.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);

        var downstream = Stage.Create(competition.Id, new StageName("Aval"), SampleRegulations.Standard(), _clock);
        downstream.AddSlot("Suite");
        competition.AddStage(downstream.Id, _clock);
        var onward = new QualificationPath(
            1,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, 1),
            PathDestination.ForSlot(downstream.Id, "Suite"));
        mid.ReplaceQualificationRules(new QualificationRules([onward]), _clock);
        var onwardProvenance = new ResolutionProvenance(
            ResolutionProvenanceKind.Qualification,
            ResolutionPathIdentifier.ForQualification(mid.Id, onward),
            "seed");
        downstream.AddResolvedPopulationEntry(sud, _clock, onwardProvenance);
        downstream.ApplyResolvedEntry("Suite", sud, _clock, onwardProvenance);
        var stages = new List<Stage> { league, mid, downstream };
        var matches = new List<Match> { match, midMatch };

        var before = ResolutionFreshnessDetector.Inspect(competition, stages, stages.DrawsByStage(), Summaries(match, midMatch), new Dictionary<StageId, StageStandingPenalties>());
        before.Should().Contain(occupant =>
            occupant.SlotKey == "Suite"
            && occupant.EntryId == sud.Value
            && occupant.State == StructureResolutionFreshness.Perime);

        var result = ReleaseResolution.Execute(
            competition,
            mid.Id,
            new ResolutionReleaseTarget(StructureResolutionOccupantTarget.Slot, nord.Value, "Champ", null),
            stages,
            stages.DrawsByStage(),
            matches,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        result.AffectedOccupants.Should().NotBeEmpty();
        result.AffectedOccupants.Should().Contain(row =>
            row.SlotKey == "Suite"
            && row.PlaceLabel == "Suite"
            && row.EntryName == "Sud"
            && row.StageName == "Aval"
            && row.StateBefore == StructureResolutionFreshness.Perime
            && row.StateAfter == StructureResolutionFreshness.AJour);
        result.Releases.Should().Contain(row => row.Target == StructureResolutionOccupantTarget.Population);
        mid.CompositionEntries.Should().NotContain(entry => entry.EntryId.Equals(nord));
    }

    [Theory]
    [InlineData(StageStatus.Running)]
    [InlineData(StageStatus.Suspended)]
    public void A_group_or_population_with_generated_matches_cannot_be_released_while_the_phase_is_open(
        StageStatus status)
    {
        var (competition, league, terminal, entries, match) = Pair();
        var group = terminal.AddGroup("A", _clock);
        var path = new QualificationPath(
            1,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, 9),
            PathDestination.ForGroup(terminal.Id, group.Id));
        league.ReplaceQualificationRules(new QualificationRules([path]), _clock);
        var provenance = new ResolutionProvenance(
            ResolutionProvenanceKind.Qualification,
            ResolutionPathIdentifier.ForQualification(league.Id, path),
            "seed");
        terminal.AddResolvedPopulationEntry(entries[0], _clock, provenance);
        terminal.ApplyResolvedGroupEntry(group.Id, entries[0], provenance);
        var matchday = terminal.AddMatchday(1, _clock);
        var fixture = terminal.AddFixture(matchday.Id, _clock);
        var attached = Match.Create(competition.Id, terminal.Id, entries[0], entries[1], _clock);
        terminal.AttachMatch(fixture.Id, attached.Id, 1, _clock);
        Move(terminal, status);
        var stages = new List<Stage> { league, terminal };
        var matches = new List<Match> { match, attached };

        var occupants = ResolutionFreshnessDetector.Evaluate(competition, stages, stages.DrawsByStage(), Summaries(match, attached), new Dictionary<StageId, StageStandingPenalties>())
            .SelectMany(pair => pair.Value)
            .ToList();
        occupants.Should().Contain(occupant =>
            occupant.Target == StructureResolutionOccupantTarget.Group && !occupant.Releasable);
        occupants.Should().Contain(occupant =>
            occupant.Target == StructureResolutionOccupantTarget.Population && !occupant.Releasable);

        var groupRelease = () => ReleaseResolution.Plan(
            competition,
            terminal.Id,
            new ResolutionReleaseTarget(
                StructureResolutionOccupantTarget.Group,
                entries[0].Value,
                null,
                group.Id.Value),
            stages,
            stages.DrawsByStage(),
            matches,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());
        groupRelease.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseBlockedByMatchesRunning);

        var lone = Stage.Create(competition.Id, new StageName("Seule"), SampleRegulations.Standard(), _clock);
        competition.AddStage(lone.Id, _clock);
        var populationPath = new QualificationPath(
            1,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, 9),
            PathDestination.ForPopulation(lone.Id));
        league.ReplaceQualificationRules(new QualificationRules([populationPath]), _clock);
        var populationProvenance = new ResolutionProvenance(
            ResolutionProvenanceKind.Qualification,
            ResolutionPathIdentifier.ForQualification(league.Id, populationPath),
            "seed");
        lone.AddResolvedPopulationEntry(entries[0], _clock, populationProvenance);
        var loneDay = lone.AddMatchday(1, _clock);
        var loneFixture = lone.AddFixture(loneDay.Id, _clock);
        var loneMatch = Match.Create(competition.Id, lone.Id, entries[0], entries[1], _clock);
        lone.AttachMatch(loneFixture.Id, loneMatch.Id, 1, _clock);
        Move(lone, status);

        var loneSummaries = new Dictionary<StageId, IReadOnlyList<MatchSummaryRow>>
        {
            [league.Id] = [Row(match)],
            [lone.Id] = [Row(loneMatch)]
        };
        ResolutionFreshnessDetector.Evaluate(competition, [league, lone], new[] { league, lone }.DrawsByStage(), loneSummaries, new Dictionary<StageId, StageStandingPenalties>())[lone.Id.Value]
            .Should().Contain(occupant =>
                occupant.Target == StructureResolutionOccupantTarget.Population && !occupant.Releasable);
        var populationRelease = () => ReleaseResolution.Plan(
            competition,
            lone.Id,
            new ResolutionReleaseTarget(StructureResolutionOccupantTarget.Population, entries[0].Value, null, null),
            [league, lone],
            new[] { league, lone }.DrawsByStage(),
            [match, loneMatch],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());
        populationRelease.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseBlockedByMatchesRunning);
    }

    [Fact]
    public void A_draw_blocks_on_entries_alone_and_on_a_group_and_lets_go_once_cancelled_placements_are_gone()
    {
        var (competition, league, terminal, entries, match) = Pair();
        StampSlot(league, terminal, entries[0], 9);
        terminal.AddSlot("B");
        var draw = terminal.CreateDraw(DrawResolutionKind.Slot, _clock);
        terminal.ConfigureDrawInputs(draw.Id, DrawInputs.ForSlot([entries[0]]));
        terminal.RecordDrawResolution(
            draw.Id,
            DrawResolution.ResolvedSlots([new SlotDrawPlacement(entries[0], "B")]),
            _clock);
        terminal.PublishDraw(draw.Id, _clock);
        var stages = new List<Stage> { league, terminal };
        var matches = new List<Match> { match };
        var target = SlotTarget(entries[0]);

        var entriesOnly = () => ReleaseResolution.Plan(
            competition, terminal.Id, target, stages, stages.DrawsByStage(), matches, _clock, new Dictionary<StageId, StageStandingPenalties>());
        entriesOnly.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseBlockedByDraw);

        terminal.CancelDraw(draw.Id, _clock);
        ReleaseResolution.Execute(competition, terminal.Id, target, stages, stages.DrawsByStage(), matches, _clock, new Dictionary<StageId, StageStandingPenalties>());
        terminal.FindSlot("Champ")!.EntryId.Should().BeNull();

        var grouped = Stage.Create(competition.Id, new StageName("Poules"), SampleRegulations.Standard(), _clock);
        var group = grouped.AddGroup("A", _clock);
        competition.AddStage(grouped.Id, _clock);
        var groupPath = new QualificationPath(
            1,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, 9),
            PathDestination.ForGroup(grouped.Id, group.Id));
        league.ReplaceQualificationRules(new QualificationRules([groupPath]), _clock);
        var provenance = new ResolutionProvenance(
            ResolutionProvenanceKind.Qualification,
            ResolutionPathIdentifier.ForQualification(league.Id, groupPath),
            "seed");
        grouped.AddResolvedPopulationEntry(entries[0], _clock, provenance);
        grouped.ApplyResolvedGroupEntry(group.Id, entries[0], provenance);
        var groupDraw = grouped.CreateDraw(DrawResolutionKind.Group, _clock);
        grouped.ConfigureDrawInputs(groupDraw.Id, DrawInputs.ForGroup([entries[0]]));
        grouped.RecordDrawResolution(
            groupDraw.Id,
            DrawResolution.ResolvedGroups([new GroupDrawPlacement(entries[0], group.Id)]),
            _clock);
        grouped.PublishDraw(groupDraw.Id, _clock);
        var drawn = new ResolutionProvenance(
            ResolutionProvenanceKind.Draw,
            ResolutionPathIdentifier.ForDrawSlot(groupDraw.Id, "A"),
            "seed");
        grouped.AddResolvedPopulationEntry(entries[1], _clock, drawn);
        grouped.ApplyResolvedGroupEntry(group.Id, entries[1], ResolutionProvenance.Unverified());
        var before = ResolutionFreshnessDetector.Inspect(competition, [league, grouped], new[] { league, grouped }.DrawsByStage(), Summaries(league, match), new Dictionary<StageId, StageStandingPenalties>())
            .Where(occupant => occupant.Kind == ResolutionProvenanceKind.Draw)
            .Select(occupant => (occupant.Target, occupant.EntryId, occupant.State))
            .ToArray();
        before.Should().NotBeEmpty();
        before.Should().OnlyContain(occupant => occupant.State != StructureResolutionFreshness.Perime);

        var held = () => ReleaseResolution.Plan(
            competition,
            grouped.Id,
            new ResolutionReleaseTarget(
                StructureResolutionOccupantTarget.Group,
                entries[0].Value,
                null,
                group.Id.Value),
            [league, grouped],
            new[] { league, grouped }.DrawsByStage(),
            matches,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());
        held.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseBlockedByDraw);
        var after = ResolutionFreshnessDetector.Inspect(competition, [league, grouped], new[] { league, grouped }.DrawsByStage(), Summaries(league, match), new Dictionary<StageId, StageStandingPenalties>())
            .Where(occupant => occupant.Kind == ResolutionProvenanceKind.Draw)
            .Select(occupant => (occupant.Target, occupant.EntryId, occupant.State))
            .ToArray();
        after.Should().BeEquivalentTo(before);
    }

    [Theory]
    [InlineData(StructureResolutionOccupantTarget.Group, StageStatus.Draft)]
    [InlineData(StructureResolutionOccupantTarget.Group, StageStatus.Ready)]
    [InlineData(StructureResolutionOccupantTarget.Group, StageStatus.Running)]
    [InlineData(StructureResolutionOccupantTarget.Group, StageStatus.Suspended)]
    [InlineData(StructureResolutionOccupantTarget.Group, StageStatus.Completed)]
    [InlineData(StructureResolutionOccupantTarget.Population, StageStatus.Draft)]
    [InlineData(StructureResolutionOccupantTarget.Population, StageStatus.Ready)]
    [InlineData(StructureResolutionOccupantTarget.Population, StageStatus.Running)]
    [InlineData(StructureResolutionOccupantTarget.Population, StageStatus.Suspended)]
    [InlineData(StructureResolutionOccupantTarget.Population, StageStatus.Completed)]
    public void An_unconfirmed_group_or_population_follows_the_phase_status(
        StructureResolutionOccupantTarget target,
        StageStatus status)
    {
        var (competition, league, terminal, entries, match) = Pair();
        var group = target == StructureResolutionOccupantTarget.Group
            ? terminal.AddGroup("A", _clock)
            : null;
        var destination = group is null
            ? PathDestination.ForPopulation(terminal.Id)
            : PathDestination.ForGroup(terminal.Id, group.Id);
        var path = new QualificationPath(
            1,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, 9),
            destination);
        league.ReplaceQualificationRules(new QualificationRules([path]), _clock);
        var provenance = new ResolutionProvenance(
            ResolutionProvenanceKind.Qualification,
            ResolutionPathIdentifier.ForQualification(league.Id, path),
            "seed");
        terminal.AddResolvedPopulationEntry(entries[0], _clock, provenance);
        if (group is not null)
        {
            terminal.ApplyResolvedGroupEntry(group.Id, entries[0], provenance);
        }

        if (terminal.Matchdays.Count == 0)
        {
            terminal.AddMatchday(1, _clock);
        }

        Move(terminal, status);
        var release = () => ReleaseResolution.Execute(
            competition,
            terminal.Id,
            new ResolutionReleaseTarget(target, entries[0].Value, null, group?.Id.Value),
            [league, terminal],
            new[] { league, terminal }.DrawsByStage(),
            [match],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        if (status == StageStatus.Completed)
        {
            release.Should().Throw<ApplicationFailureException>()
                .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseCompleted);
            terminal.CompositionEntries.Should().Contain(entry => entry.EntryId.Equals(entries[0]));
            return;
        }

        release.Should().NotThrow();
        terminal.Status.Should().Be(status);
        if (group is null)
        {
            terminal.CompositionEntries.Should().NotContain(entry => entry.EntryId.Equals(entries[0]));
        }
    }

    [Theory]
    [InlineData(StageStatus.Draft)]
    [InlineData(StageStatus.Ready)]
    [InlineData(StageStatus.Running)]
    [InlineData(StageStatus.Suspended)]
    [InlineData(StageStatus.Completed)]
    public void A_downstream_phase_of_any_status_does_not_block_the_release(StageStatus status)
    {
        var (competition, league, terminal, entries, match) = Pair();
        StampSlot(league, terminal, entries[0], 9);
        var downstream = Stage.Create(competition.Id, new StageName("Aval"), SampleRegulations.Standard(), _clock);
        downstream.AddMatchday(1, _clock);
        competition.AddStage(downstream.Id, _clock);
        Move(downstream, status);

        ReleaseResolution.Execute(
            competition,
            terminal.Id,
            SlotTarget(entries[0]),
            [league, terminal, downstream],
            new[] { league, terminal, downstream }.DrawsByStage(),
            [match],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        terminal.FindSlot("Champ")!.EntryId.Should().BeNull();
    }

    [Fact]
    public void A_penalty_that_confirms_the_team_again_refuses_confirmation_without_writing()
    {
        var (competition, league, terminal, entries, match) = Pair();
        StampSlot(league, terminal, entries[0], 1, minimumPoints: 3);
        var penalties = new StageStandingPenalties(league.Id);
        var penalty = penalties.AddPenalty(league.Capabilities, entries[0], 1, _clock);
        var penaltiesByStage = new Dictionary<StageId, StageStandingPenalties> { [league.Id] = penalties };
        var stages = new List<Stage> { league, terminal };
        var matches = new List<Match> { match };
        var target = SlotTarget(entries[0]);
        var preview = ReleaseResolution.Plan(competition, terminal.Id, target, stages, stages.DrawsByStage(), matches, _clock, penaltiesByStage);

        penalties.RemovePenalty(league.Capabilities, penalty.Id, _clock);
        var token = CascadeReplaceVersion.Compute(stages, matches, stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());

        var act = () => ReleaseResolution.Execute(
            competition, terminal.Id, target, stages, stages.DrawsByStage(), matches, _clock, penaltiesByStage);
        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.ResolutionReleaseNotIndeterminate);
        token.Should().NotBe(preview.VersionToken);
        terminal.FindSlot("Champ")!.EntryId.Should().Be(entries[0]);
    }

    [Fact]
    public void Releasing_a_group_in_draft_leaves_the_seat_reserved_for_the_feed()
    {
        var (competition, league, terminal, entries, match) = Pair();
        var group = terminal.AddGroup("A", _clock);
        terminal.SetPlacesPerGroup(2);
        var path = new QualificationPath(
            1,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, 9),
            PathDestination.ForGroup(terminal.Id, group.Id));
        league.ReplaceQualificationRules(new QualificationRules([path]), _clock);
        var provenance = new ResolutionProvenance(
            ResolutionProvenanceKind.Qualification,
            ResolutionPathIdentifier.ForQualification(league.Id, path),
            "seed");
        terminal.AddResolvedPopulationEntry(entries[0], _clock, provenance);
        terminal.AddResolvedPopulationEntry(entries[1], _clock, ResolutionProvenance.Unverified());
        terminal.ApplyResolvedGroupEntry(group.Id, entries[0], provenance);
        terminal.ApplyResolvedGroupEntry(
            group.Id,
            entries[1],
            new ResolutionProvenance(ResolutionProvenanceKind.Direct, "direct", "seed"));

        ReleaseResolution.Execute(
            competition,
            terminal.Id,
            new ResolutionReleaseTarget(
                StructureResolutionOccupantTarget.Group,
                entries[0].Value,
                null,
                group.Id.Value),
            [league, terminal],
            new[] { league, terminal }.DrawsByStage(),
            [match],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        group.EntryIds.Should().Equal(entries[1]);
        var pending = GroupPendingFeeds.CountUnresolved(terminal, [league, terminal], group.Id);
        var seat = ManualGroupSeatRules.Project(
            terminal,
            terminal.DrawsOf(),
            [league, terminal],
            group,
            2,
            null,
            [.. terminal.CompositionEntries.Select(entry => entry.EntryId)],
            [],
            pending);
        seat.SeatMode.Should().Be(GroupSeatModes.Reserved);
    }

    [Fact]
    public void An_unconfirmed_qualification_is_releasable_and_a_current_one_is_not()
    {
        var (competition, league, terminal, entries, match) = Pair();
        StampSlot(league, terminal, entries[0], 9);

        var occupants = ResolutionFreshnessDetector.Evaluate(
            competition,
            [league, terminal],
            new[] { league, terminal }.DrawsByStage(),
            Summaries(league, match),
            new Dictionary<StageId, StageStandingPenalties>()).SelectMany(pair => pair.Value);

        occupants.Should().Contain(occupant =>
            occupant.SlotKey == "Champ" && occupant.Releasable);
        StampSlot(league, terminal, entries[0], 1);
        ResolutionFreshnessDetector.Evaluate(competition, [league, terminal], new[] { league, terminal }.DrawsByStage(), Summaries(league, match), new Dictionary<StageId, StageStandingPenalties>())
            .SelectMany(pair => pair.Value)
            .Should().Contain(occupant => occupant.SlotKey == "Champ" && !occupant.Releasable);
    }

    private (Competition Competition, Stage League, Stage Terminal, EntryId[] Entries, Match Match) Pair()
    {
        var competition = CreateCompetition.Execute($"Release {Guid.NewGuid():N}", _clock);
        var entries = new[]
        {
            AddEntry.Execute(competition, "Nord", _clock).Id, AddEntry.Execute(competition, "Sud", _clock).Id
        };
        var league = Stage.Create(competition.Id, new StageName("League"), SampleRegulations.Standard(), _clock);
        league.AddMatchday(1, _clock);
        competition.AddStage(league.Id, _clock);
        var terminal = Stage.Create(competition.Id, new StageName("Terminal"), SampleRegulations.Standard(), _clock);
        terminal.AddSlot("Champ");
        competition.AddStage(terminal.Id, _clock);
        var match = Match.Create(competition.Id, league.Id, entries[0], entries[1], _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        return (competition, league, terminal, entries, match);
    }

    private void StampSlot(
        Stage league,
        Stage terminal,
        EntryId occupant,
        int position,
        string slot = "Champ",
        int? minimumPoints = null)
    {
        var path = new QualificationPath(
            1,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, position),
            PathDestination.ForSlot(terminal.Id, slot),
            minimumPoints is { } points ? QualificationCondition.PointsAtLeast(points) : null);
        league.ReplaceQualificationRules(new QualificationRules([path]), _clock);
        var provenance = new ResolutionProvenance(
            ResolutionProvenanceKind.Qualification,
            ResolutionPathIdentifier.ForQualification(league.Id, path),
            "seed");
        if (terminal.CompositionEntries.All(entry => !entry.EntryId.Equals(occupant)))
        {
            terminal.AddResolvedPopulationEntry(occupant, _clock, provenance);
        }

        terminal.ApplyResolvedEntry(slot, occupant, _clock, provenance);
    }

    private QualificationPath PopulationPath(Stage league, Stage terminal, int position)
    {
        var path = new QualificationPath(
            1,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, position),
            PathDestination.ForPopulation(terminal.Id));
        league.ReplaceQualificationRules(new QualificationRules([path]), _clock);
        return path;
    }

    private (Competition Competition, Stage Source, Stage Destination, Match Match, Fixture Fixture, EntryId Winner)
        Progression()
    {
        var competition = CreateCompetition.Execute("Progression release", _clock);
        var winner = AddEntry.Execute(competition, "Nord", _clock).Id;
        var other = AddEntry.Execute(competition, "Sud", _clock).Id;
        var source = Stage.Create(competition.Id, new StageName("Barrage"), SampleRegulations.Standard(), _clock);
        source.AddRound("Tour", new TieFormat(TieFormat.SingleLeg, false), _clock);
        source.AddSlot("A");
        source.AddSlot("B");
        source.ReplaceBracketPairs([new BracketPair("P1", "A", "B")]);
        competition.AddStage(source.Id, _clock);
        source.AddResolvedPopulationEntry(winner, _clock, ResolutionProvenance.Unverified());
        source.AddResolvedPopulationEntry(other, _clock, ResolutionProvenance.Unverified());
        source.AssignEntryToSlot("A", winner, CompetitionInboundFeeds.For(source, source), _clock);
        source.AssignEntryToSlot("B", other, CompetitionInboundFeeds.For(source, source), _clock);
        var fixture = source.AddFixture(source.Rounds[0].Id, _clock, "A", "B", "P1");
        var match = Match.Create(competition.Id, source.Id, winner, other, _clock);
        source.AttachMatch(fixture.Id, match.Id, 1, _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        var destination = Stage.Create(competition.Id, new StageName("Suite"), SampleRegulations.Standard(), _clock);
        destination.AddSlot("Jouer");
        competition.AddStage(destination.Id, _clock);
        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(destination.Id, "Jouer"))
            ]),
            _clock,
            [source, destination]);
        return (competition, source, destination, match, fixture, winner);
    }

    private void Move(Stage stage, StageStatus status)
    {
        if (status == StageStatus.Draft)
        {
            return;
        }

        if (stage.Matchdays.Count == 0 && stage.Rounds.Count == 0 && stage.Groups.Count == 0)
        {
            stage.AddMatchday(1, _clock);
        }

        if (stage.Status == StageStatus.Draft)
        {
            stage.Prepare(_clock);
        }

        if (status == StageStatus.Ready)
        {
            return;
        }

        if (stage.Status == StageStatus.Ready)
        {
            stage.Start(_clock, []);
        }

        switch (status)
        {
            case StageStatus.Running:
                return;
            case StageStatus.Suspended:
                stage.Suspend(_clock);
                return;
            default:
                stage.Complete(_clock);
                break;
        }
    }
}

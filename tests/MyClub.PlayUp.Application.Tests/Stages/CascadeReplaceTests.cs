// -----------------------------------------------------------------------
// <copyright file="CascadeReplaceTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Stages.CascadeReplace;
using MyClub.PlayUp.Application.Standings;
using MyClub.PlayUp.Application.Tests;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Domain.Standings;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class CascadeReplaceTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 11, 5, 16, 0, 0, TimeSpan.Zero));

    private static QualificationPath OverallPath(int position, StageId destinationId, string? slot)
    {
        var destination = slot is null
            ? PathDestination.ForPopulation(destinationId)
            : PathDestination.ForSlot(destinationId, slot);
        return new QualificationPath(
            position,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, position),
            destination);
    }

    private static CascadeReplaceTarget SlotTarget(Stage stage, string slot) =>
        new(
            StructureResolutionOccupantTarget.Slot,
            stage.FindSlot(slot)!.EntryId!.Value.Value,
            slot,
            null);

    private static string DisplayName(Competition competition, EntryId entryId) =>
        competition.Entries.Single(entry => entry.Id.Equals(entryId)).DisplayName;

    private static void BlankDisplayName(Competition competition, EntryId entryId)
    {
        var entry = competition.Entries.Single(candidate => candidate.Id.Equals(entryId));
        typeof(CompetitionEntry)
            .GetProperty(nameof(CompetitionEntry.DisplayName))!
            .GetSetMethod(true)!
            .Invoke(entry, [string.Empty]);
    }

    [Fact]
    public void Cup_three_rounds_replaces_the_finalist_and_invalidates_only_the_final()
    {
        var (competition, stages, quarter, semi, final, entries, quarterMatch, semiMatch, finalMatch) =
            CupThreeRounds();
        var oldFinalist = final.FindSlot("F-A")!.EntryId!.Value;
        semiMatch.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 2)), _clock);
        var newFinalist = entries[2];
        var loaded = new List<Match> { quarterMatch, semiMatch, finalMatch };

        var planned = CascadeReplace.Plan(
            competition,
            final.Id,
            SlotTarget(final, "F-A"),
            stages,
            stages.DrawsByStage(),
            loaded,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        final.FindSlot("F-A")!.EntryId.Should().Be(oldFinalist);
        finalMatch.Status.Should().Be(MatchStatus.Finished);
        finalMatch.Result.Should().NotBeNull();
        finalMatch.RecordedGoals.Should().NotBeEmpty();

        var result = CascadeReplace.Execute(
            competition,
            final.Id,
            SlotTarget(final, "F-A"),
            stages,
            stages.DrawsByStage(),
            loaded,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());
        planned.VersionToken.Should().Be(result.VersionToken);
        planned.PlayedMatches.Should().BeEquivalentTo(result.PlayedMatches);
        planned.Replacements.Should().BeEquivalentTo(result.Replacements);

        final.FindSlot("F-A")!.EntryId.Should().Be(newFinalist);
        final.FindSlot("F-A")!.EntryId.Should().NotBe(oldFinalist);
        final.FindSlot("F-B")!.EntryId.Should().Be(entries[3]);
        semi.FindSlot("SF-A")!.EntryId.Should().Be(entries[0]);
        semi.FindSlot("SF-B")!.EntryId.Should().Be(entries[2]);
        quarter.FindSlot("QF-A")!.EntryId.Should().Be(entries[0]);
        finalMatch.Status.Should().Be(MatchStatus.Scheduled);
        finalMatch.Result.Should().BeNull();
        finalMatch.HomeEntryId.Should().Be(newFinalist);
        finalMatch.RecordedGoals.Should().BeEmpty();
        finalMatch.DeclaredParticipations.Should().BeEmpty();
        semiMatch.Status.Should().Be(MatchStatus.Finished);
        semiMatch.Result!.Score.Should().Be(new Score(0, 2));
        quarterMatch.Status.Should().Be(MatchStatus.Finished);
        result.PlayedMatches.Should().ContainSingle().Which.MatchId.Should().Be(finalMatch.Id.Value);
        StandingMatchAssembler.Assemble([finalMatch]).Should().BeEmpty();
        final.CompositionEntries.Should().NotContain(entry => entry.EntryId.Equals(oldFinalist));
    }

    [Fact]
    public void Unplayed_downstream_match_is_overwritten_without_a_played_warning()
    {
        var (competition, league, cup, entries, matches) = LeagueFeed(2);
        var fixture = CupRound(cup, "F-A", "F-B");
        ApplyOverall(league, cup, entries, matches, 1, "F-A");
        var applied = cup.FindSlot("F-A")!.EntryId!.Value;
        var match = Match.Create(competition.Id, cup.Id, applied, null, _clock);
        cup.AttachMatch(fixture.Id, match.Id, 1, _clock);
        SetScore(matches, entries[0], entries[1], 0, 2);

        var result = CascadeReplace.Execute(
            competition,
            cup.Id,
            SlotTarget(cup, "F-A"),
            [league, cup],
            new[] { league, cup }.DrawsByStage(),
            [.. matches, match],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        result.PlayedMatches.Should().BeEmpty();
        match.Status.Should().Be(MatchStatus.Scheduled);
        match.HomeEntryId.Should().Be(entries[1]);
        cup.FindSlot("F-A")!.EntryId.Should().Be(entries[1]);
    }

    [Fact]
    public void Played_match_names_stay_on_the_entries_captured_before_execute()
    {
        var (competition, stages, _, _, final, entries, quarterMatch, semiMatch, finalMatch) =
            CupThreeRounds();
        semiMatch.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 2)), _clock);
        var homeName = DisplayName(competition, entries[0]);
        var awayName = DisplayName(competition, entries[3]);
        var loaded = new List<Match> { quarterMatch, semiMatch, finalMatch };

        var planned = CascadeReplace.Plan(
            competition,
            final.Id,
            SlotTarget(final, "F-A"),
            stages,
            stages.DrawsByStage(),
            loaded,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());
        var plannedRow = planned.PlayedMatches.Should().ContainSingle().Subject;
        plannedRow.HomeEntryId.Should().Be(entries[0].Value);
        plannedRow.AwayEntryId.Should().Be(entries[3].Value);
        plannedRow.HomeName.Should().Be(homeName);
        plannedRow.AwayName.Should().Be(awayName);
        plannedRow.StageName.Should().Be("Final");
        plannedRow.LegIndex.Should().BeNull();

        var executed = CascadeReplace.Execute(
            competition,
            final.Id,
            SlotTarget(final, "F-A"),
            stages,
            stages.DrawsByStage(),
            loaded,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        executed.PlayedMatches.Should().ContainSingle().Which.Should().BeEquivalentTo(plannedRow);
        finalMatch.HomeEntryId.Should().Be(entries[2]);
        executed.PlayedMatches[0].HomeEntryId.Should().Be(entries[0].Value);
        executed.PlayedMatches[0].HomeName.Should().Be(homeName);
    }

    [Fact]
    public void A_two_leg_tie_exposes_each_leg_and_the_match_home_and_away()
    {
        var (competition, league, cup, entries, matches) = LeagueFeed(2);
        var opponent = AddEntry.Execute(competition, "Gamma", _clock).Id;
        ApplyOverall(league, cup, entries, matches, 1, "Champ");
        var applied = cup.FindSlot("Champ")!.EntryId!.Value;
        var appliedName = DisplayName(competition, applied);
        cup.AddSlot("Finalist");
        var round = cup.AddRound("Final", new TieFormat(TieFormat.TwoLegs, true), _clock);
        cup.ReplaceBracketPairs([new BracketPair("P1", "Champ", "Finalist")]);
        var fixture = cup.AddFixture(round.Id, _clock, "Champ", "Finalist", "P1");
        cup.AddResolvedPopulationEntry(opponent, _clock, ResolutionProvenance.Unverified());
        cup.AssignEntryToSlot("Finalist", opponent, CompetitionInboundFeeds.For(cup, cup), _clock);
        var leg1 = Match.Create(competition.Id, cup.Id, applied, opponent, _clock);
        var leg2 = Match.Create(competition.Id, cup.Id, opponent, applied, _clock);
        cup.AttachMatch(fixture.Id, leg1.Id, 1, _clock);
        cup.AttachMatch(fixture.Id, leg2.Id, 2, _clock);
        leg1.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        leg2.Finish(new MatchResult(ResultType.Played, new Score(0, 1)), _clock);
        SetScore(matches, entries[0], entries[1], 0, 2);
        var loaded = matches.Append(leg1).Append(leg2).ToArray();

        var planned = CascadeReplace.Plan(
            competition,
            cup.Id,
            SlotTarget(cup, "Champ"),
            [league, cup],
            new[] { league, cup }.DrawsByStage(),
            loaded,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());
        var executed = CascadeReplace.Execute(
            competition,
            cup.Id,
            SlotTarget(cup, "Champ"),
            [league, cup],
            new[] { league, cup }.DrawsByStage(),
            loaded,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        executed.PlayedMatches.Should().BeEquivalentTo(planned.PlayedMatches);
        executed.PlayedMatches.Should().HaveCount(2);
        var first = executed.PlayedMatches.Single(row => row.MatchId == leg1.Id.Value);
        var second = executed.PlayedMatches.Single(row => row.MatchId == leg2.Id.Value);
        first.LegIndex.Should().Be(1);
        first.HomeName.Should().Be(appliedName);
        first.AwayName.Should().Be("Gamma");
        first.StageName.Should().Be("Terminal");
        second.LegIndex.Should().Be(2);
        second.HomeName.Should().Be("Gamma");
        second.AwayName.Should().Be(appliedName);
        second.HomeEntryId.Should().Be(opponent.Value);
        second.AwayEntryId.Should().Be(applied.Value);
        leg2.HomeEntryId.Should().Be(opponent);
        leg2.AwayEntryId.Should().NotBe(applied);
        leg1.HomeEntryId.Should().NotBe(applied);
    }

    [Fact]
    public void A_missing_entry_or_a_blank_name_stays_null()
    {
        var (competition, league, cup, entries, matches) = LeagueFeed(2);
        var ghost = EntryId.New();
        var fixture = CupRound(cup, "Champ", "Finalist");
        ApplyOverall(league, cup, entries, matches, 1, "Champ");
        var applied = cup.FindSlot("Champ")!.EntryId!.Value;
        Direct(cup, "Finalist", ghost);
        var match = Match.Create(competition.Id, cup.Id, applied, ghost, _clock);
        cup.AttachMatch(fixture.Id, match.Id, 1, _clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        SetScore(matches, entries[0], entries[1], 0, 2);
        BlankDisplayName(competition, applied);
        var loaded = new List<Match>(matches) { match };

        var planned = CascadeReplace.Plan(
            competition,
            cup.Id,
            SlotTarget(cup, "Champ"),
            [league, cup],
            new[] { league, cup }.DrawsByStage(),
            loaded,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        var row = planned.PlayedMatches.Should().ContainSingle().Subject;
        row.HomeEntryId.Should().Be(applied.Value);
        row.AwayEntryId.Should().Be(ghost.Value);
        row.HomeName.Should().BeNull();
        row.AwayName.Should().BeNull();
    }

    [Fact]
    public void Several_attachments_expose_the_leg_when_the_format_is_a_single_leg()
    {
        var (competition, league, cup, entries, matches) = LeagueFeed(2);
        var opponent = AddEntry.Execute(competition, "Gamma", _clock).Id;
        var fixture = CupRound(cup, "Champ", "Finalist");
        ApplyOverall(league, cup, entries, matches, 1, "Champ");
        var applied = cup.FindSlot("Champ")!.EntryId!.Value;
        Direct(cup, "Finalist", opponent);
        var leg1 = Match.Create(competition.Id, cup.Id, applied, opponent, _clock);
        var leg2 = Match.Create(competition.Id, cup.Id, opponent, applied, _clock);
        cup.AttachMatch(fixture.Id, leg1.Id, 1, _clock);
        cup.AttachMatch(fixture.Id, leg2.Id, 2, _clock);
        leg1.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        leg2.Finish(new MatchResult(ResultType.Played, new Score(0, 1)), _clock);
        SetScore(matches, entries[0], entries[1], 0, 2);
        var loaded = matches.Append(leg1).Append(leg2).ToArray();

        var planned = CascadeReplace.Plan(
            competition,
            cup.Id,
            SlotTarget(cup, "Champ"),
            [league, cup],
            new[] { league, cup }.DrawsByStage(),
            loaded,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        cup.Rounds[0].TieFormat!.NumberOfLegs.Should().Be(TieFormat.SingleLeg);
        planned.PlayedMatches.Should().HaveCount(2);
        planned.PlayedMatches.Single(row => row.MatchId == leg1.Id.Value).LegIndex.Should().Be(1);
        planned.PlayedMatches.Single(row => row.MatchId == leg2.Id.Value).LegIndex.Should().Be(2);
    }

    [Fact]
    public void Transitive_group_chain_replaces_the_middle_member_and_the_final_slot()
    {
        var competition = CreateCompetition.Execute("Chain", _clock);
        var entries = AddTeams(competition, 2);
        var groups = Stage.Create(competition.Id, new StageName("Groups"), SampleRegulations.Standard(), _clock);
        var group = groups.AddGroup("A", _clock);
        groups.AssignEntryToGroup(group.Id, entries[0]);
        groups.AssignEntryToGroup(group.Id, entries[1]);
        competition.AddStage(groups.Id, _clock);
        var groupMatch = Match.Create(competition.Id, groups.Id, entries[0], entries[1], _clock);
        groupMatch.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        var standing = CalculateStanding.Execute(
            [entries[0], entries[1]],
            [groupMatch],
            groups.Regulation.StandingRules!,
            []);

        var middle = Stage.Create(competition.Id, new StageName("Middle"), SampleRegulations.Standard(), _clock);
        var middleGroup = middle.AddGroup("M", _clock);
        competition.AddStage(middle.Id, _clock);
        var final = Stage.Create(competition.Id, new StageName("Final"), SampleRegulations.Standard(), _clock);
        final.AddSlot("Champ");
        competition.AddStage(final.Id, _clock);
        var stages = new List<Stage> { groups, middle, final };

        groups.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.FromGroup(group.Id),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForGroup(middle.Id, middleGroup.Id))
            ]),
            _clock);
        ApplyQualification.Execute(
            groups,
            null,
            new Dictionary<GroupId, Standing> { [group.Id] = standing },
            stages,
            new Dictionary<StageId, StageStandingPenalties>(),
            _clock);
        var qualified = middleGroup.EntryIds.Should().ContainSingle().Subject;
        var middleStanding = CalculateStanding.Execute(
            [.. middleGroup.EntryIds],
            Array.Empty<Match>(),
            middle.Regulation.StandingRules!,
            []);
        middle.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.FromGroup(middleGroup.Id),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForSlot(final.Id, "Champ"))
            ]),
            _clock);
        ApplyQualification.Execute(
            middle,
            null,
            new Dictionary<GroupId, Standing> { [middleGroup.Id] = middleStanding },
            stages,
            new Dictionary<StageId, StageStandingPenalties>(),
            _clock);
        groupMatch.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 2)), _clock);
        var finalist = final.FindSlot("Champ")!.EntryId;

        var planned = CascadeReplace.Plan(
            competition,
            middle.Id,
            new CascadeReplaceTarget(
                StructureResolutionOccupantTarget.Group,
                qualified.Value,
                null,
                middleGroup.Id.Value),
            stages,
            stages.DrawsByStage(),
            [groupMatch],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        middleGroup.EntryIds.Should().ContainSingle().Which.Should().Be(qualified);
        final.FindSlot("Champ")!.EntryId.Should().Be(finalist);

        var result = CascadeReplace.Execute(
            competition,
            middle.Id,
            new CascadeReplaceTarget(
                StructureResolutionOccupantTarget.Group,
                qualified.Value,
                null,
                middleGroup.Id.Value),
            stages,
            stages.DrawsByStage(),
            [groupMatch],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());
        planned.VersionToken.Should().Be(result.VersionToken);
        planned.PlayedMatches.Should().BeEquivalentTo(result.PlayedMatches);
        planned.Replacements.Should().BeEquivalentTo(result.Replacements);

        middleGroup.EntryIds.Should().ContainSingle().Which.Should().Be(entries[1]);
        middle.CompositionEntries.Should().NotContain(entry => entry.EntryId.Equals(entries[0]));
        final.FindSlot("Champ")!.EntryId.Should().Be(entries[1]);
        final.CompositionEntries.Should().NotContain(entry => entry.EntryId.Equals(entries[0]));
    }

    [Fact]
    public void Cascade_refuses_a_fifth_member_in_a_group_of_four()
    {
        var competition = CreateCompetition.Execute("Cap", _clock);
        var entries = AddTeams(competition, 6);
        var groups = Stage.Create(competition.Id, new StageName("Groups"), SampleRegulations.Standard(), _clock);
        var group = groups.AddGroup("A", _clock);
        groups.AssignEntryToGroup(group.Id, entries[0]);
        groups.AssignEntryToGroup(group.Id, entries[1]);
        competition.AddStage(groups.Id, _clock);
        var groupMatch = Match.Create(competition.Id, groups.Id, entries[0], entries[1], _clock);
        groupMatch.Finish(new MatchResult(ResultType.Played, new Score(2, 0)), _clock);
        var standing = CalculateStanding.Execute(
            [entries[0], entries[1]],
            [groupMatch],
            groups.Regulation.StandingRules!,
            []);

        var middle = Stage.Create(competition.Id, new StageName("Middle"), SampleRegulations.Standard(), _clock);
        var middleGroup = middle.AddGroup("M", 5, _clock);
        competition.AddStage(middle.Id, _clock);
        for (var index = 2; index < 6; index++)
        {
            middle.AssignEntryToGroup(middleGroup.Id, entries[index]);
        }

        groups.ReplaceQualificationRules(
            new QualificationRules(
            [
                new QualificationPath(
                    1,
                    QualificationSource.FromGroup(group.Id),
                    new QualificationSelection(SelectionMode.Position, 1),
                    PathDestination.ForGroup(middle.Id, middleGroup.Id))
            ]),
            _clock);
        ApplyQualification.Execute(
            groups,
            null,
            new Dictionary<GroupId, Standing> { [group.Id] = standing },
            [groups, middle],
            new Dictionary<StageId, StageStandingPenalties>(),
            _clock);
        middleGroup.EntryIds.Should().Contain(entries[0]);
        middle.SetPlacesPerGroup(4);
        groupMatch.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 2)), _clock);

        var act = () => CascadeReplace.Execute(
            competition,
            middle.Id,
            new CascadeReplaceTarget(
                StructureResolutionOccupantTarget.Group,
                entries[0].Value,
                null,
                middleGroup.Id.Value),
            [groups, middle],
            new[] { groups, middle }.DrawsByStage(),
            [groupMatch],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.GroupFull);
        middleGroup.EntryIds.Should().NotContain(entries[1]);
    }

    [Fact]
    public void Live_downstream_match_blocks_the_plan_and_the_command()
    {
        var (competition, league, cup, entries, matches) = LeagueFeed(2);
        var third = AddEntry.Execute(competition, "Gamma", _clock).Id;
        var fixture = CupRound(cup, "Champ", "Finalist");
        ApplyOverall(league, cup, entries, matches, 1, "Champ");
        Direct(cup, "Finalist", third);
        var applied = cup.FindSlot("Champ")!.EntryId!.Value;
        var match = Match.Create(competition.Id, cup.Id, applied, third, _clock);
        cup.AttachMatch(fixture.Id, match.Id, 1, _clock);
        match.Start(_clock);
        SetScore(matches, entries[0], entries[1], 0, 2);
        var loaded = new List<Match>(matches) { match };

        var plan = () => CascadeReplace.Plan(
            competition,
            cup.Id,
            SlotTarget(cup, "Champ"),
            [league, cup],
            new[] { league, cup }.DrawsByStage(),
            loaded,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());
        var execute = () => CascadeReplace.Execute(
            competition,
            cup.Id,
            SlotTarget(cup, "Champ"),
            [league, cup],
            new[] { league, cup }.DrawsByStage(),
            loaded,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        plan.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.CascadeReplaceLiveBlocked);
        execute.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.CascadeReplaceLiveBlocked);
        match.Status.Should().Be(MatchStatus.Live);
        match.HomeEntryId.Should().Be(applied);
        cup.FindSlot("Champ")!.EntryId.Should().Be(applied);
    }

    [Fact]
    public void Completed_phase_blocks_the_cascade()
    {
        var (competition, league, terminal, entries, matches) = LeagueFeed(2);
        ApplyOverall(league, terminal, entries, matches, 1, "Champ");
        terminal.AddMatchday(1, _clock);
        PrepareStage.Execute(terminal, new[] { league, terminal }.DrawsByStage(), [league, terminal], _clock);
        terminal.Start(_clock, []);
        terminal.Complete(_clock);
        SetScore(matches, entries[0], entries[1], 0, 2);

        var act = () => CascadeReplace.Execute(
            competition,
            terminal.Id,
            SlotTarget(terminal, "Champ"),
            [league, terminal],
            new[] { league, terminal }.DrawsByStage(),
            matches,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.CascadeReplaceCompleted);
    }

    [Fact]
    public void Direct_assignment_is_refused()
    {
        var (competition, league, terminal, entries, matches) = LeagueFeed(2);
        terminal.AddSlot("Direct");
        terminal.AddResolvedPopulationEntry(entries[1], _clock, ResolutionProvenance.Unverified());
        terminal.AssignEntryToSlot("Direct", entries[1], CompetitionInboundFeeds.For(terminal, terminal), _clock);

        var act = () => CascadeReplace.Execute(
            competition,
            terminal.Id,
            new CascadeReplaceTarget(
                StructureResolutionOccupantTarget.Slot,
                entries[1].Value,
                "Direct",
                null),
            [league, terminal],
            new[] { league, terminal }.DrawsByStage(),
            matches,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.CascadeReplaceDirectAssignment);
    }

    [Fact]
    public void Mutual_qualification_is_a_cycle()
    {
        var competition = CreateCompetition.Execute("Cycle", _clock);
        var entries = AddTeams(competition, 2);
        var alpha = Stage.Create(competition.Id, new StageName("Alpha"), SampleRegulations.Standard(), _clock);
        var beta = Stage.Create(competition.Id, new StageName("Beta"), SampleRegulations.Standard(), _clock);
        alpha.AddMatchday(1, _clock);
        beta.AddMatchday(1, _clock);
        competition.AddStage(alpha.Id, _clock);
        competition.AddStage(beta.Id, _clock);
        var alphaMatches = RoundRobin(alpha, entries);
        var betaMatches = RoundRobin(beta, entries);
        ApplyOverall(alpha, beta, entries, alphaMatches, 1, null);
        ApplyOverall(beta, alpha, entries, betaMatches, 1, null);
        alpha.ReplaceQualificationRules(
            new QualificationRules([OverallPath(2, beta.Id, null)]),
            _clock);
        var stored = beta.CompositionEntries.Should().ContainSingle().Subject.EntryId;

        var act = () => CascadeReplace.Execute(
            competition,
            beta.Id,
            new CascadeReplaceTarget(
                StructureResolutionOccupantTarget.Population,
                stored.Value,
                null,
                null),
            [alpha, beta],
            new[] { alpha, beta }.DrawsByStage(),
            [.. alphaMatches, .. betaMatches],
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        act.Should().Throw<ApplicationFailureException>()
            .Which.Code.Should().Be(ApplicationErrorCodes.CascadeReplaceCycle);
    }

    [Fact]
    public void Replacement_changes_the_confirmation_token()
    {
        var (competition, league, terminal, entries, matches) = LeagueFeed(2);
        ApplyOverall(league, terminal, entries, matches, 1, "Champ");
        SetScore(matches, entries[0], entries[1], 0, 2);
        var stages = new List<Stage> { league, terminal };
        var first = CascadeReplace.Execute(
            competition,
            terminal.Id,
            SlotTarget(terminal, "Champ"),
            stages,
            stages.DrawsByStage(),
            matches,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());

        var act = () =>
        {
            var current = CascadeReplaceVersion.Compute(stages, matches, stages.DrawsByStage(), new Dictionary<StageId, StageStandingPenalties>());
            current.Should().NotBe(first.VersionToken);
        };

        act.Should().NotThrow();
        terminal.FindSlot("Champ")!.EntryId.Should().Be(entries[1]);
    }

    private (
        Competition Competition,
        List<Stage> Stages,
        Stage Quarter,
        Stage Semi,
        Stage Final,
        EntryId[] Entries,
        Match QuarterMatch,
        Match SemiMatch,
        Match FinalMatch) CupThreeRounds()
    {
        var competition = CreateCompetition.Execute("Cup 3", _clock);
        var entries = AddTeams(competition, 4);
        var quarter = Stage.Create(competition.Id, new StageName("Quarter"), SampleRegulations.Standard(), _clock);
        var semi = Stage.Create(competition.Id, new StageName("Semi"), SampleRegulations.Standard(), _clock);
        var final = Stage.Create(competition.Id, new StageName("Final"), SampleRegulations.Standard(), _clock);
        competition.AddStage(quarter.Id, _clock);
        competition.AddStage(semi.Id, _clock);
        competition.AddStage(final.Id, _clock);
        var stages = new List<Stage> { quarter, semi, final };

        var quarterFixture = CupRound(quarter, "QF-A", "QF-B");
        Direct(quarter, "QF-A", entries[0]);
        Direct(quarter, "QF-B", entries[1]);
        var quarterMatch = Play(competition, quarter, quarterFixture, entries[0], entries[1], 1, 0);
        Progress(quarter, quarterFixture, quarterMatch, semi, "SF-A", stages);

        var semiFixture = CupRound(semi, "SF-A", "SF-B");
        Direct(semi, "SF-B", entries[2]);
        var semiMatch = Play(competition, semi, semiFixture, entries[0], entries[2], 2, 0);
        Progress(semi, semiFixture, semiMatch, final, "F-A", stages);

        var finalFixture = CupRound(final, "F-A", "F-B");
        Direct(final, "F-B", entries[3]);
        var finalMatch = Play(competition, final, finalFixture, entries[0], entries[3], 3, 0);
        var scorer = MemberId.New();
        finalMatch.AddDeclaredParticipation(scorer, Side.Home, CompositionStatus.Starter, _clock, 9);
        finalMatch.RecordGoal(scorer, Side.Home, _clock);
        return (competition, stages, quarter, semi, final, entries, quarterMatch, semiMatch, finalMatch);
    }

    private void Progress(
        Stage source,
        Fixture fixture,
        Match match,
        Stage destination,
        string slot,
        IReadOnlyList<Stage> stages)
    {
        if (destination.FindSlot(slot) is null)
        {
            destination.AddSlot(slot);
        }

        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath(
                    "P1",
                    ProgressionOutcome.Winner,
                    new PathDestination(destination.Id, slot))
            ]),
            _clock,
            [source, destination]);
        ApplyProgressionOutcome.Execute(source, fixture.Id, [match], stages, _clock);
    }

    private Match Play(
        Competition competition,
        Stage stage,
        Fixture fixture,
        EntryId home,
        EntryId away,
        int homeGoals,
        int awayGoals)
    {
        var match = Match.Create(competition.Id, stage.Id, home, away, _clock);
        stage.AttachMatch(fixture.Id, match.Id, 1, _clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(homeGoals, awayGoals)), _clock);
        return match;
    }

    private void Direct(Stage stage, string slot, EntryId entry)
    {
        stage.AddResolvedPopulationEntry(entry, _clock, ResolutionProvenance.Unverified());
        stage.AssignEntryToSlot(slot, entry, CompetitionInboundFeeds.For(stage, stage), _clock);
    }

    private Fixture CupRound(Stage stage, string slotA, string slotB)
    {
        stage.AddRound("R", new TieFormat(TieFormat.SingleLeg, false), _clock);
        if (stage.FindSlot(slotA) is null)
        {
            stage.AddSlot(slotA);
        }

        if (stage.FindSlot(slotB) is null)
        {
            stage.AddSlot(slotB);
        }

        stage.ReplaceBracketPairs([new BracketPair("P1", slotA, slotB)]);
        return stage.AddFixture(stage.Rounds[0].Id, _clock, slotA, slotB, "P1");
    }

    private (Competition Competition, Stage League, Stage Terminal, EntryId[] Entries, List<Match> Matches) LeagueFeed(
        int teams)
    {
        var competition = CreateCompetition.Execute($"League {teams} {Guid.NewGuid():N}", _clock);
        var entries = AddTeams(competition, teams);
        var league = Stage.Create(competition.Id, new StageName("League"), SampleRegulations.Standard(), _clock);
        league.AddMatchday(1, _clock);
        competition.AddStage(league.Id, _clock);
        var terminal = Stage.Create(competition.Id, new StageName("Terminal"), SampleRegulations.Standard(), _clock);
        terminal.AddSlot("Champ");
        competition.AddStage(terminal.Id, _clock);
        return (competition, league, terminal, entries, RoundRobin(league, entries));
    }

    private void ApplyOverall(
        Stage source,
        Stage destination,
        EntryId[] entries,
        IReadOnlyList<Match> matches,
        int position,
        string? slot)
    {
        var standing = CalculateStanding.Execute(entries, matches, source.Regulation.StandingRules!, []);
        source.ReplaceQualificationRules(
            new QualificationRules([OverallPath(position, destination.Id, slot)]),
            _clock);
        ApplyQualification.Execute(source, standing, [source, destination], new Dictionary<StageId, StageStandingPenalties>(), _clock);
    }

    private EntryId[] AddTeams(Competition competition, int count)
    {
        var ids = new EntryId[count];
        for (var index = 0; index < count; index++)
        {
            ids[index] = AddEntry.Execute(competition, $"T{index}", _clock).Id;
        }

        Array.Sort(ids, (left, right) => left.Value.CompareTo(right.Value));
        return ids;
    }

    private List<Match> RoundRobin(Stage stage, EntryId[] entries)
    {
        var matches = new List<Match>();
        for (var home = 0; home < entries.Length; home++)
        {
            for (var away = home + 1; away < entries.Length; away++)
            {
                var match = Match.Create(stage.CompetitionId, stage.Id, entries[home], entries[away], _clock);
                match.Finish(new MatchResult(ResultType.Played, new Score(entries.Length - home, 0)), _clock);
                matches.Add(match);
            }
        }

        return matches;
    }

    private void SetScore(IReadOnlyList<Match> matches, EntryId home, EntryId away, int homeGoals, int awayGoals)
    {
        var match = matches.Single(candidate =>
            candidate.HomeEntryId.Equals(home) && candidate.AwayEntryId.Equals(away));
        match.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(homeGoals, awayGoals)), _clock);
    }

    [Fact]
    public void Full_freshness_analysis_count_for_cascade_does_not_grow_with_tree_depth()
    {
        var shallow = ResolutionFreshnessAnalysisCount.Measure(PlanCascadeOnCupThreeRounds);
        var deep = ResolutionFreshnessAnalysisCount.Measure(PlanCascadeOnCupTreeLot3);

        shallow.Should().Be(deep, "cascade plan must not add a full analysis per layer");
        shallow.Should().Be(1);
    }

    private void PlanCascadeOnCupThreeRounds()
    {
        var (competition, stages, _, _, final, _, quarterMatch, semiMatch, finalMatch) = CupThreeRounds();
        semiMatch.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 2)), _clock);
        var loaded = new List<Match> { quarterMatch, semiMatch, finalMatch };
        CascadeReplace.Plan(
            competition,
            final.Id,
            SlotTarget(final, "F-A"),
            stages,
            stages.DrawsByStage(),
            loaded,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());
    }

    private void PlanCascadeOnCupTreeLot3()
    {
        var matches = new List<Match>();
        var (competition, stage) = CupTreeLot3TestScaffold.ConfigureEightTeamThreeRoundCup(_clock);
        CupTreeLot3TestScaffold.FillEntryRoundSlots(competition, stage, _clock, 4);
        PrepareStage.Execute(stage, new[] { stage }.DrawsByStage(), [stage], _clock);
        CupTreeLot3TestScaffold.MaterializeEntireEntryRound(competition, stage, _clock, matches, [stage]);
        CupTreeLot3TestScaffold.PlayAllBracketPairsThroughRound(competition, stage, 2, _clock, matches, [stage]);
        CupTreeLot3TestScaffold.PlayAndApplyIntraPhase(
            competition,
            stage,
            "T3-P1",
            _clock,
            matches,
            [stage],
            3,
            1);
        var quarterMatch = CupTreeLot3TestScaffold.MatchForFixture(
            stage,
            matches,
            stage.FindFixtureByBracketPairKey("P1")!);
        quarterMatch.CorrectMatchResult(new MatchResult(ResultType.Played, new Score(0, 1)), _clock);
        var origin = stage.FindSlot("T2-S1")!;
        var target = new CascadeReplaceTarget(
            StructureResolutionOccupantTarget.Slot,
            origin.EntryId!.Value.Value,
            "T2-S1",
            null);
        var stages = new List<Stage> { stage };
        CascadeReplace.Plan(
            competition,
            stage.Id,
            target,
            stages,
            stages.DrawsByStage(),
            matches,
            _clock,
            new Dictionary<StageId, StageStandingPenalties>());
    }
}

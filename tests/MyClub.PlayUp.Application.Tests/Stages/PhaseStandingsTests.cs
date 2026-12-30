// -----------------------------------------------------------------------
// <copyright file="PhaseStandingsTests.cs" company="Stéphane ANDRE">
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

namespace MyClub.PlayUp.Application.Tests.Stages;

/// <summary>
/// Qualification ranks the teams of the phase and skips withdrawn teams, identically in commands and reads.
/// </summary>
public sealed class PhaseStandingsTests
{
    private static readonly IReadOnlyDictionary<StageId, StageStandingPenalties> NoPenalties =
        new Dictionary<StageId, StageStandingPenalties>();

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 10, 30, 18, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Overall_qualification_ranks_only_the_teams_of_the_phase()
    {
        var setup = League(entryCount: 16, phaseTeams: 4);
        SetPaths(setup, Slot(setup, 1, position: 4, "A"));

        Apply(setup);

        setup.Terminal.FindSlot("A")!.EntryId.Should().Be(setup.Teams[3]);
    }

    [Fact]
    public void Consultation_lists_only_the_teams_of_the_phase_including_withdrawn_ones()
    {
        var setup = League(entryCount: 6, phaseTeams: 4);
        Withdraw(setup, setup.Teams[0]);

        var consultation = ConsultationAssembler.Assemble(
            setup.Competition,
            setup.Stages,
            setup.MatchesByStage,
            new Dictionary<StageId, StageSchedule>(),
            NoPenalties);

        consultation.Standings.Tables.Should().ContainSingle()
            .Which.Rows.Select(row => row.EntryId)
            .Should().BeEquivalentTo(setup.Teams.Select(team => team.Value));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Next_team_takes_the_place_of_a_withdrawn_team_and_nothing_stays_pending(bool slotDestination)
    {
        var setup = League(entryCount: 4, phaseTeams: 4);
        SetPaths(setup, slotDestination ? Slot(setup, 1, 1, "A") : Population(setup, 1, 1));
        Withdraw(setup, setup.Teams[0]);

        Apply(setup);

        setup.Terminal.CompositionEntries.Select(entry => entry.EntryId).Should().Equal(setup.Teams[1]);
        QualificationAttention(setup).Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Withdrawal_after_apply_warns_without_blocking(bool slotDestination)
    {
        var setup = League(entryCount: 4, phaseTeams: 4);
        SetPaths(setup, slotDestination ? Slot(setup, 1, 1, "A") : Population(setup, 1, 1));
        Apply(setup);

        Withdraw(setup, setup.Teams[0]);

        QualificationAttention(setup).Should().BeEmpty();
        Attention(setup).Should().Contain(item =>
            item.Source == NeedsAttentionAssembler.SourceResolutionPerime
            && item.Severity == NeedsAttentionAssembler.SeverityWarning);
    }

    [Fact]
    public void Older_data_without_provenance_is_not_blocked_by_a_later_withdrawal()
    {
        var setup = League(entryCount: 4, phaseTeams: 4);
        SetPaths(setup, Slot(setup, 1, 1, "A"));
        setup.Terminal.AddResolvedPopulationEntry(setup.Teams[0], _clock, ResolutionProvenance.Unverified());
        setup.Terminal.ApplyResolvedEntry("A", setup.Teams[0], _clock, ResolutionProvenance.Unverified());

        Withdraw(setup, setup.Teams[0]);

        QualificationAttention(setup).Should().BeEmpty();
    }

    [Fact]
    public void Vacated_position_does_not_repeat_a_team_on_the_inbound_seats()
    {
        var setup = League(entryCount: 4, phaseTeams: 4);
        SetPaths(setup, [.. Enumerable.Range(1, 4).Select(position => Population(setup, position, position))]);
        Withdraw(setup, setup.Teams[0]);
        Apply(setup);
        var rows = setup.MatchesByStage.ToDictionary(
            pair => pair.Key,
            pair => StageStartReadinessGuard.ToSummaryRows(pair.Value));

        var seats = setup.Source.Regulation.QualificationRules!.Paths
            .Select(path => InboundFeedSeatResolver.ResolveQualificationEntry(
                path,
                setup.Terminal,
                setup.Source,
                rows,
                NoPenalties))
            .ToArray();

        seats.Should().Equal(setup.Teams[1], setup.Teams[2], setup.Teams[3], null);
    }

    [Fact]
    public void Position_emptied_by_withdrawals_is_skipped_without_aborting_the_other_paths()
    {
        var setup = League(entryCount: 4, phaseTeams: 4);
        SetPaths(setup, Slot(setup, 1, 1, "A"), Slot(setup, 2, 4, "B"));
        Withdraw(setup, setup.Teams[1]);

        Apply(setup);

        setup.Terminal.FindSlot("A")!.EntryId.Should().Be(setup.Teams[0]);
        setup.Terminal.FindSlot("B")!.EntryId.Should().BeNull();
        QualificationAttention(setup).Should().BeEmpty();
    }

    [Fact]
    public void Position_missing_without_withdrawal_still_fails()
    {
        var setup = League(entryCount: 4, phaseTeams: 4);
        SetPaths(setup, Slot(setup, 1, position: 5, "A"));

        var act = () => Apply(setup);

        act.Should().Throw<DomainException>()
            .Which.Code.Should().Be(QualificationErrorCodes.SelectionUnresolved);
    }

    [Fact]
    public void Group_qualification_skips_a_withdrawn_team()
    {
        var setup = League(entryCount: 4, phaseTeams: 4);
        var group = setup.Source.AddGroup("A", _clock);
        foreach (var team in setup.Teams)
        {
            setup.Source.AssignEntryToGroup(group.Id, team);
        }

        SetPaths(
            setup,
            new QualificationPath(
                1,
                QualificationSource.FromGroup(group.Id),
                new QualificationSelection(SelectionMode.Position, 1),
                PathDestination.ForSlot(setup.Terminal.Id, "A")));
        Withdraw(setup, setup.Teams[0]);

        Apply(setup);

        setup.Terminal.FindSlot("A")!.EntryId.Should().Be(setup.Teams[1]);
        QualificationAttention(setup).Should().BeEmpty();
    }

    [Fact]
    public void Across_groups_qualification_ranks_eligible_teams_only()
    {
        var setup = League(entryCount: 4, phaseTeams: 4);
        var first = setup.Source.AddGroup("A", _clock);
        var second = setup.Source.AddGroup("B", _clock);
        setup.Source.AssignEntryToGroup(first.Id, setup.Teams[0]);
        setup.Source.AssignEntryToGroup(first.Id, setup.Teams[1]);
        setup.Source.AssignEntryToGroup(second.Id, setup.Teams[2]);
        setup.Source.AssignEntryToGroup(second.Id, setup.Teams[3]);
        SetPaths(
            setup,
            new QualificationPath(
                1,
                QualificationSource.AcrossGroups(1),
                new QualificationSelection(SelectionMode.Position, 1),
                PathDestination.ForSlot(setup.Terminal.Id, "A")));
        Withdraw(setup, setup.Teams[0]);

        Apply(setup);

        setup.Terminal.FindSlot("A")!.EntryId.Should().Be(setup.Teams[1]);
        QualificationAttention(setup).Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Read_expects_the_best_of_the_runners_up(bool seatTheBest)
    {
        var setup = League(entryCount: 4, phaseTeams: 4);
        var first = setup.Source.AddGroup("A", _clock);
        var second = setup.Source.AddGroup("B", _clock);
        setup.Source.AssignEntryToGroup(first.Id, setup.Teams[0]);
        setup.Source.AssignEntryToGroup(first.Id, setup.Teams[1]);
        setup.Source.AssignEntryToGroup(second.Id, setup.Teams[2]);
        setup.Source.AssignEntryToGroup(second.Id, setup.Teams[3]);

        // The best runner-up has the higher identifier, so that the identifier tie-break cannot pick it.
        var firstIsBest = setup.Teams[1].Value.CompareTo(setup.Teams[3].Value) > 0;
        var (best, bestLeader, other, otherLeader) = firstIsBest ? (1, 0, 3, 2) : (3, 2, 1, 0);
        setup.Matches.Clear();
        AddWin(setup, bestLeader, best);
        AddWin(setup, otherLeader, other);
        AddWin(setup, otherLeader, other);
        AddWin(setup, best, otherLeader);
        AddWin(setup, bestLeader, other);
        SetPaths(
            setup,
            new QualificationPath(
                1,
                QualificationSource.AcrossGroups(2),
                new QualificationSelection(SelectionMode.Position, 1),
                PathDestination.ForSlot(setup.Terminal.Id, "A")));
        var seated = setup.Teams[seatTheBest ? best : other];
        setup.Terminal.AddResolvedPopulationEntry(seated, _clock, ResolutionProvenance.Unverified());
        setup.Terminal.ApplyResolvedEntry("A", seated, _clock, ResolutionProvenance.Unverified());

        QualificationAttention(setup).Should().HaveCount(seatTheBest ? 0 : 1);
    }

    [Fact]
    public void Phase_without_a_played_match_expects_no_qualification()
    {
        var setup = League(entryCount: 4, phaseTeams: 4);
        SetPaths(setup, Slot(setup, 1, 1, "A"));
        setup.Matches.Clear();

        QualificationAttention(setup).Should().BeEmpty();
    }

    private static QualificationPath Slot(Setup setup, int order, int position, string slot) =>
        new(
            order,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, position),
            PathDestination.ForSlot(setup.Terminal.Id, slot));

    private static QualificationPath Population(Setup setup, int order, int position) =>
        new(
            order,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, position),
            PathDestination.ForPopulation(setup.Terminal.Id));

    private static IReadOnlyList<NeedsAttentionItemDto> Attention(Setup setup) =>
        NeedsAttentionAssembler.Assemble(
            setup.Competition,
            setup.Stages,
            setup.Stages.DrawsByStage(),
            setup.MatchesByStage.ToDictionary(
                pair => pair.Key,
                pair => StageStartReadinessGuard.ToSummaryRows(pair.Value)),
            NoPenalties).Items;

    private static IReadOnlyList<NeedsAttentionItemDto> QualificationAttention(Setup setup) =>
    [
        .. Attention(setup).Where(item =>
            item.Source is NeedsAttentionAssembler.SourceQualificationPending
                or NeedsAttentionAssembler.SourceQualificationConflict)
    ];

    private void SetPaths(Setup setup, params QualificationPath[] paths) =>
        setup.Source.ReplaceQualificationRules(new QualificationRules(paths), _clock);

    private void Apply(Setup setup)
    {
        var standings = PhaseStandings.From(setup.Competition, setup.Source, setup.Matches, NoPenalties);
        var (overall, groups) = standings.ForQualification();
        ApplyQualification.Execute(
            setup.Source,
            overall,
            groups,
            setup.Matches,
            setup.Stages,
            NoPenalties,
            _clock,
            vacatedPathOrders: standings.VacatedPathOrders());
    }

    private void Withdraw(Setup setup, EntryId team)
    {
        if (setup.Competition.Status == CompetitionStatus.Draft)
        {
            setup.Competition.Prepare(_clock);
            setup.Competition.Start(_clock);
        }

        WithdrawEntry.Execute(setup.Competition, team, setup.Stages, setup.Matches, _clock);
    }

    private void AddWin(Setup setup, int winner, int loser)
    {
        var match = Match.Create(
            setup.Competition.Id,
            setup.Source.Id,
            setup.Teams[winner],
            setup.Teams[loser],
            _clock);
        match.Start(_clock);
        match.Finish(new MatchResult(ResultType.Played, new Score(1, 0)), _clock);
        setup.Matches.Add(match);
    }

    // Phase teams finish in their array order: each one beats every team after it.
    private Setup League(int entryCount, int phaseTeams)
    {
        var competition = CreateCompetition.Execute($"League {Guid.NewGuid():N}", _clock);
        var entries = Enumerable.Range(0, entryCount)
            .Select(index => AddEntry.Execute(competition, $"T{index}", _clock).Id)
            .ToArray();
        var source = Stage.Create(competition.Id, new StageName("League"), SampleRegulations.Standard(), _clock);
        source.AddMatchday(1, _clock);
        competition.AddStage(source.Id, _clock);
        var terminal = Stage.Create(competition.Id, new StageName("Terminal"), SampleRegulations.Standard(), _clock);
        terminal.AddSlot("A");
        terminal.AddSlot("B");
        competition.AddStage(terminal.Id, _clock);

        var teams = entries.Take(phaseTeams).ToArray();
        var matches = new List<Match>();
        for (var home = 0; home < teams.Length; home++)
        {
            source.AddResolvedPopulationEntry(teams[home], _clock, ResolutionProvenance.Unverified());
            for (var away = home + 1; away < teams.Length; away++)
            {
                var match = Match.Create(competition.Id, source.Id, teams[home], teams[away], _clock);
                match.Start(_clock);
                match.Finish(new MatchResult(ResultType.Played, new Score(teams.Length - home, 0)), _clock);
                matches.Add(match);
            }
        }

        return new Setup(competition, source, terminal, teams, matches);
    }

    private sealed record Setup(
        Competition Competition,
        Stage Source,
        Stage Terminal,
        EntryId[] Teams,
        List<Match> Matches)
    {
        public Stage[] Stages => [Source, Terminal];

        public Dictionary<StageId, IReadOnlyList<Match>> MatchesByStage => new() { [Source.Id] = Matches };
    }
}

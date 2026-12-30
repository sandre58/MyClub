// -----------------------------------------------------------------------
// <copyright file="MatchParticipantSheetClearTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Matches;

public sealed class MatchParticipantSheetClearTests
{
    [Fact]
    public void ReplaceParticipant_on_a_cancelled_match_removes_substitutions_of_the_replaced_side_only()
    {
        var homeBench = MemberId.New();
        var awayBench = MemberId.New();
        var match = ScheduledWithSheets();
        match.AddDeclaredParticipation(homeBench, Side.Home, CompositionStatus.Bench, _clock);
        match.AddDeclaredParticipation(awayBench, Side.Away, CompositionStatus.Bench, _clock);
        match.Start(_clock);
        match.RecordSubstitution(_homeStarter, homeBench, Side.Home, _clock);
        match.RecordSubstitution(_awayStarter, awayBench, Side.Away, _clock);
        match.Cancel(_clock);

        match.ReplaceParticipant(Side.Home, EntryId.New(), _clock);

        match.RecordedSubstitutions.Should().ContainSingle()
            .Which.Side.Should().Be(Side.Away);
    }

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly MemberId _homeStarter = MemberId.New();
    private readonly MemberId _awayStarter = MemberId.New();

    [Fact]
    public void ReplaceParticipant_clears_the_replaced_side_sheet_and_keeps_the_other_side()
    {
        var match = ScheduledWithSheets();

        match.ReplaceParticipant(Side.Home, EntryId.New(), _clock);

        match.DeclaredParticipations.Select(p => p.Id).Should().Equal(_awayStarter);
    }

    [Fact]
    public void ReplaceParticipant_removes_goals_credited_to_the_replaced_side_and_keeps_the_other_goals()
    {
        var match = ScheduledWithSheets();
        match.RecordGoal(_homeStarter, Side.Home, _clock);
        match.RecordGoal(_awayStarter, Side.Away, _clock);

        match.ReplaceParticipant(Side.Home, EntryId.New(), _clock);

        match.RecordedGoals.Should().ContainSingle()
            .Which.ScorerMemberId.Should().Be(_awayStarter);
    }

    [Fact]
    public void ReplaceParticipant_removes_goals_assisted_by_a_player_of_the_replaced_side()
    {
        var match = ScheduledWithSheets();
        match.RecordGoal(_awayStarter, Side.Away, _clock, assisterMemberId: _homeStarter);

        match.ReplaceParticipant(Side.Home, EntryId.New(), _clock);

        match.RecordedGoals.Should().BeEmpty();
    }

    [Fact]
    public void ReplaceParticipant_removes_disciplinary_events_of_the_replaced_side_only()
    {
        var match = ScheduledWithSheets();
        match.RecordDisciplinaryEvent(_homeStarter, DisciplinaryType.Yellow, _clock);
        match.RecordDisciplinaryEvent(_awayStarter, DisciplinaryType.Yellow, _clock);

        match.ReplaceParticipant(Side.Home, EntryId.New(), _clock);

        match.RecordedDisciplinaryEvents.Should().ContainSingle()
            .Which.MemberId.Should().Be(_awayStarter);
    }

    [Fact]
    public void ReplaceParticipant_with_the_same_entry_keeps_the_sheet()
    {
        var home = EntryId.New();
        var match = ScheduledWithSheets(home);
        match.RecordGoal(_homeStarter, Side.Home, _clock);

        match.ReplaceParticipant(Side.Home, home, _clock);

        match.DeclaredParticipations.Should().HaveCount(2);
        match.RecordedGoals.Should().ContainSingle();
    }

    [Fact]
    public void ReplaceParticipant_on_a_postponed_match_clears_the_replaced_side_sheet()
    {
        var match = ScheduledWithSheets();
        match.RecordGoal(_homeStarter, Side.Home, _clock);
        match.Postpone(_clock);

        match.ReplaceParticipant(Side.Home, EntryId.New(), _clock);

        match.Status.Should().Be(MatchStatus.Postponed);
        match.DeclaredParticipations.Select(p => p.Id).Should().Equal(_awayStarter);
        match.RecordedGoals.Should().BeEmpty();
    }

    [Fact]
    public void UnresolveParticipant_clears_the_side_sheet_and_keeps_the_other_side()
    {
        var match = ScheduledWithSheets();
        match.RecordGoal(_awayStarter, Side.Away, _clock);
        match.RecordDisciplinaryEvent(_homeStarter, DisciplinaryType.Yellow, _clock);

        match.UnresolveParticipant(Side.Home, _clock);

        match.DeclaredParticipations.Select(p => p.Id).Should().Equal(_awayStarter);
        match.RecordedGoals.Should().ContainSingle();
        match.RecordedDisciplinaryEvents.Should().BeEmpty();
    }

    private Match ScheduledWithSheets(EntryId? home = null)
    {
        var match = Match.Create(
            CompetitionId.New(),
            StageId.New(),
            home ?? EntryId.New(),
            EntryId.New(),
            _clock);
        match.AddDeclaredParticipation(_homeStarter, Side.Home, CompositionStatus.Starter, _clock);
        match.AddDeclaredParticipation(_awayStarter, Side.Away, CompositionStatus.Starter, _clock);
        match.ClearDomainEvents();
        return match;
    }
}

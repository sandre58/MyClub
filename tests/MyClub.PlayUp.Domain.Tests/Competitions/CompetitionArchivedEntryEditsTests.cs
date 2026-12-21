// -----------------------------------------------------------------------
// <copyright file="CompetitionArchivedEntryEditsTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Tests.Common;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Competitions;

public sealed class CompetitionArchivedEntryEditsTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 8, 6, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public void RenameEntry_is_rejected_when_Archived()
    {
        var competition = CreateArchived();
        var entry = competition.Entries[0];

        var act = () => competition.RenameEntry(entry.Id, "X", _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(CompetitionErrorCodes.InvalidTransition);
        entry.DisplayName.Should().Be("Team A");
    }

    [Fact]
    public void UpdateEntryPresentation_is_rejected_when_Archived()
    {
        var competition = CreateArchived();
        var entry = competition.Entries[0];
        var before = entry.ShortName;

        var act = () => competition.UpdateEntryPresentation(
            entry.Id,
            new EntryPresentation(ShortName.FromDisplayName("XYZ")),
            _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(CompetitionErrorCodes.InvalidTransition);
        entry.ShortName.Should().Be(before);
    }

    [Fact]
    public void AddDeclaredMember_is_rejected_when_Archived()
    {
        var competition = CreateArchived();
        var entry = competition.Entries[0];

        var act = () => competition.AddDeclaredMember(entry.Id, "Late", DeclaredMemberRole.Player, _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(CompetitionErrorCodes.InvalidTransition);
        entry.DeclaredMembers.Should().BeEmpty();
    }

    [Fact]
    public void RenameDeclaredMember_is_rejected_when_Archived()
    {
        var competition = CreateCompletedWithMember(out var memberId);
        var entry = competition.Entries[0];
        competition.Archive(_clock);

        var act = () => competition.RenameDeclaredMember(entry.Id, memberId, "Renamed", _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(CompetitionErrorCodes.InvalidTransition);
        entry.GetDeclaredMember(memberId).DisplayName.Should().Be("Member");
    }

    [Fact]
    public void RemoveDeclaredMember_is_rejected_when_Archived()
    {
        var competition = CreateCompletedWithMember(out var memberId);
        var entry = competition.Entries[0];
        competition.Archive(_clock);

        var act = () => competition.RemoveDeclaredMember(entry.Id, memberId, _clock);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(CompetitionErrorCodes.InvalidTransition);
        entry.DeclaredMembers.Should().ContainSingle();
    }

    [Fact]
    public void RenameEntry_and_roster_edits_are_allowed_when_Completed()
    {
        var competition = CreateCompletedWithMember(out var memberId);
        var entry = competition.Entries[0];

        competition.RenameEntry(entry.Id, "Renamed", _clock);
        competition.RenameDeclaredMember(entry.Id, memberId, "Renamed member", _clock);
        competition.RemoveDeclaredMember(entry.Id, memberId, _clock);

        entry.DisplayName.Should().Be("Renamed");
        entry.DeclaredMembers.Should().BeEmpty();
    }

    private Competition CreateArchived()
    {
        var competition = CreateCompletedWithoutMember();
        competition.Archive(_clock);
        return competition;
    }

    private Competition CreateCompletedWithMember(out MemberId memberId)
    {
        var competition = CreateCompletedWithoutMember();
        var member = competition.AddDeclaredMember(competition.Entries[0].Id, "Member", DeclaredMemberRole.Player, _clock);
        memberId = member.Id;
        return competition;
    }

    private Competition CreateCompletedWithoutMember()
    {
        var competition = Competition.Create(new CompetitionName("League"), SampleRegulations.Standard(), _clock);
        competition.AddEntry(TeamId.New(), "Team A", _clock);
        competition.AddEntry(TeamId.New(), "Team B", _clock);
        competition.AddStage(StageId.New(), _clock);
        competition.Prepare(_clock);
        competition.Start(_clock);
        competition.Complete(CompletionMode.Normal, _clock);
        return competition;
    }
}

// -----------------------------------------------------------------------
// <copyright file="ScheduleGeneratorInterchangeabilityGuardTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Scheduling;
using Xunit;
using static MyClub.PlayUp.Domain.Tests.Scheduling.SchedulingTestHelpers;

namespace MyClub.PlayUp.Domain.Tests.Scheduling;

/// <summary>
/// Interchangeability grouping must compare known participants: matches sharing an entry are separated.
/// </summary>
public sealed class ScheduleGeneratorInterchangeabilityGuardTests
{
    [Fact]
    public void HaveSameDomainInputs_treats_different_known_participants_as_not_interchangeable()
    {
        var sharedDuration = Duration(90);
        var left = new MatchSchedulingContext(
            MatchId.New(),
            sharedDuration,
            home: ScheduledParticipantRef.Known(EntryId.New()),
            away: ScheduledParticipantRef.UnknownStructural());
        var right = new MatchSchedulingContext(
            MatchId.New(),
            sharedDuration,
            home: ScheduledParticipantRef.Known(EntryId.New()),
            away: ScheduledParticipantRef.UnknownStructural());

        ScheduleGenerator.HaveSameDomainInputs(left, right).Should().BeFalse();
    }

    [Fact]
    public void HaveSameDomainInputs_treats_same_known_participants_in_any_order_as_interchangeable()
    {
        var entryA = EntryId.New();
        var entryB = EntryId.New();
        var sharedDuration = Duration(90);
        var left = new MatchSchedulingContext(
            MatchId.New(),
            sharedDuration,
            home: ScheduledParticipantRef.Known(entryA),
            away: ScheduledParticipantRef.Known(entryB));
        var right = new MatchSchedulingContext(
            MatchId.New(),
            sharedDuration,
            home: ScheduledParticipantRef.Known(entryB),
            away: ScheduledParticipantRef.Known(entryA));

        ScheduleGenerator.HaveSameDomainInputs(left, right).Should().BeTrue();
    }
}

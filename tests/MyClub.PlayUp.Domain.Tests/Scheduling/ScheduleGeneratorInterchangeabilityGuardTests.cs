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
/// Guard for #394: interchangeability grouping must not assume participant identity until team constraints exist.
/// </summary>
public sealed class ScheduleGeneratorInterchangeabilityGuardTests
{
    [Fact]
    public void HaveSameDomainInputs_treats_different_participants_as_interchangeable_today()
    {
        var entryA = EntryId.New();
        var entryB = EntryId.New();
        var sharedDuration = Duration(90);
        var left = new MatchSchedulingContext(
            MatchId.New(),
            sharedDuration,
            home: MatchParticipantRef.Known(entryA),
            away: MatchParticipantRef.UnknownStructural());
        var right = new MatchSchedulingContext(
            MatchId.New(),
            sharedDuration,
            home: MatchParticipantRef.Known(entryB),
            away: MatchParticipantRef.UnknownStructural());

        left.Home.Should().NotBe(right.Home);

        ScheduleGenerator.HaveSameDomainInputs(left, right).Should().BeTrue(
            "participant identity is excluded until per-team constraints land (#394); update this guard when extending HaveSameDomainInputs");
    }
}

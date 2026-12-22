// -----------------------------------------------------------------------
// <copyright file="MatchSheetPolicyTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Matches;

public sealed class MatchSheetPolicyTests
{
    private const int ScheduledPostponedFlags =
        (int)(
            MatchSheetOperations.CompositionMutate
            | MatchSheetOperations.RecordedGoalCreateOrRemove
            | MatchSheetOperations.RecordedGoalCorrect
            | MatchSheetOperations.DisciplinaryEventCreateOrRemove
            | MatchSheetOperations.DisciplinaryEventCorrect);

    private const int LiveFlags =
        (int)(
            MatchSheetOperations.RecordedGoalCreateOrRemove
            | MatchSheetOperations.RecordedGoalCorrect
            | MatchSheetOperations.SubstitutionCreateOrRemove
            | MatchSheetOperations.SubstitutionCorrect
            | MatchSheetOperations.DisciplinaryEventCreateOrRemove
            | MatchSheetOperations.DisciplinaryEventCorrect);

    private const int FinishedNoLiveFlags =
        (int)(
            MatchSheetOperations.CompositionMutate
            | MatchSheetOperations.RecordedGoalCreateOrRemove
            | MatchSheetOperations.RecordedGoalCorrect
            | MatchSheetOperations.SubstitutionCreateOrRemove
            | MatchSheetOperations.SubstitutionCorrect
            | MatchSheetOperations.DisciplinaryEventCreateOrRemove
            | MatchSheetOperations.DisciplinaryEventCorrect);

    private const int FinishedObservedLiveFlags =
        (int)(
            MatchSheetOperations.RecordedGoalCorrect
            | MatchSheetOperations.SubstitutionCorrect
            | MatchSheetOperations.DisciplinaryEventCorrect);

    public static TheoryData<MatchStatus, bool, int> AllowedMatrix =>
        new()
        {
            { MatchStatus.Scheduled, false, ScheduledPostponedFlags },
            { MatchStatus.Scheduled, true, ScheduledPostponedFlags },
            { MatchStatus.Postponed, false, ScheduledPostponedFlags },
            { MatchStatus.Postponed, true, ScheduledPostponedFlags },
            { MatchStatus.Live, false, LiveFlags },
            { MatchStatus.Live, true, LiveFlags },
            { MatchStatus.Finished, false, FinishedNoLiveFlags },
            { MatchStatus.Finished, true, FinishedObservedLiveFlags },
            { MatchStatus.Cancelled, false, (int)MatchSheetOperations.None },
            { MatchStatus.Cancelled, true, (int)MatchSheetOperations.None },
        };

    [Theory]
    [MemberData(nameof(AllowedMatrix))]
    public void AllowedOperations_returns_expected_flags(MatchStatus status, bool hasObservedLive, int expected)
    {
        MatchSheetPolicy.AllowedOperations(status, hasObservedLive)
            .Should()
            .Be((MatchSheetOperations)expected);
    }

    [Fact]
    public void AllowedOperations_throws_for_out_of_range_status()
    {
        var act = () => MatchSheetPolicy.AllowedOperations((MatchStatus)99, false);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [MemberData(nameof(AllowedMatrix))]
    public void EnsureCompositionMutable_matches_allowed_flags(MatchStatus status, bool hasObservedLive, int expected)
    {
        var act = () => MatchSheetPolicy.EnsureCompositionMutable(status, hasObservedLive);
        var flags = (MatchSheetOperations)expected;
        if (flags.HasFlag(MatchSheetOperations.CompositionMutate))
        {
            act.Should().NotThrow();
        }
        else
        {
            act.Should().Throw<DomainException>()
                .Which.Code.Should().Be(MatchErrorCodes.CompositionImmutable);
        }
    }

    [Theory]
    [MemberData(nameof(AllowedMatrix))]
    public void EnsureRecordedGoalCreateOrRemoveAllowed_matches_allowed_flags(
        MatchStatus status,
        bool hasObservedLive,
        int expected) =>
        AssertMutationGuard(
            () => MatchSheetPolicy.EnsureRecordedGoalCreateOrRemoveAllowed(status, hasObservedLive),
            expected,
            MatchSheetOperations.RecordedGoalCreateOrRemove,
            MatchErrorCodes.RecordedGoalMutationNotAllowed);

    [Theory]
    [MemberData(nameof(AllowedMatrix))]
    public void EnsureRecordedGoalCorrectAllowed_matches_allowed_flags(
        MatchStatus status,
        bool hasObservedLive,
        int expected) =>
        AssertMutationGuard(
            () => MatchSheetPolicy.EnsureRecordedGoalCorrectAllowed(status, hasObservedLive),
            expected,
            MatchSheetOperations.RecordedGoalCorrect,
            MatchErrorCodes.RecordedGoalMutationNotAllowed);

    [Theory]
    [MemberData(nameof(AllowedMatrix))]
    public void EnsureSubstitutionCreateOrRemoveAllowed_matches_allowed_flags(
        MatchStatus status,
        bool hasObservedLive,
        int expected) =>
        AssertMutationGuard(
            () => MatchSheetPolicy.EnsureSubstitutionCreateOrRemoveAllowed(status, hasObservedLive),
            expected,
            MatchSheetOperations.SubstitutionCreateOrRemove,
            MatchErrorCodes.SubstitutionMutationNotAllowed);

    [Theory]
    [MemberData(nameof(AllowedMatrix))]
    public void EnsureSubstitutionCorrectAllowed_matches_allowed_flags(
        MatchStatus status,
        bool hasObservedLive,
        int expected) =>
        AssertMutationGuard(
            () => MatchSheetPolicy.EnsureSubstitutionCorrectAllowed(status, hasObservedLive),
            expected,
            MatchSheetOperations.SubstitutionCorrect,
            MatchErrorCodes.SubstitutionMutationNotAllowed);

    [Theory]
    [MemberData(nameof(AllowedMatrix))]
    public void EnsureDisciplinaryEventCreateOrRemoveAllowed_matches_allowed_flags(
        MatchStatus status,
        bool hasObservedLive,
        int expected) =>
        AssertMutationGuard(
            () => MatchSheetPolicy.EnsureDisciplinaryEventCreateOrRemoveAllowed(status, hasObservedLive),
            expected,
            MatchSheetOperations.DisciplinaryEventCreateOrRemove,
            MatchErrorCodes.DisciplinaryEventMutationNotAllowed);

    [Theory]
    [MemberData(nameof(AllowedMatrix))]
    public void EnsureDisciplinaryEventCorrectAllowed_matches_allowed_flags(
        MatchStatus status,
        bool hasObservedLive,
        int expected) =>
        AssertMutationGuard(
            () => MatchSheetPolicy.EnsureDisciplinaryEventCorrectAllowed(status, hasObservedLive),
            expected,
            MatchSheetOperations.DisciplinaryEventCorrect,
            MatchErrorCodes.DisciplinaryEventMutationNotAllowed);

    private static void AssertMutationGuard(
        Action act,
        int expectedFlags,
        MatchSheetOperations flag,
        string errorCode)
    {
        if (((MatchSheetOperations)expectedFlags).HasFlag(flag))
        {
            act.Should().NotThrow();
        }
        else
        {
            act.Should().Throw<DomainException>().Which.Code.Should().Be(errorCode);
        }
    }
}

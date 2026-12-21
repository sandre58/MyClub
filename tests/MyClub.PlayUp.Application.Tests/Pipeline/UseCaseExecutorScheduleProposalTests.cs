// -----------------------------------------------------------------------
// <copyright file="UseCaseExecutorScheduleProposalTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Pipeline;
using MyClub.PlayUp.Application.Reads;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Scheduling;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Pipeline;

public sealed class UseCaseExecutorScheduleProposalTests
{
    private static readonly DateTimeOffset T0 = new(2026, 9, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Invalid_request_exposes_validation_errors()
    {
        var matchId = MatchId.New();
        var resourceId = ResourceId.New();
        var result = SchedulingResult.InvalidRequest(
        [
            new SchedulingValidationError(SchedulingErrorCodes.InvalidRequest, "Target match ids cannot contain duplicates."),
            new SchedulingValidationError(
                SchedulingErrorCodes.InvalidRequest,
                "Existing assignment resource is unknown.",
                [matchId.ToString(), resourceId.ToString()])
        ]);

        var proposal = UseCaseExecutor.ToScheduleProposal(result);

        proposal.Outcome.Should().Be(SchedulingOutcome.InvalidRequest);
        proposal.IsInvalidRequest.Should().BeTrue();
        proposal.Assignments.Should().BeEmpty();
        proposal.Errors.Should().BeEquivalentTo(
            new[]
            {
                new ScheduleValidationErrorDto(
                    SchedulingErrorCodes.InvalidRequest,
                    "Target match ids cannot contain duplicates.",
                    []),
                new ScheduleValidationErrorDto(
                    SchedulingErrorCodes.InvalidRequest,
                    "Existing assignment resource is unknown.",
                    [matchId.Value.ToString(), resourceId.Value.ToString()])
            },
            options => options.WithStrictOrdering());
    }

    [Fact]
    public void Success_has_no_errors()
    {
        var matchId = MatchId.New();
        var resourceId = ResourceId.New();
        var result = SchedulingResult.Success(new Schedule([new ScheduleAssignment(matchId, resourceId, T0)]));

        var proposal = UseCaseExecutor.ToScheduleProposal(result);

        proposal.Outcome.Should().Be(SchedulingOutcome.Success);
        proposal.Assignments.Should().ContainSingle()
            .Which.Should().Be(new ScheduleAssignmentDto(matchId.Value, T0, resourceId.Value));
        proposal.Errors.Should().BeEmpty();
    }

    [Fact]
    public void No_solution_and_search_limit_have_no_errors()
    {
        UseCaseExecutor.ToScheduleProposal(SchedulingResult.NoSolution()).Errors.Should().BeEmpty();
        UseCaseExecutor.ToScheduleProposal(SchedulingResult.SearchLimitReached()).Errors.Should().BeEmpty();
    }
}

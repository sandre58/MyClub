// -----------------------------------------------------------------------
// <copyright file="ScheduleGeneratorErrorCodeTests.cs" company="Stéphane ANDRE">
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
/// One test per validation path of <see cref="ScheduleGenerator"/>: each asserts its stable code and subjects.
/// </summary>
public sealed class ScheduleGeneratorErrorCodeTests
{
    [Fact]
    public void Duplicate_match_context_has_its_own_code_and_subject()
    {
        var a = MatchId.New();
        var resource = ResourceId.New();

        var result = ScheduleGenerator.Generate(Request([Match(a), Match(a)], [Resource(resource)], [a]));

        Only(result, SchedulingErrorCodes.DuplicateMatchContext).Subjects.Should().Equal(a.ToString());
    }

    [Fact]
    public void Duplicate_resource_context_has_its_own_code_and_subject()
    {
        var a = MatchId.New();
        var resource = ResourceId.New();

        var result = ScheduleGenerator.Generate(Request([Match(a)], [Resource(resource), Resource(resource)], [a]));

        Only(result, SchedulingErrorCodes.DuplicateResourceContext).Subjects.Should().Equal(resource.ToString());
    }

    [Fact]
    public void Duplicate_target_match_has_its_own_code_and_subject()
    {
        var a = MatchId.New();
        var resource = ResourceId.New();

        var result = ScheduleGenerator.Generate(Request([Match(a)], [Resource(resource)], [a, a]));

        Only(result, SchedulingErrorCodes.DuplicateTargetMatch).Subjects.Should().Equal(a.ToString());
    }

    [Fact]
    public void Missing_expected_participant_has_its_own_code_and_subject()
    {
        var a = MatchId.New();
        var resource = ResourceId.New();

        var result = ScheduleGenerator.Generate(
            Request([Match(a, home: ScheduledParticipantRef.MissingExpected())], [Resource(resource)], [a]));

        Only(result, SchedulingErrorCodes.MatchParticipantMissing).Subjects.Should().Equal(a.ToString());
    }

    [Fact]
    public void Empty_allowed_start_windows_has_its_own_code_and_subject()
    {
        var a = MatchId.New();
        var resource = ResourceId.New();

        var result = ScheduleGenerator.Generate(Request([Match(a, allowedStartWindows: [])], [Resource(resource)], [a]));

        Only(result, SchedulingErrorCodes.AllowedStartWindowsEmpty).Subjects.Should().Equal(a.ToString());
    }

    [Fact]
    public void Overlapping_allowed_start_windows_have_their_own_code_and_subject()
    {
        var a = MatchId.New();
        var resource = ResourceId.New();
        var windows = new[] { Window(H0, 60), Window(H0.AddMinutes(30), 60) };

        var result = ScheduleGenerator.Generate(Request([Match(a, allowedStartWindows: windows)], [Resource(resource)], [a]));

        Only(result, SchedulingErrorCodes.AllowedStartWindowsOverlap).Subjects.Should().Equal(a.ToString());
    }

    [Fact]
    public void Unknown_allowed_resource_has_its_own_code_and_match_then_resource_subjects()
    {
        var a = MatchId.New();
        var known = ResourceId.New();
        var unknown = ResourceId.New();

        var result = ScheduleGenerator.Generate(Request([Match(a, allowedResourceIds: [unknown])], [Resource(known)], [a]));

        Only(result, SchedulingErrorCodes.AllowedResourceUnknown).Subjects.Should().Equal(a.ToString(), unknown.ToString());
    }

    [Fact]
    public void Overlapping_resource_availability_has_its_own_code_and_subject()
    {
        var a = MatchId.New();
        var resource = ResourceId.New();
        var availability = new ResourceSchedulingContext(resource, [Window(H0, 60), Window(H0.AddMinutes(30), 60)]);

        var result = ScheduleGenerator.Generate(Request([Match(a)], [availability], [a]));

        Only(result, SchedulingErrorCodes.ResourceAvailabilityOverlap).Subjects.Should().Equal(resource.ToString());
    }

    [Fact]
    public void Target_without_context_has_its_own_code_and_subject()
    {
        var a = MatchId.New();
        var b = MatchId.New();
        var resource = ResourceId.New();

        var result = ScheduleGenerator.Generate(Request([Match(a)], [Resource(resource)], [a, b]));

        Only(result, SchedulingErrorCodes.TargetMatchUnknown).Subjects.Should().Equal(b.ToString());
    }

    [Fact]
    public void Existing_assignment_without_match_context_has_its_own_code_and_subject()
    {
        var a = MatchId.New();
        var b = MatchId.New();
        var resource = ResourceId.New();
        var existing = ScheduleOf(Assignment(b, resource, H0));

        var result = ScheduleGenerator.Generate(Request([Match(a)], [Resource(resource)], [a], existing));

        Only(result, SchedulingErrorCodes.ExistingAssignmentMatchUnknown).Subjects.Should().Equal(b.ToString());
    }

    [Fact]
    public void Existing_assignment_with_unknown_resource_has_its_own_code_and_subject()
    {
        var a = MatchId.New();
        var known = ResourceId.New();
        var unknown = ResourceId.New();
        var existing = ScheduleOf(Assignment(a, unknown, H0));

        var result = ScheduleGenerator.Generate(Request([Match(a)], [Resource(known)], [], existing));

        Only(result, SchedulingErrorCodes.ExistingAssignmentResourceUnknown).Subjects.Should().Equal(unknown.ToString());
    }

    [Fact]
    public void Match_context_without_role_has_its_own_code_and_subject()
    {
        var a = MatchId.New();
        var ghost = MatchId.New();
        var resource = ResourceId.New();

        var result = ScheduleGenerator.Generate(Request([Match(a), Match(ghost)], [Resource(resource)], [a]));

        Only(result, SchedulingErrorCodes.MatchContextUnused).Subjects.Should().Equal(ghost.ToString());
    }

    [Fact]
    public void Precedence_with_unknown_endpoint_reports_only_the_unknown_code()
    {
        var a = MatchId.New();
        var b = MatchId.New();
        var resource = ResourceId.New();

        var result = ScheduleGenerator.Generate(Request([Match(a)], [Resource(resource)], [a], precedences: [new Precedence(a, b, 0)]));

        Only(result, SchedulingErrorCodes.PrecedenceEndpointUnknown).Subjects.Should().Equal(a.ToString(), b.ToString());
        result.Errors.Should().NotContain(e => e.Code == SchedulingErrorCodes.PrecedenceEndpointUnschedulable);
    }

    [Fact]
    public void Same_start_with_unknown_endpoint_reports_only_the_unknown_code()
    {
        var a = MatchId.New();
        var b = MatchId.New();
        var resource = ResourceId.New();

        var result = ScheduleGenerator.Generate(Request([Match(a)], [Resource(resource)], [a], sameStarts: [new SameStart(a, b)]));

        Only(result, SchedulingErrorCodes.SameStartEndpointUnknown).Subjects.Should().Equal(a.ToString(), b.ToString());
        result.Errors.Should().NotContain(e => e.Code == SchedulingErrorCodes.SameStartEndpointUnschedulable);
    }

    [Fact]
    public void Minimum_separation_with_unknown_endpoint_reports_only_the_unknown_code()
    {
        var a = MatchId.New();
        var b = MatchId.New();
        var resource = ResourceId.New();

        var result = ScheduleGenerator.Generate(Request([Match(a)], [Resource(resource)], [a], separations: [new MinimumSeparation(a, b, 0)]));

        Only(result, SchedulingErrorCodes.MinimumSeparationEndpointUnknown).Subjects.Should().Equal(a.ToString(), b.ToString());
        result.Errors.Should().NotContain(e => e.Code == SchedulingErrorCodes.MinimumSeparationEndpointUnschedulable);
    }

    [Fact]
    public void Precedence_cycle_has_its_own_code_and_cycle_subjects()
    {
        var a = MatchId.New();
        var b = MatchId.New();
        var resource = ResourceId.New();

        var result = ScheduleGenerator.Generate(Request(
            [Match(a), Match(b)],
            [Resource(resource)],
            [a, b],
            precedences: [new Precedence(a, b, 0), new Precedence(b, a, 0)]));

        Only(result, SchedulingErrorCodes.PrecedenceCycle).Subjects.Should().Equal(a.ToString(), b.ToString());
    }

    [Fact]
    public void Fixed_outside_horizon_has_its_own_code_and_subject()
    {
        var a = MatchId.New();
        var b = MatchId.New();
        var resource = ResourceId.New();
        var existing = ScheduleOf(Assignment(a, resource, H0.AddMinutes(-60)));

        var result = ScheduleGenerator.Generate(Request([Match(a), Match(b)], [Resource(resource)], [b], existing));

        Only(result, SchedulingErrorCodes.FixedOutsideHorizon).Subjects.Should().Equal(a.ToString());
    }

    [Fact]
    public void Fixed_outside_availability_has_its_own_code_and_subject()
    {
        var a = MatchId.New();
        var b = MatchId.New();
        var resource = ResourceId.New();
        var existing = ScheduleOf(Assignment(a, resource, H0.AddHours(2)));

        var result = ScheduleGenerator.Generate(Request(
            [Match(a), Match(b)],
            [Resource(resource, availabilityMinutes: 60)],
            [b],
            existing));

        Only(result, SchedulingErrorCodes.FixedOutsideAvailability).Subjects.Should().Equal(a.ToString());
    }

    [Fact]
    public void Fixed_same_start_conflict_has_its_own_code_and_subject()
    {
        var a = MatchId.New();
        var b = MatchId.New();
        var r1 = ResourceId.New();
        var r2 = ResourceId.New();
        var existing = ScheduleOf(Assignment(a, r1, H0), Assignment(b, r2, H0.AddMinutes(30)));

        var result = ScheduleGenerator.Generate(Request(
            [Match(a), Match(b)],
            [Resource(r1), Resource(r2)],
            [],
            existing,
            sameStarts: [new SameStart(a, b)]));

        Only(result, SchedulingErrorCodes.FixedSameStartConflict).Subjects.Should().Equal(b.ToString());
    }

    [Fact]
    public void Fixed_overlap_has_its_own_code_and_both_subjects()
    {
        var a = MatchId.New();
        var b = MatchId.New();
        var resource = ResourceId.New();
        var existing = ScheduleOf(Assignment(a, resource, H0), Assignment(b, resource, H0.AddMinutes(30)));

        var result = ScheduleGenerator.Generate(Request([Match(a), Match(b)], [Resource(resource)], [], existing));

        Only(result, SchedulingErrorCodes.FixedOverlap).Subjects.Should().Equal(a.ToString(), b.ToString());
    }

    [Fact]
    public void Fixed_minimum_gap_has_its_own_code_and_both_subjects()
    {
        var a = MatchId.New();
        var b = MatchId.New();
        var resource = ResourceId.New();
        var existing = ScheduleOf(Assignment(a, resource, H0), Assignment(b, resource, H0.AddMinutes(65)));

        var result = ScheduleGenerator.Generate(Request(
            [Match(a), Match(b)],
            [Resource(resource)],
            [],
            existing,
            gap: new MinimumGapBetweenMatches(10)));

        Only(result, SchedulingErrorCodes.FixedMinimumGap).Subjects.Should().Equal(a.ToString(), b.ToString());
    }

    [Fact]
    public void Fixed_precedence_violation_has_its_own_code_and_both_subjects()
    {
        var a = MatchId.New();
        var b = MatchId.New();
        var r1 = ResourceId.New();
        var r2 = ResourceId.New();
        var existing = ScheduleOf(Assignment(a, r1, H0), Assignment(b, r2, H0.AddMinutes(30)));

        var result = ScheduleGenerator.Generate(Request(
            [Match(a), Match(b)],
            [Resource(r1), Resource(r2)],
            [],
            existing,
            precedences: [new Precedence(a, b, 0)]));

        Only(result, SchedulingErrorCodes.FixedPrecedenceViolation).Subjects.Should().Equal(a.ToString(), b.ToString());
    }

    [Fact]
    public void Fixed_separation_violation_has_its_own_code_and_both_subjects()
    {
        var a = MatchId.New();
        var b = MatchId.New();
        var r1 = ResourceId.New();
        var r2 = ResourceId.New();
        var existing = ScheduleOf(Assignment(a, r1, H0), Assignment(b, r2, H0.AddMinutes(65)));

        var result = ScheduleGenerator.Generate(Request(
            [Match(a), Match(b)],
            [Resource(r1), Resource(r2)],
            [],
            existing,
            separations: [new MinimumSeparation(a, b, 15)]));

        // Separations are normalised to ascending id order before validation.
        var ascending = new[] { a, b }.OrderBy(id => id.Value).Select(id => id.ToString()).ToArray();
        Only(result, SchedulingErrorCodes.FixedSeparationViolation).Subjects.Should().Equal(ascending);
    }

    [Fact]
    public void Generator_never_emits_the_reserved_fallback_code()
    {
        var a = MatchId.New();
        var b = MatchId.New();
        var resource = ResourceId.New();

        var results = new[]
        {
            ScheduleGenerator.Generate(Request([Match(a)], [Resource(resource), Resource(resource)], [a])),
            ScheduleGenerator.Generate(Request([Match(a)], [Resource(resource)], [a], precedences: [new Precedence(a, b, 0)])),
            ScheduleGenerator.Generate(Request([Match(a), Match(b)], [Resource(resource)], [a], sameStarts: [new SameStart(a, b)])),
        };

        foreach (var result in results)
        {
            result.IsInvalidRequest.Should().BeTrue();
            result.Errors.Should().NotContain(e => e.Code == SchedulingErrorCodes.InvalidRequest);
        }
    }

    private static SchedulingValidationError Only(SchedulingResult result, string code) =>
        result.Errors.Should().ContainSingle(e => e.Code == code).Subject;
}

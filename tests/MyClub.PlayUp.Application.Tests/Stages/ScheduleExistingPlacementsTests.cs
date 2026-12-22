// -----------------------------------------------------------------------
// <copyright file="ScheduleExistingPlacementsTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Scheduling;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Stages;

public sealed class ScheduleExistingPlacementsTests
{
    private static readonly DateTimeOffset HorizonStart = new(2026, 9, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset HorizonEnd = HorizonStart.AddDays(7);
    private static readonly TimeSpan Duration = TimeSpan.FromMinutes(90);

    [Fact]
    public void Target_placements_are_ignored_even_on_other_resources()
    {
        var target = MatchId.New();
        var placements = new[] { new MatchPlacement(target, HorizonStart, ResourceId.New()) };

        var (kept, conflicts) = Partition(placements, [target], [ResourceId.New()]);

        kept.Should().BeEmpty();
        conflicts.Should().BeEmpty();
    }

    [Fact]
    public void Placements_outside_the_horizon_are_ignored()
    {
        var resource = ResourceId.New();
        var before = new MatchPlacement(MatchId.New(), HorizonStart.AddHours(-3), ResourceId.New());
        var after = new MatchPlacement(MatchId.New(), HorizonEnd.AddMinutes(10), ResourceId.New());
        var adjacentBefore = new MatchPlacement(MatchId.New(), HorizonStart.AddMinutes(-90), resource);

        var (kept, conflicts) = Partition([before, after, adjacentBefore], [], [resource]);

        kept.Should().BeEmpty();
        conflicts.Should().BeEmpty();
    }

    [Fact]
    public void Placement_fully_inside_the_horizon_on_a_requested_resource_is_kept_as_fixed()
    {
        var resource = ResourceId.New();
        var match = MatchId.New();
        var placement = new MatchPlacement(match, HorizonStart.AddHours(2), resource);

        var (kept, conflicts) = Partition([placement], [], [resource]);

        kept.Should().ContainSingle().Which.Should().Be(new ScheduleAssignment(match, resource, placement.Start));
        conflicts.Should().BeEmpty();
    }

    [Fact]
    public void Overlapping_placement_on_an_unrequested_resource_is_a_conflict()
    {
        var unrequested = ResourceId.New();
        var match = MatchId.New();
        var placement = new MatchPlacement(match, HorizonStart.AddHours(2), unrequested);

        var (kept, conflicts) = Partition([placement], [], [ResourceId.New()]);

        kept.Should().BeEmpty();
        conflicts.Should().ContainSingle().Which.Should().Contain(match.ToString()).And.Contain(unrequested.ToString());
    }

    [Fact]
    public void Placement_straddling_the_horizon_start_is_a_conflict()
    {
        var resource = ResourceId.New();
        var match = MatchId.New();
        var placement = new MatchPlacement(match, HorizonStart.AddMinutes(-30), resource);

        var (kept, conflicts) = Partition([placement], [], [resource]);

        kept.Should().BeEmpty();
        conflicts.Should().ContainSingle().Which.Should().Contain(match.ToString());
    }

    [Fact]
    public void Placement_straddling_the_horizon_end_is_a_conflict()
    {
        var resource = ResourceId.New();
        var placement = new MatchPlacement(MatchId.New(), HorizonEnd.AddMinutes(-30), resource);

        var (kept, conflicts) = Partition([placement], [], [resource]);

        kept.Should().BeEmpty();
        conflicts.Should().ContainSingle();
    }

    private static (IReadOnlyList<ScheduleAssignment> Kept, IReadOnlyList<string> Conflicts) Partition(
        IReadOnlyList<MatchPlacement> placements,
        IEnumerable<MatchId> targets,
        IEnumerable<ResourceId> requested) =>
        ScheduleExistingPlacements.Partition(
            placements,
            targets.ToHashSet(),
            requested.ToHashSet(),
            HorizonStart,
            HorizonEnd,
            Duration);
}

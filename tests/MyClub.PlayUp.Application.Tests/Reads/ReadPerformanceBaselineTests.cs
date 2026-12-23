// -----------------------------------------------------------------------
// <copyright file="ReadPerformanceBaselineTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Stages;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Reads;

/// <summary>
/// Cost of the reads of 16 groups feeding a cup of 32, counted in computations rather than in time.
/// </summary>
public sealed class ReadPerformanceBaselineTests
{
    private const int Groups = 16;

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void Overview_ranks_each_group_once_and_builds_one_structure_view(bool toSlots, bool applied)
    {
        var scenario = ReadScenario.GroupsIntoCup(Groups, toSlots, applied);
        using var scope = ReadScope.Open();

        scenario.Overview();

        scope.StandingComputations.Should().Be(Groups);
        scope.StructureViewBuilds.Should().Be(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Needs_attention_ranks_each_group_once(bool toSlots)
    {
        var scenario = ReadScenario.GroupsIntoCup(Groups, toSlots, applied: true);
        using var scope = ReadScope.Open();

        scenario.Attention();

        scope.StandingComputations.Should().Be(Groups);
    }

    [Fact]
    public void Consultation_ranks_each_group_once()
    {
        var scenario = ReadScenario.GroupsIntoCup(Groups, toSlots: true, applied: true);
        using var scope = ReadScope.Open();

        scenario.Consultation();

        scope.StandingComputations.Should().Be(Groups);
    }

    [Fact]
    public void Standings_are_not_shared_between_reads()
    {
        var scenario = ReadScenario.GroupsIntoCup(Groups, toSlots: true, applied: false);

        scenario.Attention();

        ReadScope.Current.Should().BeNull();
    }
}

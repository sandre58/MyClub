// -----------------------------------------------------------------------
// <copyright file="DrawResolutionJsonConverterTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.Infrastructure.Persistence.Converters;
using Xunit;

namespace MyClub.PlayUp.Infrastructure.Tests.Persistence.Converters;

public sealed class DrawResolutionJsonConverterTests
{
    private readonly DrawResolutionJsonConverter _converter = new();

    [Fact]
    public void Convert_round_trips_not_resolved_and_no_solution()
    {
        RoundTrip(DrawResolution.NotResolved());
        RoundTrip(DrawResolution.NoSolution());
    }

    [Fact]
    public void Convert_round_trips_resolved_slot_and_group()
    {
        var entryA = EntryId.New();

        RoundTrip(DrawResolution.ResolvedSlots([new SlotDrawPlacement(entryA, "SF1")]));
        RoundTrip(DrawResolution.ResolvedGroups([new GroupDrawPlacement(entryA, GroupId.New())]));
    }

    [Fact]
    public void Convert_round_trips_resolved_swiss_metadata()
    {
        var entryA = EntryId.New();
        var entryB = EntryId.New();
        var metadata = new SwissDrawResolutionMetadata(
            SwissDrawOrigin.Random,
            randomSeed: 99,
            new DateTimeOffset(2026, 10, 2, 8, 0, 0, TimeSpan.Zero));
        var resolution = DrawResolution.ResolvedSwiss(
        [
            new SwissDrawCaseAssignment("M1-H", entryA),
            new SwissDrawCaseAssignment("M1-A", entryB)
        ],
        metadata);

        RoundTrip(resolution);
    }

    [Fact]
    public void Convert_uses_pascal_case_and_numeric_enums()
    {
        var json = _converter.ConvertToProvider(DrawResolution.NoSolution()).Should().BeOfType<string>().Subject;
        json.Should().Contain("\"State\":");
        json.Should().NotContain("\"state\":");
        json.Should().NotContain("NoSolution");
    }

    [Fact]
    public void Comparer_is_structural()
    {
        var left = DrawResolution.ResolvedSlots([new SlotDrawPlacement(EntryId.New(), "A")]);
        var right = left.Copy();
        DrawResolutionJsonConverter.Comparer.Equals(left, right).Should().BeTrue();
        DrawResolutionJsonConverter.Comparer.Equals(left, DrawResolution.NoSolution()).Should().BeFalse();
    }

    [Fact]
    public void Comparer_detects_swiss_case_and_metadata_changes()
    {
        var entryA = EntryId.New();
        var entryB = EntryId.New();
        var metadata = new SwissDrawResolutionMetadata(
            SwissDrawOrigin.Manual,
            null,
            new DateTimeOffset(2026, 10, 2, 8, 0, 0, TimeSpan.Zero));
        var baseline = DrawResolution.ResolvedSwiss(
        [
            new SwissDrawCaseAssignment("M1-H", entryA),
            new SwissDrawCaseAssignment("M1-A", entryB)
        ],
        metadata);
        var otherOccupant = DrawResolution.ResolvedSwiss(
        [
            new SwissDrawCaseAssignment("M1-H", entryB),
            new SwissDrawCaseAssignment("M1-A", entryB)
        ],
        metadata);
        var otherMetadata = DrawResolution.ResolvedSwiss(
        [
            new SwissDrawCaseAssignment("M1-H", entryA),
            new SwissDrawCaseAssignment("M1-A", entryB)
        ],
        new SwissDrawResolutionMetadata(
            SwissDrawOrigin.Manual,
            null,
            metadata.GeneratedAt.AddMinutes(1)));

        DrawResolutionJsonConverter.Comparer.Equals(baseline, baseline.Copy()).Should().BeTrue();
        DrawResolutionJsonConverter.Comparer.Equals(baseline, otherOccupant).Should().BeFalse();
        DrawResolutionJsonConverter.Comparer.Equals(baseline, otherMetadata).Should().BeFalse();
    }

    private void RoundTrip(DrawResolution resolution)
    {
        var restored = (DrawResolution)_converter.ConvertFromProvider(_converter.ConvertToProvider(resolution))!;
        restored.State.Should().Be(resolution.State);
        restored.ResolvedKind.Should().Be(resolution.ResolvedKind);
        restored.SlotResults.Should().Equal(resolution.SlotResults);
        restored.GroupResults.Should().Equal(resolution.GroupResults);
        restored.SwissCases.Should().Equal(resolution.SwissCases);
        restored.SwissMetadata.Should().BeEquivalentTo(resolution.SwissMetadata);
    }
}

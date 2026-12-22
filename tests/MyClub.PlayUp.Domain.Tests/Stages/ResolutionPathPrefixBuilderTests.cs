// -----------------------------------------------------------------------
// <copyright file="ResolutionPathPrefixBuilderTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

public sealed class ResolutionPathPrefixBuilderTests
{
    [Fact]
    public void Qualification_prefix_segment_matches_FormPathResolutionKey_and_ResolutionPathIdentifier()
    {
        var sourceStageId = StageId.New();
        var destinationStageId = StageId.New();
        var path = new QualificationPath(
            1,
            QualificationSource.Overall(),
            new QualificationSelection(SelectionMode.Position, 1),
            PathDestination.ForPopulation(destinationStageId));

        var formKey = FormPathResolutionKey.FromQualification(sourceStageId, path);
        var persisted = ResolutionPathIdentifier.ForQualification(sourceStageId, path);

        formKey.Should().Be(persisted[..formKey.Length]);
        persisted.Should().StartWith(formKey);
        persisted.Should().StartWith(
            ResolutionPathPrefixBuilder.BuildQualificationSourcePrefix(sourceStageId));
    }

    [Fact]
    public void Progression_prefix_segment_matches_FormPathResolutionKey_and_ResolutionPathIdentifier()
    {
        var sourceStageId = StageId.New();
        var destinationStageId = StageId.New();
        var path = new ProgressionPath(
            "P1",
            ProgressionOutcome.Winner,
            PathDestination.ForForm(destinationStageId));

        var formKey = FormPathResolutionKey.FromProgression(sourceStageId, path);
        var persisted = ResolutionPathIdentifier.ForProgression(sourceStageId, path);

        formKey.Should().Be(persisted[..formKey.Length]);
        persisted.Should().StartWith(formKey);
        persisted.Should().StartWith($"P|{sourceStageId.Value:N}|");
    }

    [Fact]
    public void Qualification_source_prefix_matches_apply_witness_prefix()
    {
        var sourceStageId = StageId.New();
        ResolutionPathPrefixBuilder.BuildQualificationSourcePrefix(sourceStageId)
            .Should()
            .Be($"Q|{sourceStageId.Value:N}|");
    }
}

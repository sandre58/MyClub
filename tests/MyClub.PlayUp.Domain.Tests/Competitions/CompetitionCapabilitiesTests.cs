// -----------------------------------------------------------------------
// <copyright file="CompetitionCapabilitiesTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Competitions;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Competitions;

public sealed class CompetitionCapabilitiesTests
{
    [Theory]
    [InlineData(CompetitionStatus.Draft, true, true, true, true)]
    [InlineData(CompetitionStatus.Ready, true, true, true, true)]
    [InlineData(CompetitionStatus.Running, false, true, true, true)]
    [InlineData(CompetitionStatus.Suspended, false, false, true, true)]
    [InlineData(CompetitionStatus.Completed, false, false, false, true)]
    [InlineData(CompetitionStatus.Archived, false, false, false, false)]
    public void Stage_write_capabilities_follow_the_status(
        CompetitionStatus status,
        bool changeStructure,
        bool progress,
        bool operate,
        bool renameStage)
    {
        var capabilities = CompetitionCapabilities.For(status);

        capabilities.CanChangeStructure.Should().Be(changeStructure);
        capabilities.CanProgress.Should().Be(progress);
        capabilities.CanOperate.Should().Be(operate);
        capabilities.CanRenameStage.Should().Be(renameStage);
    }
}

// -----------------------------------------------------------------------
// <copyright file="CupFormFeedPathTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages;

public sealed class CupFormFeedPathTests
{
    [Fact]
    public void TryParse_reads_canonical_cup_form_feed_path()
    {
        var stageId = Guid.Parse("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa");
        var path = ResolutionPathIdentifier.ForCupFormFeed(
            new StageId(stageId),
            "T2-P1",
            ProgressionOutcome.Winner,
            "T2-S1");

        var ok = CupFormFeedPath.TryParse(path, out var parsed);

        ok.Should().BeTrue();
        parsed.SourceStageId.Should().Be(stageId);
        parsed.SourcePairKey.Should().Be("T2-P1");
        parsed.Outcome.Should().Be(ProgressionOutcome.Winner);
        parsed.DestinationSlotKey.Should().Be("T2-S1");
    }
}

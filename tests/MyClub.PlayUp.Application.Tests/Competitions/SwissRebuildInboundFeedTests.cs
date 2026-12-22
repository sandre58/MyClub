// -----------------------------------------------------------------------
// <copyright file="SwissRebuildInboundFeedTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Application.Tests.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using MyClub.PlayUp.TestKit;
using Xunit;

namespace MyClub.PlayUp.Application.Tests.Competitions;

public sealed class SwissRebuildInboundFeedTests
{
    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public void RebuildStageStructure_clears_peer_progression_before_swiss_slots_disappear()
    {
        var competition = CreateCompetition.Execute("Swiss rebuild", _clock);
        var swiss = ConfigureStructure.Execute(
                competition,
                null,
                StructureIntent.Swiss(3, 4, "Swiss"),
                _clock,
                [],
                TestStageDraws.Empty)
            .Stage;
        var source = AddCompetitionStage.Execute(competition, StructureIntent.Cup(2, "Cup"), _clock);
        swiss.Slots.Should().NotBeEmpty();
        var pair = source.BracketPairs[0];
        CompetitionInboundFeeds.ReplaceProgressionRules(
            source,
            new ProgressionRules(
            [
                new ProgressionPath(
                    pair.PairKey,
                    ProgressionOutcome.Winner,
                    PathDestination.ForSlot(swiss.Id, swiss.Slots[0].SlotKey))
            ]),
            _clock,
            [source, swiss]);

        RebuildStageStructure.Execute(
            competition,
            swiss,
            swiss.DrawsOf(),
            StructureIntent.Swiss(3, 4, "Swiss"),
            _clock,
            [source, swiss]);

        source.Regulation.ProgressionRules.Should().BeNull();
        var snapshot = SlotFeedSnapshotAssembler.Assemble(swiss, swiss.DrawsOf(), [source, swiss]);
        snapshot.Feeds.Should().NotContain(feed => feed.Source is ProgressionFeedSource);
    }
}

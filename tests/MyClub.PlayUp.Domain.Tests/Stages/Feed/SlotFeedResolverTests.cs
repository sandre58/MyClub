// -----------------------------------------------------------------------
// <copyright file="SlotFeedResolverTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;
using Xunit;

namespace MyClub.PlayUp.Domain.Tests.Stages.Feed;

public sealed class SlotFeedResolverTests
{
    private readonly StageId _source = StageId.New();
    private readonly StageId _target = StageId.New();

    private static SlotFeed Feed(string slotKey, FeedSource source) =>
        new(SlotKey.Create(slotKey), source);

    [Fact]
    public void Direct_assignment_resolves_unique_direct()
    {
        var entryId = EntryId.New();
        var snapshot = Snapshot(
            ["SF1-A"],
            Feed("SF1-A", new DirectFeedSource(entryId)));

        var result = SlotFeedResolver.Resolve(snapshot, "SF1-A");

        result.Status.Should().Be(FeedResolutionStatus.Unique);
        result.Source.Should().BeOfType<DirectFeedSource>()
            .Which.ConfiguredEntryId.Should().Be(entryId);
        result.Source!.Kind.Should().Be(FeedKind.Direct);
        result.ContributingKinds.Should().Equal(FeedKind.Direct);
    }

    [Fact]
    public void Slot_without_configuration_is_missing_even_if_entry_would_exist()
    {
        // Snapshot never carries Slot.EntryId — empty config ⇒ Missing.
        var snapshot = Snapshot(["SF1-A"]);

        var result = SlotFeedResolver.Resolve(snapshot, "SF1-A");

        result.Status.Should().Be(FeedResolutionStatus.Missing);
        result.Source.Should().BeNull();
        result.ContributingKinds.Should().BeEmpty();
    }

    [Fact]
    public void Direct_plus_progression_is_multiple_feeds()
    {
        var snapshot = Snapshot(
            ["SF1-A"],
            Feed("SF1-A", new DirectFeedSource(EntryId.New())),
            Feed("SF1-A", new ProgressionFeedSource(_source, "P1", ProgressionOutcome.Winner)));

        var result = SlotFeedResolver.Resolve(snapshot, "SF1-A");

        result.Status.Should().Be(FeedResolutionStatus.MultipleFeeds);
        result.ContributingKinds.Should().BeEquivalentTo([FeedKind.Direct, FeedKind.Progression]);
    }

    [Fact]
    public void Progression_winner_resolves_unique()
    {
        FixtureId.New();
        var snapshot = Snapshot(
            ["SF1-A"],
            Feed("SF1-A", new ProgressionFeedSource(_source, "P1", ProgressionOutcome.Winner)));

        var result = SlotFeedResolver.Resolve(snapshot, "SF1-A");

        result.Status.Should().Be(FeedResolutionStatus.Unique);
        var progression = result.Source.Should().BeOfType<ProgressionFeedSource>().Subject;
        progression.Outcome.Should().Be(ProgressionOutcome.Winner);
        progression.SourcePairKey.Should().Be("P1");
        progression.SourceStageId.Should().Be(_source);
    }

    [Fact]
    public void Progression_loser_resolves_unique()
    {
        var snapshot = Snapshot(
            ["Consolante"],
            Feed("Consolante", new ProgressionFeedSource(_source, "P1", ProgressionOutcome.Loser)));

        var result = SlotFeedResolver.Resolve(snapshot, "Consolante");

        result.Status.Should().Be(FeedResolutionStatus.Unique);
        result.Source!.Kind.Should().Be(FeedKind.Progression);
        result.Source.Should().BeOfType<ProgressionFeedSource>()
            .Which.Outcome.Should().Be(ProgressionOutcome.Loser);
    }

    [Fact]
    public void Two_progression_paths_are_invalid_feed()
    {
        var snapshot = Snapshot(
            ["SF1-A"],
            Feed("SF1-A", new ProgressionFeedSource(_source, "P1", ProgressionOutcome.Winner)),
            Feed("SF1-A", new ProgressionFeedSource(_source, "P1", ProgressionOutcome.Loser)));

        var result = SlotFeedResolver.Resolve(snapshot, "SF1-A");

        result.Status.Should().Be(FeedResolutionStatus.InvalidFeed);
    }

    [Fact]
    public void Progression_plus_draw_is_multiple_feeds()
    {
        var snapshot = Snapshot(
            ["SF1-A"],
            Feed("SF1-A", new ProgressionFeedSource(_source, "P1", ProgressionOutcome.Winner)),
            Feed("SF1-A", new DrawFeedSource(DrawId.New())));

        SlotFeedResolver.Resolve(snapshot, "SF1-A").Status.Should().Be(FeedResolutionStatus.MultipleFeeds);
    }

    [Fact]
    public void Direct_plus_draw_is_multiple_feeds()
    {
        var snapshot = Snapshot(
            ["SF1-A"],
            Feed("SF1-A", new DirectFeedSource(EntryId.New())),
            Feed("SF1-A", new DrawFeedSource(DrawId.New())));

        SlotFeedResolver.Resolve(snapshot, "SF1-A").Status.Should().Be(FeedResolutionStatus.MultipleFeeds);
    }

    [Fact]
    public void InvalidFeed_precedes_MultipleFeeds_when_same_kind_duplicated()
    {
        var snapshot = Snapshot(
            ["SF1-A"],
            Feed("SF1-A", new ProgressionFeedSource(_source, "P1", ProgressionOutcome.Winner)),
            Feed("SF1-A", new ProgressionFeedSource(_source, "P1", ProgressionOutcome.Loser)),
            Feed("SF1-A", new DrawFeedSource(DrawId.New())));

        var result = SlotFeedResolver.Resolve(snapshot, "SF1-A");

        result.Status.Should().Be(FeedResolutionStatus.InvalidFeed);
        result.ContributingKinds.Should().BeEquivalentTo([FeedKind.Progression, FeedKind.Draw]);
    }

    [Fact]
    public void ResolveAll_returns_missing_for_empty_slot()
    {
        var snapshot = Snapshot(["A", "B"]);

        var results = SlotFeedResolver.ResolveAll(snapshot);

        results.Should().HaveCount(2);
        results.Should().OnlyContain(r => r.Status == FeedResolutionStatus.Missing);
    }

    [Fact]
    public void Unique_draw_resolves_with_draw_id()
    {
        var drawId = DrawId.New();
        var snapshot = Snapshot(["SF1-A"], Feed("SF1-A", new DrawFeedSource(drawId)));

        var result = SlotFeedResolver.Resolve(snapshot, "SF1-A");

        result.Status.Should().Be(FeedResolutionStatus.Unique);
        result.Source!.Kind.Should().Be(FeedKind.Draw);
        result.Source.Should().BeOfType<DrawFeedSource>()
            .Which.DrawId.Should().Be(drawId);
    }

    [Fact]
    public void Snapshot_rejects_dangling_destination()
    {
        var act = () => new SlotFeedSnapshot(
            _target,
            ["SF1-A"],
            [Feed("Missing", new ProgressionFeedSource(_source, "P1", ProgressionOutcome.Winner))]);

        act.Should().Throw<DomainException>().Which.Code.Should().Be(StageErrorCodes.FeedSnapshotInvalid);
    }

    private SlotFeedSnapshot Snapshot(string[] slotKeys, params SlotFeed[] feeds) =>
        new(_target, slotKeys, feeds);
}

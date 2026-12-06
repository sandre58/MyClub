// -----------------------------------------------------------------------
// <copyright file="DeferredMatchParticipantFill.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Matches;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Stages;

/// <summary>
/// Fills or clears cup-match sides after slot occupancy changes on the entry round.
/// The slot reference stays on the fixture (SlotA / SlotB + leg), not on the match.
/// </summary>
internal static class DeferredMatchParticipantFill
{
    /// <summary>
    /// Pre-flight before <see cref="Stage.AssignEntryToSlot"/> and <see cref="FillSlot"/>:
    /// match status and every leg must accept the same <see cref="Match.ResolveParticipant"/> rules as fill.
    /// </summary>
    public static void EnsureSlotMatchesAllowManualPlacement(
        Stage stage,
        string slotKey,
        EntryId entryId,
        IEnumerable<Match> matches)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(slotKey);
        ArgumentNullException.ThrowIfNull(matches);

        foreach (var leg in CollectSlotLegs(stage, slotKey, matches))
        {
            EnsureCancelledMatchDoesNotInvolveSlot(leg.Match);
            EnsureScheduledOrPostponedForPlacement(leg.Match);
            EnsureResolveParticipantWouldSucceed(
                leg.Match,
                SideFor(leg.Attachment.LegIndex, leg.SlotA),
                entryId);
        }
    }

    /// <summary>
    /// Clears every attached match side that still points at <paramref name="slotKey"/>.
    /// </summary>
    public static void ClearSlot(
        Stage stage,
        string slotKey,
        IEnumerable<Match> matches,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(slotKey);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentNullException.ThrowIfNull(clock);

        var legs = CollectSlotLegs(stage, slotKey, matches);
        foreach (var leg in legs)
        {
            EnsureCancelledMatchDoesNotInvolveSlot(leg.Match);
            EnsureParticipantClearAllowed(leg.Match);
        }

        foreach (var leg in legs)
        {
            leg.Match.UnresolveParticipant(SideFor(leg.Attachment.LegIndex, leg.SlotA), clock);
        }
    }

    /// <summary>
    /// Resolves every attached match side that still points at <paramref name="slotKey"/>.
    /// </summary>
    public static void FillSlot(
        Stage stage,
        string slotKey,
        EntryId entryId,
        IEnumerable<Match> matches,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(stage);
        ArgumentNullException.ThrowIfNull(slotKey);
        ArgumentNullException.ThrowIfNull(matches);
        ArgumentNullException.ThrowIfNull(clock);

        var byId = matches
            .Where(match => match.StageId.Equals(stage.Id))
            .ToDictionary(match => match.Id);

        foreach (var round in stage.Rounds)
        {
            foreach (var fixture in round.Fixtures)
            {
                FillFixture(fixture, slotKey, entryId, byId, clock);
            }
        }
    }

    private static void FillFixture(
        Fixture fixture,
        string slotKey,
        EntryId entryId,
        Dictionary<MatchId, Match> matches,
        IClock clock)
    {
        var onA = string.Equals(fixture.SlotAKey, slotKey, StringComparison.Ordinal);
        var onB = string.Equals(fixture.SlotBKey, slotKey, StringComparison.Ordinal);
        if (!onA && !onB)
        {
            return;
        }

        foreach (var attachment in fixture.Attachments)
        {
            if (!matches.TryGetValue(attachment.MatchId, out var match))
            {
                continue;
            }

            match.ResolveParticipant(SideFor(attachment.LegIndex, onA), entryId, clock);
        }
    }

    private readonly record struct SlotLeg(Fixture Fixture, MatchAttachment Attachment, Match Match, bool SlotA);

    private static List<SlotLeg> CollectSlotLegs(
        Stage stage,
        string slotKey,
        IEnumerable<Match> matches)
    {
        var byId = matches
            .Where(match => match.StageId.Equals(stage.Id))
            .ToDictionary(match => match.Id);

        var legs = new List<SlotLeg>();
        foreach (var round in stage.Rounds)
        {
            foreach (var fixture in round.Fixtures)
            {
                var onA = string.Equals(fixture.SlotAKey, slotKey, StringComparison.Ordinal);
                var onB = string.Equals(fixture.SlotBKey, slotKey, StringComparison.Ordinal);
                if (!onA && !onB)
                {
                    continue;
                }

                foreach (var attachment in fixture.Attachments)
                {
                    if (byId.TryGetValue(attachment.MatchId, out var match))
                    {
                        legs.Add(new SlotLeg(fixture, attachment, match, onA));
                    }
                }
            }
        }

        return legs;
    }

    private static void EnsureCancelledMatchDoesNotInvolveSlot(Match match)
    {
        if (match.Status == MatchStatus.Cancelled)
        {
            throw new ApplicationFailureException(
                "A cancelled match involves this slot.",
                ApplicationErrorCodes.ResolutionReleaseBlockedByCancelledMatch);
        }
    }

    private static void EnsureParticipantClearAllowed(Match match)
    {
        // Pre-flight before any leg is mutated; live/finished refusal matches Match.UnresolveParticipant.
        if (match.Status is MatchStatus.Live or MatchStatus.Finished)
        {
            throw new DomainException(
                "A live or finished match participant cannot be cleared.",
                MatchErrorCodes.ParticipantImmutable);
        }
    }

    private static void EnsureScheduledOrPostponedForPlacement(Match match)
    {
        if (match.Status is not (MatchStatus.Scheduled or MatchStatus.Postponed))
        {
            throw new DomainException(
                "A live or finished match participant cannot be assigned.",
                MatchErrorCodes.ParticipantImmutable);
        }
    }

    private static void EnsureResolveParticipantWouldSucceed(Match match, Side side, EntryId entryId)
    {
        var current = side == Side.Home ? match.HomeEntryId : match.AwayEntryId;
        if (current is { } known)
        {
            if (known.Equals(entryId))
            {
                return;
            }

            throw new DomainException(
                "A known match participant cannot be replaced.",
                MatchErrorCodes.ParticipantAlreadyResolved);
        }

        var other = side == Side.Home ? match.AwayEntryId : match.HomeEntryId;
        if (other is { } otherEntry && otherEntry.Equals(entryId))
        {
            throw new DomainException(
                "Home and away entries must be different.",
                MatchErrorCodes.SameParticipant);
        }
    }

    /// <summary>
    /// Leg 1 keeps SlotA as home. Leg 2 mirrors home and away.
    /// </summary>
    private static Side SideFor(int legIndex, bool slotA) =>
        legIndex == 2
            ? slotA ? Side.Away : Side.Home
            : slotA ? Side.Home : Side.Away;
}

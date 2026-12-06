// -----------------------------------------------------------------------
// <copyright file="DeferredMatchParticipantFill.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application;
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

        var byId = matches
            .Where(match => match.StageId.Equals(stage.Id))
            .ToDictionary(match => match.Id);

        foreach (var round in stage.Rounds)
        {
            foreach (var fixture in round.Fixtures)
            {
                ClearFixture(fixture, slotKey, byId, clock);
            }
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

            EnsureScheduledOrPostponed(match);
            match.ResolveParticipant(SideFor(attachment.LegIndex, onA), entryId, clock);
        }
    }

    private static void ClearFixture(
        Fixture fixture,
        string slotKey,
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

            EnsureScheduledOrPostponed(match);
            match.UnresolveParticipant(SideFor(attachment.LegIndex, onA), clock);
        }
    }

    private static void EnsureScheduledOrPostponed(Match match)
    {
        if (match.Status == MatchStatus.Cancelled)
        {
            throw new ApplicationFailureException(
                "A cancelled match involves this slot.",
                ApplicationErrorCodes.ResolutionReleaseBlockedByCancelledMatch);
        }

        if (match.Status is not (MatchStatus.Scheduled or MatchStatus.Postponed))
        {
            throw new DomainException(
                "A live or finished match participant cannot be cleared.",
                MatchErrorCodes.ParticipantImmutable);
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

// -----------------------------------------------------------------------
// <copyright file="AddDeclaredParticipation.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;

namespace MyClub.PlayUp.Application.Matches;

/// <summary>
/// Application use case: add a player to the match composition sheet.
/// </summary>
/// <remarks>
/// Domain owns sheet invariants and lifecycle gates. Application enforces player eligibility.
/// </remarks>
public static class AddDeclaredParticipation
{
    /// <summary>
    /// Adds an eligible player to the match sheet.
    /// </summary>
    public static DeclaredParticipation Execute(
        Match match,
        Competition competition,
        MemberId memberId,
        Side side,
        CompositionStatus compositionStatus,
        IClock clock,
        int? jerseyNumber = null)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(clock);
        var entryId = ResolveEntryId(match, side, compositionStatus);
        var entry = MatchSheetEligibility.GetEntry(match, competition, entryId);
        return Execute(match, entry, memberId, side, compositionStatus, clock, jerseyNumber);
    }

    /// <summary>
    /// Validates the requested side and status, then returns the entry whose roster eligibility needs.
    /// </summary>
    internal static EntryId ResolveEntryId(Match match, Side side, CompositionStatus compositionStatus)
    {
        MatchSheetEligibility.EnsureDefinedSide(side);
        MatchSheetEligibility.EnsureDefinedCompositionStatus(compositionStatus);
        return MatchSheetEligibility.ResolveEntryId(match, side);
    }

    /// <summary>
    /// Adds the participation, with the entry returned for <see cref="ResolveEntryId"/>.
    /// </summary>
    internal static DeclaredParticipation Execute(
        Match match,
        MatchSheetEntry entry,
        MemberId memberId,
        Side side,
        CompositionStatus compositionStatus,
        IClock clock,
        int? jerseyNumber)
    {
        MatchSheetEligibility.EnsurePlayerEligible(entry, memberId);
        return RequestedRuleValue.Build(
            () => match.AddDeclaredParticipation(memberId, side, compositionStatus, clock, jerseyNumber),
            MatchErrorCodes.InvalidJerseyNumber);
    }
}

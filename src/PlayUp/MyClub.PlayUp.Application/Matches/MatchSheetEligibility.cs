// -----------------------------------------------------------------------
// <copyright file="MatchSheetEligibility.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Application.Abstractions;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Matches;

namespace MyClub.PlayUp.Application.Matches;

/// <summary>
/// Application orchestration rules for match composition eligibility (players only).
/// </summary>
internal static class MatchSheetEligibility
{
    /// <summary>
    /// Projects one entry of a loaded competition that owns the match.
    /// </summary>
    public static MatchSheetEntry GetEntry(Match match, Competition competition, EntryId entryId)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(competition);

        if (!match.CompetitionId.Equals(competition.Id))
        {
            throw new ApplicationFailureException(
                $"Match '{match.Id}' does not belong to competition '{competition.Id}'.",
                ApplicationErrorCodes.MatchNotInCompetition);
        }

        var entry = competition.GetEntry(entryId);
        return new MatchSheetEntry(
            entry.Id,
            entry.Status,
            [.. entry.DeclaredMembers.Select(member => new MatchSheetEntryMember(member.Id, member.Role))]);
    }

    /// <summary>
    /// Ensures the member of the entry may be added to the match sheet.
    /// </summary>
    public static void EnsurePlayerEligible(MatchSheetEntry entry, MemberId memberId)
    {
        ArgumentNullException.ThrowIfNull(entry);

        if (entry.Status != EntryStatus.Active)
        {
            throw new ApplicationFailureException(
                $"Entry '{entry.Id}' is not active for match sheet selection.",
                ApplicationErrorCodes.ParticipationNotEligible);
        }

        var member = entry.Members.FirstOrDefault(declared => declared.Id.Equals(memberId)) ??
                     throw new ApplicationFailureException(
                         $"Member '{memberId}' is not declared on entry '{entry.Id}'.",
                         ApplicationErrorCodes.ParticipationNotEligible);
        if (member.Role != DeclaredMemberRole.Player)
        {
            throw new ApplicationFailureException(
                $"Member '{memberId}' is not a player and cannot be added to the match sheet.",
                ApplicationErrorCodes.ParticipationNotEligible);
        }
    }

    internal static void EnsureDefinedSide(Side side)
    {
        if (!Enum.IsDefined(side))
        {
            throw new ApplicationFailureException(
                $"Unknown match side '{side}'.",
                ApplicationErrorCodes.InvalidSide);
        }
    }

    internal static void EnsureDefinedCompositionStatus(CompositionStatus compositionStatus)
    {
        if (!Enum.IsDefined(compositionStatus))
        {
            throw new ApplicationFailureException(
                $"Unknown composition status '{compositionStatus}'.",
                ApplicationErrorCodes.InvalidCompositionStatus);
        }
    }

    internal static EntryId ResolveEntryId(Match match, Side side)
    {
        var entryId = side switch
        {
            Side.Home => match.HomeEntryId,
            Side.Away => match.AwayEntryId,
            _ => throw new ApplicationFailureException(
                $"Unknown match side '{side}'.",
                ApplicationErrorCodes.InvalidSide)
        };
        return entryId ?? throw new ApplicationFailureException(
            "Match side has no entry yet.",
            MatchErrorCodes.ParticipantsUnresolved,
            ApplicationErrorCategory.Conflict);
    }
}

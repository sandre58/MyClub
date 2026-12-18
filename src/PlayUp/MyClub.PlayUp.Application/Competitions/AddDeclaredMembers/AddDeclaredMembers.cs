// -----------------------------------------------------------------------
// <copyright file="AddDeclaredMembers.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;

namespace MyClub.PlayUp.Application.Competitions;

/// <summary>
/// Named atomic batch: add several declared members to one entry roster (a whole squad in one write).
/// Every role is validated before the first member is added; any refusal leaves the lot unsaved.
/// </summary>
public static class AddDeclaredMembers
{
    /// <summary>
    /// Adds every listed member to the entry roster, in order.
    /// </summary>
    /// <param name="competition">Target competition.</param>
    /// <param name="entryId">Entry identity.</param>
    /// <param name="members">Members to add (at least one).</param>
    /// <param name="newMemberId">Issues the identity of each added member.</param>
    /// <param name="clock">Clock for domain events.</param>
    /// <returns>The created declared members, in input order.</returns>
    public static IReadOnlyList<DeclaredMember> Execute(
        Competition competition,
        EntryId entryId,
        IReadOnlyList<DeclaredMemberSpec> members,
        Func<MemberId> newMemberId,
        IClock clock)
    {
        ArgumentNullException.ThrowIfNull(competition);
        ArgumentNullException.ThrowIfNull(members);
        ArgumentNullException.ThrowIfNull(newMemberId);
        ArgumentNullException.ThrowIfNull(clock);
        if (members.Count == 0)
        {
            throw new ApplicationFailureException(
                "Adding declared members requires at least one member.",
                ApplicationErrorCodes.EmptyEntryLot);
        }

        foreach (var member in members)
        {
            ArgumentNullException.ThrowIfNull(member);
            AddDeclaredMember.EnsureDefinedRole(member.Role);
        }

        return
        [
            .. members.Select(member =>
                AddDeclaredMember.Execute(competition, entryId, member.DisplayName, member.Role, newMemberId(), clock))
        ];
    }
}

/// <summary>
/// Application DTO for one declared member to add to a roster.
/// </summary>
/// <param name="DisplayName">Member display name.</param>
/// <param name="Role">Declared role (Player or Staff).</param>
public sealed record DeclaredMemberSpec(string DisplayName, DeclaredMemberRole Role);

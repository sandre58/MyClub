// -----------------------------------------------------------------------
// <copyright file="MatchSheetEntry.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Competitions;

namespace MyClub.PlayUp.Application.Abstractions;

/// <summary>
/// What match-sheet eligibility needs from one competition entry.
/// </summary>
/// <param name="Id">Entry identity.</param>
/// <param name="Status">Entry status.</param>
/// <param name="Members">Declared members, in no particular order.</param>
public sealed record MatchSheetEntry(EntryId Id, EntryStatus Status, IReadOnlyList<MatchSheetEntryMember> Members);

/// <summary>
/// A declared member as seen by match-sheet eligibility.
/// </summary>
/// <param name="Id">Member identity.</param>
/// <param name="Role">Declared role.</param>
public sealed record MatchSheetEntryMember(MemberId Id, DeclaredMemberRole Role);

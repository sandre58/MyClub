// -----------------------------------------------------------------------
// <copyright file="AssignSwissDrawCaseRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// HTTP body for assigning an entry to a Swiss round 1 case.
/// </summary>
/// <param name="EntryId">Entry to place; null clears when supported on PUT (prefer DELETE for clear).</param>
/// <param name="ExpectedEntryId">Occupant the caller observed. Required in the JSON body.</param>
public sealed record AssignSwissDrawCaseRequest(
    Guid? EntryId,
    [property: JsonRequired] Guid? ExpectedEntryId);

// -----------------------------------------------------------------------
// <copyright file="ReplaceStageManualEntriesRequest.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;

namespace MyClub.PlayUp.Host.Contracts;

/// <summary>
/// HTTP body for replacing the manual entries of a stage.
/// </summary>
/// <param name="EntryIds">New manual entries, in order.</param>
/// <param name="ExpectedEntryIds">Manual entries the change is based on; compared as a set.</param>
public sealed record ReplaceStageManualEntriesRequest(
    [property: JsonRequired] IReadOnlyList<Guid> EntryIds,
    [property: JsonRequired] IReadOnlyList<Guid> ExpectedEntryIds);

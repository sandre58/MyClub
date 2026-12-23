// -----------------------------------------------------------------------
// <copyright file="ResolvedReplacementBatch.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Resolved replacements that one stage applies together.
/// </summary>
/// <param name="Population">Entries the resolutions now supply, with their provenance.</param>
/// <param name="Slots">Cases that receive an entry.</param>
/// <param name="Groups">Group members that are exchanged.</param>
/// <param name="Substitutions">Previous entry to the entry that its path now supplies.</param>
/// <param name="Departures">Entries no resolution supplies any more; kept when still placed.</param>
public sealed record ResolvedReplacementBatch(
    IReadOnlyList<(EntryId EntryId, ResolutionProvenance Provenance)> Population,
    IReadOnlyList<ResolvedSlotReplacement> Slots,
    IReadOnlyList<ResolvedGroupReplacement> Groups,
    IReadOnlyDictionary<EntryId, EntryId> Substitutions,
    IReadOnlyList<EntryId> Departures);

/// <summary>
/// The entry one case receives.
/// </summary>
/// <param name="SlotKey">Case.</param>
/// <param name="EntryId">Entry that takes the case.</param>
/// <param name="Provenance">Resolution provenance to store.</param>
/// <param name="KeepsPosition">Whether the case keeps the way it was filled (direct assignment or draw placement).</param>
public sealed record ResolvedSlotReplacement(
    string SlotKey,
    EntryId EntryId,
    ResolutionProvenance Provenance,
    bool KeepsPosition);

/// <summary>
/// One group member exchanged for another.
/// </summary>
/// <param name="GroupId">Group.</param>
/// <param name="PreviousEntryId">Member before the replacement.</param>
/// <param name="EntryId">Member after the replacement.</param>
/// <param name="Provenance">Resolution provenance to store.</param>
public sealed record ResolvedGroupReplacement(
    GroupId GroupId,
    EntryId PreviousEntryId,
    EntryId EntryId,
    ResolutionProvenance Provenance);

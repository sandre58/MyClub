// -----------------------------------------------------------------------
// <copyright file="Slot.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics;
using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Positional placeholder within a stage (bracket / draw destination).
/// Business identity is <see cref="SlotKey"/>; <see cref="EntryId"/> is resolution only (never a feed).
/// </summary>
[DebuggerDisplay("{SlotKey} → {EntryId}")]
public sealed class Slot : Entity<string>
{
    /// <summary>
    /// Maximum allowed length of a slot key after trim.
    /// </summary>
    public const int SlotKeyMaxLength = 100;

    internal Slot(string slotKey)
        : base(NormalizeKey(slotKey))
    {
        EntryUniquenessGroup = CupTreeSlotOccupancyRound.NonCupTreeGroup;
    }

    /// <summary>
    /// Gets the entry-uniqueness bucket: cup-tree competitive round number, or <see cref="CupTreeSlotOccupancyRound.NonCupTreeGroup"/>.
    /// </summary>
    public int EntryUniquenessGroup { get; private set; }

    /// <summary>
    /// Gets the business slot key (same as <see cref="Entity{TId}.Id"/>).
    /// </summary>
    public string SlotKey => Id;

    /// <summary>
    /// Gets the currently resolved occupant, if any.
    /// </summary>
    public EntryId? EntryId { get; private set; }

    /// <summary>
    /// Gets the resolution provenance kind for the current dynamic occupant, if any.
    /// </summary>
    public ResolutionProvenanceKind? ResolutionProvenanceKind { get; private set; }

    /// <summary>
    /// Gets the resolution source path identifier, if any.
    /// </summary>
    public string? ResolutionSourcePathId { get; private set; }

    /// <summary>
    /// Gets the resolution upstream fingerprint, if any.
    /// </summary>
    public string? ResolutionUpstreamFingerprint { get; private set; }

    /// <summary>
    /// Gets the resolution provenance for the current dynamic occupant, if any.
    /// </summary>
    public ResolutionProvenance? ResolutionProvenance =>
        ResolutionProvenanceKind is null
            ? null
            : new ResolutionProvenance(
                ResolutionProvenanceKind.Value,
                ResolutionSourcePathId!,
                ResolutionUpstreamFingerprint!);

    internal static string NormalizeKey(string slotKey)
    {
        ArgumentNullException.ThrowIfNull(slotKey);

        var trimmed = slotKey.Trim();
        return trimmed.Length switch
        {
            0 => throw new DomainException(
                "Slot key cannot be empty.",
                StageErrorCodes.SlotKeyInvalid),
            > SlotKeyMaxLength => throw new DomainException(
                $"Slot key cannot exceed {SlotKeyMaxLength} characters.",
                StageErrorCodes.SlotKeyInvalid),
            _ => trimmed
        };
    }

    internal void SetEntry(EntryId entryId, ResolutionProvenance? provenance = null)
    {
        EntryId = entryId;
        if (provenance is null)
        {
            ResolutionProvenanceKind = null;
            ResolutionSourcePathId = null;
            ResolutionUpstreamFingerprint = null;
            return;
        }

        ResolutionProvenanceKind = provenance.Kind;
        ResolutionSourcePathId = provenance.SourcePathId;
        ResolutionUpstreamFingerprint = provenance.UpstreamResultFingerprint;
    }

    internal void ClearEntry()
    {
        EntryId = null;
        ResolutionProvenanceKind = null;
        ResolutionSourcePathId = null;
        ResolutionUpstreamFingerprint = null;
    }

    internal void AssignEntryUniquenessGroup(int group) => EntryUniquenessGroup = group;
}

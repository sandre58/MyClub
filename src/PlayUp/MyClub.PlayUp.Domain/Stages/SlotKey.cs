// -----------------------------------------------------------------------
// <copyright file="SlotKey.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Normalized business identity of a <see cref="Slot"/>. Built only through <see cref="Create(string?)"/>,
/// so every instance is trimmed and within <see cref="Slot.SlotKeyMaxLength"/>.
/// </summary>
public readonly record struct SlotKey
{
    private SlotKey(string value) => Value = value;

    /// <summary>
    /// Gets the normalized slot key.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Normalizes a raw slot key (trim, non-empty, bounded length).
    /// </summary>
    /// <exception cref="DomainException">The key is null, blank or too long.</exception>
    public static SlotKey Create(string? slotKey)
    {
        if (slotKey is null)
        {
            throw new DomainException("Slot key cannot be empty.", StageErrorCodes.SlotKeyInvalid);
        }

        var trimmed = slotKey.Trim();
        return trimmed.Length switch
        {
            0 => throw new DomainException(
                "Slot key cannot be empty.",
                StageErrorCodes.SlotKeyInvalid),
            > Slot.SlotKeyMaxLength => throw new DomainException(
                $"Slot key cannot exceed {Slot.SlotKeyMaxLength} characters.",
                StageErrorCodes.SlotKeyInvalid),
            _ => new SlotKey(trimmed)
        };
    }

    /// <summary>
    /// Returns an already-normalized key unchanged.
    /// </summary>
    public static SlotKey Create(SlotKey slotKey) => slotKey;

    /// <summary>
    /// Implicit normalization from a raw string at API boundaries.
    /// </summary>
    public static implicit operator SlotKey(string slotKey) => FromString(slotKey);

    /// <summary>
    /// Alias of <see cref="Create(string?)"/> used by the implicit conversion from string.
    /// </summary>
    public static SlotKey FromString(string? slotKey) => Create(slotKey);

    /// <inheritdoc />
    public override string ToString() => Value;
}

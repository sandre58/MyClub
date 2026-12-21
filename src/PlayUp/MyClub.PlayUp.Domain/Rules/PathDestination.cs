// -----------------------------------------------------------------------
// <copyright file="PathDestination.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;
using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Domain.Rules;

/// <summary>
/// Placement / population destination of a path (one-of), shared by qualification and progression.
/// Population | Form (Championship/Swiss) | Group (Groups) | Slot (Cup).
/// </summary>
public sealed record PathDestination
{
    /// <summary>
    /// Maximum allowed length of a slot key after trim (shared by qualification and progression paths).
    /// </summary>
    public const int SlotKeyMaxLength = Slot.SlotKeyMaxLength;

    /// <summary>
    /// Initializes a new instance of the <see cref="PathDestination"/> class.
    /// One-of: population (defaults), form, slot, or group.
    /// </summary>
    [JsonConstructor]
    public PathDestination(
        StageId stageId,
        string? slotKey = null,
        GroupId? groupId = null,
        bool form = false)
        : this(stageId, slotKey, groupId, form, RuleKind.Qualification)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PathDestination"/> class for the given rule family.
    /// </summary>
    /// <param name="stageId">Destination stage.</param>
    /// <param name="slotKey">Cup slot key; <see langword="null" /> when not slot-targeting.</param>
    /// <param name="groupId">Groups poule; <see langword="null" /> when not group-targeting.</param>
    /// <param name="form">When <see langword="true" />, targets the Form placement.</param>
    /// <param name="kind">Rule family, selecting the validation error code.</param>
    public PathDestination(
        StageId stageId,
        string? slotKey,
        GroupId? groupId,
        bool form,
        RuleKind kind)
    {
        var hasSlot = slotKey is not null;
        var hasGroup = groupId is not null;
        var modes = (form ? 1 : 0) + (hasSlot ? 1 : 0) + (hasGroup ? 1 : 0);
        if (modes > 1)
        {
            throw new DomainException(
                "Qualification destination must be exactly one of: population, form, slot, or group.",
                RuleKindInfo.ErrorCode(kind));
        }

        StageId = stageId;
        SlotKey = hasSlot ? NormalizeSlotKey(slotKey!, kind) : null;
        GroupId = groupId;
        Form = form;
    }

    /// <summary>Gets the destination stage identity.</summary>
    public StageId StageId { get; }

    /// <summary>Gets the Cup slot key when <see cref="TargetsSlot"/>; otherwise <see langword="null" />.</summary>
    public string? SlotKey { get; }

    /// <summary>Gets the Groups poule when <see cref="TargetsGroup"/>; otherwise <see langword="null" />.</summary>
    public GroupId? GroupId { get; }

    /// <summary>
    /// Gets a value indicating whether this destination is Form Placement (persisted discriminator vs Population).
    /// </summary>
    public bool Form { get; }

    /// <summary>Gets a value indicating whether this destination is population only (no Placement).</summary>
    public bool TargetsPopulation => !Form && SlotKey is null && GroupId is null;

    /// <summary>Gets a value indicating whether this destination is Form Placement.</summary>
    public bool TargetsForm => Form;

    /// <summary>Gets a value indicating whether this destination targets a Cup slot.</summary>
    public bool TargetsSlot => SlotKey is not null;

    /// <summary>Gets a value indicating whether this destination targets a Groups poule.</summary>
    public bool TargetsGroup => GroupId is not null;

    /// <summary>Creates a population-only destination (no form feed).</summary>
    public static PathDestination ForPopulation(StageId stageId, RuleKind kind = RuleKind.Qualification) =>
        new(stageId, null, null, false, kind);

    /// <summary>Creates a form Placement destination (Championship / Swiss — WhoFeeds at Form grain).</summary>
    public static PathDestination ForForm(StageId stageId, RuleKind kind = RuleKind.Qualification) =>
        new(stageId, null, null, true, kind);

    /// <summary>Creates a slot Placement destination (Cup).</summary>
    public static PathDestination ForSlot(StageId stageId, string slotKey, RuleKind kind = RuleKind.Qualification) =>
        new(stageId, slotKey, null, false, kind);

    /// <summary>Creates a group Placement destination (Groups).</summary>
    public static PathDestination ForGroup(StageId stageId, GroupId groupId, RuleKind kind = RuleKind.Qualification) =>
        new(stageId, null, groupId, false, kind);

    private static string NormalizeSlotKey(string slotKey, RuleKind kind)
    {
        ArgumentNullException.ThrowIfNull(slotKey);

        var trimmed = slotKey.Trim();
        return trimmed.Length switch
        {
            0 => throw new DomainException(
                "Slot key cannot be empty.",
                RuleKindInfo.ErrorCode(kind)),
            > SlotKeyMaxLength => throw new DomainException(
                $"Slot key cannot exceed {SlotKeyMaxLength} characters.",
                RuleKindInfo.ErrorCode(kind)),
            _ => trimmed
        };
    }
}

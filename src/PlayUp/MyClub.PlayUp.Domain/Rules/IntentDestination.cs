// -----------------------------------------------------------------------
// <copyright file="IntentDestination.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Rules;

/// <summary>
/// Destination shared by qualification and progression intents: stage, slot keys, group ids and form.
/// Exactly one of population, form, slot keys or group ids applies.
/// </summary>
public sealed class IntentDestination : IEquatable<IntentDestination>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="IntentDestination"/> class.
    /// </summary>
    /// <param name="kind">Rule family, selecting the error code and label of validation failures.</param>
    /// <param name="stageId">Destination stage.</param>
    /// <param name="slotKeys">Cup Place slot keys (index-aligned with the expansion); empty when not slot-targeting.</param>
    /// <param name="groupIds">Groups Place group ids (index-aligned with the expansion); empty when not group-targeting.</param>
    /// <param name="form">When <see langword="true" />, targets the Form placement.</param>
    public IntentDestination(
        RuleKind kind,
        StageId stageId,
        IReadOnlyList<string>? slotKeys = null,
        IReadOnlyList<GroupId>? groupIds = null,
        bool form = false)
    {
        var slots = slotKeys is { Count: > 0 } ? slotKeys : null;
        var groups = groupIds is { Count: > 0 } ? groupIds : null;
        var modes = (form ? 1 : 0) + (slots is not null ? 1 : 0) + (groups is not null ? 1 : 0);
        if (modes > 1)
        {
            throw new DomainException(
                $"{RuleKindInfo.Label(kind)} intent destination must be exactly one of: population, form, slot keys, or group ids.",
                RuleKindInfo.IntentDestinationErrorCode(kind));
        }

        StageId = stageId;
        SlotKeys = NormalizeSlotKeys(kind, stageId, slots);
        GroupIds = groups is null ? [] : [.. groups];
        Form = form;
    }

    /// <summary>Gets the destination stage.</summary>
    public StageId StageId { get; }

    /// <summary>Gets the Cup Place slot keys (normalized). Empty when not slot-targeting.</summary>
    public IReadOnlyList<string> SlotKeys { get; }

    /// <summary>Gets the Groups Place group ids. Empty when not group-targeting. Duplicates allowed.</summary>
    public IReadOnlyList<GroupId> GroupIds { get; }

    /// <summary>Gets a value indicating whether this destination targets the Form placement.</summary>
    public bool Form { get; }

    /// <summary>Gets a value indicating whether this destination targets population only.</summary>
    public bool TargetsPopulation => !Form && SlotKeys.Count == 0 && GroupIds.Count == 0;

    /// <summary>Gets a value indicating whether this destination targets the Form placement.</summary>
    public bool TargetsForm => Form;

    /// <summary>Gets a value indicating whether this destination targets Cup slots.</summary>
    public bool TargetsSlot => SlotKeys.Count > 0;

    /// <summary>Gets a value indicating whether this destination targets Groups pools.</summary>
    public bool TargetsGroup => GroupIds.Count > 0;

    /// <inheritdoc />
    public bool Equals(IntentDestination? other) =>
        other is not null
        && StageId == other.StageId
        && SlotKeys.SequenceEqual(other.SlotKeys, StringComparer.Ordinal)
        && GroupIds.SequenceEqual(other.GroupIds)
        && Form == other.Form;

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as IntentDestination);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = default(HashCode);
        hash.Add(StageId);
        foreach (var slotKey in SlotKeys)
        {
            hash.Add(slotKey, StringComparer.Ordinal);
        }

        foreach (var groupId in GroupIds)
        {
            hash.Add(groupId);
        }

        hash.Add(Form);
        return hash.ToHashCode();
    }

    private static string[] NormalizeSlotKeys(RuleKind kind, StageId stageId, IReadOnlyList<string>? slotKeys)
    {
        if (slotKeys is null || slotKeys.Count == 0)
        {
            return [];
        }

        var normalized = new string[slotKeys.Count];
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < slotKeys.Count; i++)
        {
            var key = slotKeys[i];
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new DomainException(
                    $"{RuleKindInfo.Label(kind)} place destination slot keys cannot be empty.",
                    RuleKindInfo.IntentDestinationErrorCode(kind));
            }

            var slotKey = new PathDestination(stageId, key, null, false, kind).SlotKey!;
            if (!seen.Add(slotKey))
            {
                throw new DomainException(
                    $"{RuleKindInfo.Label(kind)} place destination slot keys must be unique within an intent.",
                    RuleKindInfo.IntentDestinationErrorCode(kind));
            }

            normalized[i] = slotKey;
        }

        return normalized;
    }
}

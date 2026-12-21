// -----------------------------------------------------------------------
// <copyright file="ProgressionIntent.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Rules;

/// <summary>
/// Persisted authoring unit: one round × outcome intention that expands to N <see cref="ProgressionPath"/>.
/// Paths are derived (Expand) — Intent is the authoring source of truth.
/// Destination is Population, Form (Championship/Swiss), Cup Place (slots), or Groups Place (group ids).
/// </summary>
/// <remarks>
/// Placement maps are total functions Expand → destination grain: <see cref="DestinationSlotKeys"/>
/// or <see cref="DestinationGroupIds"/> count must equal Expand source count (BracketPairs or fixtures),
/// index-aligned.
/// <see cref="DestinationForm"/> applies <c>ForForm(DestinationStageId)</c> to every expanded Path.
/// Exactly one of: Population | Form | Slot keys | Group ids. After Expand, Apply / WhoFeeds
/// consume <c>path.Destination</c> only.
/// </remarks>
public sealed record ProgressionIntent
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ProgressionIntent"/> class.
    /// </summary>
    public ProgressionIntent(
        IntentId id,
        int order,
        RoundId roundId,
        ProgressionOutcome outcome,
        StageId destinationStageId,
        IReadOnlyList<string>? destinationSlotKeys = null,
        IReadOnlyList<GroupId>? destinationGroupIds = null,
        bool destinationForm = false)
    {
        if (order < 1)
        {
            throw new DomainException(
                "Progression intent order must be at least 1.",
                RulesErrorCodes.ProgressionRulesInvalid);
        }

        if (!Enum.IsDefined(outcome))
        {
            throw new DomainException(
                "Progression intent outcome is unknown.",
                RulesErrorCodes.ProgressionRulesInvalid);
        }

        Id = id;
        Order = order;
        RoundId = roundId;
        Outcome = outcome;
        Destination = new IntentDestination(
            RuleKind.Progression,
            destinationStageId,
            destinationSlotKeys,
            destinationGroupIds,
            destinationForm);
    }

    /// <summary>Gets the stable authoring identity (Guid v7).</summary>
    public IntentId Id { get; }

    /// <summary>Gets the display / processing order among intents (≥ 1).</summary>
    public int Order { get; }

    /// <summary>Gets the source round whose fixtures expand to paths.</summary>
    public RoundId RoundId { get; }

    /// <summary>Gets Winner or Loser applied to each fixture of the round.</summary>
    public ProgressionOutcome Outcome { get; }

    /// <summary>Gets the destination (stage, slot keys, group ids, form) applied to every expanded path.</summary>
    public IntentDestination Destination { get; }

    /// <summary>Gets the destination stage applied to every expanded path.</summary>
    public StageId DestinationStageId => Destination.StageId;

    /// <summary>
    /// Gets Cup Place destination slot keys (fixture index ↔ key index). Empty when not slot-targeting.
    /// </summary>
    public IReadOnlyList<string> DestinationSlotKeys => Destination.SlotKeys;

    /// <summary>
    /// Gets Groups Place destination group ids (fixture index ↔ group index). Empty when not group-targeting.
    /// Duplicates allowed.
    /// </summary>
    public IReadOnlyList<GroupId> DestinationGroupIds => Destination.GroupIds;

    /// <summary>
    /// Gets a value indicating whether Expand emits <c>ForForm(DestinationStageId)</c> on every Path.
    /// </summary>
    public bool DestinationForm => Destination.Form;

    /// <summary>Gets a value indicating whether this intent targets population only.</summary>
    public bool TargetsPopulation =>
        !DestinationForm && DestinationSlotKeys.Count == 0 && DestinationGroupIds.Count == 0;

    /// <summary>Gets a value indicating whether this intent targets Form Placement.</summary>
    public bool TargetsForm => DestinationForm;

    /// <summary>Gets a value indicating whether this intent targets Cup slots.</summary>
    public bool TargetsSlot => DestinationSlotKeys.Count > 0;

    /// <summary>Gets a value indicating whether this intent targets Groups pools.</summary>
    public bool TargetsGroup => DestinationGroupIds.Count > 0;

    /// <inheritdoc />
    public bool Equals(ProgressionIntent? other) =>
        other is not null
        && Id == other.Id
        && Order == other.Order
        && RoundId == other.RoundId
        && Outcome == other.Outcome
        && Destination.Equals(other.Destination);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = default(HashCode);
        hash.Add(Id);
        hash.Add(Order);
        hash.Add(RoundId);
        hash.Add(Outcome);
        hash.Add(Destination);
        return hash.ToHashCode();
    }
}

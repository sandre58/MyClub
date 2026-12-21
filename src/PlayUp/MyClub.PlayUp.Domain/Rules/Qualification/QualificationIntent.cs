// -----------------------------------------------------------------------
// <copyright file="QualificationIntent.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;

namespace MyClub.PlayUp.Domain.Rules;

/// <summary>
/// Persisted authoring unit: one selection intention that expands to N <see cref="QualificationPath"/>.
/// Paths are derived (Expand) — Intent is the authoring source of truth.
/// Destination is Population, Form (Championship/Swiss), Cup Place (slots), or Groups Place (group ids).
/// </summary>
/// <remarks>
/// Placement maps are total functions Expand → destination grain: <see cref="DestinationSlotKeys"/>
/// or <see cref="DestinationGroupIds"/> count must equal Expand occurrence count, index-aligned.
/// <see cref="DestinationForm"/> applies <c>ForForm(DestinationStageId)</c> to every expanded Path.
/// Exactly one of: Population | Form | Slot keys | Group ids. After Expand, Apply / WhoFeeds
/// consume <c>path.Destination</c> only — never re-read these maps.
/// </remarks>
public sealed record QualificationIntent
{
    /// <summary>
    /// Initializes a new instance of the <see cref="QualificationIntent"/> class.
    /// </summary>
    public QualificationIntent(
        IntentId id,
        int order,
        QualificationIntentSourceKind sourceKind,
        int positionFrom,
        int positionTo,
        StageId destinationStageId,
        GroupId? groupId = null,
        int? acrossGroupsPosition = null,
        QualificationCondition? condition = null,
        IReadOnlyList<string>? destinationSlotKeys = null,
        IReadOnlyList<GroupId>? destinationGroupIds = null,
        bool destinationForm = false)
    {
        if (!Enum.IsDefined(sourceKind))
        {
            throw new DomainException(
                "Qualification intent source kind is unknown.",
                RulesErrorCodes.QualificationIntentInvalid);
        }

        if (order < 1)
        {
            throw new DomainException(
                "Qualification intent order must be at least 1.",
                RulesErrorCodes.QualificationIntentInvalid);
        }

        if (positionFrom < 1)
        {
            throw new DomainException(
                "Position from must be at least 1.",
                RulesErrorCodes.QualificationIntentInvalid);
        }

        if (positionTo < positionFrom)
        {
            throw new DomainException(
                "Position to must be greater than or equal to position from.",
                RulesErrorCodes.QualificationIntentInvalid);
        }

        switch (sourceKind)
        {
            case QualificationIntentSourceKind.SingleGroup when groupId is null:
                throw new DomainException(
                    "Single-group intent requires a group identity.",
                    RulesErrorCodes.QualificationIntentInvalid);
            case QualificationIntentSourceKind.SingleGroup when acrossGroupsPosition is not null:
                throw new DomainException(
                    "Single-group intent cannot carry an across-groups position.",
                    RulesErrorCodes.QualificationIntentInvalid);
            case QualificationIntentSourceKind.EachGroup when groupId is not null || acrossGroupsPosition is not null:
                throw new DomainException(
                    "Each-group intent cannot carry group id or across-groups position.",
                    RulesErrorCodes.QualificationIntentInvalid);
            case QualificationIntentSourceKind.Overall when groupId is not null || acrossGroupsPosition is not null:
                throw new DomainException(
                    "Overall intent cannot carry group id or across-groups position.",
                    RulesErrorCodes.QualificationIntentInvalid);
            case QualificationIntentSourceKind.AcrossGroups when acrossGroupsPosition is null or < 1:
                throw new DomainException(
                    "Across-groups intent requires position P ≥ 1.",
                    RulesErrorCodes.QualificationIntentInvalid);
            case QualificationIntentSourceKind.AcrossGroups when groupId is not null:
                throw new DomainException(
                    "Across-groups intent cannot target a specific group.",
                    RulesErrorCodes.QualificationIntentInvalid);
            case QualificationIntentSourceKind.SingleGroup:
            case QualificationIntentSourceKind.EachGroup:
            case QualificationIntentSourceKind.Overall:
            case QualificationIntentSourceKind.AcrossGroups:
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(sourceKind), sourceKind, null);
        }

        Id = id;
        Order = order;
        SourceKind = sourceKind;
        PositionFrom = positionFrom;
        PositionTo = positionTo;
        GroupId = groupId;
        AcrossGroupsPosition = acrossGroupsPosition;
        Condition = condition;
        Destination = new IntentDestination(
            RuleKind.Qualification,
            destinationStageId,
            destinationSlotKeys,
            destinationGroupIds,
            destinationForm);
    }

    /// <summary>Gets the stable authoring identity (Guid v7).</summary>
    public IntentId Id { get; }

    /// <summary>Gets the display / processing order among intents (≥ 1).</summary>
    public int Order { get; }

    /// <summary>Gets the authoring source kind.</summary>
    public QualificationIntentSourceKind SourceKind { get; }

    /// <summary>Gets the inclusive lower bound of selection positions.</summary>
    public int PositionFrom { get; }

    /// <summary>Gets the inclusive upper bound of selection positions.</summary>
    public int PositionTo { get; }

    /// <summary>Gets the destination (stage, slot keys, group ids, form).</summary>
    public IntentDestination Destination { get; }

    /// <summary>Gets the destination stage.</summary>
    public StageId DestinationStageId => Destination.StageId;

    /// <summary>
    /// Gets Cup Place destination slot keys (Expand index ↔ key index). Empty when not slot-targeting.
    /// </summary>
    public IReadOnlyList<string> DestinationSlotKeys => Destination.SlotKeys;

    /// <summary>
    /// Gets Groups Place destination group ids (Expand index ↔ group index). Empty when not group-targeting.
    /// Duplicates allowed (several Expand rows may feed the same poule).
    /// </summary>
    public IReadOnlyList<GroupId> DestinationGroupIds => Destination.GroupIds;

    /// <summary>
    /// Gets a value indicating whether Expand emits <c>ForForm(DestinationStageId)</c> on every Path.
    /// </summary>
    public bool DestinationForm => Destination.Form;

    /// <summary>Gets the group when <see cref="SourceKind"/> is <see cref="QualificationIntentSourceKind.SingleGroup"/>.</summary>
    public GroupId? GroupId { get; }

    /// <summary>Gets P when <see cref="SourceKind"/> is <see cref="QualificationIntentSourceKind.AcrossGroups"/>.</summary>
    public int? AcrossGroupsPosition { get; }

    /// <summary>Gets the optional Points gate applied to each generated Position path.</summary>
    public QualificationCondition? Condition { get; }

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
    public bool Equals(QualificationIntent? other) =>
        other is not null
        && Id == other.Id
        && Order == other.Order
        && SourceKind == other.SourceKind
        && PositionFrom == other.PositionFrom
        && PositionTo == other.PositionTo
        && GroupId == other.GroupId
        && AcrossGroupsPosition == other.AcrossGroupsPosition
        && Condition == other.Condition
        && Destination.Equals(other.Destination);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = default(HashCode);
        hash.Add(Id);
        hash.Add(Order);
        hash.Add(SourceKind);
        hash.Add(PositionFrom);
        hash.Add(PositionTo);
        hash.Add(GroupId);
        hash.Add(AcrossGroupsPosition);
        hash.Add(Condition);
        hash.Add(Destination);
        return hash.ToHashCode();
    }
}

// -----------------------------------------------------------------------
// <copyright file="ApplicationErrorCodes.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Application;

/// <summary>
/// Stable machine-readable codes for application orchestration failures.
/// </summary>
public static class ApplicationErrorCodes
{
    /// <summary>
    /// Gets the code when an inbound feed targets a missing slot on the destination stage.
    /// </summary>
    public const string DanglingFeedTarget = "Application.DanglingFeedTarget";

    /// <summary>
    /// Gets the code when the target stage is not in the provided competition stages list.
    /// </summary>
    public const string StageNotInCompetition = "Application.StageNotInCompetition";

    /// <summary>
    /// Gets the code when a stage identity cannot be loaded from persistence.
    /// </summary>
    public const string StageNotFound = "Application.StageNotFound";

    /// <summary>
    /// Gets the code when a competition identity cannot be loaded from persistence.
    /// </summary>
    public const string CompetitionNotFound = "Application.CompetitionNotFound";

    /// <summary>
    /// Gets the code when a match identity cannot be loaded from persistence.
    /// </summary>
    public const string MatchNotFound = "Application.MatchNotFound";

    /// <summary>
    /// Gets the code when WhoFeeds validation fails before Prepare.
    /// </summary>
    public const string SlotFeedsInvalid = "Application.SlotFeedsInvalid";

    /// <summary>
    /// Gets the code when Fixture↔Match coherence fails for progression (attachments / matches / legs).
    /// </summary>
    public const string FixtureInvalid = "Application.FixtureInvalid";

    /// <summary>
    /// Gets the code when ProgressionRules exist but no Path matches the fixture's structural PairKey.
    /// Distinct from empty rules (no-op Apply).
    /// </summary>
    public const string ProgressionPathNotFound = "Application.ProgressionPathNotFound";

    /// <summary>
    /// Gets the code when ApplyProgressionOutcome cannot resolve a Round for the fixture
    /// (e.g. Matchday fixture — Progression requires a Round-hosted Fixture).
    /// Null <c>Round.TieFormat</c> is not an error (effective OneLeg).
    /// </summary>
    public const string TieFormatRequired = "Application.TieFormatRequired";

    /// <summary>
    /// Historical code: group-scoped paths once rejected before multi-Standing orchestration (7.0.9.2).
    /// Prefer <see cref="QualificationStandingMissing"/> / <see cref="QualificationGroupNotFound"/>.
    /// </summary>
    public const string QualificationSourceNotSupported = "Application.QualificationSourceNotSupported";

    /// <summary>
    /// Gets the code when a qualification path needs a standing that was not supplied.
    /// </summary>
    public const string QualificationStandingMissing = "Application.QualificationStandingMissing";

    /// <summary>
    /// Gets the code when a qualification path references a group absent from the source stage.
    /// </summary>
    public const string QualificationGroupNotFound = "Application.QualificationGroupNotFound";

    /// <summary>
    /// Gets the code when AcrossGroups extraction yields no candidates.
    /// </summary>
    public const string QualificationCandidatesEmpty = "Application.QualificationCandidatesEmpty";

    /// <summary>
    /// Gets the code when AcrossGroups extraction finds the same entry more than once.
    /// </summary>
    public const string QualificationCandidateDuplicate = "Application.QualificationCandidateDuplicate";

    /// <summary>
    /// Gets the code when AcrossGroups paths are applied without a matches list.
    /// </summary>
    public const string QualificationMatchesRequired = "Application.QualificationMatchesRequired";

    /// <summary>
    /// Gets the code when a published Draw resolution cannot be applied to the current Stage state.
    /// Distinct from Domain <c>NoSolution</c> (solver found no resolution).
    /// </summary>
    public const string DrawApplyFailure = "Application.DrawApplyFailure";

    /// <summary>
    /// Gets the code when ApplyDraw does not support the Draw resolution kind.
    /// </summary>
    public const string DrawKindNotSupported = "Application.DrawKindNotSupported";

    /// <summary>
    /// Gets the code when GenerateDrawResolution cannot run (e.g. not Draft, missing inputs).
    /// Distinct from Domain <c>DrawGenerationInvalid</c> (malformed request) and <c>NoSolution</c>.
    /// </summary>
    public const string DrawGenerationFailure = "Application.DrawGenerationFailure";

    /// <summary>
    /// Gets the code when CreateDraw is refused because DrawRules are not engaged on the stage.
    /// </summary>
    public const string DrawRulesRequired = "Application.DrawRulesRequired";

    /// <summary>
    /// Gets the code when draw rerun inputs are refused because bracket places block launch.
    /// </summary>
    public const string DrawLaunchGridNotVacant = "Application.DrawLaunchGridNotVacant";

    /// <summary>
    /// Gets the code when draw rerun inputs are refused because direct assignments exist.
    /// </summary>
    public const string DrawLaunchDirectAssignmentPresent = "Application.DrawLaunchDirectAssignmentPresent";

    /// <summary>
    /// Gets the code when a partial slot draw has no free slot left to fill.
    /// </summary>
    public const string DrawNoFreeSlot = "Application.DrawNoFreeSlot";

    /// <summary>
    /// Gets the code when unplaced teams are fewer than the free slots.
    /// </summary>
    public const string DrawNotEnoughTeams = "Application.DrawNotEnoughTeams";

    /// <summary>
    /// Gets the code when unplaced teams outnumber the free slots.
    /// </summary>
    public const string DrawTooManyTeams = "Application.DrawTooManyTeams";

    /// <summary>
    /// Gets the code when ReleaseDrawAlignedPlacements cannot run (e.g. not Resolved Slot).
    /// Distinct from Domain <c>SlotFeedConflict</c> (DirectAssignment on a target slot).
    /// </summary>
    public const string DrawReleaseFailure = "Application.DrawReleaseFailure";

    /// <summary>
    /// Gets the code when a Group release is refused because the stage is Ready and matches are attached.
    /// Draft keeps the per-entry opponent coherence check. Manual group removal stays Draft-only.
    /// </summary>
    public const string DrawReleaseBlockedByAttachedMatches = "Application.DrawReleaseBlockedByAttachedMatches";

    /// <summary>
    /// Gets the code when Release targets a draw that is not Cancelled.
    /// Mapped to HTTP 409. Distinct from <see cref="DrawReleaseFailure"/> (400).
    /// </summary>
    public const string DrawReleaseRequiresCancelled = "Application.DrawReleaseRequiresCancelled";

    /// <summary>
    /// Gets the code when Redo targets a draw that is not applied (Draft, Published not consumed, Cancelled).
    /// Mapped to HTTP 409.
    /// </summary>
    public const string DrawRedoRequiresApplied = "Application.DrawRedoRequiresApplied";

    /// <summary>
    /// Gets the code when GenerateSchedule cannot run (e.g. target match not attached to the Stage).
    /// Distinct from Domain <c>SchedulingResult.InvalidRequest</c> / <c>NoSolution</c>.
    /// </summary>
    public const string ScheduleGenerationFailure = "Application.ScheduleGenerationFailure";

    /// <summary>
    /// Gets the code when a GenerateSchedule request exceeds <c>ScheduleGenerationLimits</c>
    /// (granularity, match duration, horizon, or total candidate placements). Mapped to HTTP 400.
    /// </summary>
    public const string ScheduleGenerationLimitExceeded = "Application.ScheduleGenerationLimitExceeded";

    /// <summary>
    /// Gets the code when a GenerateSchedule request repeats an id in <c>targetMatchIds</c> or <c>resourceIds</c>.
    /// Rejected before any Stage or Match load and before the generation limits. Mapped to HTTP 400.
    /// </summary>
    public const string ScheduleRequestDuplicateId = "Application.ScheduleRequestDuplicateId";

    /// <summary>
    /// Gets the code when a GenerateSchedule request is blocked by current Stage placements that are not
    /// targets: placed on a resource outside the request, or overlapping the horizon without being fully
    /// inside it. Mapped to HTTP 400, with one reason per blocking placement.
    /// </summary>
    public const string ScheduleBlockedByExistingPlacement = "Application.ScheduleBlockedByExistingPlacement";

    /// <summary>
    /// Gets the code when ApplySchedule cannot run because the result is not Success
    /// (NoSolution, InvalidRequest, or SearchLimitReached). Distinct from Domain placement invariants.
    /// </summary>
    public const string ScheduleApplyFailure = "Application.ScheduleApplyFailure";

    /// <summary>
    /// Gets the code when an applied schedule would move a match that can no longer be scheduled, double-book a
    /// resource or a participant, or break the sporting order. Mapped to HTTP 400, with one reason per conflict.
    /// </summary>
    public const string ScheduleApplyConflict = "Application.ScheduleApplyConflict";

    /// <summary>
    /// Gets the code when AddEntry would exceed <c>EntryRules.MaximumTeams</c>.
    /// </summary>
    public const string EntryCapacityExceeded = "Application.EntryCapacityExceeded";

    /// <summary>
    /// Gets the code when ReplaceRegulation would set <c>MaximumTeams</c> below the occupying entry count.
    /// </summary>
    public const string EntryMaxBelowOccupying = "Application.EntryMaxBelowOccupying";

    /// <summary>
    /// Gets the code when Prepare is refused because a necessary confrontation cannot always decide a draw.
    /// </summary>
    public const string ConfrontationUndecidable = "Application.ConfrontationUndecidable";

    /// <summary>
    /// Gets the code when Prepare is refused because authored placement award paths are structurally unreachable.
    /// </summary>
    public const string AttributionUnreachable = "Application.Attribution";

    /// <summary>
    /// Gets the code when Prepare is refused because the Qual/Prog graph contains a cycle.
    /// </summary>
    public const string StructureCycleDetected = "Application.StructureCycleDetected";

    /// <summary>
    /// Gets the code when Prepare is refused because Qual/Prog routing is nondeterministic.
    /// </summary>
    public const string RoutingNondeterminism = "Application.RoutingNondeterminism";

    /// <summary>
    /// Gets the code when Prepare is refused because inbound volume exceeds places capacity.
    /// </summary>
    public const string OverCapacityEdge = "Application.OverCapacityEdge";

    /// <summary>
    /// Gets the code when Prepare is refused because outbound extraction exceeds source capacity.
    /// </summary>
    public const string OverExtraction = "Application.OverExtraction";

    /// <summary>
    /// Gets the code when a ConfigureStructure intent has invalid parameters.
    /// </summary>
    public const string InvalidStructureIntent = "Application.InvalidStructureIntent";

    /// <summary>
    /// Gets the code when a PUT rules body carries neither a non-empty list (intents / paths) nor <c>clear: true</c>, or
    /// both.
    /// Mapped to HTTP 400.
    /// </summary>
    public const string RulesReplaceRequiresListOrClear = "Application.RulesReplaceRequiresListOrClear";

    /// <summary>
    /// Gets the code when Cup bracket size is not a supported power of two.
    /// </summary>
    public const string CupBracketNotPowerOfTwo = "Application.CupBracketNotPowerOfTwo";

    /// <summary>
    /// Gets the code when a mono-round stage uses canonical <c>S1…Sn</c> naming but an invalid entry bracket shape.
    /// </summary>
    public const string CupCanonicalTopologyInvalid = "Application.CupCanonicalTopologyInvalid";

    /// <summary>
    /// Gets the code when cup materialization omits pair keys without confirming the whole round.
    /// </summary>
    public const string CupRoundPlanSelectionRequired = "Application.CupRoundPlanSelectionRequired";

    /// <summary>
    /// Gets the code when a cup tree stage rebuild omits tree shape parameters and only supplies bracket size.
    /// </summary>
    public const string CupTreeRebuildRequiresShape = "Application.CupTreeRebuildRequiresShape";

    /// <summary>
    /// Gets the code when manual round addition is attempted on a persisted cup tree stage.
    /// </summary>
    public const string CupTreeManualRoundForbidden = "Application.CupTreeManualRoundForbidden";

    /// <summary>
    /// Gets the code when Structure mutations are refused for the current lifecycle status.
    /// </summary>
    public const string StructureNotMutable = "Application.StructureNotMutable";

    /// <summary>
    /// Gets the code when an upstream qualification exit change would break a Ready downstream consumer feed contract.
    /// </summary>
    public const string ReadyConsumerWouldBreak = "Application.ReadyConsumerWouldBreak";

    /// <summary>
    /// Gets the code when affectation pool <c>EntryId</c> membership would change while a draw is Applied on the stage.
    /// </summary>
    public const string AppliedDrawPoolChangeBlocked = "Application.AppliedDrawPoolChangeBlocked";

    /// <summary>
    /// Gets the code when qualification or progression rules would change while a draw is Applied.
    /// </summary>
    public const string AppliedDrawFeedRulesChangeBlocked = "Application.AppliedDrawFeedRulesChangeBlocked";

    /// <summary>
    /// Gets the code when progression rules would change after a touched path satisfied its destination.
    /// </summary>
    public const string ProgressionFeedConsumed = "Application.ProgressionFeedConsumed";

    /// <summary>
    /// Gets the code when progression consumption for a touched path cannot be determined (prudent refuse).
    /// </summary>
    public const string ProgressionFeedImpactAmbiguous = "Application.ProgressionFeedImpactAmbiguous";

    /// <summary>
    /// Gets the code when a touched path participates in downstream attached match production.
    /// </summary>
    public const string ProgressionDownstreamProductionBlocked = "Application.ProgressionDownstreamProductionBlocked";

    /// <summary>
    /// Gets the code when downstream production participation for a touched path cannot be determined.
    /// </summary>
    public const string ProgressionProductionParticipationAmbiguous =
        "Application.ProgressionProductionParticipationAmbiguous";

    /// <summary>
    /// Gets the code when a Cup slot assignment would break a placement guaranteed by an Applied draw.
    /// </summary>
    public const string AppliedDrawSlotPlacementProtected = "Application.AppliedDrawSlotPlacementProtected";

    /// <summary>
    /// Gets the code when a manual group assignment would break a placement guaranteed by an Applied group draw.
    /// </summary>
    public const string AppliedDrawGroupPlacementProtected = "Application.AppliedDrawGroupPlacementProtected";

    /// <summary>
    /// Gets the code when a manual group assignment would take a place still reserved
    /// for a pending qualification or progression feed.
    /// </summary>
    public const string GroupSeatReservedByInboundFeed = "Application.GroupSeatReservedByInboundFeed";

    /// <summary>
    /// Gets the code when a manual group assignment or clear is attempted while a group draw
    /// is not cancelled and not applied, including a draft and a published draw that no longer matches the groups.
    /// </summary>
    public const string ManualGroupPlacementBlockedByActiveDraw = "Application.ManualGroupPlacementBlockedByActiveDraw";

    /// <summary>
    /// Gets the code when a PostgreSQL unique violation (23505) on <c>group_entries</c> survives the competition lock.
    /// Mapped to HTTP 409. Other constraints are not mapped to this code.
    /// </summary>
    public const string GroupMembershipConflict = "Application.GroupMembershipConflict";

    /// <summary>
    /// Gets the code when the competition advisory lock could not be acquired before <c>lock_timeout</c>, or when
    /// PostgreSQL reports a deadlock while waiting for that lock.
    /// </summary>
    public const string CompetitionLockTimeout = "Application.CompetitionLockTimeout";

    /// <summary>
    /// Gets the code when <c>expectedEntryIds</c> does not match the current group membership set.
    /// </summary>
    public const string GroupMembershipStale = "Application.GroupMembershipStale";

    /// <summary>
    /// Gets the code when <c>expectedEntryId</c> does not match the resolved occupant of a Cup slot.
    /// </summary>
    public const string SlotAssignmentStale = "Application.SlotAssignmentStale";

    /// <summary>
    /// Gets the code when a draw resolution is obsolete for consumption.
    /// </summary>
    public const string DrawObsoleteForConsumption = "Application.DrawObsoleteForConsumption";

    /// <summary>
    /// Gets the code when a Groups draw is refused because inbound feeds reserve places.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string DrawGroupSeatsReservedByInboundFeed = "Application.DrawGroupSeatsReservedByInboundFeed";

    /// <summary>
    /// Gets the code when two fixed teams from the same pot share a group.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string DrawFixedPotConflict = "Application.DrawFixedPotConflict";

    /// <summary>
    /// Gets the code when a group occupant is outside the phase composition.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string DrawFixedOutsideComposition = "Application.DrawFixedOutsideComposition";

    /// <summary>
    /// Gets the code when group occupants exceed the draw capacity.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string DrawFixedExceedsCapacity = "Application.DrawFixedExceedsCapacity";

    /// <summary>
    /// Gets the code when the group shape cannot be drawn, including a redo whose pool no longer divides.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string DrawGroupShapeInvalid = "Application.DrawGroupShapeInvalid";

    /// <summary>
    /// Gets the code when group draw pots are missing or incomplete.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string DrawPotsMissing = "Application.DrawPotsMissing";

    /// <summary>
    /// Gets the code when a stage skeleton rebuild attempts to change <c>StructureFormatKind</c>.
    /// </summary>
    public const string StructureFormatImmutable = "Application.StructureFormatImmutable";

    /// <summary>
    /// Gets the code when Fixture/Match materialization cannot run.
    /// </summary>
    public const string MaterializationFailure = "Application.MaterializationFailure";

    /// <summary>
    /// Gets the code when Swiss <c>GenerateNextRound</c> fails (preconditions or NoSolution).
    /// </summary>
    public const string SwissRoundGenerationFailure = "Application.SwissRoundGenerationFailure";

    /// <summary>
    /// Gets the code when an optional preview fingerprint no longer matches the recalculated pairing.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string SwissRoundPreviewStale = "Application.SwissRoundPreviewStale";

    /// <summary>
    /// Swiss round generation refused without preview fingerprint when the target round already exists.
    /// </summary>
    public const string SwissRoundAlreadyGenerated = "Application.SwissRoundAlreadyGenerated";

    /// <summary>
    /// Round 1 is created from the phase cases, not by GenerateNextRound.
    /// </summary>
    public const string SwissRoundOneRequiresCaseMaterialization =
        "Application.SwissRoundOneRequiresCaseMaterialization";

    /// <summary>
    /// Round 1 cannot be removed while the Swiss phase is Running.
    /// </summary>
    public const string SwissRoundOneRemovalBlockedRunning = "Application.SwissRoundOneRemovalBlockedRunning";

    /// <summary>
    /// Explicit Swiss round-1 materialization refused because one slot in the pair is still empty.
    /// </summary>
    public const string SwissPairIncomplete = "Application.SwissPairIncomplete";

    /// <summary>
    /// Swiss composition (every status) does not match the occupants of the round-1 cases.
    /// </summary>
    public const string SwissCompositionSlotMismatch = "Application.SwissCompositionSlotMismatch";

    /// <summary>
    /// Reapplying a Swiss form path would leave the previous team in a case.
    /// </summary>
    public const string SwissFormPathOccupiesSlot = "Application.SwissFormPathOccupiesSlot";

    /// <summary>
    /// Gets the code when Start/Finish is refused because the Competition is Completed or Archived.
    /// </summary>
    public const string MatchOperationNotAllowed = "Application.MatchOperationNotAllowed";

    /// <summary>
    /// Gets the code when Qualification/Progression is refused because the Competition is Completed or Archived.
    /// </summary>
    public const string ConsequenceOperationNotAllowed = "Application.ConsequenceOperationNotAllowed";

    /// <summary>
    /// Gets the code when ApplyProgression would overwrite a dynamic slot occupant.
    /// </summary>
    public const string SlotOccupancyConflict = "Application.SlotOccupancyConflict";

    /// <summary>
    /// Gets the code when a team would occupy two places in the same phase.
    /// </summary>
    public const string SlotEntryUniqueConflict = "Application.SlotEntryUniqueConflict";

    /// <summary>
    /// Gets the code when Complete(Normal) is refused because the competition is not sportively complete.
    /// </summary>
    public const string CompletionNotAllowed = "Application.CompletionNotAllowed";

    /// <summary>
    /// Gets the code when <see cref="Stages.CompleteStage"/> is refused because stage matches are still open.
    /// </summary>
    public const string StageCompletionBlocked = "Application.StageCompletionBlocked";

    /// <summary>
    /// Gets the code when the completion mode string cannot be parsed.
    /// </summary>
    public const string InvalidCompletionMode = "Application.InvalidCompletionMode";

    /// <summary>
    /// Gets the code when a normal lifecycle mutation is refused because the Competition is Completed or Archived.
    /// </summary>
    public const string CompetitionClosed = "Application.CompetitionClosed";

    /// <summary>
    /// Gets the code when a logo Media reference does not exist.
    /// </summary>
    public const string MediaNotFound = "Application.MediaNotFound";

    /// <summary>
    /// Gets the code when an inbound declared member role is not a defined enum value.
    /// </summary>
    public const string InvalidDeclaredMemberRole = "Application.InvalidDeclaredMemberRole";

    /// <summary>
    /// Gets the code when removing a declared member is refused because a match sheet still references them.
    /// </summary>
    public const string DeclaredMemberReferencedByMatchSheet = "Application.DeclaredMemberReferencedByMatchSheet";

    /// <summary>
    /// Gets the code when a declared member identity is not on the entry roster.
    /// </summary>
    public const string DeclaredMemberNotFound = "Application.DeclaredMemberNotFound";

    /// <summary>
    /// Gets the code when a named entry lot is empty.
    /// </summary>
    public const string EmptyEntryLot = "Application.EmptyEntryLot";

    /// <summary>
    /// Gets the code when a named entry lot contains duplicate identities.
    /// </summary>
    public const string DuplicateEntryLotId = "Application.DuplicateEntryLotId";

    /// <summary>
    /// Gets the code when a lot withdraw is refused because an entry is not Active.
    /// </summary>
    public const string EntryNotWithdrawable = "Application.EntryNotWithdrawable";

    /// <summary>
    /// Gets the code when an inbound match side is not a defined enum value.
    /// </summary>
    public const string InvalidSide = "Application.InvalidSide";

    /// <summary>
    /// Gets the code when an inbound composition status is not a defined enum value.
    /// </summary>
    public const string InvalidCompositionStatus = "Application.InvalidCompositionStatus";

    /// <summary>
    /// Gets the code when a member cannot be added to a match sheet (roster, role, entry status).
    /// </summary>
    public const string ParticipationNotEligible = "Application.ParticipationNotEligible";

    /// <summary>
    /// Gets the code when a match does not belong to the supplied competition.
    /// </summary>
    public const string MatchNotInCompetition = "Application.MatchNotInCompetition";

    /// <summary>
    /// Gets the code when an inbound disciplinary type is not a defined enum value.
    /// </summary>
    public const string InvalidDisciplinaryType = "Application.InvalidDisciplinaryType";

    /// <summary>
    /// Gets the code when a disciplinary type is not authorized by competition rules.
    /// </summary>
    public const string DisciplinaryTypeNotAllowed = "Application.DisciplinaryTypeNotAllowed";

    /// <summary>
    /// Gets the code when RemoveCompetitionStage is refused because the competition has a single stage.
    /// </summary>
    public const string LastStageCannotBeRemoved = "Application.LastStageCannotBeRemoved";

    /// <summary>
    /// Gets the code when dematerialization is refused because a match in scope was already played.
    /// </summary>
    public const string DematerializationBlocked = "Application.DematerializationBlocked";

    /// <summary>
    /// Gets the code when dematerialization is refused because stage match topology is inconsistent (e.g. orphan matches).
    /// </summary>
    public const string MaterializationStateInconsistent = "Application.MaterializationStateInconsistent";

    /// <summary>
    /// Gets the code when dematerialization cannot run for the stage format or lifecycle.
    /// </summary>
    public const string DematerializationFailure = "Application.DematerializationFailure";

    /// <summary>
    /// Gets the code when sportive or schedule exploitation is refused because the phase is not open.
    /// </summary>
    public const string StageExploitationNotOpen = "Application.StageExploitationNotOpen";

    /// <summary>
    /// Gets the code when sportive or schedule exploitation is refused because the phase is Completed.
    /// </summary>
    public const string StageExploitationClosed = "Application.StageExploitationClosed";

    /// <summary>
    /// Gets the code when RevertToDraft is refused because matches are attached to the stage.
    /// </summary>
    public const string RevertToDraftBlocked = "Application.RevertToDraftBlocked";

    /// <summary>
    /// Gets the code when TieFormat edits are refused because matches are attached while the stage is Ready.
    /// </summary>
    public const string TieFormatFrozenByMatches = "Application.TieFormatFrozenByMatches";

    /// <summary>
    /// Gets the code when RevertToReady is refused because a match was sportively engaged.
    /// </summary>
    public const string RevertToReadyBlocked = "Application.RevertToReadyBlocked";

    /// <summary>
    /// Gets the code when Start is refused because eligible confrontations are not fully materialized.
    /// </summary>
    public const string StartBlockedUnmaterialized = "Application.StartBlockedUnmaterialized";

    /// <summary>
    /// Gets the code when Start is refused because canonical Cup entry-round pairs are not all determined.
    /// </summary>
    public const string StartBlockedIncompleteEntryRound = "Application.StartBlockedIncompleteEntryRound";

    /// <summary>
    /// Gets the code when Start is refused because no Cup confrontation is determined yet.
    /// </summary>
    public const string StartBlockedNoDeterminedConfrontations =
        "Application.StartBlockedNoDeterminedConfrontations";

    /// <summary>
    /// Gets the code when Start is refused because Championship / Groups require initial confrontations but none are
    /// established.
    /// </summary>
    public const string StartBlockedNoExploitableInitialConfrontations =
        "Application.StartBlockedNoExploitableInitialConfrontations";

    /// <summary>
    /// Gets the code when Start is refused because the championship phase roster is incomplete.
    /// </summary>
    public const string StartBlockedPhaseRosterIncomplete =
        "Application.StartBlockedPhaseRosterIncomplete";

    /// <summary>
    /// Gets the code when Start is refused because groups are not ready on a groups phase.
    /// </summary>
    public const string StartBlockedGroupsNotReady = "Application.StartBlockedGroupsNotReady";

    /// <summary>
    /// Gets the code when Start is refused because the first cup round is not playable.
    /// </summary>
    public const string StartBlockedInitialRoundNotPlayable = "Application.StartBlockedInitialRoundNotPlayable";

    /// <summary>
    /// Gets the code when Prepare is refused because a structure connection is invalid.
    /// </summary>
    public const string StructureGraphInvalid = "Application.StructureGraphInvalid";

    /// <summary>
    /// Gets the code when materialization is refused because a slot occupant conflicts with the configured feed.
    /// </summary>
    public const string MaterializationOccupantConflict = "Application.MaterializationOccupantConflict";

    /// <summary>
    /// Gets the code when inbound replay for materialization is ambiguous or impossible.
    /// </summary>
    public const string InboundResolutionAmbiguous = "Application.InboundResolutionAmbiguous";

    /// <summary>
    /// Gets the code when progression outcome is projected but not applied on slots for materialization.
    /// </summary>
    public const string ProgressionNotAppliedForMaterialization =
        "Application.ProgressionNotAppliedForMaterialization";

    /// <summary>
    /// Gets the code when a Prog/Qual slot destination is not satisfied for materialization.
    /// </summary>
    public const string InboundDestinationNotSatisfied = "Application.InboundDestinationNotSatisfied";

    /// <summary>
    /// Gets the code when a cascade confirmation token no longer matches the loaded state.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string CascadeReplaceConflict = "Application.CascadeReplaceConflict";

    /// <summary>
    /// Gets the code when the confirmed occupant does not exist.
    /// </summary>
    public const string CascadeReplaceOccupantNotFound = "Application.CascadeReplaceOccupantNotFound";

    /// <summary>
    /// Gets the code when the confirmed occupant is not a replayable qualification or progression.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string CascadeReplaceNotReplayable = "Application.CascadeReplaceNotReplayable";

    /// <summary>
    /// Gets the code when the confirmed occupant is not stale.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string CascadeReplaceNotStale = "Application.CascadeReplaceNotStale";

    /// <summary>
    /// Gets the code when the cascade would write a direct assignment.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string CascadeReplaceDirectAssignment = "Application.CascadeReplaceDirectAssignment";

    /// <summary>
    /// Gets the code when a phase in the cascade is completed.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string CascadeReplaceCompleted = "Application.CascadeReplaceCompleted";

    /// <summary>
    /// Gets the code when the resolution chain contains a cycle.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string CascadeReplaceCycle = "Application.CascadeReplaceCycle";

    /// <summary>
    /// Gets the code when the confirmed selection cannot be decided.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string CascadeReplaceIndeterminate = "Application.CascadeReplaceIndeterminate";

    /// <summary>
    /// Gets the code when a live match would change participant.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string CascadeReplaceLiveBlocked = "Application.CascadeReplaceLiveBlocked";

    /// <summary>
    /// Gets the code when a release confirmation token no longer matches the loaded state.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string ResolutionReleaseConflict = "Application.ResolutionReleaseConflict";

    /// <summary>
    /// Gets the code when the place to release does not exist.
    /// Mapped to HTTP 404.
    /// </summary>
    public const string ResolutionReleaseOccupantNotFound = "Application.ResolutionReleaseOccupantNotFound";

    /// <summary>
    /// Gets the code when the place is not an unconfirmed qualification or progression,
    /// or the cause is a configuration exception, or a population entry is still referenced.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string ResolutionReleaseNotReleasable = "Application.ResolutionReleaseNotReleasable";

    /// <summary>
    /// Gets the code when the place is no longer unconfirmed.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string ResolutionReleaseNotIndeterminate = "Application.ResolutionReleaseNotIndeterminate";

    /// <summary>
    /// Gets the code when the phase is completed.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string ResolutionReleaseCompleted = "Application.ResolutionReleaseCompleted";

    /// <summary>
    /// Gets the code when the place is held by a direct assignment.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string ResolutionReleaseDirectAssignment = "Application.ResolutionReleaseDirectAssignment";

    /// <summary>
    /// Gets the code when a live or finished match involves the team.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string ResolutionReleaseBlockedByPlayedMatch = "Application.ResolutionReleaseBlockedByPlayedMatch";

    /// <summary>
    /// Gets the code when a cancelled match involves the team.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string ResolutionReleaseBlockedByCancelledMatch =
        "Application.ResolutionReleaseBlockedByCancelledMatch";

    /// <summary>
    /// Gets the code when a grouped confirmation names a place that is no longer definitive.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string ResolutionReleaseNotDefinitive = "Application.ResolutionReleaseNotDefinitive";

    /// <summary>
    /// Gets the code when the places a grouped confirmation would release are not the places it was given.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string ResolutionReleaseBatchChanged = "Application.ResolutionReleaseBatchChanged";

    /// <summary>
    /// Gets the code when an attached match involves the team and the phase is still Draft or Ready.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string ResolutionReleaseBlockedByMatches = "Application.ResolutionReleaseBlockedByMatches";

    /// <summary>
    /// Gets the code when an attached match involves the team and the phase is Running or Suspended.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string ResolutionReleaseBlockedByMatchesRunning =
        "Application.ResolutionReleaseBlockedByMatchesRunning";

    /// <summary>
    /// Gets the code when the team is still in a draw whose placements remain.
    /// Mapped to HTTP 409.
    /// </summary>
    public const string ResolutionReleaseBlockedByDraw = "Application.ResolutionReleaseBlockedByDraw";

    /// <summary>
    /// Gets the code when extra time or a penalty shootout is set on a non-final leg of a two-leg tie.
    /// </summary>
    public const string ExtraTimeOrShootoutOnNonFinalLeg = "Match.ExtraTimeOrShootoutOnNonFinalLeg";

    /// <summary>
    /// Gets the code when extra time is recorded but the effective tie format does not allow it.
    /// </summary>
    public const string ExtraTimeNotAllowedByTieFormat = "Match.ExtraTimeNotAllowedByTieFormat";

    /// <summary>
    /// Gets the code when a penalty shootout is recorded but the effective tie format does not allow it.
    /// </summary>
    public const string PenaltyShootoutNotAllowedByTieFormat = "Match.PenaltyShootoutNotAllowedByTieFormat";

    /// <summary>
    /// Gets the code when a standing is requested without its ranking rules.
    /// </summary>
    public const string StandingRulesRequired = "Standing.RulesRequired";

    /// <summary>
    /// Gets the code when a Swiss slot destination is locked by an already-resolved outcome.
    /// </summary>
    public const string SwissResolvedDestinationLocked = "Stage.SwissResolvedDestinationLocked";
}

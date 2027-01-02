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
    /// Gets the code when a correction is based on a result or teams that have changed in the meantime.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string MatchResultChanged = "Application.MatchResultChanged";

    /// <summary>
    /// Gets the code when a goal is added while the match holds one the caller has not seen.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string RecordedGoalsChanged = "Application.RecordedGoalsChanged";

    /// <summary>
    /// Gets the code when a write is based on a running score that has changed in the meantime.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string RunningScoreChanged = "Application.RunningScoreChanged";

    /// <summary>
    /// Gets the code when an inbound feed targets a missing slot on the destination stage.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DanglingFeedTarget = "Application.DanglingFeedTarget";

    /// <summary>
    /// Gets the code when the target stage is not in the provided competition stages list.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string StageNotInCompetition = "Application.StageNotInCompetition";

    /// <summary>
    /// Gets the code when a stage identity cannot be loaded from persistence.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.NotFound)]
    public const string StageNotFound = "Application.StageNotFound";

    /// <summary>
    /// Gets the code when a competition identity cannot be loaded from persistence.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.NotFound)]
    public const string CompetitionNotFound = "Application.CompetitionNotFound";

    /// <summary>
    /// Gets the code when a match identity cannot be loaded from persistence.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.NotFound)]
    public const string MatchNotFound = "Application.MatchNotFound";

    /// <summary>
    /// Gets the code when WhoFeeds validation fails before Prepare.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string SlotFeedsInvalid = "Application.SlotFeedsInvalid";

    /// <summary>
    /// Gets the code when Fixture↔Match coherence fails for progression (attachments / matches / legs).
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string FixtureInvalid = "Application.FixtureInvalid";

    /// <summary>
    /// Gets the code when ProgressionRules exist but no Path matches the fixture's structural PairKey.
    /// Distinct from empty rules (no-op Apply).
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ProgressionPathNotFound = "Application.ProgressionPathNotFound";

    /// <summary>
    /// Gets the code when a tie format replacement omits the tie format payload.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string TieFormatRequired = "Application.TieFormatRequired";

    /// <summary>
    /// Gets the code when ApplyProgressionOutcome targets a fixture that no Round hosts
    /// (e.g. a Matchday fixture). A Round without tie format is not an error (effective OneLeg).
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ProgressionRequiresRound = "Application.ProgressionRequiresRound";

    /// <summary>
    /// Gets the code when a qualification path needs a standing that was not supplied.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string QualificationStandingMissing = "Application.QualificationStandingMissing";

    /// <summary>
    /// Gets the code when a qualification path references a group absent from the source stage.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string QualificationGroupNotFound = "Application.QualificationGroupNotFound";

    /// <summary>
    /// Gets the code when AcrossGroups extraction yields no candidates.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string QualificationCandidatesEmpty = "Application.QualificationCandidatesEmpty";

    /// <summary>
    /// Gets the code when AcrossGroups extraction finds the same entry more than once.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string QualificationCandidateDuplicate = "Application.QualificationCandidateDuplicate";

    /// <summary>
    /// Gets the code when AcrossGroups paths are applied without a matches list.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string QualificationMatchesRequired = "Application.QualificationMatchesRequired";

    /// <summary>
    /// Gets the code when qualification was already applied and the expected team has changed
    /// on a destination that cannot remove the previous team.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string QualificationAlreadyApplied = "Application.QualificationAlreadyApplied";

    /// <summary>
    /// Gets the code when progression was already applied and the expected team has changed
    /// on a destination that cannot remove the previous team.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ProgressionAlreadyApplied = "Application.ProgressionAlreadyApplied";

    /// <summary>
    /// Gets the code when a published Draw resolution cannot be applied to the current Stage state.
    /// Distinct from Domain <c>NoSolution</c> (solver found no resolution).
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DrawApplyFailure = "Application.DrawApplyFailure";

    /// <summary>
    /// Gets the code when ApplyDraw does not support the Draw resolution kind.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string DrawKindNotSupported = "Application.DrawKindNotSupported";

    /// <summary>
    /// Gets the code when a draw request names an unknown inputs intent.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string DrawInputsIntentNotSupported = "Application.DrawInputsIntentNotSupported";

    /// <summary>
    /// Gets the code when GenerateDrawResolution cannot run (e.g. not Draft, missing inputs).
    /// Distinct from Domain <c>DrawGenerationInvalid</c> (malformed request) and <c>NoSolution</c>.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DrawGenerationFailure = "Application.DrawGenerationFailure";

    /// <summary>
    /// Gets the code when CreateDraw is refused because DrawRules are not engaged on the stage.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DrawRulesRequired = "Application.DrawRulesRequired";

    /// <summary>
    /// Gets the code when draw rerun inputs are refused because bracket places block launch.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DrawLaunchGridNotVacant = "Application.DrawLaunchGridNotVacant";

    /// <summary>
    /// Gets the code when draw rerun inputs are refused because direct assignments exist.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DrawLaunchDirectAssignmentPresent = "Application.DrawLaunchDirectAssignmentPresent";

    /// <summary>
    /// Gets the code when a partial slot draw has no free slot left to fill.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DrawNoFreeSlot = "Application.DrawNoFreeSlot";

    /// <summary>
    /// Gets the code when unplaced teams are fewer than the free slots.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DrawNotEnoughTeams = "Application.DrawNotEnoughTeams";

    /// <summary>
    /// Gets the code when unplaced teams outnumber the free slots.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DrawTooManyTeams = "Application.DrawTooManyTeams";

    /// <summary>
    /// Gets the code when ReleaseDrawAlignedPlacements cannot run (e.g. not Resolved Slot).
    /// Distinct from Domain <c>SlotFeedConflict</c> (DirectAssignment on a target slot).
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DrawReleaseFailure = "Application.DrawReleaseFailure";

    /// <summary>
    /// Gets the code when a Group release is refused because the stage is Ready and matches are attached.
    /// Draft keeps the per-entry opponent coherence check. Manual group removal stays Draft-only.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DrawReleaseBlockedByAttachedMatches = "Application.DrawReleaseBlockedByAttachedMatches";

    /// <summary>
    /// Gets the code when Release targets a draw that is not Cancelled.
    /// Distinct from <see cref="DrawReleaseFailure"/>.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DrawReleaseRequiresCancelled = "Application.DrawReleaseRequiresCancelled";

    /// <summary>
    /// Gets the code when Redo targets a draw that is not applied (Draft, Published not consumed, Cancelled).
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DrawRedoRequiresApplied = "Application.DrawRedoRequiresApplied";

    /// <summary>
    /// Gets the code when the Stage matches do not allow GenerateSchedule (e.g. nothing left to schedule).
    /// Distinct from Domain <c>SchedulingResult.InvalidRequest</c> / <c>NoSolution</c>.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ScheduleGenerationFailure = "Application.ScheduleGenerationFailure";

    /// <summary>
    /// Gets the code when GenerateSchedule is requested without any resource.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string ScheduleResourceRequired = "Application.ScheduleResourceRequired";

    /// <summary>
    /// Gets the code when a GenerateSchedule request exceeds <c>ScheduleGenerationLimits</c>
    /// (granularity, match duration, horizon, or total candidate placements).
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string ScheduleGenerationLimitExceeded = "Application.ScheduleGenerationLimitExceeded";

    /// <summary>
    /// Gets the code when a GenerateSchedule request repeats an id in <c>targetMatchIds</c> or <c>resourceIds</c>.
    /// Rejected before any Stage or Match load and before the generation limits.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string ScheduleRequestDuplicateId = "Application.ScheduleRequestDuplicateId";

    /// <summary>
    /// Gets the code when a GenerateSchedule request is blocked by current Stage placements that are not
    /// targets: placed on a resource outside the request, or overlapping the horizon without being fully
    /// inside it. Carries one reason per blocking placement.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ScheduleBlockedByExistingPlacement = "Application.ScheduleBlockedByExistingPlacement";

    /// <summary>
    /// Gets the code when ApplySchedule cannot run because the result is not Success
    /// (NoSolution, InvalidRequest, or SearchLimitReached). Distinct from Domain placement invariants.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string ScheduleApplyFailure = "Application.ScheduleApplyFailure";

    /// <summary>
    /// Gets the code when an applied schedule would move a match that can no longer be scheduled, double-book a
    /// resource or a participant, or break the sporting order. Carries one reason per conflict.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ScheduleApplyConflict = "Application.ScheduleApplyConflict";

    /// <summary>
    /// Gets the code when AddEntry would exceed <c>EntryRules.MaximumTeams</c>.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string EntryCapacityExceeded = "Application.EntryCapacityExceeded";

    /// <summary>
    /// Gets the code when ReplaceRegulation would set <c>MaximumTeams</c> below the occupying entry count.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string EntryMaxBelowOccupying = "Application.EntryMaxBelowOccupying";

    /// <summary>
    /// Gets the code when Prepare is refused because a necessary confrontation cannot always decide a draw.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ConfrontationUndecidable = "Application.ConfrontationUndecidable";

    /// <summary>
    /// Gets the code when Prepare is refused because authored placement award paths are structurally unreachable.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string AttributionUnreachable = "Application.Attribution";

    /// <summary>
    /// Gets the code when Prepare is refused because the Qual/Prog graph contains a cycle.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string StructureCycleDetected = "Application.StructureCycleDetected";

    /// <summary>
    /// Gets the code when Prepare is refused because Qual/Prog routing is nondeterministic.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string RoutingNondeterminism = "Application.RoutingNondeterminism";

    /// <summary>
    /// Gets the code when Prepare is refused because inbound volume exceeds places capacity.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string OverCapacityEdge = "Application.OverCapacityEdge";

    /// <summary>
    /// Gets the code when Prepare is refused because outbound extraction exceeds source capacity.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string OverExtraction = "Application.OverExtraction";

    /// <summary>
    /// Gets the code when a ConfigureStructure intent has invalid parameters.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string InvalidStructureIntent = "Application.InvalidStructureIntent";

    /// <summary>
    /// Gets the code when the requested team limits of a regulation are outside the static limits.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string EntryRulesOutOfRange = "Application.EntryRulesOutOfRange";

    /// <summary>
    /// Gets the code when a requested group capacity is below the static minimum.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string GroupCapacityOutOfRange = "Application.GroupCapacityOutOfRange";

    /// <summary>
    /// Gets the code when a requested cup shape is impossible for every cup tree.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string CupShapeOutOfRange = "Application.CupShapeOutOfRange";

    /// <summary>
    /// Gets the code when a cup shape edit targets a stage that is not a cup tree.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string CupShapeNotApplicable = "Application.CupShapeNotApplicable";

    /// <summary>
    /// Gets the code when a PUT rules body carries neither a non-empty list (intents / paths) nor <c>clear: true</c>, or
    /// both.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string RulesReplaceRequiresListOrClear = "Application.RulesReplaceRequiresListOrClear";

    /// <summary>
    /// Gets the code when Cup bracket size is not a supported power of two.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string CupBracketNotPowerOfTwo = "Application.CupBracketNotPowerOfTwo";

    /// <summary>
    /// Gets the code when Prepare refuses the entry bracket already stored on a Cup stage.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string CupStageBracketInvalid = "Application.CupStageBracketInvalid";

    /// <summary>
    /// Gets the code when a mono-round stage uses canonical <c>S1…Sn</c> naming but an invalid entry bracket shape.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string CupCanonicalTopologyInvalid = "Application.CupCanonicalTopologyInvalid";

    /// <summary>
    /// Gets the code when cup materialization omits pair keys without confirming the whole round.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string CupRoundPlanSelectionRequired = "Application.CupRoundPlanSelectionRequired";

    /// <summary>
    /// Gets the code when a cup tree stage rebuild omits tree shape parameters and only supplies bracket size.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string CupTreeRebuildRequiresShape = "Application.CupTreeRebuildRequiresShape";

    /// <summary>
    /// Gets the code when manual round addition is attempted on a persisted cup tree stage.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string CupTreeManualRoundForbidden = "Application.CupTreeManualRoundForbidden";

    /// <summary>
    /// Gets the code when Structure mutations are refused for the current lifecycle status.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string StructureNotMutable = "Application.StructureNotMutable";

    /// <summary>
    /// Gets the code when an upstream qualification exit change would break a Ready downstream consumer feed contract.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ReadyConsumerWouldBreak = "Application.ReadyConsumerWouldBreak";

    /// <summary>
    /// Gets the code when affectation pool <c>EntryId</c> membership would change while a draw is Applied on the stage.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string AppliedDrawPoolChangeBlocked = "Application.AppliedDrawPoolChangeBlocked";

    /// <summary>
    /// Gets the code when qualification or progression rules would change while a draw is Applied.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string AppliedDrawFeedRulesChangeBlocked = "Application.AppliedDrawFeedRulesChangeBlocked";

    /// <summary>
    /// Gets the code when progression rules would change after a touched path satisfied its destination.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ProgressionFeedConsumed = "Application.ProgressionFeedConsumed";

    /// <summary>
    /// Gets the code when progression consumption for a touched path cannot be determined (prudent refuse).
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ProgressionFeedImpactAmbiguous = "Application.ProgressionFeedImpactAmbiguous";

    /// <summary>
    /// Gets the code when a touched path participates in downstream attached match production.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ProgressionDownstreamProductionBlocked = "Application.ProgressionDownstreamProductionBlocked";

    /// <summary>
    /// Gets the code when downstream production participation for a touched path cannot be determined.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ProgressionProductionParticipationAmbiguous =
        "Application.ProgressionProductionParticipationAmbiguous";

    /// <summary>
    /// Gets the code when a Cup slot assignment would break a placement guaranteed by an Applied draw.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string AppliedDrawSlotPlacementProtected = "Application.AppliedDrawSlotPlacementProtected";

    /// <summary>
    /// Gets the code when a manual group assignment would break a placement guaranteed by an Applied group draw.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string AppliedDrawGroupPlacementProtected = "Application.AppliedDrawGroupPlacementProtected";

    /// <summary>
    /// Gets the code when a manual group assignment would take a place still reserved
    /// for a pending qualification or progression feed.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string GroupSeatReservedByInboundFeed = "Application.GroupSeatReservedByInboundFeed";

    /// <summary>
    /// Gets the code when a manual group assignment or clear is attempted while a group draw
    /// is not cancelled and not applied, including a draft and a published draw that no longer matches the groups.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ManualGroupPlacementBlockedByActiveDraw = "Application.ManualGroupPlacementBlockedByActiveDraw";

    /// <summary>
    /// Gets the code when a PostgreSQL unique violation (23505) on <c>group_entries</c> survives the competition lock.
    /// Other constraints are not mapped to this code.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string GroupMembershipConflict = "Application.GroupMembershipConflict";

    /// <summary>
    /// Gets the code when the competition advisory lock could not be acquired before <c>lock_timeout</c>, or when
    /// PostgreSQL reports a deadlock while waiting for that lock.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string CompetitionLockTimeout = "Application.CompetitionLockTimeout";

    /// <summary>
    /// Gets the code when <c>expectedEntryIds</c> does not match the current group membership set.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string GroupMembershipStale = "Application.GroupMembershipStale";

    /// <summary>
    /// Gets the code when a replacement is based on a content that has changed since it was read.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ContentStale = "Application.ContentStale";

    /// <summary>
    /// Gets the code when <c>expectedEntryId</c> does not match the resolved occupant of a Cup slot.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string SlotAssignmentStale = "Application.SlotAssignmentStale";

    /// <summary>
    /// Gets the code when a draw resolution is obsolete for consumption.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DrawObsoleteForConsumption = "Application.DrawObsoleteForConsumption";

    /// <summary>
    /// Gets the code when a Groups draw is refused because inbound feeds reserve places.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DrawGroupSeatsReservedByInboundFeed = "Application.DrawGroupSeatsReservedByInboundFeed";

    /// <summary>
    /// Gets the code when two fixed teams from the same pot share a group.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DrawFixedPotConflict = "Application.DrawFixedPotConflict";

    /// <summary>
    /// Gets the code when a group occupant is outside the phase composition.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DrawFixedOutsideComposition = "Application.DrawFixedOutsideComposition";

    /// <summary>
    /// Gets the code when group occupants exceed the draw capacity.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DrawFixedExceedsCapacity = "Application.DrawFixedExceedsCapacity";

    /// <summary>
    /// Gets the code when the group shape cannot be drawn, including a redo whose pool no longer divides.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DrawGroupShapeInvalid = "Application.DrawGroupShapeInvalid";

    /// <summary>
    /// Gets the code when group draw pots are missing or incomplete.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DrawPotsMissing = "Application.DrawPotsMissing";

    /// <summary>
    /// Gets the code when a stage skeleton rebuild attempts to change <c>StructureFormatKind</c>.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string StructureFormatImmutable = "Application.StructureFormatImmutable";

    /// <summary>
    /// Gets the code when Fixture/Match materialization cannot run.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string MaterializationFailure = "Application.MaterializationFailure";

    /// <summary>
    /// Gets the code when a requested bracket pair key is blank, malformed or repeated.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string MaterializationPairKeyInvalid = "Application.MaterializationPairKeyInvalid";

    /// <summary>
    /// Gets the code when Swiss <c>GenerateNextRound</c> fails (preconditions or NoSolution).
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string SwissRoundGenerationFailure = "Application.SwissRoundGenerationFailure";

    /// <summary>
    /// Gets the code when an optional preview fingerprint no longer matches the recalculated pairing.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string SwissRoundPreviewStale = "Application.SwissRoundPreviewStale";

    /// <summary>
    /// Round 1 is created from the phase cases, not by GenerateNextRound.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string SwissRoundOneRequiresCaseMaterialization =
        "Application.SwissRoundOneRequiresCaseMaterialization";

    /// <summary>
    /// Round 1 cannot be removed while the Swiss phase is Running.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string SwissRoundOneRemovalBlockedRunning = "Application.SwissRoundOneRemovalBlockedRunning";

    /// <summary>
    /// Explicit Swiss round-1 materialization refused because one slot in the pair is still empty.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string SwissPairIncomplete = "Application.SwissPairIncomplete";

    /// <summary>
    /// Swiss composition (every status) does not match the occupants of the round-1 cases.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string SwissCompositionSlotMismatch = "Application.SwissCompositionSlotMismatch";

    /// <summary>
    /// Reapplying a Swiss form path would leave the previous team in a case.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string SwissFormPathOccupiesSlot = "Application.SwissFormPathOccupiesSlot";

    /// <summary>
    /// Gets the code when Start/Finish is refused because the Competition is Completed or Archived.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string MatchOperationNotAllowed = "Application.MatchOperationNotAllowed";

    /// <summary>
    /// Gets the code when Qualification/Progression is refused because the Competition is Completed or Archived.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ConsequenceOperationNotAllowed = "Application.ConsequenceOperationNotAllowed";

    /// <summary>
    /// Gets the code when ApplyProgression would overwrite a dynamic slot occupant.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string SlotOccupancyConflict = "Application.SlotOccupancyConflict";

    /// <summary>
    /// Gets the code when a team would occupy two places in the same phase.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string SlotEntryUniqueConflict = "Application.SlotEntryUniqueConflict";

    /// <summary>
    /// Gets the code when Complete(Normal) is refused because the competition is not sportively complete.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string CompletionNotAllowed = "Application.CompletionNotAllowed";

    /// <summary>
    /// Gets the code when <see cref="Stages.CompleteStage"/> is refused because stage matches are still open.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string StageCompletionBlocked = "Application.StageCompletionBlocked";

    /// <summary>
    /// Gets the code when the completion mode string cannot be parsed.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string InvalidCompletionMode = "Application.InvalidCompletionMode";

    /// <summary>
    /// Gets the code when a normal lifecycle mutation is refused because the Competition is Completed or Archived.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string CompetitionClosed = "Application.CompetitionClosed";

    /// <summary>
    /// Gets the code when a logo Media reference does not exist.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string MediaNotFound = "Application.MediaNotFound";

    /// <summary>
    /// Gets the code when an inbound declared member role is not a defined enum value.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string InvalidDeclaredMemberRole = "Application.InvalidDeclaredMemberRole";

    /// <summary>
    /// Gets the code when removing a declared member is refused because a match sheet still references them.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DeclaredMemberReferencedByMatchSheet = "Application.DeclaredMemberReferencedByMatchSheet";

    /// <summary>
    /// Gets the code when a declared member identity is not on the entry roster.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.NotFound)]
    public const string DeclaredMemberNotFound = "Application.DeclaredMemberNotFound";

    /// <summary>
    /// Gets the code when a named entry lot is empty.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string EmptyEntryLot = "Application.EmptyEntryLot";

    /// <summary>
    /// Gets the code when a named entry lot contains duplicate identities.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string DuplicateEntryLotId = "Application.DuplicateEntryLotId";

    /// <summary>
    /// Gets the code when a lot withdraw is refused because an entry is not Active.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string EntryNotWithdrawable = "Application.EntryNotWithdrawable";

    /// <summary>
    /// Gets the code when an inbound match side is not a defined enum value.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string InvalidSide = "Application.InvalidSide";

    /// <summary>
    /// Gets the code when an inbound composition status is not a defined enum value.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string InvalidCompositionStatus = "Application.InvalidCompositionStatus";

    /// <summary>
    /// Gets the code when a member cannot be added to a match sheet (roster, role, entry status).
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ParticipationNotEligible = "Application.ParticipationNotEligible";

    /// <summary>
    /// Gets the code when a match does not belong to the supplied competition.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string MatchNotInCompetition = "Application.MatchNotInCompetition";

    /// <summary>
    /// Gets the code when an inbound disciplinary type is not a defined enum value.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Invalid)]
    public const string InvalidDisciplinaryType = "Application.InvalidDisciplinaryType";

    /// <summary>
    /// Gets the code when a disciplinary type is not authorized by competition rules.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DisciplinaryTypeNotAllowed = "Application.DisciplinaryTypeNotAllowed";

    /// <summary>
    /// Gets the code when RemoveCompetitionStage is refused because the competition has a single stage.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string LastStageCannotBeRemoved = "Application.LastStageCannotBeRemoved";

    /// <summary>
    /// Gets the code when dematerialization is refused because a match in scope was already played.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DematerializationBlocked = "Application.DematerializationBlocked";

    /// <summary>
    /// Gets the code when dematerialization is refused because stage match topology is inconsistent (e.g. orphan matches).
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string MaterializationStateInconsistent = "Application.MaterializationStateInconsistent";

    /// <summary>
    /// Gets the code when dematerialization cannot run for the stage format or lifecycle.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string DematerializationFailure = "Application.DematerializationFailure";

    /// <summary>
    /// Gets the code when sportive or schedule exploitation is refused because the phase is not open.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string StageExploitationNotOpen = "Application.StageExploitationNotOpen";

    /// <summary>
    /// Gets the code when sportive or schedule exploitation is refused because the phase is Completed.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string StageExploitationClosed = "Application.StageExploitationClosed";

    /// <summary>
    /// Gets the code when RevertToDraft is refused because matches are attached to the stage.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string RevertToDraftBlocked = "Application.RevertToDraftBlocked";

    /// <summary>
    /// Gets the code when TieFormat edits are refused because matches are attached while the stage is Ready.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string TieFormatFrozenByMatches = "Application.TieFormatFrozenByMatches";

    /// <summary>
    /// Gets the code when RevertToReady is refused because a match was sportively engaged.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string RevertToReadyBlocked = "Application.RevertToReadyBlocked";

    /// <summary>
    /// Gets the code when Start is refused because eligible confrontations are not fully materialized.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string StartBlockedUnmaterialized = "Application.StartBlockedUnmaterialized";

    /// <summary>
    /// Gets the code when Start is refused because canonical Cup entry-round pairs are not all determined.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string StartBlockedIncompleteEntryRound = "Application.StartBlockedIncompleteEntryRound";

    /// <summary>
    /// Gets the code when Start is refused because no Cup confrontation is determined yet.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string StartBlockedNoDeterminedConfrontations =
        "Application.StartBlockedNoDeterminedConfrontations";

    /// <summary>
    /// Gets the code when Start is refused because Championship / Groups require initial confrontations but none are
    /// established.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string StartBlockedNoExploitableInitialConfrontations =
        "Application.StartBlockedNoExploitableInitialConfrontations";

    /// <summary>
    /// Gets the code when Start is refused because the championship phase roster is incomplete.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string StartBlockedPhaseRosterIncomplete =
        "Application.StartBlockedPhaseRosterIncomplete";

    /// <summary>
    /// Gets the code when Start is refused because groups are not ready on a groups phase.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string StartBlockedGroupsNotReady = "Application.StartBlockedGroupsNotReady";

    /// <summary>
    /// Gets the code when Start is refused because the first cup round is not playable.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string StartBlockedInitialRoundNotPlayable = "Application.StartBlockedInitialRoundNotPlayable";

    /// <summary>
    /// Gets the code when Start is refused because the competition is still Draft or Ready
    /// and its active entries are below <c>EntryRules.MinimumTeams</c>.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string StartBlockedCompetitionBelowMinimumTeams =
        "Application.StartBlockedCompetitionBelowMinimumTeams";

    /// <summary>
    /// Gets the code when Prepare is refused because a structure connection is invalid.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string StructureGraphInvalid = "Application.StructureGraphInvalid";

    /// <summary>
    /// Gets the code when materialization is refused because a slot occupant conflicts with the configured feed.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string MaterializationOccupantConflict = "Application.MaterializationOccupantConflict";

    /// <summary>
    /// Gets the code when inbound replay for materialization is ambiguous or impossible.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string InboundResolutionAmbiguous = "Application.InboundResolutionAmbiguous";

    /// <summary>
    /// Gets the code when progression outcome is projected but not applied on slots for materialization.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ProgressionNotAppliedForMaterialization =
        "Application.ProgressionNotAppliedForMaterialization";

    /// <summary>
    /// Gets the code when a Prog/Qual slot destination is not satisfied for materialization.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string InboundDestinationNotSatisfied = "Application.InboundDestinationNotSatisfied";

    /// <summary>
    /// Gets the code when a cascade confirmation token no longer matches the loaded state.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string CascadeReplaceConflict = "Application.CascadeReplaceConflict";

    /// <summary>
    /// Gets the code when the confirmed occupant does not exist.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.NotFound)]
    public const string CascadeReplaceOccupantNotFound = "Application.CascadeReplaceOccupantNotFound";

    /// <summary>
    /// Gets the code when the confirmed occupant is not a replayable qualification or progression.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string CascadeReplaceNotReplayable = "Application.CascadeReplaceNotReplayable";

    /// <summary>
    /// Gets the code when the confirmed occupant is not stale.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string CascadeReplaceNotStale = "Application.CascadeReplaceNotStale";

    /// <summary>
    /// Gets the code when the cascade would write a direct assignment.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string CascadeReplaceDirectAssignment = "Application.CascadeReplaceDirectAssignment";

    /// <summary>
    /// Gets the code when a phase in the cascade is completed.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string CascadeReplaceCompleted = "Application.CascadeReplaceCompleted";

    /// <summary>
    /// Gets the code when the resolution chain contains a cycle.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string CascadeReplaceCycle = "Application.CascadeReplaceCycle";

    /// <summary>
    /// Gets the code when the confirmed selection cannot be decided.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string CascadeReplaceIndeterminate = "Application.CascadeReplaceIndeterminate";

    /// <summary>
    /// Gets the code when a live match would change participant.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string CascadeReplaceLiveBlocked = "Application.CascadeReplaceLiveBlocked";

    /// <summary>
    /// Gets the code when a release confirmation token no longer matches the loaded state.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ResolutionReleaseConflict = "Application.ResolutionReleaseConflict";

    /// <summary>
    /// Gets the code when the place to release does not exist.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.NotFound)]
    public const string ResolutionReleaseOccupantNotFound = "Application.ResolutionReleaseOccupantNotFound";

    /// <summary>
    /// Gets the code when the place is not an unconfirmed qualification or progression,
    /// or the cause is a configuration exception, or a population entry is still referenced.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ResolutionReleaseNotReleasable = "Application.ResolutionReleaseNotReleasable";

    /// <summary>
    /// Gets the code when the place is no longer unconfirmed.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ResolutionReleaseNotIndeterminate = "Application.ResolutionReleaseNotIndeterminate";

    /// <summary>
    /// Gets the code when the phase is completed.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ResolutionReleaseCompleted = "Application.ResolutionReleaseCompleted";

    /// <summary>
    /// Gets the code when the place is held by a direct assignment.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ResolutionReleaseDirectAssignment = "Application.ResolutionReleaseDirectAssignment";

    /// <summary>
    /// Gets the code when a live or finished match involves the team.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ResolutionReleaseBlockedByPlayedMatch = "Application.ResolutionReleaseBlockedByPlayedMatch";

    /// <summary>
    /// Gets the code when a cancelled match involves the team.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ResolutionReleaseBlockedByCancelledMatch =
        "Application.ResolutionReleaseBlockedByCancelledMatch";

    /// <summary>
    /// Gets the code when a grouped confirmation names a place that is no longer definitive.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ResolutionReleaseNotDefinitive = "Application.ResolutionReleaseNotDefinitive";

    /// <summary>
    /// Gets the code when the places a grouped confirmation would release are not the places it was given.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ResolutionReleaseBatchChanged = "Application.ResolutionReleaseBatchChanged";

    /// <summary>
    /// Gets the code when an attached match involves the team and the phase is still Draft or Ready.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ResolutionReleaseBlockedByMatches = "Application.ResolutionReleaseBlockedByMatches";

    /// <summary>
    /// Gets the code when an attached match involves the team and the phase is Running or Suspended.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ResolutionReleaseBlockedByMatchesRunning =
        "Application.ResolutionReleaseBlockedByMatchesRunning";

    /// <summary>
    /// Gets the code when the team is still in a draw whose placements remain.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ResolutionReleaseBlockedByDraw = "Application.ResolutionReleaseBlockedByDraw";

    /// <summary>
    /// Gets the code when extra time or a penalty shootout is set on a non-final leg of a two-leg tie.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ExtraTimeOrShootoutOnNonFinalLeg = "Match.ExtraTimeOrShootoutOnNonFinalLeg";

    /// <summary>
    /// Gets the code when extra time is recorded but the effective tie format does not allow it.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string ExtraTimeNotAllowedByTieFormat = "Match.ExtraTimeNotAllowedByTieFormat";

    /// <summary>
    /// Gets the code when a penalty shootout is recorded but the effective tie format does not allow it.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string PenaltyShootoutNotAllowedByTieFormat = "Match.PenaltyShootoutNotAllowedByTieFormat";

    /// <summary>
    /// Gets the code when a standing is requested without its ranking rules.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string StandingRulesRequired = "Standing.RulesRequired";

    /// <summary>
    /// Gets the code when a Swiss slot destination is locked by an already-resolved outcome.
    /// </summary>
    [ApplicationErrorCategory(ApplicationErrorCategory.Conflict)]
    public const string SwissResolvedDestinationLocked = "Stage.SwissResolvedDestinationLocked";
}

// -----------------------------------------------------------------------
// <copyright file="StageErrorCodes.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

namespace MyClub.PlayUp.Domain.Stages;

/// <summary>
/// Stable machine-readable codes for Stage aggregate invariant violations.
/// </summary>
public static class StageErrorCodes
{
    /// <summary>
    /// Gets the code for an invalid lifecycle or capability transition.
    /// </summary>
    public const string InvalidTransition = "Stage.InvalidTransition";

    /// <summary>
    /// Gets the code when the stage is not ready to prepare or start.
    /// </summary>
    public const string NotReady = "Stage.NotReady";

    /// <summary>A cup tree, bracket or cup shape configuration is invalid.</summary>
    public const string CupTreeInvalid = "Stage.CupTreeInvalid";

    /// <summary>A cup tree cannot be replaced while the phase has progression rules.</summary>
    public const string CupTreeHasProgressions = "Stage.CupTreeHasProgressions";

    /// <summary>A group stage configuration is invalid.</summary>
    public const string GroupConfigurationInvalid = "Stage.GroupConfigurationInvalid";

    /// <summary>A form path resolution is invalid.</summary>
    public const string FormPathInvalid = "Stage.FormPathInvalid";

    /// <summary>
    /// Gets the code when an illegal composition is requested.
    /// </summary>
    public const string InvalidComposition = "Stage.InvalidComposition";

    /// <summary>
    /// Gets the code when structure mutation is attempted after Running.
    /// </summary>
    public const string StructureLocked = "Stage.StructureLocked";

    /// <summary>
    /// Gets the code when the display name cannot be renamed (completed phase).
    /// </summary>
    public const string DisplayNameLocked = "Stage.DisplayNameLocked";

    /// <summary>
    /// Gets the code when standing rules cannot be replaced while the phase is Ready.
    /// </summary>
    public const string StandingRulesLocked = "Stage.StandingRulesLocked";

    /// <summary>
    /// Gets the code when a group cannot be found.
    /// </summary>
    public const string GroupNotFound = "Stage.GroupNotFound";

    /// <summary>
    /// Gets the code when a round cannot be found.
    /// </summary>
    public const string RoundNotFound = "Stage.RoundNotFound";

    /// <summary>
    /// Gets the code when a matchday cannot be found.
    /// </summary>
    public const string MatchdayNotFound = "Stage.MatchdayNotFound";

    /// <summary>
    /// Gets the code when an entry is already assigned to a group.
    /// </summary>
    public const string DuplicateEntry = "Stage.DuplicateEntry";

    /// <summary>
    /// Gets the code when an entry is not present in the target group.
    /// </summary>
    public const string EntryNotFound = "Stage.EntryNotFound";

    /// <summary>
    /// Gets the code when Arrange* is not a permutation of current ids.
    /// </summary>
    public const string InvalidOrder = "Stage.InvalidOrder";

    /// <summary>
    /// Gets the code when a stage name is invalid.
    /// </summary>
    public const string NameInvalid = "Stage.NameInvalid";

    /// <summary>
    /// Gets the code when a group or round name is invalid.
    /// </summary>
    public const string InvalidDisplayName = "Stage.InvalidDisplayName";

    /// <summary>
    /// Gets the code when a fixture cannot be found.
    /// </summary>
    public const string FixtureNotFound = "Stage.FixtureNotFound";

    /// <summary>
    /// Gets the code when a match identity is already attached to a fixture in the stage.
    /// </summary>
    public const string MatchAlreadyAttached = "Stage.MatchAlreadyAttached";

    /// <summary>
    /// Gets the code when a match identity is not attached to the target fixture.
    /// </summary>
    public const string MatchNotAttached = "Stage.MatchNotAttached";

    /// <summary>
    /// Gets the code when a direct assignment entry is not in the stage population.
    /// </summary>
    public const string EntryNotInPopulation = "Stage.EntryNotInPopulation";

    /// <summary>
    /// Gets the code when a slot key is empty or too long.
    /// </summary>
    public const string SlotKeyInvalid = "Stage.SlotKeyInvalid";

    /// <summary>
    /// Gets the code when a slot key already exists in the stage.
    /// </summary>
    public const string DuplicateSlotKey = "Stage.DuplicateSlotKey";

    /// <summary>
    /// Gets the code when a slot cannot be found.
    /// </summary>
    public const string SlotNotFound = "Stage.SlotNotFound";

    /// <summary>
    /// Gets the code when a slot cannot be removed because it is still referenced.
    /// </summary>
    public const string SlotReferenced = "Stage.SlotReferenced";

    /// <summary>
    /// Gets the code when a direct assignment conflicts with a declarative feed.
    /// </summary>
    public const string SlotFeedConflict = "Stage.SlotFeedConflict";

    /// <summary>
    /// Gets the code when a determination-source mutation would diverge from materialized match opponents.
    /// </summary>
    public const string MaterializedOpponentConflict = "Stage.MaterializedOpponentConflict";

    /// <summary>
    /// Gets the code when an upstream correction is impossible because Swiss round 1 has been played.
    /// </summary>
    public const string SwissRoundOnePlayed = "Stage.SwissRoundOnePlayed";

    /// <summary>
    /// Gets the code when a resolved Swiss path would switch between form and a case.
    /// </summary>

    /// <summary>
    /// Gets the code when a slot has more than one local feed (Direct and/or Progression).
    /// </summary>
    public const string MultipleFeeds = "Stage.MultipleFeeds";

    /// <summary>
    /// Gets the code when a WhoFeeds snapshot is structurally invalid.
    /// </summary>
    public const string FeedSnapshotInvalid = "Stage.FeedSnapshotInvalid";

    /// <summary>
    /// Gets the code when a resolution provenance payload is invalid.
    /// </summary>
    public const string ResolutionProvenanceInvalid = "Stage.ResolutionProvenanceInvalid";

    /// <summary>
    /// Gets the code when a fixture outcome cannot be decided (e.g. draw score).
    /// </summary>
    public const string FixtureOutcomeUndecided = "Stage.FixtureOutcomeUndecided";

    /// <summary>
    /// Gets the code when the match in a fixture outcome snapshot is not finished.
    /// </summary>
    public const string FixtureOutcomeNotFinished = "Stage.FixtureOutcomeNotFinished";

    /// <summary>
    /// Gets the code when a fixture outcome snapshot is invalid for resolution.
    /// </summary>
    public const string FixtureOutcomeInvalid = "Stage.FixtureOutcomeInvalid";

    /// <summary>
    /// Gets the code when a progression path source fixture does not match the supplied fixture identity.
    /// </summary>
    public const string ProgressionApplyFixtureMismatch = "Stage.ProgressionApplyFixtureMismatch";

    /// <summary>
    /// Gets the code when a placement award path source fixture does not match the supplied fixture identity.
    /// </summary>
    public const string FinalRankingApplyFixtureMismatch = "Stage.FinalRankingApplyFixtureMismatch";

    /// <summary>
    /// Gets the code when a draw cannot be found.
    /// </summary>
    public const string DrawNotFound = "Stage.DrawNotFound";

    /// <summary>
    /// Gets the code when draw inputs are invalid.
    /// </summary>
    public const string DrawInputsInvalid = "Stage.DrawInputsInvalid";

    /// <summary>
    /// Gets the code when a draw resolution payload is invalid.
    /// </summary>
    public const string DrawResolutionInvalid = "Stage.DrawResolutionInvalid";

    /// <summary>
    /// Gets the code when a resolution kind does not match the draw kind.
    /// </summary>
    public const string DrawResolutionKindMismatch = "Stage.DrawResolutionKindMismatch";

    /// <summary>
    /// Gets the code when a draw lifecycle transition is illegal.
    /// </summary>
    public const string DrawInvalidTransition = "Stage.DrawInvalidTransition";

    /// <summary>
    /// Gets the code when a published (or non-draft) draw is mutated.
    /// </summary>
    public const string DrawImmutable = "Stage.DrawImmutable";

    /// <summary>
    /// Gets the code when a resolution does not include configured fixed placements.
    /// </summary>
    public const string DrawFixedPlacementViolation = "Stage.DrawFixedPlacementViolation";

    /// <summary>
    /// Gets the code when a draw operation is otherwise invalid.
    /// </summary>
    public const string DrawInvalid = "Stage.DrawInvalid";

    /// <summary>
    /// Gets the code when a draw generation request is structurally invalid (≠ NoSolution).
    /// </summary>
    public const string DrawGenerationInvalid = "Stage.DrawGenerationInvalid";

    /// <summary>
    /// Gets the code when Group generation is refused because NumberOfPots is not the largest group capacity.
    /// </summary>
    public const string DrawPotCountNotEqualCapacity = "Stage.DrawPotCountNotEqualCapacity";

    /// <summary>
    /// Gets the code when a pot does not contain one entry per eligible group.
    /// </summary>
    public const string DrawPotSizeMismatch = "Stage.DrawPotSizeMismatch";

    /// <summary>
    /// Gets the code when fixed group placements put two entries from the same pot into one group.
    /// </summary>
    public const string DrawFixedPotConflict = "Stage.DrawFixedPotConflict";

    /// <summary>
    /// Gets the code when fixed group placements exceed group capacity.
    /// </summary>
    public const string DrawFixedExceedsCapacity = "Stage.DrawFixedExceedsCapacity";

    /// <summary>
    /// Gets the code when a standing penalty cannot be found.
    /// </summary>
    public const string PenaltyNotFound = "Stage.PenaltyNotFound";

    /// <summary>
    /// Gets the code when a standing penalty payload is invalid.
    /// </summary>
    public const string PenaltyInvalid = "Stage.PenaltyInvalid";

    /// <summary>
    /// Gets the code when match placements in an Apply batch are invalid
    /// (duplicates, missing target, Fixed divergence, unattached match).
    /// </summary>
    public const string MatchPlacementInvalid = "Stage.MatchPlacementInvalid";

    /// <summary>
    /// Gets the code when the match generation format is not a defined enum value.
    /// </summary>
    public const string InvalidMatchGenerationFormat = "Stage.InvalidMatchGenerationFormat";

    /// <summary>
    /// Gets the code when MatchGenerationFormat cannot be set for the current topology
    /// (Swiss or knockout rounds — RR property only).
    /// </summary>
    public const string MatchGenerationFormatNotApplicable = "Stage.MatchGenerationFormatNotApplicable";

    /// <summary>
    /// Gets the code when a group capacity cannot be set because the stage has no Groups.
    /// </summary>
    public const string PlacesPerGroupNotApplicable = "Stage.PlacesPerGroupNotApplicable";

    /// <summary>
    /// Gets the code when a group already holds <see cref="Group.Capacity"/> entries.
    /// </summary>
    public const string GroupFull = "Stage.GroupFull";

    /// <summary>
    /// Gets the code when a group capacity change is below the occupied seats.
    /// </summary>
    public const string GroupCapacityBelowAssignedEntries = "Stage.GroupCapacityBelowAssignedEntries";

    /// <summary>
    /// Gets the code when a group capacity change is below occupied seats plus reserved inbound feeds.
    /// </summary>
    public const string GroupCapacityBelowReservedSeats = "Stage.GroupCapacityBelowReservedSeats";

    /// <summary>
    /// Gets the code when a group capacity change is refused because the group already has attached matches.
    /// </summary>
    public const string GroupCapacityLockedByGroupMatches = "Stage.GroupCapacityLockedByGroupMatches";

    /// <summary>
    /// Gets the code when a group capacity change is refused because an applied draw exists on the stage.
    /// </summary>
    public const string GroupCapacityLockedByAppliedDraw = "Stage.GroupCapacityLockedByAppliedDraw";

    /// <summary>
    /// Gets the code when adding a group requires an explicit capacity.
    /// </summary>
    public const string GroupCapacityRequired = "Stage.GroupCapacityRequired";

    /// <summary>
    /// Gets the code when a manual group assignment targets a group that already has an attached match.
    /// </summary>
    public const string GroupAssignLockedByGroupMatches = "Stage.GroupAssignLockedByGroupMatches";

    /// <summary>
    /// Gets the code when a manual group clear is attempted while the stage has any attached match.
    /// </summary>
    public const string GroupClearLockedByStageMatches = "Stage.GroupClearLockedByStageMatches";

    /// <summary>
    /// Gets the code when manual group membership cannot change a qualification/progression-resolved placement.
    /// </summary>
    public const string GroupPlacementResolutionLocked = "Stage.GroupPlacementResolutionLocked";

    /// <summary>
    /// Gets the code when a manual group assignment targets an entry outside the phase composition.
    /// </summary>
    public const string GroupAssignmentEntryNotInComposition = "Stage.GroupAssignmentEntryNotInComposition";

    /// <summary>
    /// Gets the code when withdrawing a composition entry cannot clear group membership (matches or placements).
    /// </summary>
    public const string CompositionWithdrawalGroupMembershipBlocked =
        "Stage.CompositionWithdrawalGroupMembershipBlocked";

    /// <summary>
    /// Gets the code when Swiss settings are invalid or incompatible with stage composition.
    /// </summary>
    public const string SwissSettingsInvalid = "Stage.SwissSettingsInvalid";

    /// <summary>
    /// Gets the code when a Swiss bye payload is invalid or conflicts with existing history.
    /// </summary>
    public const string SwissByeInvalid = "Stage.SwissByeInvalid";

    /// <summary>
    /// Gets the code when a Swiss pairing request is structurally invalid (≠ NoSolution).
    /// </summary>
    public const string SwissPairingInvalid = "Stage.SwissPairingInvalid";

    /// <summary>
    /// Gets the code when clearing DrawRules is blocked by a non-cancelled Draw execution.
    /// </summary>
    public const string DrawRulesClearBlockedByActiveDraw = "Stage.DrawRulesClearBlockedByActiveDraw";

    /// <summary>
    /// Gets the code when replacing DrawRules is blocked because a non-cancelled Draw
    /// already has a generated resolution (Resolved or NoSolution).
    /// </summary>
    public const string DrawRulesReplaceBlockedAfterGenerate = "Stage.DrawRulesReplaceBlockedAfterGenerate";

    /// <summary>
    /// Gets the code when a second non-cancelled draw would be created.
    /// </summary>
    public const string NonCancelledDrawAlreadyExists = "Stage.NonCancelledDrawAlreadyExists";

    /// <summary>
    /// Gets the code when standing rules presence violates topology (classifying vs non-classifying).
    /// </summary>
    public const string StandingRulesInvariant = "Stage.StandingRulesInvariant";

    /// <summary>
    /// Gets the code when a manual round is added to a multi-round cup tree phase.
    /// </summary>
    public const string CupTreeRoundAdditionForbidden = "Stage.CupTreeRoundAdditionForbidden";

    /// <summary>
    /// Gets the code when placement targets a cup slot beyond the entry round.
    /// </summary>
    public const string CupBeyondEntryRoundSlot = "Stage.CupBeyondEntryRoundSlot";

    /// <summary>A matchday number is invalid.</summary>
    public const string MatchdayInvalid = "Stage.MatchdayInvalid";

    /// <summary>A group stage needs at least one matchday before preparation.</summary>
    public const string MatchdayRequired = "Stage.MatchdayRequired";

    /// <summary>A direct slot assignment is out of sync with the slot entry.</summary>
    public const string SlotAssignmentOutOfSync = "Stage.SlotAssignmentOutOfSync";

    /// <summary>The competition context of a stage is incomplete.</summary>
    public const string CompetitionContextIncomplete = "Stage.CompetitionContextIncomplete";

    /// <summary>A match attachment leg index is invalid.</summary>
    public const string MatchAttachmentLegInvalid = "Stage.MatchAttachmentLegInvalid";

    /// <summary>A qualification destination stage is not in the competition context.</summary>
    public const string DestinationStageNotFound = "Stage.DestinationStageNotFound";

    /// <summary>A heritable regulation part is unknown.</summary>
    public const string RegulationPartInvalid = "Stage.RegulationPartInvalid";

    /// <summary>The stage cannot be completed from its current status.</summary>
    public const string CompletionNotAllowed = "Stage.CompletionNotAllowed";

    /// <summary>The stage cannot revert to ready from its current status.</summary>
    public const string RevertToReadyNotAllowed = "Stage.RevertToReadyNotAllowed";

    /// <summary>A resolution (slot occupant or form path) cannot be changed in the current stage status.</summary>
    public const string ResolutionLocked = "Stage.ResolutionLocked";

    /// <summary>Penalties cannot be modified in the current stage status.</summary>
    public const string PenaltiesLocked = "Stage.PenaltiesLocked";

    /// <summary>A Swiss bye cannot be recorded in the current stage status.</summary>
    public const string SwissByeLocked = "Stage.SwissByeLocked";

    /// <summary>A Swiss round cannot be materialized in the current stage status.</summary>
    public const string SwissRoundLocked = "Stage.SwissRoundLocked";
}

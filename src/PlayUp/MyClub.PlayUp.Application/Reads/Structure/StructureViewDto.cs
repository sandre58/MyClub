// -----------------------------------------------------------------------
// <copyright file="StructureViewDto.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Text.Json.Serialization;
using MyClub.PlayUp.Application.Competitions;
using MyClub.PlayUp.Application.Stages;
using MyClub.PlayUp.Domain.Competitions;
using MyClub.PlayUp.Domain.Rules;
using MyClub.PlayUp.Domain.Stages;

namespace MyClub.PlayUp.Application.Reads;

/// <summary>
/// Assembled Structure hub read (not a Domain mirror).
/// </summary>
/// <param name="CompetitionId">Competition identity.</param>
/// <param name="Name">Competition name.</param>
/// <param name="Status">Lifecycle status.</param>
/// <param name="Participants">Participant summary.</param>
/// <param name="Format">Inferred / configured format summary.</param>
/// <param name="Regulation">High-level regulation summary.</param>
/// <param name="Structure">Structure counts (not full Domain graph).</param>
/// <param name="Actions">Available structure action codes.</param>
/// <param name="Readiness">Application readiness diagnostic.</param>
/// <param name="Stages">Per-stage topology + regulation tokens (Regulation hub).</param>
/// <param name="HubNextStep">
/// At most one hub-level structural next step; null when calm, ambiguous, or closed (not
/// success).
/// </param>
/// <param name="ShortName">Optional abbreviated name.</param>
/// <param name="LogoMediaId">Optional Media Guid for the logo.</param>
/// <param name="ScheduledStart">Optional declared start.</param>
/// <param name="ScheduledEnd">Optional declared end.</param>
public sealed record StructureViewDto(
    Guid CompetitionId,
    string Name,
    CompetitionStatus Status,
    StructureParticipantsSummaryDto Participants,
    StructureFormatSummaryDto Format,
    StructureRegulationSummaryDto Regulation,
    StructureTopologySummaryDto Structure,
    IReadOnlyList<string> Actions,
    StructureReadinessDto Readiness,
    IReadOnlyList<StructureStageHubSummaryDto> Stages,
    StructureHubNextStepDto? HubNextStep = null,
    string? ShortName = null,
    Guid? LogoMediaId = null,
    DateTimeOffset? ScheduledStart = null,
    DateTimeOffset? ScheduledEnd = null);

/// <summary>Participants section.</summary>
/// <param name="ActiveCount">Active entries.</param>
/// <param name="OccupyingCount">Entries still present (Active + Withdrawn — forfait keeps the place).</param>
/// <param name="Entries">Light entry rows.</param>
public sealed record StructureParticipantsSummaryDto(
    int ActiveCount,
    int OccupyingCount,
    IReadOnlyList<StructureEntryDto> Entries);

/// <summary>Entry row for Structure.</summary>
/// <param name="EntryId">Entry identity.</param>
/// <param name="DisplayName">Display name.</param>
/// <param name="Status">Entry status.</param>
/// <param name="ShortName">Optional abbreviated name.</param>
/// <param name="LogoMediaId">Optional Media Guid for the logo.</param>
/// <param name="PrimaryColor">Optional primary kit color.</param>
/// <param name="SecondaryColor">Optional secondary kit color.</param>
/// <param name="DeclaredMembers">Declared roster members for this entry.</param>
public sealed record StructureEntryDto(
    Guid EntryId,
    string DisplayName,
    EntryStatus Status,
    string? ShortName = null,
    Guid? LogoMediaId = null,
    string? PrimaryColor = null,
    string? SecondaryColor = null,
    IReadOnlyList<DeclaredMemberDto>? DeclaredMembers = null);

/// <summary>Format summary (Application inference — not Domain Format aggregate).</summary>
/// <param name="Kind">Inferred format, or null when structure empty (authoritative for SPA i18n).</param>
/// <param name="PrimaryStageId">Primary stage id when present.</param>
/// <param name="PrimaryStageName">Primary stage name when present.</param>
/// <param name="PrimaryStageStatus">Primary stage status when present.</param>
public sealed record StructureFormatSummaryDto(
    StructureFormatKind? Kind,
    Guid? PrimaryStageId,
    string? PrimaryStageName,
    StageStatus? PrimaryStageStatus);

/// <summary>Regulation summary.</summary>
/// <param name="MinimumTeams">EntryRules.MinimumTeams.</param>
/// <param name="MaximumTeams">EntryRules.MaximumTeams.</param>
/// <param name="DurationPerPeriod">Match duration per period.</param>
/// <param name="NumberOfPeriods">Match periods.</param>
/// <param name="WinPoints">Standing win points.</param>
/// <param name="DrawPoints">Standing draw points.</param>
/// <param name="LossPoints">Standing loss points.</param>
/// <param name="AllowedTypes">Authorized disciplinary catalogue types (empty = none).</param>
/// <param name="HalfTimeDuration">Half-time break minutes.</param>
/// <param name="HasExtraTime">Match ExtraTimePolicy present.</param>
/// <param name="ExtraTimeDurationPerPeriod">ET minutes per period when HasExtraTime.</param>
/// <param name="ExtraTimeNumberOfPeriods">ET period count when HasExtraTime.</param>
/// <param name="HasPenaltyShootout">Match PenaltyShootoutPolicy present.</param>
/// <param name="PenaltyInitialKicksPerTeam">TAB initial kicks when HasPenaltyShootout.</param>
/// <param name="RankingCriteria">Ordered standing ranking criteria.</param>
/// <param name="ForfeitWinnerGoals">Administrative forfeit goals for the winning side.</param>
/// <param name="ForfeitLoserGoals">Administrative forfeit goals for the losing side.</param>
/// <param name="HeadToHeadMode">How head-to-head ranking is applied among tied teams.</param>
/// <param name="Version">Opaque <see cref="ContentVersion" /> to send back when replacing the regulation.</param>
public sealed record StructureRegulationSummaryDto(
    int MinimumTeams,
    int MaximumTeams,
    int DurationPerPeriod,
    int NumberOfPeriods,
    int WinPoints,
    int DrawPoints,
    int LossPoints,
    IReadOnlyList<DisciplinaryType> AllowedTypes,
    int HalfTimeDuration = 0,
    bool HasExtraTime = false,
    int? ExtraTimeDurationPerPeriod = null,
    int? ExtraTimeNumberOfPeriods = null,
    bool HasPenaltyShootout = false,
    int? PenaltyInitialKicksPerTeam = null,
    IReadOnlyList<RankingCriterion>? RankingCriteria = null,
    int ForfeitWinnerGoals = 0,
    int ForfeitLoserGoals = 0,
    HeadToHeadMode HeadToHeadMode = HeadToHeadMode.SinglePass,
    string Version = "");

/// <summary>Structure counts for the primary stage.</summary>
/// <param name="GroupCount">Groups.</param>
/// <param name="RoundCount">Rounds.</param>
/// <param name="MatchdayCount">Matchdays.</param>
/// <param name="SlotCount">Slots.</param>
/// <param name="HasDrawRules">Whether stage DrawRules are set.</param>
/// <param name="NumberOfPots">Draw PotRules only (draw). Never a substitute for group capacity.</param>
/// <param name="MatchGenerationFormat">Championship / Groups generation mode.</param>
/// <param name="SwissRoundCount">Planned Swiss rounds K when Kind is Swiss.</param>
public sealed record StructureTopologySummaryDto(
    int GroupCount,
    int RoundCount,
    int MatchdayCount,
    int SlotCount,
    bool HasDrawRules,
    int? NumberOfPots,
    MatchGenerationFormat MatchGenerationFormat,
    int? SwissRoundCount = null);

/// <summary>One readiness blocker with optional owning stage (canonical attribution).</summary>
/// <param name="Code">Machine-readable blocker code.</param>
/// <param name="StageId">Owner stage when known; null for competition-scoped blockers.</param>
public sealed record StructureReadinessBlockerDto(string Code, Guid? StageId);

/// <summary>Application readiness diagnostic (not persisted, not Domain).</summary>
/// <param name="ReadyForNextSlice">True when structure is sufficient for the next construction step.</param>
/// <param name="ReadyForDraw">True when a Draw path is identifiable.</param>
/// <param name="ReadyForMaterialization">
/// True when Championship/Groups structure can run MaterializeMatches (not an
/// uncovered-pair opportunity). Overview CTA uses uncovered determined pairs.
/// </param>
/// <param name="ReadyForSchedule">True when attached Matches exist for scheduling.</param>
/// <param name="ReadyForMatchOperation">True when match operations can start (Matches attached; schedule optional).</param>
/// <param name="ReadyForSchedulePath">Structure hint: championship schedule path identifiable from structure.</param>
/// <param name="AttachedMatchCount">Matches attached to the primary stage.</param>
/// <param name="Blockers">Legacy unique codes for .Contains consumers (derived from <see cref="BlockerDetails"/>).</param>
/// <param name="NextConstructionStepHint">
/// When <see cref="ReadyForNextSlice"/> is true, SPA title for the hub ready band
/// (i18n key segment).
/// </param>
/// <param name="BlockerDetails">
/// Canonical list; duplicate codes allowed with different
/// <see cref="StructureReadinessBlockerDto.StageId"/>.
/// </param>
public sealed record StructureReadinessDto(
    bool ReadyForNextSlice,
    bool ReadyForDraw,
    bool ReadyForMaterialization,
    bool ReadyForSchedule,
    bool ReadyForMatchOperation,
    bool ReadyForSchedulePath,
    int AttachedMatchCount,
    IReadOnlyList<string> Blockers,
    string NextConstructionStepHint,
    IReadOnlyList<StructureReadinessBlockerDto> BlockerDetails);

/// <summary>
/// Per-stage hub row for Structure / Regulation (topology + regulation tokens + graph authoring).
/// Optional families omitted when absent (presence-only).
/// </summary>
/// <param name="StageId">Stage identity.</param>
/// <param name="Name">Stage display name.</param>
/// <param name="Status">Stage lifecycle status.</param>
/// <param name="TeamCount">Topology: teams in this phase (Host-derived).</param>
/// <param name="MatchCount">Topology: attached matches in this phase.</param>
/// <param name="GroupCount">Topology: groups in this phase.</param>
/// <param name="RoundCount">Topology: cup rounds in this phase.</param>
/// <param name="MatchdayCount">Topology: matchdays with at least one attached match (not skeleton seed).</param>
/// <param name="ConfiguredMatchdayCount">
/// Topology: organizer-facing skeleton matchdays (Championship / Groups exclude the lone technical empty seed).
/// Independent of attached matches.
/// </param>
/// <param name="SlotCount">Slots.</param>
/// <param name="NumberOfPeriods">MatchRules periods.</param>
/// <param name="DurationPerPeriod">MatchRules duration.</param>
/// <param name="HasExtraTime">Match ExtraTimePolicy present.</param>
/// <param name="ExtraTimeNumberOfPeriods">Extra-time periods when HasExtraTime.</param>
/// <param name="ExtraTimeDurationPerPeriod">Extra-time minutes per period when HasExtraTime.</param>
/// <param name="HasPenaltyShootout">Match PenaltyShootoutPolicy present.</param>
/// <param name="PenaltyInitialKicksPerTeam">Initial TAB kicks per team when HasPenaltyShootout.</param>
/// <param name="HasStandingRules">Whether StandingRules are present (classifying phase).</param>
/// <param name="WinPoints">Standing win points when HasStandingRules.</param>
/// <param name="DrawPoints">Standing draw points when HasStandingRules.</param>
/// <param name="LossPoints">Standing loss points when HasStandingRules.</param>
/// <param name="HasDrawRules">DrawRules present.</param>
/// <param name="DrawMode">DrawRules.Mode when HasDrawRules.</param>
/// <param name="NumberOfPots">Draw PotRules only (draw). Never a substitute for group capacity.</param>
/// <param name="HasQualificationRules">QualificationRules present.</param>
/// <param name="QualificationPathCount">Qualification path count.</param>
/// <param name="HasProgressionRules">ProgressionRules present.</param>
/// <param name="ProgressionPathCount">Progression path count.</param>
/// <param name="HasTieFormat">TieFormat present (stage default or round).</param>
/// <param name="NumberOfLegs">TieFormat legs when present (default one-leg if none).</param>
/// <param name="AggregateScoring">TieFormat aggregate scoring when multi-leg.</param>
/// <param name="DrawCreateLaunch">
/// Whether a new draw execution may be launched on this phase.
/// <see cref="StructureDrawCreateLaunchDto.BlockReasonCode"/>
/// is set when <see cref="StructureDrawCreateLaunchDto.Allowed"/> is false.
/// </param>
/// <param name="HasAwayGoalsRule">Away-goals rule on the effective TieFormat.</param>
/// <param name="HasTieExtraTime">Extra-time rule on the effective TieFormat (confrontation).</param>
/// <param name="HasTiePenaltyShootout">Penalty-shootout rule on the effective TieFormat.</param>
/// <param name="RankingCriteria">Stage StandingRules ranking criteria when HasStandingRules.</param>
/// <param name="HasFinalRankingRules">FinalRankingRules present.</param>
/// <param name="FinalRankingCount">Placement award path count.</param>
/// <param name="FinalRankings">Placement paths (rank + outcome), ordered by rank.</param>
/// <param name="FormatKind">Inferred structure format for this stage.</param>
/// <param name="SwissRoundCount">Planned Swiss rounds when FormatKind is Swiss.</param>
/// <param name="ForfeitWinnerGoals">Administrative forfeit goals for the winning side.</param>
/// <param name="ForfeitLoserGoals">Administrative forfeit goals for the losing side.</param>
/// <param name="NumberOfSeeds">SeedingRules.NumberOfSeeds when DrawRules seeding is set.</param>
/// <param name="DrawConstraints">DrawRules.Constraints (all stored constraints).</param>
/// <param name="DefaultsBinding">Provenance of heritable Match/Standing parts (DefaultsBinding).</param>
/// <param name="ConfrontationSegments">
/// Consecutive Round runs sharing the same effective TieFormat when HasTieFormat and the stage has rounds;
/// otherwise <see langword="null" />.
/// </param>
/// <param name="Actions">Per-phase Structure mutation action codes (server-gated).</param>
/// <param name="QualificationIntents">
/// Authoring projection of qualification intents (legacy path rules synthesized on
/// read).
/// </param>
/// <param name="ProgressionIntents">Authoring projection of progression intents (legacy path rules synthesized on read).</param>
/// <param name="StructureIssues">Machine-readable graph validity codes for this phase (Draft-persistable).</param>
/// <param name="PresentedIssueCodes">
/// Host-authored presented diagnostics for this phase (structure projection + lifecycle + readiness attribution).
/// </param>
/// <param name="PhaseRosterPresentation">
/// Read classifier for fed championship/Swiss roster gaps (Ready phases); drives presented-code substitution.
/// </param>
/// <param name="StructureIssueSemantics">Organizer-problem semantics for selected issue codes.</param>
/// <param name="HalfTimeDuration">MatchRules half-time break minutes.</param>
/// <param name="DirectAssignmentCount">Configured DirectAssignment feed count (SlotKey → Entry).</param>
/// <param name="CompositionEntryCount">Runtime population membership size (Draw / Live pool).</param>
/// <param name="CompositionEntryIds">Runtime composition entry identities (stable order as stored).</param>
/// <param name="CompositionCapacity">
/// Target Places N at T (≠ composition set k). Cup = entry places (1st-round cardinality;
/// ≠ total slotCount when multi-round); Swiss = configured team count; root Championship =
/// competition entries; fed Championship = expected population;
/// Groups = sum of group capacities. Null means indeterminable, not zero.
/// </param>
/// <param name="CompositionPreviewNames">Display names for runtime composition (Draw / Live).</param>
/// <param name="CompositionIneligibleCount">Runtime composition entries that are no longer Active (row chrome only).</param>
/// <param name="ManualEntryCount">Manual entries set size (Population tile).</param>
/// <param name="ManualEntryIds">Manual entry identities.</param>
/// <param name="ManualEntryPreviewNames">Display names for manual entries.</param>
/// <param name="ManualEntryIneligibleCount">Manual entries that are no longer Active.</param>
/// <param name="IsRootComposition">True when the phase has no inbound Qualif/Prog feeds.</param>
/// <param name="GroupCapacities">Per-group declared capacities in group order. Null when the stage has no groups.</param>
/// <param name="DefaultTieFormat">Stage regulation TieFormat (AddRound copy source); null when unset.</param>
/// <param name="DrawExecutionBadge">Topology execution badge when DrawRules engaged; null otherwise.</param>
/// <param name="Materialize">Workspace materialize capability (null when the format has no Materialize command).</param>
/// <param name="Dematerialize">
/// Workspace dematerialize capability (null when nothing is materialized or the format is
/// unsupported).
/// </param>
/// <param name="Lifecycle">Phase lifecycle band (Prepare / Start / Complete transition + checklist / match progress).</param>
/// <param name="InboundComposition">
/// Inbound Qual/Prog resolution for the Composition Qualifiés band; null when root
/// composition.
/// </param>
/// <param name="CompositionBandResolvedCount">Composition band — resolved seat count (inbound or roster size).</param>
/// <param name="SchematicOccupiedPlaceCount">
/// Structural schematic occupancy vs <see cref="CompositionCapacity"/> (strip / diagnostics); not hero.
/// Null when Places N is unknown or the format is out of scope.
/// </param>
/// <param name="MatchProductionPresentation">Shared Matchs production projection for strip and aside tile.</param>
/// <param name="ResolutionOccupants">
/// Stored resolution occupants and server-computed freshness. Null when the phase has no provenance.
/// </param>
/// <param name="CompositionEntryPots">
/// Current composition pot of each entry, in composition order, when the phase is Groups and pots can be
/// computed. Null otherwise, and omitted on the wire. This is the current composition, not a pot recorded
/// on a past draw. Same calculation as a Group draw's pot membership.
/// </param>
/// <param name="CupShape">Persisted cup-tree form when present (distinct from hub <c>RoundCount</c>).</param>
/// <param name="CupTreeRounds">Per-round hub actions for cup-tree phases; null for legacy cups.</param>
/// <param name="CupEntryRoundConfrontationCount">
/// Entry-round confrontation count for Cup without <see cref="CupShape"/>; omitted for tree cups and non-Cup phases.
/// </param>
/// <param name="SwissGenerateNextRound">
/// Swiss next-round readiness for this phase; omitted for non-Swiss formats.
/// </param>
/// <param name="HasHeterogeneousGroupCapacities">
/// True when the stage has at least two groups whose declared capacities differ.
/// AcrossGroups then compares positions drawn from groups that did not play the same number of matches.
/// </param>
/// <param name="HeadToHeadMode">Stage StandingRules head-to-head mode when HasStandingRules.</param>
/// <param name="InboundPopulationCount">Entries promised to this phase by saved qualification and progression paths.</param>
/// <param name="ExpectedPopulationCount">Expected population of the saved phase: manual entries + inbound.</param>
/// <param name="ReceivesCompetitionDefaults">
/// True when replacing the competition regulation updates the bound parts of this phase.
/// </param>
/// <param name="ApplicableQualificationSources">
/// Source phases whose qualification can be applied from this destination.
/// </param>
/// <param name="ApplicableProgressionSources">
/// Source phases whose progression can be applied from this destination.
/// </param>
/// <param name="BlockedInboundSources">
/// Inbound sources that cannot be applied on this destination, with the blocking reasons.
/// </param>
/// <param name="QualificationRulesVersion">
/// Opaque version of the stored qualification rules, required to replace them.
/// </param>
/// <param name="ProgressionRulesVersion">
/// Opaque version of the stored progression rules, required to replace them.
/// </param>
/// <param name="FinalRankingRulesVersion">
/// Opaque version of the stored final ranking rules, required to replace them.
/// </param>
public sealed record StructureStageHubSummaryDto(
    Guid StageId,
    string Name,
    StageStatus Status,
    int TeamCount,
    int MatchCount,
    int GroupCount,
    int RoundCount,
    int MatchdayCount,
    int ConfiguredMatchdayCount,
    int SlotCount,
    int NumberOfPeriods,
    int DurationPerPeriod,
    bool HasExtraTime,
    int? ExtraTimeNumberOfPeriods,
    int? ExtraTimeDurationPerPeriod,
    bool HasPenaltyShootout,
    int? PenaltyInitialKicksPerTeam,
    bool HasStandingRules,
    int? WinPoints,
    int? DrawPoints,
    int? LossPoints,
    bool HasDrawRules,
    DrawMode? DrawMode,
    int? NumberOfPots,
    bool HasQualificationRules,
    int QualificationPathCount,
    bool HasProgressionRules,
    int ProgressionPathCount,
    bool HasTieFormat,
    int? NumberOfLegs,
    bool? AggregateScoring,
    StructureDrawCreateLaunchDto DrawCreateLaunch,
    bool HasAwayGoalsRule = false,
    bool HasTieExtraTime = false,
    bool HasTiePenaltyShootout = false,
    IReadOnlyList<RankingCriterion>? RankingCriteria = null,
    bool HasFinalRankingRules = false,
    int FinalRankingCount = 0,
    IReadOnlyList<StructureFinalRankingDto>? FinalRankings = null,
    StructureFormatKind? FormatKind = null,
    int? SwissRoundCount = null,
    int? ForfeitWinnerGoals = null,
    int? ForfeitLoserGoals = null,
    int? NumberOfSeeds = null,
    IReadOnlyList<StructureDrawConstraintDto>? DrawConstraints = null,
    StructureStageDefaultsBindingDto? DefaultsBinding = null,
    IReadOnlyList<StructureConfrontationSegmentDto>? ConfrontationSegments = null,
    IReadOnlyList<string>? Actions = null,
    IReadOnlyList<StructureQualificationIntentDto>? QualificationIntents = null,
    IReadOnlyList<StructureProgressionIntentDto>? ProgressionIntents = null,
    IReadOnlyList<string>? StructureIssues = null,
    IReadOnlyList<string>? PresentedIssueCodes = null,
    PhaseRosterPresentationKind? PhaseRosterPresentation = null,
    IReadOnlyList<OrganizerProblemReadDto>? StructureIssueSemantics = null,
    int HalfTimeDuration = 0,
    int DirectAssignmentCount = 0,
    int CompositionEntryCount = 0,
    IReadOnlyList<Guid>? CompositionEntryIds = null,
    int? CompositionCapacity = null,
    IReadOnlyList<string>? CompositionPreviewNames = null,
    int CompositionIneligibleCount = 0,
    int ManualEntryCount = 0,
    IReadOnlyList<Guid>? ManualEntryIds = null,
    IReadOnlyList<string>? ManualEntryPreviewNames = null,
    int ManualEntryIneligibleCount = 0,
    bool IsRootComposition = true,
    IReadOnlyList<int>? GroupCapacities = null,
    StructureTieFormatSummaryDto? DefaultTieFormat = null,
    StructureDrawExecutionBadge? DrawExecutionBadge = null,
    StructureMaterializeDto? Materialize = null,
    StructureDematerializeDto? Dematerialize = null,
    StructureStageLifecycleDto? Lifecycle = null,
    StructureInboundCompositionDto? InboundComposition = null,
    int CompositionBandResolvedCount = 0,
    int? SchematicOccupiedPlaceCount = null,
    StructureMatchProductionPresentationDto? MatchProductionPresentation = null,
    IReadOnlyList<StructureResolutionOccupantDto>? ResolutionOccupants = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<StructureCompositionEntryPotDto>? CompositionEntryPots = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    StructureCupShapeDto? CupShape = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<StructureCupTreeRoundReadDto>? CupTreeRounds = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    int? CupEntryRoundConfrontationCount = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    SwissGenerateNextRoundReadinessDto? SwissGenerateNextRound = null,
    bool HasHeterogeneousGroupCapacities = false,
    HeadToHeadMode? HeadToHeadMode = null,
    int InboundPopulationCount = 0,
    int ExpectedPopulationCount = 0,
    bool ReceivesCompetitionDefaults = false,
    IReadOnlyList<StructureApplicableQualificationSourceDto>? ApplicableQualificationSources = null,
    IReadOnlyList<StructureApplicableProgressionSourceDto>? ApplicableProgressionSources = null,
    IReadOnlyList<StructureBlockedInboundSourceDto>? BlockedInboundSources = null,
    string QualificationRulesVersion = "",
    string ProgressionRulesVersion = "",
    string FinalRankingRulesVersion = "");

/// <summary>One source whose qualification can be applied from this destination.</summary>
/// <param name="StageId">Source phase identity.</param>
/// <param name="StageName">Source phase name.</param>
/// <param name="AlsoAppliesToStageNames">Other destinations the same apply also writes, when any.</param>
public sealed record StructureApplicableQualificationSourceDto(
    Guid StageId,
    string StageName,
    IReadOnlyList<string>? AlsoAppliesToStageNames = null);

/// <summary>One source whose progression can be applied from this destination.</summary>
/// <param name="StageId">Source phase identity.</param>
/// <param name="StageName">Source phase name.</param>
/// <param name="FixtureIds">Ready confrontations of this source that still write this destination.</param>
/// <param name="AlsoAppliesToStageNames">Other destinations the same apply also writes, when any.</param>
/// <param name="AlsoAdvancesInSourceCup">True when applying also advances a team in the source cup.</param>
public sealed record StructureApplicableProgressionSourceDto(
    Guid StageId,
    string StageName,
    IReadOnlyList<Guid> FixtureIds,
    IReadOnlyList<string>? AlsoAppliesToStageNames = null,
    bool? AlsoAdvancesInSourceCup = null);

/// <summary>One inbound source that cannot be applied on this destination.</summary>
/// <param name="StageId">Source phase identity.</param>
/// <param name="StageName">Source phase name.</param>
/// <param name="Kind"><c>Qualification</c> or <c>Progression</c>.</param>
/// <param name="Reasons">Deduplicated block reasons.</param>
public sealed record StructureBlockedInboundSourceDto(
    Guid StageId,
    string StageName,
    string Kind,
    IReadOnlyList<StructureBlockedInboundReasonDto> Reasons);

/// <summary>One reason an inbound source cannot be applied.</summary>
/// <param name="Code">Stable reason code, translated by the client.</param>
/// <param name="BlockedStageId">Phase where the organizer has to act.</param>
/// <param name="BlockedStageName">Name of that phase.</param>
/// <param name="FixtureIds">Blocked confrontations, for a progression.</param>
/// <param name="SlotKey">Slot involved in the block, when known.</param>
/// <param name="GroupId">Group involved in the block, when known.</param>
/// <param name="GroupName">Name of that group.</param>
/// <param name="OccupantEntryId">Team involved in the block, when known.</param>
/// <param name="OccupantName">Name of that team.</param>
/// <param name="OccupantOrigin">How that team took its place.</param>
/// <param name="OccupantSourceName">Phase that team comes from.</param>
/// <param name="Correction">Stable correction code, translated by the client.</param>
/// <param name="DrawCancelRequired">Whether the draw has to be cancelled first.</param>
/// <param name="FeedKeys">Feed rules blocked by this reason; null when it concerns the whole source.</param>
public sealed record StructureBlockedInboundReasonDto(
    string Code,
    Guid BlockedStageId,
    string BlockedStageName,
    IReadOnlyList<string> FixtureIds,
    string? SlotKey,
    Guid? GroupId,
    string? GroupName,
    Guid? OccupantEntryId,
    string? OccupantName,
    string? OccupantOrigin,
    string? OccupantSourceName,
    string Correction,
    bool DrawCancelRequired,
    IReadOnlyList<string>? FeedKeys = null);

/// <summary>Persisted cup-tree shape on a phase (read projection).</summary>
/// <param name="FirstRoundConfrontations">Confrontations at competitive round 1.</param>
/// <param name="RoundCount">Competitive round count (excludes third place).</param>
/// <param name="ThirdPlace">Whether the optional third-place match is enabled.</param>
public sealed record StructureCupShapeDto(
    int FirstRoundConfrontations,
    int RoundCount,
    bool ThirdPlace);

/// <summary>Per competitive/third-place round hub row for cup-tree phases.</summary>
/// <param name="CupTreeRoundNumber">Domain cup round number (third place = 0).</param>
/// <param name="RoundId">Round identity.</param>
/// <param name="Name">Round display name.</param>
/// <param name="TieFormat">Effective tie format for this round.</param>
/// <param name="MaterializeEligibleCount">Bracket pairs the server would materialize now in this round.</param>
/// <param name="MaterializeCommandEnabled">Whether materialize is allowed for this round (mirror write guard).</param>
/// <param name="MatchSlotCapacity">Match-slot capacity for this round (legs included).</param>
/// <param name="MaterializedMatchSlotCount">Attached match legs in this round.</param>
/// <param name="ApplyProgressionFixtureIds">Finished fixtures in this round that still have unfilled intra-tree feeds.</param>
public sealed record StructureCupTreeRoundReadDto(
    int CupTreeRoundNumber,
    Guid RoundId,
    string Name,
    StructureTieFormatSummaryDto TieFormat,
    int MaterializeEligibleCount,
    bool MaterializeCommandEnabled,
    int MatchSlotCapacity = 0,
    int MaterializedMatchSlotCount = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<Guid>? ApplyProgressionFixtureIds = null);

/// <summary>
/// Pot of one entry in the current phase composition.
/// </summary>
/// <param name="EntryId">Composition entry identity.</param>
/// <param name="Pot">Pot number, starting at 1.</param>
public sealed record StructureCompositionEntryPotDto(Guid EntryId, int Pot);

/// <summary>
/// Read-side decision for starting a new draw execution on a phase hub row.
/// </summary>
public sealed record StructureDrawCreateLaunchDto
{
    public StructureDrawCreateLaunchDto(
        bool allowed,
        string? blockReasonCode,
        IReadOnlyList<string>? blockDetail = null)
    {
        if (allowed)
        {
            if (blockReasonCode is not null)
            {
                throw new ArgumentException(
                    "BlockReasonCode must be null when launch is allowed.",
                    nameof(blockReasonCode));
            }

            if (blockDetail is { Count: > 0 })
            {
                throw new ArgumentException(
                    "BlockDetail must be null when launch is allowed.",
                    nameof(blockDetail));
            }
        }
        else if (string.IsNullOrEmpty(blockReasonCode))
        {
            throw new ArgumentException(
                "BlockReasonCode is required when launch is not allowed.",
                nameof(blockReasonCode));
        }

        Allowed = allowed;
        BlockReasonCode = blockReasonCode;
        BlockDetail = blockDetail is { Count: > 0 } ? blockDetail : null;
    }

    /// <summary>Gets a value indicating whether the launch gate admits a new draw.</summary>
    public bool Allowed { get; }

    /// <summary>Gets the stable block reason code when launch is not allowed; otherwise null.</summary>
    public string? BlockReasonCode { get; }

    /// <summary>
    /// Gets machine detail for a Groups refusal (groups, pots, teams). Null when launch is allowed
    /// or the refusal has no detail. Omitted from JSON when null. The SPA reads it when it sends Default.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? BlockDetail { get; }
}

/// <summary>
/// Shared Structure workspace projection for Matchs production (strip + aside tile).
/// </summary>
/// <param name="ProductionVisible">When the match production projection applies to this phase.</param>
/// <param name="ShowPrimaryGauge">When the full primary production gauge should be rendered.</param>
/// <param name="PrimaryGauge">Match slots created vs capacity (legs-aware).</param>
/// <param name="PrimaryGaugeMode">Materialized match slots or determined confrontation rows.</param>
/// <param name="PrerequisiteGauge">At most one prerequisite gauge when materialize is blocked.</param>
/// <param name="FrozenPartial">Compact signal when production is frozen and incomplete during exploitation.</param>
/// <param name="FollowUp">Optional info when label is exhausted but more confrontations may appear later.</param>
/// <param name="Materialize">Create/complete command presentation.</param>
/// <param name="Dematerialize">Remove matches command presentation.</param>
public sealed record StructureMatchProductionPresentationDto(
    bool ProductionVisible,
    bool ShowPrimaryGauge,
    StructureMatchProductionGaugeDto PrimaryGauge,
    string PrimaryGaugeMode,
    StructureMatchProductionGaugeDto? PrerequisiteGauge,
    StructureMatchProductionFrozenPartialDto? FrozenPartial,
    StructureMatchProductionFollowUpDto? FollowUp,
    StructureMatchProductionMaterializeActionDto Materialize,
    StructureMatchProductionDematerializeActionDto Dematerialize);

/// <summary>Compact production signal when the phase is in play but materialization is frozen and incomplete.</summary>
public sealed record StructureMatchProductionFrozenPartialDto(
    int Current,
    int Capacity,
    string MessageCode,
    string MessageKind);

/// <summary>Ratio gauge for match production or a prerequisite.</summary>
public sealed record StructureMatchProductionGaugeDto(
    int Current,
    int Capacity,
    string MessageCode,
    string MessageKind,
    bool BlocksPhaseStart = false);

/// <summary>Info line below production when the command is exhausted but the bracket is not final.</summary>
public sealed record StructureMatchProductionFollowUpDto(
    string MessageCode,
    string MessageKind);

public sealed record StructureMatchProductionMaterializeActionDto(
    bool Visible,
    bool Enabled,
    string CommandCode,
    string LabelVariant,
    string? DisabledReason = null);

public sealed record StructureMatchProductionDematerializeActionDto(
    bool Visible,
    bool Enabled,
    string? DisabledReason,
    string? Scope);

/// <summary>
/// Structure workspace projection of match materialization (not Overview opportunity).
/// Championship lists counts only; Groups/Cup list determined confrontations.
/// </summary>
/// <param name="CommandCode">MaterializeMatches or MaterializeFromOccupiedSlots.</param>
/// <param name="LabelVariant">create | complete | exhausted | idle.</param>
/// <param name="DeterminedCount">Confrontations whose opponents are known.</param>
/// <param name="EligibleCount">Confrontations the command can create now.</param>
/// <param name="MaterializedCount">Determined confrontations that already have a Match.</param>
/// <param name="CommandEnabled">True when the workspace command can run.</param>
/// <param name="Confrontations">Exhaustive rows (empty for Championship phase grain).</param>
/// <param name="DisabledReason">When command is disabled and not terminal — minimal causal code for UI copy.</param>
/// <param name="CanonicalEntryPairCount">Canonical Cup entry-round pair count; zero when not applicable.</param>
/// <param name="UndeterminedCanonicalEntryPairCount">
/// Canonical pairs with at least one placement slot empty (aligned with
/// operational « Paires » gauge); zero when not applicable.
/// </param>
/// <param name="GroupsPlacementFilledCount">Groups: entries assigned across pools; zero when not applicable.</param>
/// <param name="GroupsPlacementCapacityCount">Groups: sum of group capacities; zero when not applicable.</param>
/// <param name="ProspectiveConfrontationCount">
/// Groups: round-robin pairs if every pool were filled to its declared
/// capacity; zero when not applicable.
/// </param>
/// <param name="CreatableRoundRemainingMatchSlots">Cup: match slots remaining on the creatable round (legs included).</param>
/// <param name="CreatableRoundCupTreeRoundNumber">
/// Cup: domain cup-tree round number for the creatable round; null when not
/// applicable.
/// </param>
public sealed record StructureMaterializeDto(
    string CommandCode,
    string LabelVariant,
    int DeterminedCount,
    int EligibleCount,
    int MaterializedCount,
    bool CommandEnabled,
    IReadOnlyList<StructureMaterializeConfrontationDto> Confrontations,
    string? DisabledReason = null,
    int CanonicalEntryPairCount = 0,
    int UndeterminedCanonicalEntryPairCount = 0,
    int GroupsPlacementFilledCount = 0,
    int GroupsPlacementCapacityCount = 0,
    int ProspectiveConfrontationCount = 0,
    int CreatableRoundRemainingMatchSlots = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    int? CreatableRoundCupTreeRoundNumber = null);

/// <summary>
/// Structure workspace dematerialization capability (sibling of materialize; not Overview).
/// </summary>
/// <param name="Enabled">When true, POST dematerialize may succeed (command remains authoritative).</param>
/// <param name="DisabledReason">Stable code when exposed and disabled.</param>
/// <param name="Scope">FullPhase or LastSwissRound — UI copy only.</param>
public sealed record StructureDematerializeDto(
    bool Enabled,
    string? DisabledReason,
    string Scope);

/// <summary>One determined or structural confrontation for the Structure workspace.</summary>
/// <param name="Key">Cup = BracketPair.PairKey; Groups = directed Home|Away.</param>
/// <param name="SideA">Home / slot A display name (or slot key when unoccupied).</param>
/// <param name="SideB">Away / slot B display name (or slot key when unoccupied).</param>
/// <param name="Determined">Both opponents known and distinct.</param>
/// <param name="Materialized">A Match already covers this confrontation.</param>
/// <param name="Eligible">The workspace command can create this confrontation now.</param>
/// <param name="Selectable">True when the workspace may submit this key (Cup pairKeys).</param>
/// <param name="GroupName">Groups poule name when applicable.</param>
/// <param name="CupTreeRoundNumber">Cup-tree round when shape is present; third place uses sentinel 0.</param>
public sealed record StructureMaterializeConfrontationDto(
    string Key,
    string SideA,
    string SideB,
    bool Determined,
    bool Materialized,
    bool Eligible,
    bool Selectable = false,
    string? GroupName = null,
    int? CupTreeRoundNumber = null);

/// <summary>Effective TieFormat flags for stage default or a confrontation segment.</summary>
public sealed record StructureTieFormatSummaryDto(
    int NumberOfLegs,
    bool AggregateScoring,
    bool HasAwayGoalsRule,
    bool HasTieExtraTime,
    bool HasTiePenaltyShootout);

/// <summary>One qualification authoring intent for Structure dialog.</summary>
public sealed record StructureQualificationIntentDto(
    Guid IntentId,
    int Order,
    QualificationIntentSourceKind SourceKind,
    int PositionFrom,
    int PositionTo,
    Guid DestinationStageId,
    Guid? GroupId = null,
    string? GroupName = null,
    int? AcrossGroupsPosition = null,
    int? MinimumPoints = null,
    int DestinationCount = 0,
    IReadOnlyList<string>? DestinationSlotKeys = null,
    IReadOnlyList<Guid>? DestinationGroupIds = null,
    bool DestinationForm = false);

/// <summary>One progression authoring intent for Structure dialog.</summary>
public sealed record StructureProgressionIntentDto(
    Guid IntentId,
    int Order,
    Guid RoundId,
    string? RoundName,
    ProgressionOutcome Outcome,
    Guid DestinationStageId,
    IReadOnlyList<string>? DestinationSlotKeys,
    int ExpandedPathCount,
    IReadOnlyList<Guid>? DestinationGroupIds = null,
    bool DestinationForm = false);

/// <summary>Round identity + display name inside a confrontation segment.</summary>
/// <param name="RoundId">Round identity.</param>
/// <param name="Name">Round display name.</param>
/// <param name="SortOrder">Stage round order (0-based), for stable multi-segment display.</param>
/// <param name="InheritsDefaultTieFormat"><see langword="true" /> when no round TieFormat is stored.</param>
public sealed record StructureConfrontationRoundRefDto(
    Guid RoundId,
    string Name,
    int SortOrder,
    bool InheritsDefaultTieFormat);

/// <summary>
/// Consecutive rounds that share the same effective TieFormat (legs + resolution options).
/// </summary>
/// <param name="Rounds">Rounds in stage order for this segment.</param>
/// <param name="NumberOfLegs">Effective legs (1 or 2).</param>
/// <param name="AggregateScoring">Aggregate scoring on the effective TieFormat.</param>
/// <param name="HasAwayGoalsRule">Away-goals rule present.</param>
/// <param name="HasTieExtraTime">Confrontation extra-time rule present.</param>
/// <param name="HasTiePenaltyShootout">Confrontation penalty-shootout rule present.</param>
public sealed record StructureConfrontationSegmentDto(
    IReadOnlyList<StructureConfrontationRoundRefDto> Rounds,
    int NumberOfLegs,
    bool AggregateScoring,
    bool HasAwayGoalsRule,
    bool HasTieExtraTime,
    bool HasTiePenaltyShootout);

/// <summary>Whether a heritable part still follows Competition defaults.</summary>
/// <param name="IsBound"><see langword="true" /> when the part is bound to Competition.</param>
public sealed record StructureHeritablePartBindingDto(bool IsBound);

/// <summary>
/// Stage DefaultsBinding projection for hub lecture / impact preview (never value equality).
/// Standing parts are <see langword="null" /> when the phase does not classify.
/// </summary>
public sealed record StructureStageDefaultsBindingDto(
    StructureHeritablePartBindingDto MatchDuration,
    StructureHeritablePartBindingDto ExtraTime,
    StructureHeritablePartBindingDto PenaltyShootout,
    StructureHeritablePartBindingDto AdministrativeResult,
    StructureHeritablePartBindingDto? Points,
    StructureHeritablePartBindingDto? RankingCriteria);

/// <summary>One placement-award path for the Regulation / Structure hubs.</summary>
/// <param name="Rank">1-based final competition rank.</param>
/// <param name="Outcome">Winner or Loser of the source confrontation.</param>
/// <param name="SourcePairKey">Structural source key (Cup = BracketPair.PairKey).</param>
/// <param name="SourceLabel">Human display label (includes PairKey).</param>
/// <param name="BoundFixtureId">Optional execution fixture when the PairKey is materialized (read overlay only).</param>
/// <param name="MatchNumberInContainer">Secondary Match #n within round or matchday when known.</param>
public sealed record StructureFinalRankingDto(
    int Rank,
    ProgressionOutcome Outcome,
    string SourcePairKey,
    string? SourceLabel = null,
    Guid? BoundFixtureId = null,
    int? MatchNumberInContainer = null);

/// <summary>One draw constraint for the Regulation hub Draw column.</summary>
/// <param name="Type">DrawConstraintType member name.</param>
/// <param name="Enforcement">Preferred or Required.</param>
/// <param name="MaxPerGroup">Only for MaxSameAssociationPerGroup.</param>
public sealed record StructureDrawConstraintDto(
    DrawConstraintType Type,
    ConstraintEnforcement Enforcement,
    int? MaxPerGroup = null);

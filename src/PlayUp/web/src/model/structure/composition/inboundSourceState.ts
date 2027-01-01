// State of each source phase that feeds a destination: what is left to play, to apply or to correct.
import type {
  StructureApplicableProgressionSource,
  StructureApplicableQualificationSource,
  StructureBlockedInboundReason,
  StructureInboundComposition,
  StructureInboundFeedRule,
  StructureStageHubSummary,
} from '../../../types';

/** Reasons that concern the whole source rather than one expected team. */
const SOURCE_LEVEL_CODES: ReadonlySet<string> = new Set([
  'SourceMatchesIncomplete',
  'SwissPreviousTeamOccupiesSlot',
  'SourceCupConflict',
  'SourceCupCompleted',
  'DestinationCompleted',
  'TargetMissing',
]);

/** The place keeps a team whose result has changed since it was applied. */
const STALE_OCCUPANT_CODES: ReadonlySet<string> = new Set([
  'SlotResultChanged',
  'ResultChangedAfterApply',
  'StaleOtherPathOccupant',
]);

/** No correction exists, so nothing else is worth asking for first. */
const PERMANENT_CODES: ReadonlySet<string> = new Set([
  'SourceCupCompleted',
  'DestinationCompleted',
  'TargetMissing',
]);

const OCCUPIED_PLACE_CODES: ReadonlySet<string> = new Set([
  'ManualAssignment',
  'DrawOccupant',
  'StaleOtherPathOccupant',
  'OtherPathOccupant',
  'UnknownOccupant',
]);

export type InboundSourceStage = Pick<
  StructureStageHubSummary,
  | 'stageId'
  | 'status'
  | 'applicableQualificationSources'
  | 'applicableProgressionSources'
  | 'blockedInboundSources'
  | 'inboundComposition'
>;

export type InboundTeamIssue = {
  kind: 'places' | 'replacements' | 'teams';
  count: number;
};

export type InboundSourceIssue =
  InboundTeamIssue | { kind: 'reason'; reason: StructureBlockedInboundReason };

export type InboundSourceState = {
  apply: {
    qualification: StructureApplicableQualificationSource | null;
    progression: StructureApplicableProgressionSource | null;
  } | null;
  /** `progress` is null when matches remain but their number is unknown. */
  waiting: {
    progress: { finished: number; planned: number } | null;
  } | null;
  issue: InboundSourceIssue | null;
  /** Reasons that belong to one expected team of this destination. */
  teamReasons: StructureBlockedInboundReason[];
};

export function isInboundTeamReason(
  reason: StructureBlockedInboundReason,
  destinationStageId: string,
): boolean {
  return (
    reason.blockedStageId === destinationStageId &&
    !SOURCE_LEVEL_CODES.has(reason.code)
  );
}

function sourceProgress(
  composition: StructureInboundComposition | null | undefined,
  sourceStageId: string,
) {
  const row = composition?.sources?.find(
    (source) => source.stageId === sourceStageId,
  );
  return row
    ? { finished: row.finishedMatches, planned: row.plannedMatches }
    : null;
}

/** Sums up the blocked teams of one phase. */
export function summarizeBlockedTeams(
  reasons: readonly StructureBlockedInboundReason[],
): InboundTeamIssue {
  const count = reasons.reduce(
    (sum, reason) => sum + Math.max(1, reason.feedKeys?.length ?? 0),
    0,
  );
  const correctable = reasons.every((reason) => reason.correction !== 'None');
  if (
    correctable &&
    reasons.every((reason) => OCCUPIED_PLACE_CODES.has(reason.code))
  ) {
    return { kind: 'places', count };
  }
  if (
    correctable &&
    reasons.every((reason) => reason.code === 'SlotResultChanged')
  ) {
    return { kind: 'replacements', count };
  }
  return { kind: 'teams', count };
}

/** Returns null when the source has nothing to show. */
export function resolveInboundSourceState(
  stage: InboundSourceStage,
  sourceStageId: string,
): InboundSourceState | null {
  if (stage.status === 'Completed') {
    return null;
  }
  const qualification =
    stage.applicableQualificationSources?.find(
      (source) => source.stageId === sourceStageId,
    ) ?? null;
  const progression =
    stage.applicableProgressionSources?.find(
      (source) => source.stageId === sourceStageId,
    ) ?? null;
  const apply =
    qualification || progression ? { qualification, progression } : null;
  const reasons = (stage.blockedInboundSources ?? [])
    .filter((source) => source.stageId === sourceStageId)
    .flatMap((source) => source.reasons);

  const progress = sourceProgress(stage.inboundComposition, sourceStageId);
  const matchesRemain =
    reasons.some((reason) => reason.code === 'SourceMatchesIncomplete') ||
    (progress != null && progress.finished < progress.planned);
  // A cup can have a confrontation to apply while its other matches are still open.
  const waiting = matchesRemain && !apply ? { progress } : null;

  const blocking = reasons.filter(
    (reason) => reason.code !== 'SourceMatchesIncomplete',
  );
  const teamReasons = blocking.filter((reason) =>
    isInboundTeamReason(reason, stage.stageId),
  );
  const sourceReasons = blocking.filter(
    (reason) => !isInboundTeamReason(reason, stage.stageId),
  );
  const permanentReason = sourceReasons.find((reason) =>
    PERMANENT_CODES.has(reason.code),
  );
  const sourceReason =
    permanentReason ??
    sourceReasons.find((reason) => SOURCE_LEVEL_CODES.has(reason.code)) ??
    sourceReasons.at(0);
  const sourceIssue: InboundSourceIssue | null = sourceReason
    ? { kind: 'reason', reason: sourceReason }
    : null;
  const issue = apply
    ? sourceIssue
    : waiting
      ? null
      : permanentReason
        ? sourceIssue
        : teamReasons.length > 0
          ? summarizeBlockedTeams(teamReasons)
          : sourceIssue;

  return apply || waiting || issue || teamReasons.length > 0
    ? { apply, waiting, issue, teamReasons }
    : null;
}

/** Source phases of `stage` that have a state to show, in server order. */
export function inboundSourceIdsWithState(stage: InboundSourceStage): string[] {
  const ids = [
    ...(stage.inboundComposition?.rules ?? []).map(
      (rule) => rule.sourceStageId,
    ),
    ...(stage.applicableQualificationSources ?? []).map((row) => row.stageId),
    ...(stage.applicableProgressionSources ?? []).map((row) => row.stageId),
    ...(stage.blockedInboundSources ?? []).map((row) => row.stageId),
  ];
  return [...new Set(ids)].filter(
    (id) => resolveInboundSourceState(stage, id) != null,
  );
}

/** Team reasons of every source, by the rule they block. */
export function inboundTeamReasonsByFeedKey(
  stage: Partial<InboundSourceStage>,
): ReadonlyMap<string, StructureBlockedInboundReason[]> {
  const map = new Map<string, StructureBlockedInboundReason[]>();
  if (stage.status === 'Completed') {
    return map;
  }
  for (const reason of (stage.blockedInboundSources ?? []).flatMap(
    (source) => source.reasons,
  )) {
    if (!isInboundTeamReason(reason, stage.stageId ?? '')) {
      continue;
    }
    for (const feedKey of reason.feedKeys ?? []) {
      map.set(feedKey, [...(map.get(feedKey) ?? []), reason]);
    }
  }
  return map;
}

/**
 * The expected team to show on a rule. When the place keeps a team whose result has changed,
 * that team stays on screen, because its own freshness control makes the replacement.
 */
export function announcedArrival(
  rule: StructureInboundFeedRule | undefined,
  reasons: readonly StructureBlockedInboundReason[] | undefined,
) {
  const arrival = rule?.arrival;
  if (!arrival) {
    return null;
  }
  const heldByAnother = rule.seats.some(
    (seat) => seat.entryId && seat.entryId !== arrival.entryId,
  );
  const heldByPreviousTeam =
    heldByAnother &&
    arrival.state === 'Blocked' &&
    (reasons ?? []).every((reason) => STALE_OCCUPANT_CODES.has(reason.code));
  return heldByPreviousTeam ? null : arrival;
}

/** Announced teams by state, and those that the resolved count does not include yet. */
export function announcedArrivalCounts(stage: Partial<InboundSourceStage>): {
  toApply: number;
  blocked: number;
  unresolved: number;
} {
  const reasons = inboundTeamReasonsByFeedKey(stage);
  const counts = { toApply: 0, blocked: 0, unresolved: 0 };
  for (const rule of stage.inboundComposition?.rules ?? []) {
    const arrival = announcedArrival(rule, reasons.get(rule.feedKey));
    if (!arrival) {
      continue;
    }
    counts[arrival.state === 'ToApply' ? 'toApply' : 'blocked'] += 1;
    if (!rule.seats.some((seat) => seat.entryId)) {
      counts.unresolved += 1;
    }
  }
  return counts;
}

// Composition Équipes — merge inbound qual/prog seats with runtime pool (exploitation / historical).
import type {
  StructureEntry,
  StructureFormatKind,
  StructureInboundComposition,
} from '../../../types';
import {
  inboundSeatsForFeedRule,
  type InboundFeedSlotView,
} from './structureCompositionInboundHub';
import {
  announcedArrival,
  inboundTeamReasonsByFeedKey,
} from './inboundSourceState';
import type {
  CompositionQualifierFeedGroup,
  CompositionQualifierRule,
} from './structureCompositionQualifierFeeds';
import type { StructureStageHubSummary } from '../../../types';
import {
  listEngagedCompositionEntries,
  resolveEngagedPoolResolution,
  type CompositionTileMode,
} from './compositionTilePresentation';
import type { PlayUpChipTone } from '../../../playup-ui/components/Chip';
import {
  compactCompositionProvenanceBadge,
  fullInterPhaseProvenanceLabel,
  progressionOutcomeFromRule,
} from './compositionTeamProvenanceLabel';

export type CompositionTeamProvenance = {
  full: string;
  badge: string;
  chipTone?: PlayUpChipTone;
  progressionOutcome?: 'Winner' | 'Loser';
};

export type CompositionTeamRow =
  | {
      key: string;
      kind: 'inbound';
      rule: CompositionQualifierRule;
      seat: InboundFeedSlotView;
      /** Expected team that the seat does not hold yet. */
      arrivalEntryId?: string | null;
      entry?: StructureEntry;
      sourcePhaseName: string;
      sourcePhaseFormatKind?: StructureFormatKind | null;
    }
  | {
      key: string;
      kind: 'direct';
      entry: StructureEntry;
      provenance: CompositionTeamProvenance | null;
    };

export function provenanceLabelsForQualifierRule(
  group: CompositionQualifierFeedGroup,
  rule: CompositionQualifierRule,
): CompositionTeamProvenance {
  const full = fullInterPhaseProvenanceLabel(group.peerName, rule);
  const badge = compactCompositionProvenanceBadge(group.peerName, rule);
  const progressionOutcome = progressionOutcomeFromRule(rule);
  const chipTone =
    progressionOutcome === 'Loser'
      ? 'loss'
      : progressionOutcome === 'Winner'
        ? 'win'
        : 'soft';
  return {
    full,
    badge,
    chipTone,
    progressionOutcome: progressionOutcome ?? undefined,
  };
}

export function inboundEntryProvenanceByEntryId(
  groups: readonly CompositionQualifierFeedGroup[],
): ReadonlyMap<string, CompositionTeamProvenance> {
  const map = new Map<string, CompositionTeamProvenance>();
  for (const group of groups) {
    for (const rule of group.rules) {
      const labels = provenanceLabelsForQualifierRule(group, rule);
      for (const seat of rule.hubSeats ?? []) {
        const entryId = seat.entryId?.trim();
        if (entryId) {
          map.set(entryId, labels);
        }
      }
    }
  }
  return map;
}

export function listCompositionTeamRows(
  mode: CompositionTileMode,
  stage: StructureStageHubSummary,
  entries: readonly StructureEntry[],
  groups: readonly CompositionQualifierFeedGroup[],
  inbound: StructureInboundComposition | null | undefined,
): CompositionTeamRow[] | null {
  if (mode === 'prep' || groups.length === 0) {
    return null;
  }

  const teamReasons = inboundTeamReasonsByFeedKey(stage);
  const arrivalByFeedKey = new Map(
    (inbound?.rules ?? []).map((rule) => [
      rule.feedKey,
      announcedArrival(rule, teamReasons.get(rule.feedKey))?.entryId,
    ]),
  );
  const rows: CompositionTeamRow[] = [];
  const seenEntryIds = new Set<string>();

  for (const group of groups) {
    for (const rule of group.rules) {
      const seats =
        rule.hubSeats ??
        inboundSeatsForFeedRule(
          inbound,
          {
            uiFeedKey: rule.key,
            sourceStageId: group.peerId,
            qualPathOrder: rule.qualPathOrder,
            progressionPairKey: rule.progressionPairKey,
            progressionOutcome: rule.progressionOutcome,
          },
          rule.volume,
        );
      seats.forEach((seat, seatIndex) => {
        const key = `${rule.key}-${seatIndex}`;
        const expectedEntryId = arrivalByFeedKey.get(rule.key);
        const arrivalEntryId =
          expectedEntryId && expectedEntryId !== seat.entryId
            ? expectedEntryId
            : null;
        const entryId = arrivalEntryId ?? seat.entryId;
        const entry = entryId
          ? entries.find((e) => e.entryId === entryId)
          : undefined;
        if (entry && !arrivalEntryId) {
          seenEntryIds.add(entry.entryId);
        }
        rows.push({
          key,
          kind: 'inbound',
          rule,
          seat,
          ...(arrivalEntryId ? { arrivalEntryId } : {}),
          entry,
          sourcePhaseName: group.peerName,
          sourcePhaseFormatKind: group.peerFormatKind ?? null,
        });
      });
    }
  }

  if (resolveEngagedPoolResolution(stage).kind !== 'undetermined') {
    for (const entry of listEngagedCompositionEntries(stage, entries)) {
      if (seenEntryIds.has(entry.entryId)) {
        continue;
      }
      seenEntryIds.add(entry.entryId);
      const fromMap = inboundEntryProvenanceByEntryId(groups).get(
        entry.entryId,
      );
      rows.push({
        key: entry.entryId,
        kind: 'direct',
        entry,
        provenance: fromMap ?? null,
      });
    }
  }

  return rows;
}

export function compositionTeamRowsResolutionStats(
  rows: CompositionTeamRow[] | null | undefined,
): { resolved: number; total: number } | null {
  if (!rows?.length) {
    return null;
  }
  let resolved = 0;
  let total = 0;
  for (const row of rows) {
    total += 1;
    if (row.kind === 'direct') {
      resolved += 1;
    } else if (row.seat.resolved || row.arrivalEntryId) {
      resolved += 1;
    }
  }
  return { resolved, total };
}

/** Exploitation / historical composition band — always « Résolues » when total > 0. */
export function resolveCompositionResolvedGaugeStats(
  mode: CompositionTileMode,
  teamRows: CompositionTeamRow[] | null | undefined,
  engagedPoolFallback: { resolved: number; capacity: number } | null,
): { resolved: number; total: number } | null {
  if (mode === 'prep') {
    return null;
  }
  const fromInbound = compositionTeamRowsResolutionStats(teamRows);
  if (fromInbound != null && fromInbound.total > 0) {
    return fromInbound;
  }
  if (engagedPoolFallback != null && engagedPoolFallback.capacity > 0) {
    return {
      resolved: Math.min(
        engagedPoolFallback.resolved,
        engagedPoolFallback.capacity,
      ),
      total: engagedPoolFallback.capacity,
    };
  }
  return null;
}

export function hasCompositionTeamsInboundMerge(
  mode: CompositionTileMode,
  groups: readonly CompositionQualifierFeedGroup[],
): boolean {
  return mode !== 'prep' && groups.length > 0;
}

import type { TFunction } from 'i18next';
import { summarizeBlockedTeams } from '../../../model/structure/composition/inboundSourceState';
import type { StructureBlockedInboundReason } from '../../../types';

/** Texts that already name the blocked phase. */
const PHASE_NAMING_CODES: ReadonlySet<string> = new Set([
  'SourceMatchesIncomplete',
  'SourceCupConflict',
  'SourceCupCompleted',
  'DestinationCompleted',
  'TargetMissing',
]);

/** Texts that already say that nothing can be done here, or what to check. */
const SELF_SUFFICIENT_CODES: ReadonlySet<string> = new Set([
  'SourceMatchesIncomplete',
  'SourceCupCompleted',
  'DestinationCompleted',
  'ResultChangedAfterApply',
  'TargetMissing',
]);

/** Corrections that a link to the place does not make obvious. */
const SPELLED_OUT_CORRECTIONS: ReadonlySet<string> = new Set([
  'ClearManualSlot',
  'RemoveManualGroupMember',
  'ReleaseDrawPlacements',
  'IncreaseGroupCapacity',
]);

/** `phaseReasons` are all the reasons of the blocked phase, summed up when it is another phase. */
export function blockedInboundReasonText(
  t: TFunction<'structure'>,
  reason: StructureBlockedInboundReason,
  destinationStageId: string,
  placeLabel?: string | null,
  phaseReasons: readonly StructureBlockedInboundReason[] = [reason],
): string {
  const stage = reason.blockedStageName;
  const key = `composition.qualifiers.reason.${reason.code}`;
  const values = {
    place:
      placeLabel ?? reason.slotKey ?? t('composition.qualifiers.thisPlace'),
    team: reason.occupantName ?? t('manualPlacement.unknownTeam'),
    source: reason.occupantSourceName ?? '',
    stage,
    group: reason.groupName ?? t('composition.qualifiers.thisGroup'),
    defaultValue: t('composition.qualifiers.otherReason'),
  };
  if (
    reason.blockedStageId !== destinationStageId &&
    !PHASE_NAMING_CODES.has(reason.code)
  ) {
    const { kind, count } = summarizeBlockedTeams(phaseReasons);
    return t('composition.qualifiers.blockedBy', {
      stage,
      summary: t(`composition.qualifiers.issue.${kind}`, { count }),
    });
  }
  const body = t(key, values);
  const correction = correctionText(t, reason);
  return correction ? `${body}. ${correction}` : body;
}

function correctionText(
  t: TFunction<'structure'>,
  reason: StructureBlockedInboundReason,
): string | null {
  if (
    reason.code === 'SwissPreviousTeamOccupiesSlot' &&
    reason.correction === 'ReplaceOnSchematic'
  ) {
    return t('composition.qualifiers.correction.ReplaceSwissCase');
  }
  if (reason.correction === 'None') {
    return SELF_SUFFICIENT_CODES.has(reason.code)
      ? null
      : t('composition.qualifiers.correction.None');
  }
  if (!SPELLED_OUT_CORRECTIONS.has(reason.correction)) {
    return null;
  }
  const variant =
    reason.correction === 'ReleaseDrawPlacements' && !reason.drawCancelRequired
      ? 'ReleaseDrawPlacementsReady'
      : reason.correction;
  return t(`composition.qualifiers.correction.${variant}`, {
    defaultValue: '',
  });
}

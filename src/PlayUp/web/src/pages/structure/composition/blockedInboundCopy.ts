import type { TFunction } from 'i18next';
import type { StructureBlockedInboundReason } from '../../../types';

/** Texts that already name the blocked phase. */
const PHASE_NAMING_CODES: ReadonlySet<string> = new Set([
  'SourceMatchesIncomplete',
  'SourceCupConflict',
  'SourceCupCompleted',
  'DestinationCompleted',
  'TargetMissing',
]);

/** Corrections made away from the place itself, which a link to the place cannot show. */
const SPELLED_OUT_CORRECTIONS: ReadonlySet<string> = new Set([
  'RemoveManualGroupMember',
  'ReleaseDrawPlacements',
  'IncreaseGroupCapacity',
]);

export function blockedInboundReasonText(
  t: TFunction<'structure'>,
  reason: StructureBlockedInboundReason,
  destinationStageId: string,
  placeLabel?: string | null,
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
    return t('composition.qualifiers.blockedBy', { stage });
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

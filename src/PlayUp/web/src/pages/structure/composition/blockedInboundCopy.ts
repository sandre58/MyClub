import type { TFunction } from 'i18next';
import type { StructureBlockedInboundReason } from '../../../types';

export function blockedInboundReasonText(
  t: TFunction<'structure'>,
  reason: StructureBlockedInboundReason,
  destinationStageId: string,
): string {
  const team = reason.occupantName ?? '';
  const source = reason.occupantSourceName ?? '';
  const stage = reason.blockedStageName;
  const group = reason.groupName ?? reason.slotKey ?? reason.groupId ?? '';
  const body = t(`composition.qualifiers.reason.${reason.code}`, {
    team,
    source,
    stage,
    group,
    defaultValue: reason.code,
  });
  const correction = correctionText(t, reason, team, source);
  const prefix =
    reason.code === 'SourceMatchesIncomplete' ||
    reason.blockedStageId === destinationStageId
      ? ''
      : `${t('composition.qualifiers.blockedOn', { stage })} `;
  if (
    reason.code === 'SourceMatchesIncomplete' &&
    reason.correction === 'FinishSourceMatches'
  ) {
    return body;
  }
  return `${prefix}${body}${correction ? ` ${correction}` : ''}`;
}

function correctionText(
  t: TFunction<'structure'>,
  reason: StructureBlockedInboundReason,
  team: string,
  source: string,
): string {
  if (reason.correction === 'None') {
    if (
      reason.code === 'DestinationCompleted' ||
      reason.code === 'SourceCupCompleted' ||
      reason.code === 'UnknownOccupant' ||
      reason.code === 'OtherPathOccupant'
    ) {
      return '';
    }
    if (reason.code === 'DrawOccupant') {
      return t('composition.qualifiers.correction.DrawNotAlone');
    }
    return reason.code === 'ResultChangedAfterApply' ||
      reason.code === 'SwissPreviousTeamOccupiesSlot'
      ? t('composition.qualifiers.noTeamCorrection')
      : t('composition.qualifiers.noCorrection');
  }
  if (
    reason.code === 'SwissPreviousTeamOccupiesSlot' &&
    reason.correction === 'ReplaceOnSchematic'
  ) {
    return t('composition.qualifiers.correction.ReplaceSwissCase');
  }
  if (reason.correction === 'ReleaseDrawPlacements') {
    return reason.drawCancelRequired
      ? t('composition.qualifiers.correction.ReleaseDrawPlacements')
      : t('composition.qualifiers.correction.ReleaseDrawPlacementsReady');
  }
  return t(`composition.qualifiers.correction.${reason.correction}`, {
    team,
    source,
    defaultValue: '',
  });
}

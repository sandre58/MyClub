// -----------------------------------------------------------------------
// Swiss upstream correction — explicit server state after round 1 exists.
// Cup keeps the generic calendar refusal. No client guess from match counts.
// -----------------------------------------------------------------------

import { apiErrorCodeLabel } from '../../../i18n/apiErrorLabel';
import type { DynamicTranslate } from '../../../i18n/dynamicTranslate';
import type { StageStatus, StructureFormatKind } from '../../../types';

export type SwissUpstreamCorrection = {
  stateKey: 'enums:stageStatus.Ready' | 'enums:stageStatus.Running';
  /** Structure copy. Null when the sentence already lives in errors.json. */
  messageKey: 'resolution.freshness.swissRemoveRoundMessage' | null;
};

export function swissUpstreamCorrection(
  code: string | null | undefined,
  stage:
    | {
        formatKind?: StructureFormatKind | null;
        status?: StageStatus | null;
      }
    | null
    | undefined,
): SwissUpstreamCorrection | null {
  if (!code || stage?.formatKind !== 'Swiss') return null;
  if (code === 'Stage.SwissRoundOnePlayed') {
    return {
      stateKey: 'enums:stageStatus.Running',
      messageKey: null,
    };
  }
  if (
    code === 'Stage.MaterializedOpponentConflict' &&
    stage.status === 'Ready'
  ) {
    return {
      stateKey: 'enums:stageStatus.Ready',
      messageKey: 'resolution.freshness.swissRemoveRoundMessage',
    };
  }
  return null;
}

export function swissUpstreamCorrectionMessage(
  t: DynamicTranslate,
  code: string,
  copy: SwissUpstreamCorrection,
): string {
  if (copy.messageKey) {
    return t(copy.messageKey);
  }
  return apiErrorCodeLabel(code) ?? t('problems.mutation._unknown');
}

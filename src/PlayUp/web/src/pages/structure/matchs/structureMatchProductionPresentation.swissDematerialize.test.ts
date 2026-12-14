import { describe, expect, it } from 'vitest';

import type { StructureStageHubSummary } from '../../../types';
import {
  matchProductionDematerializeEnabled,
  matchProductionDematerializeVisible,
} from './structureMatchProductionPresentation';

function swissStage(
  dematerialize: StructureStageHubSummary['dematerialize'],
): StructureStageHubSummary {
  return {
    stageId: 'cccccccc-cccc-cccc-cccc-cccccccccccc',
    name: 'Swiss',
    status: 'Running',
    formatKind: 'Swiss',
    teamCount: 4,
    matchCount: 2,
    numberOfPeriods: 2,
    durationPerPeriod: 45,
    hasExtraTime: false,
    hasPenaltyShootout: false,
    hasDrawRules: false,
    hasQualificationRules: false,
    qualificationPathCount: 0,
    hasProgressionRules: false,
    progressionPathCount: 0,
    hasTieFormat: false,
    matchProductionPresentation: undefined,
    dematerialize,
  };
}

describe('Swiss dematerialize from stage.dematerialize', () => {
  it('is visible and enabled when dematerialize.enabled is true', () => {
    const stage = swissStage({ enabled: true, scope: 'LastSwissRound' });
    expect(matchProductionDematerializeVisible(stage)).toBe(true);
    expect(matchProductionDematerializeEnabled(stage)).toBe(true);
  });

  it('is hidden when dematerialize.enabled is false', () => {
    const stage = swissStage({ enabled: false, scope: 'LastSwissRound' });
    expect(matchProductionDematerializeVisible(stage)).toBe(false);
    expect(matchProductionDematerializeEnabled(stage)).toBe(false);
  });

  it('is hidden when dematerialize is absent', () => {
    const stage = swissStage(undefined);
    expect(matchProductionDematerializeVisible(stage)).toBe(false);
    expect(matchProductionDematerializeEnabled(stage)).toBe(false);
  });

  it('is hidden in Running when only round 1 exists (Q6)', () => {
    const stage: StructureStageHubSummary = {
      ...swissStage({ enabled: true, scope: 'LastSwissRound' }),
      swissGenerateNextRound: {
        ready: false,
        blockerCodes: [],
        nextRoundIndex: 2,
        generatedRoundCount: 1,
        plannedRoundCount: 3,
      },
    };
    expect(matchProductionDematerializeVisible(stage)).toBe(false);
    expect(matchProductionDematerializeEnabled(stage)).toBe(false);
  });
});

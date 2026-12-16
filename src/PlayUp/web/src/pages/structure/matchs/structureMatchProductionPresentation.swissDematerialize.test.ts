import { describe, expect, it } from 'vitest';

import type { StructureStageHubSummary } from '../../../types';
import { readyMatchProductionHub } from './structureMatchProductionPresentation.testPayloads';
import {
  matchProductionDematerializeEnabled,
  matchProductionDematerializeVisible,
  matchProductionMaterializeEnabled,
  matchProductionMaterializeVisible,
} from './structureMatchProductionPresentation';

function swissStage(
  hubOverrides: Parameters<typeof readyMatchProductionHub>[0] = {},
  stageOverrides: Partial<StructureStageHubSummary> = {},
): StructureStageHubSummary {
  return {
    stageId: 'cccccccc-cccc-cccc-cccc-cccccccccccc',
    name: 'Swiss',
    status: 'Ready',
    formatKind: 'Swiss',
    teamCount: 8,
    matchCount: 0,
    numberOfPeriods: 2,
    durationPerPeriod: 45,
    hasExtraTime: false,
    hasPenaltyShootout: false,
    hasDrawRules: true,
    hasQualificationRules: false,
    qualificationPathCount: 0,
    hasProgressionRules: false,
    progressionPathCount: 0,
    hasTieFormat: false,
    matchProductionPresentation: readyMatchProductionHub(hubOverrides),
    ...stageOverrides,
  };
}

describe('Swiss tour-1 materialize from matchProductionPresentation', () => {
  it('shows materialize CTA when hub presentation allows it', () => {
    const stage = swissStage({
      materializeVisible: true,
      materializeEnabled: true,
      materializeCommandCode: 'MaterializeFromOccupiedSlots',
    });
    expect(matchProductionMaterializeVisible(stage)).toBe(true);
    expect(matchProductionMaterializeEnabled(stage)).toBe(true);
  });

  it('hides materialize CTA when hub marks terminal', () => {
    const stage = swissStage({
      productionVisible: true,
      materializeVisible: false,
      materializeEnabled: false,
      primaryCurrent: 4,
      primaryCapacity: 4,
      primaryMessageCode: 'Complete',
    });
    expect(matchProductionMaterializeVisible(stage)).toBe(false);
  });
});

describe('Swiss dematerialize from matchProductionPresentation', () => {
  it('is visible and enabled when hub presentation allows it', () => {
    const stage = swissStage({
      dematerializeVisible: true,
      dematerializeEnabled: true,
      dematerializeScope: 'LastSwissRound',
    });
    expect(matchProductionDematerializeVisible(stage)).toBe(true);
    expect(matchProductionDematerializeEnabled(stage)).toBe(true);
  });

  it('is hidden when dematerialize.visible is false', () => {
    const stage = swissStage({
      dematerializeVisible: false,
      dematerializeEnabled: false,
    });
    expect(matchProductionDematerializeVisible(stage)).toBe(false);
    expect(matchProductionDematerializeEnabled(stage)).toBe(false);
  });

  it('stays visible and disabled in Running when only round 1 exists (Q6)', () => {
    const stage: StructureStageHubSummary = {
      ...swissStage({
        dematerializeVisible: true,
        dematerializeEnabled: false,
        dematerializeDisabledReason:
          'Application.SwissRoundOneRemovalBlockedRunning',
        dematerializeScope: 'LastSwissRound',
      }),
      status: 'Running',
      swissGenerateNextRound: {
        ready: false,
        blockerCodes: [],
        nextRoundIndex: 2,
        generatedRoundCount: 1,
        plannedRoundCount: 3,
      },
    };
    expect(matchProductionDematerializeVisible(stage)).toBe(true);
    expect(matchProductionDematerializeEnabled(stage)).toBe(false);
  });
});

import { describe, expect, it } from 'vitest';

import type { StructureStageHubSummary } from '../../../types';
import {
  matchProductionDematerializeEnabled,
  matchProductionDematerializeVisible,
  matchProductionMaterializeEnabled,
  matchProductionMaterializeVisible,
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

describe('Swiss tour-1 materialize from stage.materialize', () => {
  const baseSwiss: StructureStageHubSummary = {
    stageId: 'bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb',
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
    matchProductionPresentation: undefined,
    swissGenerateNextRound: {
      ready: false,
      blockerCodes: ['SwissRoundOneRequiresCaseMaterialization'],
      nextRoundIndex: 1,
      generatedRoundCount: 0,
      plannedRoundCount: 3,
    },
  };

  it('shows materialize CTA from materialize read when presentation is omitted', () => {
    const stage: StructureStageHubSummary = {
      ...baseSwiss,
      materialize: {
        commandCode: 'MaterializeFromOccupiedSlots',
        labelVariant: 'create',
        determinedCount: 4,
        eligibleCount: 4,
        materializedCount: 0,
        commandEnabled: true,
        confrontations: [],
      },
    };
    expect(matchProductionMaterializeVisible(stage)).toBe(true);
    expect(matchProductionMaterializeEnabled(stage)).toBe(true);
  });

  it('hides materialize CTA when tour 1 is fully materialized', () => {
    const stage: StructureStageHubSummary = {
      ...baseSwiss,
      materialize: {
        commandCode: 'MaterializeFromOccupiedSlots',
        labelVariant: 'complete',
        determinedCount: 4,
        eligibleCount: 0,
        materializedCount: 4,
        commandEnabled: false,
        confrontations: [],
      },
    };
    expect(matchProductionMaterializeVisible(stage)).toBe(false);
  });
});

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

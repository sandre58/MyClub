import { describe, expect, it } from 'vitest';

import { structureReadiness } from '../../../test/structureTestFixtures';
import type {
  StageOverview,
  StructureStageHubSummary,
  StructureView,
} from '../../../types';
import { buildPhaseView } from './buildPhaseView';

const t = ((key: string) => key) as never;

function phase(
  overrides: Partial<StructureStageHubSummary> = {},
): StructureStageHubSummary {
  return {
    stageId: 'stage-1',
    name: 'Phase',
    status: 'Draft',
    formatKind: 'Cup',
    teamCount: 0,
    matchCount: 0,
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
    actions: [],
    ...overrides,
  };
}

function view(
  stage: StructureStageHubSummary,
  peers: StructureStageHubSummary[] = [],
  overview?: StageOverview,
) {
  const data: StructureView = {
    competitionId: 'competition-1',
    name: 'Cup',
    status: 'Draft',
    participants: { activeCount: 0, occupyingCount: 0, entries: [] },
    format: {
      kind: 'Cup',
      primaryStageId: stage.stageId,
      primaryStageName: stage.name,
      primaryStageStatus: stage.status,
    },
    regulation: {
      version: 'regulation-v1',
      minimumTeams: 2,
      maximumTeams: 64,
      durationPerPeriod: 45,
      numberOfPeriods: 2,
      winPoints: 3,
      drawPoints: 1,
      lossPoints: 0,
    },
    structure: {
      groupCount: 0,
      roundCount: 1,
      matchdayCount: 0,
      slotCount: 4,
      hasDrawRules: false,
      numberOfPots: null,
      matchGenerationFormat: 'SingleRoundRobin',
    },
    stages: [stage, ...peers],
    readiness: structureReadiness(),
    actions: [],
  };
  return buildPhaseView({
    data,
    stage,
    schematic: undefined,
    overview,
    language: 'en',
    t,
    tDraw: t,
  });
}

describe('buildPhaseView', () => {
  it('offers to activate the draw only when the phase may author draw rules', () => {
    expect(view(phase()).showActivateDrawCta).toBe(false);
    expect(
      view(phase({ actions: ['ReplaceDrawRules'] })).showActivateDrawCta,
    ).toBe(true);
    expect(
      view(phase({ actions: ['ReplaceDrawRules'], status: 'Running' }))
        .showActivateDrawCta,
    ).toBe(false);
  });

  it('takes the places count from the Host capacity', () => {
    expect(view(phase({ compositionCapacity: 8 })).placesN).toBe(8);
  });

  it('keeps occupancy unknown until the schematic is read', () => {
    expect(
      view(phase({ compositionCapacity: 8 })).occupiedPlacesCount,
    ).toBeNull();
    expect(
      view(phase({ schematicOccupiedPlaceCount: 3 })).occupiedPlacesCount,
    ).toBe(3);
  });

  it('allows creating an exit only with a downstream peer and an edit action', () => {
    const editable = phase({ actions: ['ReplaceQualificationRules'] });
    expect(view(editable).canCreateExit).toBe(false);
    expect(view(editable, [phase({ stageId: 'stage-2' })]).canCreateExit).toBe(
      true,
    );
  });

  it('shows the attribution rail only with the placement action', () => {
    expect(view(phase()).showAttributionRail).toBe(false);
    expect(
      view(phase({ actions: ['ReplaceFinalRankingRules'] }))
        .showAttributionRail,
    ).toBe(true);
  });

  it('blocks the draw launch when the Host refuses and no draw exists', () => {
    const refused = view(
      phase({
        hasDrawRules: true,
        drawCreateLaunch: { allowed: false, blockReasonCode: null },
      }),
    );
    expect(refused.launchAllowed).toBe(false);
    expect(refused.blockPerformDrawCta).toBe(true);
  });

  it('hides composition edit when a draw is applied and the server does not allow adding teams', () => {
    const editable = phase({
      actions: ['ReplaceManualEntries'],
      formatKind: 'Cup',
    });
    expect(view(editable, [], appliedDrawOverview()).canComposeTeams).toBe(
      false,
    );
  });

  it('shows composition edit when a draw is applied and manualEntriesAddAllowed is true', () => {
    const editable = phase({
      actions: ['ReplaceManualEntries'],
      formatKind: 'Cup',
    });
    expect(
      view(editable, [], appliedDrawOverview({ manualEntriesAddAllowed: true }))
        .canComposeTeams,
    ).toBe(true);
  });
});

function appliedDrawOverview(
  overrides: Partial<StageOverview> = {},
): StageOverview {
  return {
    id: 'stage-1',
    competitionId: 'competition-1',
    name: 'Phase',
    status: 'Draft',
    rounds: [],
    slots: [],
    draws: [
      {
        id: 'draw-1',
        kind: 'Slot',
        status: 'Published',
        resolutionState: 'Resolved',
        slotPlacements: [],
        isApplied: true,
      },
    ],
    ...overrides,
  };
}

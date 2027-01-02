import { describe, expect, it } from 'vitest';

import type { StructureStageHubSummary } from '../../../types';
import { resolveAsideMatchsStripContent } from './structureMatchsSectionUi';
import {
  isSwissAwaitingRoundResultsOnlyBlocker,
  swissGenerateNextRoundClusterVisible,
  swissReadyGenerateGuidanceBlockers,
  swissServerBlockersDisplayedInMatchs,
  swissShowsGenerateButtonInCluster,
} from './swissGenerateNextRoundStructure';

const baseStage = (
  overrides: Partial<StructureStageHubSummary> = {},
): StructureStageHubSummary => ({
  stageId: 's1',
  name: 'Swiss',
  status: 'Ready',
  teamCount: 8,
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
  formatKind: 'Swiss',
  swissRoundCount: 3,
  matchdayCount: 0,
  ...overrides,
});

describe('swiss server blocker vs guidance priority', () => {
  it('hides generate cluster on Ready when round 1 is not generated yet', () => {
    const content = resolveAsideMatchsStripContent(
      baseStage({
        status: 'Ready',
        swissGenerateNextRound: {
          ready: false,
          blockerCodes: ['SwissStageNotRunning'],
          nextRoundIndex: 1,
          generatedRoundCount: 0,
          plannedRoundCount: 3,
        },
      }),
      null,
    );

    expect(content.showSwissNextRoundCluster).toBe(false);
  });

  it('shows server blockers in cluster instead of browser guidance when Running not ready', () => {
    const content = resolveAsideMatchsStripContent(
      baseStage({
        status: 'Running',
        swissGenerateNextRound: {
          ready: false,
          blockerCodes: ['SwissAwaitingRoundResults'],
          nextRoundIndex: 3,
          generatedRoundCount: 2,
          plannedRoundCount: 3,
        },
      }),
      null,
    );

    expect(content.showSwissNextRoundCluster).toBe(true);
    expect(content.showSwissGuidanceOnly).toBe(false);
  });
});

describe('swiss generate CTA in Ready', () => {
  it('does not show generate button in cluster on Ready', () => {
    const stage = baseStage({
      status: 'Ready',
      swissGenerateNextRound: {
        ready: false,
        blockerCodes: ['SwissStartPhaseForNextRound'],
        nextRoundIndex: 2,
        generatedRoundCount: 1,
        plannedRoundCount: 3,
      },
    });
    expect(swissShowsGenerateButtonInCluster(stage)).toBe(false);
    expect(swissReadyGenerateGuidanceBlockers(stage)).toEqual([
      'SwissStartPhaseForNextRound',
    ]);
  });
});

describe('isSwissAwaitingRoundResultsOnlyBlocker', () => {
  it('is true when Running Swiss has a single awaiting-results blocker', () => {
    expect(
      isSwissAwaitingRoundResultsOnlyBlocker(
        baseStage({
          status: 'Running',
          swissGenerateNextRound: {
            ready: false,
            blockerCodes: ['SwissAwaitingRoundResults'],
            nextRoundIndex: 2,
            generatedRoundCount: 1,
            plannedRoundCount: 3,
          },
        }),
      ),
    ).toBe(true);
  });

  it('is false when another blocker is present', () => {
    expect(
      isSwissAwaitingRoundResultsOnlyBlocker(
        baseStage({
          status: 'Running',
          swissGenerateNextRound: {
            ready: false,
            blockerCodes: [
              'SwissAwaitingRoundResults',
              'SwissPhaseRosterIncomplete',
            ],
            nextRoundIndex: 2,
            generatedRoundCount: 1,
            plannedRoundCount: 3,
          },
        }),
      ),
    ).toBe(false);
  });
});

describe('suspended Swiss stage', () => {
  it('keeps the generate cluster and its server blockers', () => {
    const stage = baseStage({
      status: 'Suspended',
      swissGenerateNextRound: {
        ready: false,
        blockerCodes: ['SwissAwaitingRoundResults'],
        nextRoundIndex: 2,
        generatedRoundCount: 1,
        plannedRoundCount: 3,
      },
    });

    expect(swissGenerateNextRoundClusterVisible(stage)).toBe(true);
    expect(swissServerBlockersDisplayedInMatchs(stage)).toBe(true);
    expect(swissShowsGenerateButtonInCluster(stage)).toBe(true);
  });
});

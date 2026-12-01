import { describe, expect, it } from 'vitest';
import type { StructureStageHubSummary } from '../../../types';
import { attachMatchProductionPresentation } from '../matchs/structureMatchProductionPresentation.testFixtures';
import { readyMatchProductionHub } from '../matchs/structureMatchProductionPresentation.testPayloads';
import {
  resolveShapedCupPlannedMatchSlots,
  shouldShowCupStartLaterRoundsHint,
} from './structureCupStartLaterRoundsHint';

const oneLegTieFormat = {
  numberOfLegs: 1,
  aggregateScoring: false,
  hasAwayGoalsRule: false,
  hasTieExtraTime: false,
  hasTiePenaltyShootout: false,
} as const;

const baseCupTreeRounds = [
  {
    cupTreeRoundNumber: 1,
    roundId: 'r1',
    name: 'QF',
    tieFormat: oneLegTieFormat,
    materializeEligibleCount: 4,
    materializeCommandEnabled: true,
  },
  {
    cupTreeRoundNumber: 2,
    roundId: 'r2',
    name: 'SF',
    tieFormat: oneLegTieFormat,
    materializeEligibleCount: 2,
    materializeCommandEnabled: true,
  },
  {
    cupTreeRoundNumber: 3,
    roundId: 'r3',
    name: 'F',
    tieFormat: oneLegTieFormat,
    materializeEligibleCount: 0,
    materializeCommandEnabled: false,
  },
  {
    cupTreeRoundNumber: 0,
    roundId: 'pf',
    name: 'PF',
    tieFormat: oneLegTieFormat,
    materializeEligibleCount: 0,
    materializeCommandEnabled: false,
  },
] satisfies StructureStageHubSummary['cupTreeRounds'];

function cupStage(
  overrides: Partial<StructureStageHubSummary> = {},
): StructureStageHubSummary {
  return {
    stageId: 'stage-1',
    name: 'Coupe',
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
    cupShape: {
      firstRoundConfrontations: 4,
      roundCount: 3,
      thirdPlace: true,
    },
    cupTreeRounds: baseCupTreeRounds,
    ...overrides,
  };
}

describe('resolveShapedCupPlannedMatchSlots', () => {
  it('counts competitive rounds and third place with per-round legs', () => {
    const slots = resolveShapedCupPlannedMatchSlots(
      { firstRoundConfrontations: 4, roundCount: 3, thirdPlace: true },
      baseCupTreeRounds,
    );
    expect(slots).toBe(8);
  });
});

describe('shouldShowCupStartLaterRoundsHint', () => {
  it('shows hint after round one only when primary gauge is partial', () => {
    const stage = attachMatchProductionPresentation(
      cupStage({ matchCount: 4 }),
      readyMatchProductionHub({
        primaryCurrent: 4,
        primaryCapacity: 8,
        primaryMessageCode: 'Partial',
      }),
    );
    expect(shouldShowCupStartLaterRoundsHint(stage)).toBe(true);
  });

  it('shows hint when third place is enabled and form is incomplete via gauge', () => {
    const stage = attachMatchProductionPresentation(
      cupStage({
        matchCount: 7,
        cupTreeRounds: baseCupTreeRounds.map((row) =>
          row.cupTreeRoundNumber === 0
            ? { ...row, materializeEligibleCount: 1 }
            : row,
        ),
      }),
      readyMatchProductionHub({
        primaryCurrent: 7,
        primaryCapacity: 8,
        primaryMessageCode: 'Partial',
      }),
    );
    expect(shouldShowCupStartLaterRoundsHint(stage)).toBe(true);
  });

  it('hides hint when primary gauge reports Complete', () => {
    const stage = attachMatchProductionPresentation(
      cupStage({ matchCount: 8 }),
      readyMatchProductionHub({
        primaryCurrent: 8,
        primaryCapacity: 8,
        primaryMessageCode: 'Complete',
        primaryMessageKind: 'success',
      }),
    );
    expect(shouldShowCupStartLaterRoundsHint(stage)).toBe(false);
  });

  it('hides hint for single-round chain without third place', () => {
    const chain = cupStage({
      status: 'Ready',
      cupShape: {
        firstRoundConfrontations: 4,
        roundCount: 1,
        thirdPlace: false,
      },
      cupTreeRounds: [
        {
          cupTreeRoundNumber: 1,
          roundId: 'r1',
          name: 'Tour 1',
          tieFormat: oneLegTieFormat,
          materializeEligibleCount: 0,
          materializeCommandEnabled: false,
        },
      ],
      matchCount: 0,
    });
    expect(shouldShowCupStartLaterRoundsHint(chain)).toBe(false);
  });

  it('in Draft uses matchCount against planned slots without hub production', () => {
    const draft = cupStage({
      status: 'Draft',
      matchCount: 4,
      matchProductionPresentation: null,
    });
    expect(shouldShowCupStartLaterRoundsHint(draft)).toBe(true);
  });

  it('does not imply Start is blocked — lifecycle may stay enabled', () => {
    const stage = attachMatchProductionPresentation(
      cupStage({
        lifecycle: { transition: { code: 'StartStage', enabled: true } },
      }),
      readyMatchProductionHub({
        primaryCurrent: 4,
        primaryCapacity: 8,
        primaryMessageCode: 'Partial',
      }),
    );
    expect(shouldShowCupStartLaterRoundsHint(stage)).toBe(true);
    expect(stage.lifecycle?.transition?.enabled).toBe(true);
  });
});

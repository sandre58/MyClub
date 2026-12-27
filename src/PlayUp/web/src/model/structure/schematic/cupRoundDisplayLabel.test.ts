import { beforeEach, describe, expect, it } from 'vitest';

import i18n from '../../../i18n';
import type {
  OverviewSportUnit,
  StructureStageHubSummary,
} from '../../../types';
import {
  cupRoundDistanceToFinal,
  displayCupRoundLabel,
  displayCupRoundLabelForHubRound,
  resolveOverviewSportUnitLabel,
} from './cupRoundDisplayLabel';

describe('cupRoundDisplayLabel', () => {
  let fr: ReturnType<typeof i18n.getFixedT<'structure'>>;
  let en: ReturnType<typeof i18n.getFixedT<'structure'>>;

  beforeEach(async () => {
    await i18n.changeLanguage('fr');
    fr = i18n.getFixedT('fr', 'structure');
    await i18n.changeLanguage('en');
    en = i18n.getFixedT('en', 'structure');
    await i18n.changeLanguage('fr');
    fr = i18n.getFixedT('fr', 'structure');
  });

  it('distance helper matches competitive index', () => {
    expect(cupRoundDistanceToFinal(3, 1)).toBe(2);
    expect(cupRoundDistanceToFinal(3, 3)).toBe(0);
  });

  it('third place uses translated petite finale label', async () => {
    expect(
      displayCupRoundLabel(
        { competitiveRoundCount: 3, cupTreeRoundNumber: 0 },
        fr,
      ),
    ).toBe('Petite finale');
    expect(
      displayCupRoundLabel(
        {
          competitiveRoundCount: 3,
          cupTreeRoundNumber: 0,
          language: 'en',
        },
        en,
      ),
    ).toBe('Third-place match');
  });

  const frByRounds: Record<number, string[]> = {
    1: ['Finale'],
    2: ['Demi-finales', 'Finale'],
    3: ['Quarts de finale', 'Demi-finales', 'Finale'],
    4: ['Huitièmes de finale', 'Quarts de finale', 'Demi-finales', 'Finale'],
    5: [
      'Seizièmes de finale',
      'Huitièmes de finale',
      'Quarts de finale',
      'Demi-finales',
      'Finale',
    ],
    6: [
      '32es de finale',
      'Seizièmes de finale',
      'Huitièmes de finale',
      'Quarts de finale',
      'Demi-finales',
      'Finale',
    ],
    7: [
      '64es de finale',
      '32es de finale',
      'Seizièmes de finale',
      'Huitièmes de finale',
      'Quarts de finale',
      'Demi-finales',
      'Finale',
    ],
    8: [
      'Tour 1',
      '64es de finale',
      '32es de finale',
      'Seizièmes de finale',
      'Huitièmes de finale',
      'Quarts de finale',
      'Demi-finales',
      'Finale',
    ],
  };

  it.each([1, 2, 3, 4, 5, 6, 7, 8] as const)(
    'French truth table for %i competitive rounds',
    (roundCount) => {
      const expected = frByRounds[roundCount];
      expected.forEach((label, index) => {
        expect(
          displayCupRoundLabel(
            {
              competitiveRoundCount: roundCount,
              cupTreeRoundNumber: index + 1,
              storedRoundName: roundCount === 1 ? undefined : 'Tour legacy',
            },
            fr,
          ),
        ).toBe(label);
      });
    },
  );

  const enByRounds: Record<number, string[]> = {
    1: ['Final'],
    2: ['Semi-finals', 'Final'],
    3: ['Quarter-finals', 'Semi-finals', 'Final'],
    4: ['Round of 16', 'Quarter-finals', 'Semi-finals', 'Final'],
    5: ['Round of 32', 'Round of 16', 'Quarter-finals', 'Semi-finals', 'Final'],
    6: [
      'Round of 64',
      'Round of 32',
      'Round of 16',
      'Quarter-finals',
      'Semi-finals',
      'Final',
    ],
    7: [
      'Round 1',
      'Round of 64',
      'Round of 32',
      'Round of 16',
      'Quarter-finals',
      'Semi-finals',
      'Final',
    ],
    8: [
      'Round 1',
      'Round 2',
      'Round of 64',
      'Round of 32',
      'Round of 16',
      'Quarter-finals',
      'Semi-finals',
      'Final',
    ],
  };

  it.each([1, 2, 3, 4, 5, 6, 7, 8] as const)(
    'English truth table for %i competitive rounds',
    (roundCount) => {
      const expected = enByRounds[roundCount];
      expected.forEach((label, index) => {
        expect(
          displayCupRoundLabel(
            {
              competitiveRoundCount: roundCount,
              cupTreeRoundNumber: index + 1,
              storedRoundName: roundCount === 1 ? undefined : 'Legacy round',
              language: 'en',
            },
            en,
          ),
        ).toBe(label);
      });
    },
  );

  it('ignores stored French names on multi-round trees', () => {
    expect(
      displayCupRoundLabel(
        {
          competitiveRoundCount: 3,
          cupTreeRoundNumber: 1,
          storedRoundName: 'Tour 1',
        },
        fr,
      ),
    ).toBe('Quarts de finale');
  });

  it('displayCupRoundLabelForHubRound replaces legacy stored names on hub rows', () => {
    const stage = {
      cupShape: {
        firstRoundConfrontations: 4,
        roundCount: 4,
        thirdPlace: false,
      },
      cupTreeRounds: [
        {
          roundId: 'final',
          cupTreeRoundNumber: 4,
          name: 'Tour 4',
        },
      ],
    } as StructureStageHubSummary;
    expect(displayCupRoundLabelForHubRound(stage, 'final', 'Tour 4', fr)).toBe(
      'Finale',
    );
    expect(
      displayCupRoundLabelForHubRound(
        {
          ...stage,
          cupShape: {
            firstRoundConfrontations: 2,
            roundCount: 1,
            thirdPlace: false,
          },
        },
        'final',
        'Tableau',
        fr,
      ),
    ).toBe('Tableau');
  });

  it('English byDistance.6 parity key is not used beyond namedMax (Round N)', () => {
    expect(
      displayCupRoundLabel(
        {
          competitiveRoundCount: 8,
          cupTreeRoundNumber: 2,
          storedRoundName: 'Legacy',
          language: 'en',
        },
        en,
      ),
    ).toBe('Round 2');
  });

  it('resolveOverviewSportUnitLabel uses computed round for sport units (English)', async () => {
    await i18n.changeLanguage('en');
    const tOverview = i18n.getFixedT('en', 'overview');
    const tStructure = i18n.getFixedT('en', 'structure');
    const unit = {
      unitKind: 'Round',
      unitKey: 'final',
      roundName: 'Tour 4',
      stageName: 'Cup',
      matchdayNumber: null,
    } as OverviewSportUnit;
    const stage = {
      cupShape: {
        firstRoundConfrontations: 4,
        roundCount: 4,
        thirdPlace: false,
      },
      cupTreeRounds: [
        {
          roundId: 'final',
          cupTreeRoundNumber: 4,
          name: 'Tour 4',
        },
      ],
    } as StructureStageHubSummary;
    expect(
      resolveOverviewSportUnitLabel(unit, stage, tOverview, tStructure),
    ).toBe('Final');
    await i18n.changeLanguage('fr');
  });

  it('resolveOverviewSportUnitLabel uses computed round for sport units', () => {
    const tOverview = i18n.getFixedT('fr', 'overview');
    const unit = {
      unitKind: 'Round',
      unitKey: 'final',
      roundName: 'Tour 4',
      stageName: 'Coupe',
      matchdayNumber: null,
    } as OverviewSportUnit;
    const stage = {
      cupShape: {
        firstRoundConfrontations: 4,
        roundCount: 4,
        thirdPlace: false,
      },
      cupTreeRounds: [
        {
          roundId: 'final',
          cupTreeRoundNumber: 4,
          name: 'Tour 4',
        },
      ],
    } as StructureStageHubSummary;
    expect(resolveOverviewSportUnitLabel(unit, stage, tOverview, fr)).toBe(
      'Finale',
    );
  });

  it('single-round cup keeps stored name', () => {
    expect(
      displayCupRoundLabel(
        {
          competitiveRoundCount: 1,
          cupTreeRoundNumber: 1,
          storedRoundName: 'Tableau unique',
        },
        fr,
      ),
    ).toBe('Tableau unique');
  });
});

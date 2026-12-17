import { describe, expect, it } from 'vitest';

import type { DynamicTranslate } from '../../../i18n/dynamicTranslate';
import type { StageSchematic } from '../../../types';
import {
  listLabeledPlaces,
  listSwissCaseChoices,
  swissDestinationHasCases,
} from './structurePlaceLabel';

const t = ((key: string, options?: Record<string, unknown>) => {
  if (key === 'fiche.swissNextRoundPreview.bye') return 'Exempt';
  if (key === 'place.swissExempt') {
    return `${String(options?.slot)} · ${String(options?.exempt)}`;
  }
  if (key === 'place.form') return 'Organisation';
  return key;
}) as DynamicTranslate;

function swissSchematic(): StageSchematic {
  return {
    stageId: 'swiss',
    competitionId: 'c',
    name: 'Suisse',
    status: 'Draft',
    formatKind: 'Swiss',
    connections: [],
    cases: [
      {
        formPosition: { kind: 'CupSlot', slotKey: 'S1', roundName: 'Tour 1' },
      },
      {
        formPosition: { kind: 'CupSlot', slotKey: 'S2', roundName: 'Tour 1' },
        feedOrigin: { kind: 'Direct' },
      },
      {
        formPosition: { kind: 'CupSlot', slotKey: 'S3', roundName: 'Exempt' },
        feedOrigin: { kind: 'Qualification', sourceStageId: 'groups' },
        placeable: false,
      },
    ],
  };
}

describe('listSwissCaseChoices', () => {
  it('lists S1..SN including Exempt and disables a hand-placed or already fed case', () => {
    const schematic = swissSchematic();
    expect(swissDestinationHasCases(schematic)).toBe(true);
    const choices = listSwissCaseChoices(schematic, t, new Set());
    expect(choices.map((choice) => choice.slotKey)).toEqual(['S1', 'S2', 'S3']);
    expect(choices[0]).toMatchObject({ label: 'S1', disabled: false });
    expect(choices[1]).toMatchObject({
      disabled: true,
      disabledReason: 'manual',
    });
    expect(choices[2]).toMatchObject({
      label: 'S3 · Exempt',
      disabled: true,
      disabledReason: 'fed',
    });
  });

  it('keeps the case already chosen on this path selectable', () => {
    const choices = listSwissCaseChoices(swissSchematic(), t, new Set(['S3']));
    expect(choices.find((choice) => choice.slotKey === 'S3')?.disabled).toBe(
      false,
    );
  });

  it('does not replace the form option used by Cup and Groups lists', () => {
    const cup = listLabeledPlaces(
      {
        ...swissSchematic(),
        formatKind: 'Cup',
        cases: [
          {
            formPosition: {
              kind: 'CupSlot',
              slotKey: 'S1',
              roundName: 'Finale',
              side: 'A',
            },
          },
        ],
      },
      t,
    );
    expect(cup.map((place) => place.label)).toEqual(['S1']);
    expect(listLabeledPlaces(swissSchematic(), t)[0]?.label).toBe(
      'Organisation',
    );
  });
});

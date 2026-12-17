import { describe, expect, it } from 'vitest';

import {
  applyDestinationToDraft,
  applySwissDestinationGrain,
  normalizeFormOnlyDestinationDraft,
  showsPopulationPlaceChoice,
  swissDestinationGrain,
} from './structureSortiesDestination';
import {
  emptyQualIntent,
  toApiIntent,
  type QualIntentDraft,
} from './structureQualificationDraft';

function swissDraft(overrides: Partial<QualIntentDraft> = {}): QualIntentDraft {
  return {
    ...applyDestinationToDraft(emptyQualIntent('swiss'), 'swiss', 'Swiss'),
    sourceKind: 'Overall',
    ...overrides,
  };
}

describe('Swiss destination grain', () => {
  it('keeps a new Swiss destination on the form', () => {
    const draft = applyDestinationToDraft(emptyQualIntent(), 'swiss', 'Swiss');
    expect(swissDestinationGrain(draft)).toBe('form');
    expect(draft.destinationForm).toBe(true);
    expect(draft.destinationSlotKeys).toEqual([]);
    expect(showsPopulationPlaceChoice('Swiss')).toBe(false);
    expect(showsPopulationPlaceChoice('Cup')).toBe(true);
    expect(showsPopulationPlaceChoice('Groups')).toBe(true);
  });

  it('does not convert an existing form relation when the editor opens', () => {
    const draft = swissDraft();
    const opened = normalizeFormOnlyDestinationDraft(draft, 'Swiss');
    expect(opened.destinationForm).toBe(true);
    expect(opened.destinationSlotKeys).toEqual([]);
    expect(toApiIntent(opened, 1).destinationForm).toBe(true);
    expect(toApiIntent(opened, 1).destinationSlotKeys).toBeNull();
  });

  it('keeps an existing case relation, including Exempt, without rewriting it to the form', () => {
    const draft = swissDraft({
      destinationForm: false,
      destinationSlotKeys: ['S3'],
    });
    const opened = normalizeFormOnlyDestinationDraft(draft, 'Swiss');
    expect(swissDestinationGrain(opened)).toBe('case');
    expect(toApiIntent(opened, 1)).toMatchObject({
      destinationForm: false,
      destinationSlotKeys: ['S3'],
    });
  });

  it('switches to a case only when the organizer asks', () => {
    const form = swissDraft();
    const asCase = applySwissDestinationGrain(form, 'case');
    expect(asCase.destinationForm).toBe(false);
    expect(asCase.destinationSlotKeys).toEqual([]);
    const back = applySwissDestinationGrain(
      { ...asCase, destinationSlotKeys: ['S1'] },
      'form',
    );
    expect(back.destinationForm).toBe(true);
    expect(toApiIntent(back, 1).destinationSlotKeys).toBeNull();
  });
});

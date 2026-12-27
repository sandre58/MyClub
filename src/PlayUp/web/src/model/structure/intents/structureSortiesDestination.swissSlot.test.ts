import { describe, expect, it } from 'vitest';
import { emptyQualIntent, toApiIntent } from './structureQualificationDraft';
import { normalizeFormOnlyDestinationDraft } from './structureSortiesDestination';

describe('Swiss slot destination on save', () => {
  it('keeps an existing Swiss case instead of rewriting it to the form', () => {
    const draft = {
      ...emptyQualIntent('swiss', 'place'),
      sourceKind: 'EachGroup' as const,
      destinationSlotKeys: ['S1'],
      destinationForm: false,
    };
    const kept = normalizeFormOnlyDestinationDraft(draft, 'Swiss');
    expect(kept.destinationSlotKeys).toEqual(['S1']);
    expect(kept.destinationForm).toBe(false);

    const api = toApiIntent(kept, 1, [{ id: 'g', name: 'A' }]);
    expect(api.destinationForm).toBe(false);
    expect(api.destinationSlotKeys).toEqual(['S1']);
  });

  it('still rewrites a Swiss population destination to the form', () => {
    const draft = emptyQualIntent('swiss', 'population');
    const normalized = normalizeFormOnlyDestinationDraft(draft, 'Swiss');
    expect(normalized.destinationForm).toBe(true);
    expect(normalized.destinationSlotKeys).toEqual([]);
  });
});

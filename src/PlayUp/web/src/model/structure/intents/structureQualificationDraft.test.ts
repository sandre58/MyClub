import { describe, expect, it } from 'vitest';
import {
  clampQualIntentRanks,
  emptyQualIntent,
  hasDuplicateSourceOccurrence,
  incompleteIntentReason,
  intentFromApi,
  isIntentComplete,
  ordinalRank,
  pathToSingletonIntent,
  summarizeIntentWho,
  summarizeIntentWhoParts,
  countUnmappedPlaceSlots,
  fillEmptyPlaceSlotKeys,
  resizeDestinationSlotKeys,
  syncPlaceSlotKeys,
  toApiIntent,
} from './structureQualificationDraft';

const groups = [
  { id: 'g1', name: 'Groupe A' },
  { id: 'g2', name: 'Groupe B' },
];

const heterogeneousCapacityGroups = [
  { id: 'g6', name: 'Groupe F', capacity: 6 },
  { id: 'g4', name: 'Groupe D', capacity: 4 },
];

describe('qualification rank bounds', () => {
  it('clampQualIntentRanks shrinks SingleGroup range when switching to a smaller group', () => {
    const draft = emptyQualIntent('dest');
    draft.sourceKind = 'SingleGroup';
    draft.groupId = 'g6';
    draft.groupName = 'Groupe F';
    draft.positionFrom = '2';
    draft.positionTo = '6';

    const clamped = clampQualIntentRanks(
      {
        ...draft,
        groupId: 'g4',
        groupName: 'Groupe D',
      },
      heterogeneousCapacityGroups,
    );

    expect(clamped.positionFrom).toBe('2');
    expect(clamped.positionTo).toBe('4');
  });

  it('clampQualIntentRanks shrinks EachGroup range to minimum group capacity', () => {
    const draft = emptyQualIntent('dest');
    draft.sourceKind = 'SingleGroup';
    draft.groupId = 'g6';
    draft.positionFrom = '2';
    draft.positionTo = '6';

    const clamped = clampQualIntentRanks(
      {
        ...draft,
        sourceKind: 'EachGroup',
        groupId: '',
        groupName: '',
      },
      heterogeneousCapacityGroups,
    );

    expect(clamped.positionFrom).toBe('2');
    expect(clamped.positionTo).toBe('4');
  });

  it('clampQualIntentRanks shrinks among selection when across place increases', () => {
    const acrossGroups = [
      { id: 'a', name: 'A', capacity: 3 },
      { id: 'b', name: 'B', capacity: 5 },
    ];
    const draft = emptyQualIntent('dest');
    draft.sourceKind = 'AcrossGroups';
    draft.acrossGroupsPosition = '1';
    draft.positionFrom = '1';
    draft.positionTo = '2';

    const clamped = clampQualIntentRanks(
      { ...draft, acrossGroupsPosition: '5' },
      acrossGroups,
    );

    expect(clamped.acrossGroupsPosition).toBe('5');
    expect(clamped.positionTo).toBe('1');
  });

  it('incompleteIntentReason rejects out-of-bounds SingleGroup ranks', () => {
    const draft = emptyQualIntent('dest');
    draft.sourceKind = 'SingleGroup';
    draft.groupId = 'g4';
    draft.groupName = 'Groupe D';
    draft.positionFrom = '2';
    draft.positionTo = '6';
    draft.destinationStageId = 'dest';

    expect(incompleteIntentReason(draft, heterogeneousCapacityGroups)).toBe(
      'Selection',
    );
  });

  it('incompleteIntentReason rejects AcrossGroups among count above eligible groups', () => {
    const acrossGroups = [
      { id: 'a', name: 'A', capacity: 3 },
      { id: 'b', name: 'B', capacity: 5 },
    ];
    const draft = emptyQualIntent('dest');
    draft.sourceKind = 'AcrossGroups';
    draft.acrossGroupsPosition = '5';
    draft.positionFrom = '1';
    draft.positionTo = '2';
    draft.destinationStageId = 'dest';

    expect(incompleteIntentReason(draft, acrossGroups)).toBe('Selection');
  });
});

describe('qualification duplicate source detection', () => {
  it('flags overlapping source occurrences across destinations (soft)', () => {
    const a = emptyQualIntent('sf');
    a.sourceKind = 'EachGroup';
    a.positionFrom = '1';
    a.positionTo = '1';

    const b = emptyQualIntent('final');
    b.sourceKind = 'EachGroup';
    b.positionFrom = '1';
    b.positionTo = '1';

    expect(hasDuplicateSourceOccurrence(a, [a, b], groups)).toBe(true);
    expect(hasDuplicateSourceOccurrence(b, [a, b], groups)).toBe(true);
    // Soft: does not block completeness
    expect(incompleteIntentReason(a, groups)).toBeNull();
    expect(isIntentComplete(a, groups)).toBe(true);
  });

  it('flags range overlap on the same source place', () => {
    const a = emptyQualIntent('sf');
    a.sourceKind = 'EachGroup';
    a.positionFrom = '1';
    a.positionTo = '1';

    const b = emptyQualIntent('sf');
    b.sourceKind = 'EachGroup';
    b.positionFrom = '1';
    b.positionTo = '2';

    expect(hasDuplicateSourceOccurrence(a, [a, b], groups)).toBe(true);
  });

  it('flags SingleGroup overlapping an EachGroup occurrence', () => {
    const each = emptyQualIntent('sf');
    each.sourceKind = 'EachGroup';
    each.positionFrom = '1';
    each.positionTo = '1';

    const single = emptyQualIntent('final');
    single.sourceKind = 'SingleGroup';
    single.groupId = 'g1';
    single.groupName = 'Groupe A';
    single.positionFrom = '1';
    single.positionTo = '1';

    expect(hasDuplicateSourceOccurrence(single, [each, single], groups)).toBe(
      true,
    );
  });

  it('ignores points condition when comparing sources', () => {
    const plain = emptyQualIntent('sf');
    plain.sourceKind = 'SingleGroup';
    plain.groupId = 'g1';
    plain.positionFrom = '1';
    plain.positionTo = '1';

    const gated = emptyQualIntent('final');
    gated.sourceKind = 'SingleGroup';
    gated.groupId = 'g1';
    gated.positionFrom = '1';
    gated.positionTo = '1';
    gated.conditionKind = 'points';
    gated.minimumPoints = '3';

    expect(hasDuplicateSourceOccurrence(plain, [plain, gated], groups)).toBe(
      true,
    );
  });

  it('does not flag distinct source places', () => {
    const a = emptyQualIntent('sf');
    a.sourceKind = 'SingleGroup';
    a.groupId = 'g1';
    a.positionFrom = '1';
    a.positionTo = '1';

    const b = emptyQualIntent('sf');
    b.sourceKind = 'SingleGroup';
    b.groupId = 'g1';
    b.positionFrom = '2';
    b.positionTo = '2';

    expect(hasDuplicateSourceOccurrence(a, [a, b], groups)).toBe(false);
  });

  it('ignores destination / Place when detecting duplicates', () => {
    const a = emptyQualIntent('sf', 'place');
    a.sourceKind = 'EachGroup';
    a.destinationSlotKeys = ['SF1-A', 'SF1-B'];
    a.positionFrom = '1';
    a.positionTo = '1';

    const b = emptyQualIntent('final', 'population');
    b.sourceKind = 'EachGroup';
    b.positionFrom = '1';
    b.positionTo = '1';

    expect(hasDuplicateSourceOccurrence(a, [a, b], groups)).toBe(true);
  });
});

describe('qualification Place destinationSlotKeys', () => {
  it('maps Place API intents with destinationSlotKeys', () => {
    const draft = intentFromApi({
      intentId: 'i1',
      order: 1,
      sourceKind: 'Overall',
      positionFrom: 1,
      positionTo: 2,
      destinationStageId: 'peer',
      destinationSlotKeys: ['SF1-A', 'SF1-B'],
    });
    expect(draft.targetKind).toBe('place');
    expect(draft.destinationSlotKeys).toEqual(['SF1-A', 'SF1-B']);
    expect(toApiIntent(draft, 1).destinationSlotKeys).toEqual([
      'SF1-A',
      'SF1-B',
    ]);
  });

  it('coerces legacy singular destinationSlotKey from API', () => {
    const draft = intentFromApi({
      intentId: 'i1',
      order: 1,
      sourceKind: 'Overall',
      positionFrom: 1,
      positionTo: 1,
      destinationStageId: 'peer',
      destinationSlotKey: 'SF1-A',
    } as import('../../../types').StructureQualificationIntent);
    expect(draft.targetKind).toBe('place');
    expect(draft.destinationSlotKeys).toEqual(['SF1-A']);
  });

  it('maps Population API intents to null slot keys', () => {
    const draft = intentFromApi({
      intentId: 'i1',
      order: 1,
      sourceKind: 'Overall',
      positionFrom: 1,
      positionTo: 1,
      destinationStageId: 'peer',
      destinationSlotKeys: null,
    });
    expect(draft.targetKind).toBe('population');
    expect(toApiIntent(draft, 1).destinationSlotKeys).toBeNull();
  });

  it('requires all Place slots filled and matching Expand count', () => {
    const draft = emptyQualIntent('peer', 'place');
    draft.sourceKind = 'Overall';
    draft.positionFrom = '1';
    draft.positionTo = '2';
    expect(incompleteIntentReason(draft, groups, true)).toBe('MultiSlot');
    draft.destinationSlotKeys = ['SF1-A'];
    expect(incompleteIntentReason(draft, groups, true)).toBe('MultiSlot');
    draft.destinationSlotKeys = ['SF1-A', ''];
    expect(incompleteIntentReason(draft, groups, true)).toBe('MultiSlot');
    draft.destinationSlotKeys = ['SF1-A', 'SF1-B'];
    expect(incompleteIntentReason(draft, groups, true)).toBeNull();
  });

  it('flags duplicate Place slot keys within an intent', () => {
    const draft = emptyQualIntent('peer', 'place');
    draft.sourceKind = 'Overall';
    draft.positionFrom = '1';
    draft.positionTo = '2';
    draft.destinationSlotKeys = ['SF1-A', 'SF1-A'];
    expect(incompleteIntentReason(draft, groups, true)).toBe('DuplicateSlot');
  });

  it('flags duplicate Place destinations across intents', () => {
    const a = emptyQualIntent('peer', 'place');
    a.sourceKind = 'Overall';
    a.positionFrom = '1';
    a.positionTo = '1';
    a.destinationSlotKeys = ['SF1-A'];
    const b = emptyQualIntent('peer', 'place');
    b.sourceKind = 'Overall';
    b.positionFrom = '2';
    b.positionTo = '2';
    b.destinationSlotKeys = ['SF1-A'];
    expect(incompleteIntentReason(a, groups, true, [a, b])).toBe(
      'DuplicatePlace',
    );
    expect(isIntentComplete(a, groups, true, [a, b])).toBe(false);
  });

  it('allows two intents to the same Population destination', () => {
    const a = emptyQualIntent('peer', 'population');
    a.sourceKind = 'Overall';
    a.positionFrom = '1';
    a.positionTo = '1';
    const b = emptyQualIntent('peer', 'population');
    b.sourceKind = 'Overall';
    b.positionFrom = '2';
    b.positionTo = '2';
    expect(incompleteIntentReason(a, groups, true, [a, b])).toBeNull();
  });

  it('blocks Place while destination places are unlabeled', () => {
    const draft = emptyQualIntent('peer', 'place');
    draft.sourceKind = 'Overall';
    draft.destinationSlotKeys = ['SF1-A'];
    expect(incompleteIntentReason(draft, groups, false)).toBe(
      'PlaceUnavailable',
    );
    expect(isIntentComplete(draft, groups, false)).toBe(false);
  });

  it('resizes destinationSlotKeys when Expand count changes', () => {
    expect(resizeDestinationSlotKeys(['A', 'B', 'C'], 2)).toEqual(['A', 'B']);
    expect(resizeDestinationSlotKeys(['A'], 3)).toEqual(['A', '', '']);
    expect(resizeDestinationSlotKeys(['A', 'B'], 2)).toEqual(['A', 'B']);

    const draft = emptyQualIntent('peer', 'place');
    draft.sourceKind = 'Overall';
    draft.positionFrom = '1';
    draft.positionTo = '2';
    draft.destinationSlotKeys = ['SF1-A', 'SF1-B'];
    draft.positionTo = '3';
    const grown = syncPlaceSlotKeys(draft, groups);
    expect(grown.destinationSlotKeys).toEqual(['SF1-A', 'SF1-B', '']);
    draft.positionTo = '1';
    draft.destinationSlotKeys = ['SF1-A', 'SF1-B', 'SF1-C'];
    const shrunk = syncPlaceSlotKeys(draft, groups);
    expect(shrunk.destinationSlotKeys).toEqual(['SF1-A']);
  });

  it('clears slot keys when switching to Population via sync', () => {
    const draft = emptyQualIntent('peer', 'place');
    draft.destinationSlotKeys = ['SF1-A'];
    draft.targetKind = 'population';
    expect(syncPlaceSlotKeys(draft, groups).destinationSlotKeys).toEqual([]);
  });

  it('fillEmptyPlaceSlotKeys fills only empties in available order', () => {
    expect(
      fillEmptyPlaceSlotKeys(
        ['R16-3', '', 'R16-1', ''],
        ['R16-1', 'R16-2', 'R16-3', 'R16-4'],
      ),
    ).toEqual(['R16-3', 'R16-2', 'R16-1', 'R16-4']);
  });

  it('countUnmappedPlaceSlots sums empty Place rows', () => {
    const a = emptyQualIntent('peer', 'place');
    a.sourceKind = 'Overall';
    a.positionFrom = '1';
    a.positionTo = '2';
    a.destinationSlotKeys = ['SF1-A', ''];
    expect(countUnmappedPlaceSlots([a], groups)).toBe(1);
  });

  it('maps Place API intents with destinationGroupIds (Groups A1)', () => {
    const draft = intentFromApi({
      intentId: 'i1',
      order: 1,
      sourceKind: 'Overall',
      positionFrom: 1,
      positionTo: 2,
      destinationStageId: 'peer',
      destinationGroupIds: ['grp-a', 'grp-b'],
    });
    expect(draft.targetKind).toBe('place');
    expect(draft.destinationGroupIds).toEqual(['grp-a', 'grp-b']);
    expect(draft.destinationSlotKeys).toEqual([]);
    expect(toApiIntent(draft, 1).destinationGroupIds).toEqual([
      'grp-a',
      'grp-b',
    ]);
    expect(toApiIntent(draft, 1).destinationSlotKeys).toBeNull();
  });

  it('allows duplicate group ids within an intent (no DuplicateSlot)', () => {
    const draft = emptyQualIntent('peer', 'place');
    draft.sourceKind = 'Overall';
    draft.positionFrom = '1';
    draft.positionTo = '2';
    draft.destinationGroupIds = ['grp-a', 'grp-a'];
    draft.destinationSlotKeys = [];
    expect(incompleteIntentReason(draft, groups, true)).toBeNull();
  });

  it('allows two intents to map Expand rows to the same group', () => {
    const a = emptyQualIntent('peer', 'place');
    a.sourceKind = 'Overall';
    a.positionFrom = '1';
    a.positionTo = '1';
    a.destinationGroupIds = ['grp-a'];
    a.destinationSlotKeys = [];
    const b = emptyQualIntent('peer', 'place');
    b.sourceKind = 'Overall';
    b.positionFrom = '2';
    b.positionTo = '2';
    b.destinationGroupIds = ['grp-a'];
    b.destinationSlotKeys = [];
    expect(incompleteIntentReason(a, groups, true, [a, b])).toBeNull();
    expect(isIntentComplete(a, groups, true, [a, b])).toBe(true);
  });

  it('resizes destinationGroupIds when Expand count changes', () => {
    const draft = emptyQualIntent('peer', 'place');
    draft.sourceKind = 'Overall';
    draft.positionFrom = '1';
    draft.positionTo = '2';
    draft.destinationGroupIds = ['grp-a', 'grp-b'];
    draft.destinationSlotKeys = [];
    draft.positionTo = '3';
    const grown = syncPlaceSlotKeys(draft, groups);
    expect(grown.destinationGroupIds).toEqual(['grp-a', 'grp-b', '']);
    expect(grown.destinationSlotKeys).toEqual([]);
  });

  it('clears group ids when switching to Population via sync', () => {
    const draft = emptyQualIntent('peer', 'place');
    draft.destinationGroupIds = ['grp-a'];
    draft.targetKind = 'population';
    expect(syncPlaceSlotKeys(draft, groups).destinationGroupIds).toEqual([]);
  });
});

describe('qualification single rank and points condition', () => {
  it('accepts a single-rank rule within declared capacities', () => {
    const draft = emptyQualIntent('dest');
    draft.positionFrom = '2';
    draft.positionTo = '2';

    expect(
      incompleteIntentReason(draft, heterogeneousCapacityGroups),
    ).toBeNull();
  });

  it('accepts minimum points of 0 and rejects a negative value', () => {
    const draft = emptyQualIntent('dest');
    draft.conditionKind = 'points';
    draft.minimumPoints = '0';
    expect(incompleteIntentReason(draft, groups)).toBeNull();

    draft.minimumPoints = '-1';
    expect(incompleteIntentReason(draft, groups)).toBe('Points');
  });

  it('keeps minimum points of 0 when reading intents and paths', () => {
    const fromIntent = intentFromApi({
      intentId: 'i1',
      order: 1,
      sourceKind: 'Overall',
      positionFrom: 1,
      positionTo: 1,
      destinationStageId: 'peer',
      minimumPoints: 0,
    });
    const fromPath = pathToSingletonIntent({
      rankingScope: 'Overall',
      selectionValue: 1,
      destinationStageId: 'peer',
      destinationSlotKey: '',
      minimumPoints: 0,
    } as import('../../../types').StructureQualificationPath);

    for (const draft of [fromIntent, fromPath]) {
      expect(draft.conditionKind).toBe('points');
      expect(draft.minimumPoints).toBe('0');
    }
  });
});

describe('qualification summaries', () => {
  const t = (key: string, options?: Record<string, unknown>) =>
    `${key.replace('qualification.summary.', '')} ${JSON.stringify(options ?? {})}`;

  it.each([
    [1, 'en', '1st'],
    [2, 'en', '2nd'],
    [3, 'en', '3rd'],
    [4, 'en', '4th'],
    [11, 'en', '11th'],
    [12, 'en', '12th'],
    [13, 'en', '13th'],
    [21, 'en', '21st'],
    [111, 'en', '111th'],
    [1, 'fr', '1er'],
    [2, 'fr', '2e'],
    [21, 'fr', '21e'],
  ])('writes the ordinal of %i in %s', (n, locale, expected) => {
    expect(ordinalRank(n, locale)).toBe(expected);
  });

  it.each([
    ['1', '1', 'acrossBest {"place":"3rd"}'],
    ['2', '2', 'acrossNth {"rank":"2nd","place":"3rd"}'],
    ['1', '2', 'acrossRange {"from":"1st","to":"2nd","place":"3rd"}'],
  ])('summarizes ranks %s to %s across groups', (from, to, expected) => {
    const draft = emptyQualIntent('dest');
    draft.sourceKind = 'AcrossGroups';
    draft.acrossGroupsPosition = '3';
    draft.positionFrom = from;
    draft.positionTo = to;

    expect(summarizeIntentWho(draft, 'en', t)).toBe(expected);
  });

  it('adds the points condition, including 0 points', () => {
    const draft = emptyQualIntent('dest');
    draft.sourceKind = 'Overall';
    draft.conditionKind = 'points';
    draft.minimumPoints = '0';

    expect(summarizeIntentWho(draft, 'en', t)).toBe(
      `withPoints ${JSON.stringify({ who: 'overall {"rank":"1st"}', points: 0 })}`,
    );
  });

  it.each([
    ['2', '2', '2nd'],
    ['2', '3', 'selectionPair {"from":"2nd","to":"3rd"}'],
    ['2', '4', 'selectionRange {"from":"2nd","to":"4th"}'],
  ])('summarizes the selection %s to %s', (from, to, expected) => {
    const draft = emptyQualIntent('dest');
    draft.positionFrom = from;
    draft.positionTo = to;

    expect(summarizeIntentWhoParts(draft, 'en', t).selection).toBe(expected);
  });
});

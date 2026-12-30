import { describe, expect, it } from 'vitest';
import type { SchematicCase, StructureEntry } from '../../../types';
import {
  canBatchAssignToGroup,
  canOfferGroupManualPlacement,
  canShowManualPlacementTargetMenu,
  canReplaceInGroup,
  countGroupReservedFeedSeats,
  entryGroupPlacementHint,
  firstGroupIdWithBatchCap,
  groupBatchCap,
  groupSeatCounter,
  listAvailableGroupEntries,
  listGroupManualTargets,
  listGroupMemberEntries,
  listGroupSelectTargets,
  resolveGroupStatusSuffix,
  orderBatchSelection,
  batchSelectionExceedsCapacity,
  memberEntryClearable,
  membershipAdditionLimit,
  purgeUnavailableSelection,
  resolveGroupDisplayLabel,
  resolveGroupSeatInteraction,
  resolveSeatLive,
} from './manualGroupPlacementUi';

const actions = ['AssignEntryToGroup', 'ClearEntryFromGroup'];

function place(partial: Partial<SchematicCase> = {}): SchematicCase {
  return {
    formPosition: {
      kind: 'GroupPlace',
      groupId: 'g-a',
      groupName: 'A',
      index: 1,
    },
    entry: null,
    assignment: null,
    seatMode: 'Editable',
    canClear: false,
    ...partial,
  };
}

describe('resolveGroupSeatInteraction', () => {
  it('places an empty editable seat when assign is allowed', () => {
    expect(resolveGroupSeatInteraction(place(), { actions })).toEqual({
      kind: 'place',
      reasonKey: 'placeInvite',
    });
  });

  it('locks an empty seat that has a match, a reservation, or a pending draw', () => {
    expect(
      resolveGroupSeatInteraction(place({ seatMode: 'MatchLocked' }), {
        actions,
      }),
    ).toEqual({ kind: 'locked', reasonKey: 'matchLocked' });
    expect(
      resolveGroupSeatInteraction(place({ seatMode: 'Reserved' }), { actions }),
    ).toEqual({ kind: 'locked', reasonKey: 'reserved' });
    expect(
      resolveGroupSeatInteraction(place({ seatMode: 'DrawPending' }), {
        actions,
      }),
    ).toEqual({ kind: 'locked', reasonKey: 'drawPending' });
  });

  it('edits an occupied editable seat that can be cleared, including excess and outside composition', () => {
    const occupied = place({
      entry: { entryId: 'e1', displayName: 'Alpha' },
      canClear: true,
    });
    expect(resolveGroupSeatInteraction(occupied, { actions })).toEqual({
      kind: 'edit',
      reasonKey: 'removeInvite',
    });
    expect(
      resolveGroupSeatInteraction(
        place({ ...occupied, excess: true, outsideComposition: true }),
        { actions },
      ),
    ).toEqual({ kind: 'edit', reasonKey: 'removeInvite' });
  });

  it('locks occupied seats that cannot be cleared', () => {
    const occupied = {
      entry: { entryId: 'e1', displayName: 'Alpha' },
      canClear: false as const,
    };
    expect(
      resolveGroupSeatInteraction(
        place({ ...occupied, seatMode: 'Editable' }),
        {
          actions,
        },
      ),
    ).toEqual({ kind: 'locked', reasonKey: 'clearLocked' });
    expect(
      resolveGroupSeatInteraction(
        place({ ...occupied, seatMode: 'QualProg' }),
        {
          actions,
        },
      ),
    ).toEqual({ kind: 'locked', reasonKey: 'qualProg' });
    expect(
      resolveGroupSeatInteraction(place({ ...occupied, seatMode: 'Draw' }), {
        actions,
      }),
    ).toEqual({ kind: 'locked', reasonKey: 'draw' });
    expect(
      resolveGroupSeatInteraction(
        place({ ...occupied, seatMode: 'DrawPending' }),
        { actions },
      ),
    ).toEqual({ kind: 'locked', reasonKey: 'drawPending' });
  });

  it('offers nothing without the group actions or without a seat mode', () => {
    const editable = place({
      entry: { entryId: 'e1', displayName: 'Alpha' },
      canClear: true,
    });
    expect(resolveGroupSeatInteraction(editable, { actions: [] })).toEqual({
      kind: 'none',
    });
    expect(
      resolveGroupSeatInteraction(place(), { actions: undefined }),
    ).toEqual({ kind: 'none' });
    expect(
      resolveGroupSeatInteraction(place({ seatMode: null }), { actions }),
    ).toEqual({ kind: 'none' });
    expect(
      resolveGroupSeatInteraction(
        place({
          formPosition: { kind: 'CupSlot', slotKey: 'A' },
          seatMode: 'Editable',
        }),
        { actions },
      ),
    ).toEqual({ kind: 'none' });
  });
});

describe('listAvailableGroupEntries', () => {
  const entries: StructureEntry[] = [
    { entryId: 'e1', displayName: 'Alpha', status: 'Active' },
    { entryId: 'e2', displayName: 'Bravo', status: 'Active' },
    { entryId: 'e3', displayName: 'Charlie', status: 'Active' },
  ];

  it('excludes teams already placed in any group and keeps composition order without pots', () => {
    const cases = [
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-b',
          groupName: 'B',
          index: 1,
        },
        entry: { entryId: 'e2', displayName: 'Bravo' },
      }),
    ];
    expect(
      listAvailableGroupEntries(
        { compositionEntryIds: ['e1', 'e2', 'e3'], compositionEntryPots: null },
        cases,
        entries,
      ).map((row) => row.entryId),
    ).toEqual(['e1', 'e3']);
    expect(
      listAvailableGroupEntries(
        { compositionEntryIds: ['e1', 'e3'] },
        [],
        entries,
      ).map((row) => [row.entryId, row.pot]),
    ).toEqual([
      ['e1', null],
      ['e3', null],
    ]);
  });

  it('builds a group placement hint for team tiles', () => {
    const cases = [
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index: 2,
        },
        entry: { entryId: 'e2', displayName: 'Bravo' },
      }),
    ];
    const t = (key: string, opts?: Record<string, unknown>) => {
      if (key === 'place.group' && opts) {
        return `Groupe ${opts.name}`;
      }
      return key;
    };
    expect(entryGroupPlacementHint(cases, 'e2', t)).toBe('Groupe A');
  });

  it('sorts by pot and then composition order', () => {
    const listed = listAvailableGroupEntries(
      {
        compositionEntryIds: ['e1', 'e2', 'e3'],
        compositionEntryPots: [
          { entryId: 'e1', pot: 2 },
          { entryId: 'e2', pot: 1 },
          { entryId: 'e3', pot: 1 },
        ],
      },
      [],
      entries,
    );
    expect(listed.map((row) => row.entryId)).toEqual(['e2', 'e3', 'e1']);
    expect(listed.map((row) => row.pot)).toEqual([1, 1, 2]);
  });
});

describe('resolveGroupDisplayLabel', () => {
  it('uses groupName from any seat, not only placeable targets', () => {
    const cases = [
      place({
        entry: { entryId: 'e1', displayName: 'Alpha' },
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index: 1,
        },
      }),
    ];
    expect(
      resolveGroupDisplayLabel(cases, 'g-a', (name) => `Groupe ${name}`),
    ).toBe('Groupe A');
  });
});

describe('listGroupManualTargets', () => {
  it('lists groups that expose at least one place interaction', () => {
    const cases = [
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index: 1,
        },
        entry: { entryId: 'e1', displayName: 'Alpha' },
      }),
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index: 2,
        },
      }),
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-b',
          groupName: 'B',
          index: 1,
        },
        entry: { entryId: 'e2', displayName: 'Bravo' },
      }),
    ];
    const targets = listGroupManualTargets(
      cases,
      actions,
      (name) => `Groupe ${name}`,
    );
    expect(targets.map((row) => row.groupId)).toEqual(['g-a']);
  });
});

describe('canBatchAssignToGroup', () => {
  it('requires AssignEntriesToGroup', () => {
    expect(
      canBatchAssignToGroup(['AssignEntryToGroup', 'AssignEntriesToGroup']),
    ).toBe(true);
    expect(canBatchAssignToGroup(['AssignEntryToGroup'])).toBe(false);
  });
});

describe('canReplaceInGroup', () => {
  it('detects ReplaceEntryInGroup in actions', () => {
    expect(canReplaceInGroup(['ReplaceEntryInGroup'])).toBe(true);
    expect(canReplaceInGroup([])).toBe(false);
  });
});

describe('groupBatchCap', () => {
  it('returns 0 when every seat is full', () => {
    const cases = [1, 2, 3, 4].map((index) =>
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index,
        },
        entry: { entryId: `e${index}`, displayName: `T${index}` },
      }),
    );
    expect(groupBatchCap(cases, 'g-a', actions)).toBe(0);
  });

  it('counts only editable empty seats without inbound feed', () => {
    const cases = [
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index: 1,
        },
        entry: { entryId: 'e1', displayName: 'A' },
      }),
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index: 2,
        },
        entry: { entryId: 'e2', displayName: 'B' },
      }),
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index: 3,
        },
        feedOrigin: { kind: 'Qualification', sourceStageId: 'src' },
      }),
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index: 4,
        },
      }),
    ];
    expect(groupBatchCap(cases, 'g-a', actions)).toBe(1);
  });

  it('returns 0 when the only empty seat is reserved or has a feed', () => {
    const cases = [
      ...[1, 2, 3].map((index) =>
        place({
          formPosition: {
            kind: 'GroupPlace',
            groupId: 'g-a',
            groupName: 'A',
            index,
          },
          entry: { entryId: `e${index}`, displayName: `T${index}` },
        }),
      ),
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index: 4,
        },
        seatMode: 'Reserved',
      }),
    ];
    expect(groupBatchCap(cases, 'g-a', actions)).toBe(0);
  });
});

describe('orderBatchSelection', () => {
  it('preserves display order regardless of click order', () => {
    const available = listAvailableGroupEntries(
      { compositionEntryIds: ['e1', 'e2', 'e3'] },
      [],
      [
        { entryId: 'e1', displayName: 'A', status: 'Active' },
        { entryId: 'e2', displayName: 'B', status: 'Active' },
        { entryId: 'e3', displayName: 'C', status: 'Active' },
      ],
    );
    expect(orderBatchSelection(available, ['e3', 'e1'])).toEqual(['e1', 'e3']);
  });
});

describe('purgeUnavailableSelection', () => {
  it('filters stale ids and reports how many were removed', () => {
    const available = [{ entryId: 'e1', displayName: 'A', pot: null }];
    expect(purgeUnavailableSelection(['e1', 'e2'], available)).toEqual({
      ids: ['e1'],
      removedCount: 1,
    });
  });
});

describe('resolveSeatLive', () => {
  it('finds the current schematic seat by group and index', () => {
    const seat2 = place({
      formPosition: {
        kind: 'GroupPlace',
        groupId: 'g-a',
        groupName: 'A',
        index: 2,
      },
      entry: { entryId: 'e2', displayName: 'B' },
    });
    expect(resolveSeatLive([place(), seat2], 'g-a', 2)?.entry?.entryId).toBe(
      'e2',
    );
  });
});

describe('listGroupMemberEntries', () => {
  it('lists occupants of the selected group only', () => {
    const cases = [
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index: 1,
        },
        entry: { entryId: 'e1', displayName: 'Alpha' },
      }),
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-b',
          groupName: 'B',
          index: 1,
        },
        entry: { entryId: 'e2', displayName: 'Bravo' },
      }),
    ];
    const listed = listGroupMemberEntries(
      { compositionEntryIds: ['e1', 'e2', 'e3'] },
      cases,
      'g-a',
      [
        { entryId: 'e1', displayName: 'Alpha', status: 'Active' },
        { entryId: 'e2', displayName: 'Bravo', status: 'Active' },
      ],
    );
    expect(listed.map((row) => row.entryId)).toEqual(['e1']);
  });
});

describe('countGroupReservedFeedSeats', () => {
  it('counts empty seats that carry a feed origin', () => {
    const cases = [
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index: 1,
        },
        feedOrigin: { kind: 'Qualification', sourceStageId: 'src' },
      }),
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index: 2,
        },
      }),
    ];
    expect(countGroupReservedFeedSeats(cases, 'g-a')).toBe(1);
  });
});

describe('resolveGroupStatusSuffix', () => {
  it('marks full groups complete and reserves empty locked seats', () => {
    const full = [1, 2, 3, 4].map((index) =>
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index,
        },
        entry: { entryId: `e${index}`, displayName: `T${index}` },
      }),
    );
    expect(resolveGroupStatusSuffix(full, 'g-a')).toBe('complete');

    const reserved = [
      ...full.slice(0, 3),
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index: 4,
        },
        seatMode: 'Reserved',
      }),
    ];
    expect(resolveGroupStatusSuffix(reserved, 'g-a')).toBe('reserved');

    const matchLocked = [
      ...full.slice(0, 3),
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index: 4,
        },
        seatMode: 'MatchLocked',
      }),
    ];
    expect(resolveGroupStatusSuffix(matchLocked, 'g-a')).toBe('match');

    const drawPending = [
      ...full.slice(0, 3),
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index: 4,
        },
        seatMode: 'DrawPending',
      }),
    ];
    expect(resolveGroupStatusSuffix(drawPending, 'g-a')).toBe('draw');
  });
});

describe('canShowManualPlacementTargetMenu', () => {
  it('stays visible when every group is full in Ready', () => {
    const cases = [1, 2, 3, 4].map((index) =>
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index,
        },
        entry: { entryId: `e${index}`, displayName: `T${index}` },
      }),
    );
    expect(
      canShowManualPlacementTargetMenu(
        {
          formatKind: 'Groups',
          status: 'Ready',
          actions: [...actions, 'SetGroupEntries'],
        },
        cases,
      ),
    ).toBe(true);
  });

  it('hides in Running', () => {
    expect(
      canShowManualPlacementTargetMenu(
        { formatKind: 'Groups', status: 'Running', actions },
        [],
      ),
    ).toBe(false);
  });

  it('hides Cup menu when schematic has only non-placeable slots', () => {
    expect(
      canShowManualPlacementTargetMenu(
        {
          formatKind: 'Cup',
          status: 'Draft',
          actions: ['AssignEntryToSlot'],
        },
        [
          {
            formPosition: { kind: 'CupSlot', slotKey: 'T2-P1-A' },
            placeable: false,
          },
        ],
      ),
    ).toBe(false);
  });

  it('shows Cup menu when at least one placeable slot exists', () => {
    expect(
      canShowManualPlacementTargetMenu(
        {
          formatKind: 'Cup',
          status: 'Draft',
          actions: ['AssignEntryToSlot'],
        },
        [
          { formPosition: { kind: 'CupSlot', slotKey: 'S1' } },
          {
            formPosition: { kind: 'CupSlot', slotKey: 'T2-P1-A' },
            placeable: false,
          },
        ],
      ),
    ).toBe(true);
  });
});

describe('canOfferGroupManualPlacement', () => {
  it('stays false when every group is full for manual assign', () => {
    const cases = [1, 2, 3, 4].map((index) =>
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index,
        },
        entry: { entryId: `e${index}`, displayName: `T${index}` },
      }),
    );
    expect(canOfferGroupManualPlacement(cases, actions)).toBe(false);
  });
});

describe('firstGroupIdWithBatchCap', () => {
  it('skips full groups in display order', () => {
    const cases = [
      ...[1, 2, 3, 4].map((index) =>
        place({
          formPosition: {
            kind: 'GroupPlace',
            groupId: 'g-a',
            groupName: 'A',
            index,
          },
          entry: { entryId: `a${index}`, displayName: `A${index}` },
        }),
      ),
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-b',
          groupName: 'B',
          index: 1,
        },
      }),
    ];
    expect(
      firstGroupIdWithBatchCap(cases, actions, (name) => `Groupe ${name}`),
    ).toBe('g-b');
  });
});

describe('listGroupSelectTargets', () => {
  it('includes groups without batch capacity for read-only selection', () => {
    const cases = [
      ...[1, 2, 3, 4].map((index) =>
        place({
          formPosition: {
            kind: 'GroupPlace',
            groupId: 'g-a',
            groupName: 'A',
            index,
          },
          entry: { entryId: `a${index}`, displayName: `A${index}` },
        }),
      ),
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-b',
          groupName: 'B',
          index: 1,
        },
      }),
    ];
    const options = listGroupSelectTargets(cases, (name) => `Groupe ${name}`);
    expect(options.map((row) => row.groupId)).toEqual(['g-a', 'g-b']);
    expect(options[0]?.suffix).toBe('complete');
  });
});

describe('groupSeatCounter', () => {
  it('counts every projected member against the declared group capacity', () => {
    const cases = [
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index: 1,
          capacity: 4,
        },
        entry: { entryId: 'e1', displayName: 'Alpha' },
      }),
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index: 2,
          capacity: 4,
        },
        entry: { entryId: 'e2', displayName: 'Bravo' },
      }),
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index: 3,
          capacity: 4,
        },
        entry: { entryId: 'e3', displayName: 'Charlie' },
      }),
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index: 4,
          capacity: 4,
        },
      }),
    ];
    expect(groupSeatCounter({ id: 'g-a' }, cases)).toEqual({
      occupied: 3,
      capacity: 4,
    });

    const excess = [
      ...cases.slice(0, 3),
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index: 4,
          capacity: 4,
        },
        entry: { entryId: 'e4', displayName: 'Delta' },
      }),
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId: 'g-a',
          groupName: 'A',
          index: 5,
          capacity: 4,
        },
        entry: { entryId: 'e5', displayName: 'Echo' },
        excess: true,
        outsideComposition: true,
      }),
    ];
    expect(groupSeatCounter({ id: 'g-a' }, excess)).toEqual({
      occupied: 5,
      capacity: 4,
    });
  });

  it('uses each group capacity on a heterogeneous [3, 5] phase', () => {
    const cases = [
      ...[1, 2, 3].map((index) =>
        place({
          formPosition: {
            kind: 'GroupPlace',
            groupId: 'g-a',
            groupName: 'A',
            index,
            capacity: 3,
          },
        }),
      ),
      ...[1, 2, 3, 4, 5].map((index) =>
        place({
          formPosition: {
            kind: 'GroupPlace',
            groupId: 'g-b',
            groupName: 'B',
            index,
            capacity: 5,
          },
        }),
      ),
    ];
    expect(groupSeatCounter({ id: 'g-a' }, cases)).toEqual({
      occupied: 0,
      capacity: 3,
    });
    expect(groupSeatCounter({ id: 'g-b' }, cases)).toEqual({
      occupied: 0,
      capacity: 5,
    });
  });
});

describe('membershipAdditionLimit', () => {
  const groupId = 'g-a';

  it('credits empty seats plus clearable removals only', () => {
    const cases = [
      place({ entry: { entryId: 'e1', displayName: 'A' }, canClear: true }),
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId,
          groupName: 'A',
          index: 2,
        },
        entry: { entryId: 'e2', displayName: 'B' },
        canClear: true,
      }),
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId,
          groupName: 'A',
          index: 3,
        },
        entry: { entryId: 'e3', displayName: 'C' },
        canClear: true,
      }),
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId,
          groupName: 'A',
          index: 4,
        },
        entry: { entryId: 'e4', displayName: 'D' },
        canClear: true,
      }),
    ];
    const expected = ['e1', 'e2', 'e3', 'e4'];
    const selected = ['e1', 'e2', 'e3'];
    expect(
      membershipAdditionLimit(0, cases, groupId, expected, selected, false),
    ).toBe(1);
    expect(
      membershipAdditionLimit(0, cases, groupId, expected, expected, false),
    ).toBe(0);
  });

  it('does not grant credit for clearable members still selected', () => {
    const cases = [1, 2, 3, 4].map((index) =>
      place({
        formPosition: {
          kind: 'GroupPlace',
          groupId,
          groupName: 'A',
          index,
        },
        entry: { entryId: `e${index}`, displayName: `T${index}` },
        canClear: true,
      }),
    );
    const expected = ['e1', 'e2', 'e3', 'e4'];
    const selected = ['e1', 'e2', 'e3', 'e4', 'e5'];
    expect(
      membershipAdditionLimit(0, cases, groupId, expected, selected, false),
    ).toBe(0);
  });
});

describe('batchSelectionExceedsCapacity', () => {
  it('blocks selections beyond capacity when the group was not in excess', () => {
    expect(
      batchSelectionExceedsCapacity(
        4,
        ['e1', 'e2', 'e3', 'e4'],
        ['e1', 'e2', 'e3', 'e4', 'e5'],
      ),
    ).toBe(true);
  });

  it('allows a full excess group that does not grow', () => {
    expect(
      batchSelectionExceedsCapacity(
        4,
        ['e1', 'e2', 'e3', 'e4', 'e5'],
        ['e1', 'e2', 'e3', 'e4', 'e5'],
      ),
    ).toBe(false);
  });

  it('blocks growing an excess group', () => {
    expect(
      batchSelectionExceedsCapacity(
        4,
        ['e1', 'e2', 'e3', 'e4', 'e5'],
        ['e1', 'e2', 'e3', 'e4', 'e5', 'e6'],
      ),
    ).toBe(true);
  });
});

describe('memberEntryClearable', () => {
  it('requires an editable seat with server clear permission', () => {
    expect(
      memberEntryClearable(
        [place({ entry: { entryId: 'e1', displayName: 'A' }, canClear: true })],
        'g-a',
        'e1',
      ),
    ).toBe(true);
    expect(
      memberEntryClearable(
        [
          place({
            entry: { entryId: 'e1', displayName: 'A' },
            seatMode: 'Draw',
          }),
        ],
        'g-a',
        'e1',
      ),
    ).toBe(false);
  });
});

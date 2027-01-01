import { describe, expect, it } from 'vitest';
import type {
  StructureBlockedInboundReason,
  StructureInboundComposition,
  StructureStageHubSummary,
} from '../../../types';
import {
  resolveCompositionBandResolvedGaugeStats,
  resolveCompositionResolvedSeatCount,
} from './compositionBandGauge';
import { listCompositionTeamRows } from './compositionTeamsInboundRows';
import {
  announcedArrival,
  announcedArrivalCounts,
  inboundSourceIdsWithState,
  resolveInboundSourceState,
} from './inboundSourceState';

function reason(
  overrides: Partial<StructureBlockedInboundReason>,
): StructureBlockedInboundReason {
  return {
    code: 'ManualAssignment',
    blockedStageId: 'dest',
    blockedStageName: 'Demi',
    fixtureIds: [],
    slotKey: 'S1',
    groupId: null,
    occupantEntryId: 'x',
    occupantName: 'X',
    occupantOrigin: 'Direct',
    occupantSourceName: null,
    correction: 'ClearManualSlot',
    drawCancelRequired: false,
    ...overrides,
  };
}

const composition: StructureInboundComposition = {
  configuredVolume: 3,
  resolvedCount: 1,
  rules: [
    {
      feedKey: 'q-src-1',
      sourceStageId: 'src',
      seats: [{ entryId: null, displayName: null, placed: false }],
      arrival: { entryId: 'a', displayName: 'A', state: 'ToApply' },
    },
    {
      // Progression seats are projected before they are applied.
      feedKey: 'p-src-P1-Winner',
      sourceStageId: 'src',
      seats: [{ entryId: 'b', displayName: 'B', placed: false }],
      arrival: { entryId: 'b', displayName: 'B', state: 'ToApply' },
    },
    {
      feedKey: 'q-src-3',
      sourceStageId: 'src',
      seats: [{ entryId: 'old', displayName: 'Old', placed: true }],
      arrival: { entryId: 'c', displayName: 'C', state: 'Blocked' },
    },
  ],
};

const blockedStage = (...reasons: StructureBlockedInboundReason[]) => ({
  stageId: 'dest',
  status: 'Ready' as const,
  blockedInboundSources: [
    {
      stageId: 'src',
      stageName: 'Poules',
      kind: 'Qualification' as const,
      reasons,
    },
  ],
});

describe('resolveInboundSourceState', () => {
  it.each([
    { reasons: [reason({})], expected: { kind: 'places', count: 1 } },
    {
      reasons: [
        reason({ code: 'SlotResultChanged', correction: 'ReplaceInPlace' }),
      ],
      expected: { kind: 'replacements', count: 1 },
    },
    {
      reasons: [reason({ correction: 'None' })],
      expected: { kind: 'teams', count: 1 },
    },
    {
      reasons: [reason({ code: 'GroupFull', feedKeys: ['a', 'b'] })],
      expected: { kind: 'teams', count: 2 },
    },
  ])('summarizes the blocked teams of this phase', ({ reasons, expected }) => {
    expect(
      resolveInboundSourceState(blockedStage(...reasons), 'src')?.issue,
    ).toEqual(expected);
  });

  it('reports this phase before another one', () => {
    const remote = reason({ blockedStageId: 'other' });
    expect(
      resolveInboundSourceState(blockedStage(remote, reason({})), 'src')?.issue,
    ).toEqual({ kind: 'places', count: 1 });
    expect(
      resolveInboundSourceState(blockedStage(remote), 'src')?.issue,
    ).toEqual({ kind: 'reason', reason: remote });
  });

  it('puts a permanent block before the teams that could be corrected', () => {
    const permanent = reason({
      code: 'DestinationCompleted',
      blockedStageId: 'other',
      correction: 'None',
    });
    expect(
      resolveInboundSourceState(blockedStage(reason({}), permanent), 'src')
        ?.issue,
    ).toEqual({ kind: 'reason', reason: permanent });
  });

  it('waits for the source before its first match, without any blocked reason', () => {
    const stage = {
      stageId: 'dest',
      status: 'Ready' as const,
      inboundComposition: {
        ...composition,
        sources: [{ stageId: 'src', finishedMatches: 0, plannedMatches: 12 }],
      },
    };
    expect(resolveInboundSourceState(stage, 'src')?.waiting).toEqual({
      progress: { finished: 0, planned: 12 },
    });
    expect(inboundSourceIdsWithState(stage)).toEqual(['src']);
  });

  it('has no state once everything is applied or the phase is completed', () => {
    expect(
      resolveInboundSourceState({ stageId: 'dest', status: 'Ready' }, 'src'),
    ).toBeNull();
    expect(
      inboundSourceIdsWithState({
        ...blockedStage(reason({})),
        status: 'Completed',
      }),
    ).toEqual([]);
  });
});

describe('announced teams', () => {
  it('counts each announced team once and leaves a replaced team out', () => {
    expect(
      announcedArrivalCounts({
        stageId: 'dest',
        status: 'Ready',
        inboundComposition: composition,
      }),
    ).toEqual({
      toApply: 2,
      blocked: 0,
      unresolved: 1,
    });
  });

  it.each([
    { code: 'ManualAssignment', shown: 'c' },
    { code: 'OtherPathOccupant', shown: 'c' },
    { code: 'SlotResultChanged', shown: undefined },
    { code: 'ResultChangedAfterApply', shown: undefined },
    { code: 'StaleOtherPathOccupant', shown: undefined },
  ])(
    'names the expected team of a held place unless its result has changed ($code)',
    ({ code, shown }) => {
      expect(
        announcedArrival(composition.rules[2], [reason({ code })])?.entryId,
      ).toBe(shown);
    },
  );

  it('names an applicable team even when its place shows the previous one', () => {
    const rule = composition.rules[2];
    expect(
      announcedArrival(
        { ...rule, arrival: { ...rule.arrival!, state: 'ToApply' } },
        undefined,
      )?.entryId,
    ).toBe('c');
  });

  it('adds announced teams to the displayed gauge only', () => {
    const stage = {
      stageId: 'dest',
      status: 'Ready' as const,
      inboundComposition: composition,
    };
    expect(resolveCompositionResolvedSeatCount(stage)).toBe(1);
    expect(resolveCompositionBandResolvedGaugeStats(stage, 4)).toEqual({
      resolved: 2,
      total: 4,
    });
  });

  it('names the announced team on its row without resolving the seat', () => {
    const rows = listCompositionTeamRows(
      'exploitation',
      { stageId: 'dest' } as StructureStageHubSummary,
      [{ entryId: 'a', displayName: 'A', status: 'Active' }],
      [
        {
          peerId: 'src',
          peerName: 'Poules',
          peerOrder: 0,
          volume: 1,
          rules: [
            {
              key: 'q-src-1',
              volume: 1,
              family: 'place',
              sortPrimary: 1,
              sortSecondary: '1',
              badge: '1er',
              badgeTone: 'accent',
              context: '',
            },
          ],
        },
      ],
      composition,
    );
    expect(rows?.[0]).toMatchObject({
      entry: { entryId: 'a' },
      seat: { resolved: false },
      arrivalEntryId: 'a',
    });
  });
});

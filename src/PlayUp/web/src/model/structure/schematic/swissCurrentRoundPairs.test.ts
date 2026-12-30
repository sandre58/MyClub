import { describe, expect, it } from 'vitest';

import type { MatchSummary, SchematicCase } from '../../../types';
import { swissCurrentRoundPairs } from './swissCurrentRoundPairs';

function place(
  index: number,
  entryId: string,
  displayName: string,
): SchematicCase {
  return {
    formPosition: { kind: 'RosterPlace', index },
    entry: { entryId, displayName },
    assignment: { entryId, displayName },
  };
}

function withdrawn(seat: SchematicCase): SchematicCase {
  return { ...seat, entry: { ...seat.entry!, status: 'Withdrawn' } };
}

function match(
  homeId: string,
  awayId: string,
  matchdayNumber: number,
  matchId = `${homeId}-${awayId}-${matchdayNumber}`,
): MatchSummary {
  return {
    matchId,
    stageId: 'stage-1',
    status: 'Scheduled',
    home: { entryId: homeId, displayName: homeId },
    away: { entryId: awayId, displayName: awayId },
    score: null,
    fixtureId: null,
    roundId: null,
    matchdayNumber,
  };
}

describe('swissCurrentRoundPairs', () => {
  const cases: SchematicCase[] = [
    place(1, 'e1', 'Un'),
    place(2, 'e2', 'Deux'),
    place(3, 'e3', 'Trois'),
    place(4, 'e4', 'Quatre'),
  ];

  it('builds pairs for round 1', () => {
    const result = swissCurrentRoundPairs(cases, [
      match('e1', 'e2', 1),
      match('e3', 'e4', 1),
    ]);
    expect(result).not.toBeNull();
    expect(result!.currentRoundNumber).toBe(1);
    expect(result!.pairs).toHaveLength(2);
    expect(result!.pairs[0]![0]!.entry?.entryId).toBe('e1');
    expect(result!.pairs[0]![1]!.entry?.entryId).toBe('e2');
    expect(result!.bye).toBeNull();
  });

  it('uses the highest matchday as the current round', () => {
    const result = swissCurrentRoundPairs(cases, [
      match('e1', 'e2', 1, 'm-r1'),
      match('e3', 'e4', 1, 'm-r1b'),
      match('e1', 'e3', 2, 'm-r2'),
      match('e2', 'e4', 2, 'm-r2b'),
    ]);
    expect(result!.currentRoundNumber).toBe(2);
    expect(result!.pairs).toHaveLength(2);
    expect(result!.pairs[0]![0]!.entry?.entryId).toBe('e1');
    expect(result!.pairs[0]![1]!.entry?.entryId).toBe('e3');
  });

  it('returns a bye when exactly one team has no match in the round', () => {
    const five = [...cases, place(5, 'e5', 'Cinq')];
    const result = swissCurrentRoundPairs(five, [
      match('e1', 'e2', 1),
      match('e3', 'e4', 1),
    ]);
    expect(result!.bye?.entry?.entryId).toBe('e5');
  });

  it('does not give the bye to a withdrawn team', () => {
    const result = swissCurrentRoundPairs(
      [...cases.slice(0, 2), withdrawn(cases[2]!)],
      [match('e1', 'e2', 2)],
    );
    expect(result!.pairs).toHaveLength(1);
    expect(result!.bye).toBeNull();
  });

  it('keeps the current round and its bye after a withdrawal', () => {
    const result = swissCurrentRoundPairs(
      [...cases.slice(0, 3), withdrawn(cases[3]!)],
      [
        match('e1', 'e2', 1),
        match('e3', 'e4', 1),
        match('e1', 'e3', 2, 'm-r2'),
      ],
    );
    expect(result!.currentRoundNumber).toBe(2);
    expect(result!.pairs).toHaveLength(1);
    expect(result!.bye?.entry?.entryId).toBe('e2');
  });

  it('keeps a withdrawn team in the match it has in the round', () => {
    const result = swissCurrentRoundPairs(
      [...cases.slice(0, 3), withdrawn(cases[3]!)],
      [match('e1', 'e2', 1), match('e3', 'e4', 1)],
    );
    expect(result!.pairs).toHaveLength(2);
  });

  it('keeps pairings when some matches in the round are already played', () => {
    const played: MatchSummary = {
      ...match('e1', 'e2', 1),
      status: 'Finished',
      score: { homeGoals: 2, awayGoals: 1 },
      resultType: 'Played',
    };
    const result = swissCurrentRoundPairs(cases, [
      played,
      match('e3', 'e4', 1, 'm-open'),
    ]);
    expect(result!.pairs).toHaveLength(2);
  });

  it('deduplicates two matches for the same pair in one round', () => {
    const result = swissCurrentRoundPairs(cases, [
      match('e1', 'e2', 1, 'leg-a'),
      match('e1', 'e2', 1, 'leg-b'),
      match('e3', 'e4', 1),
    ]);
    expect(result!.pairs).toHaveLength(2);
  });

  it('returns null when two teams are without a match', () => {
    const six = [...cases, place(5, 'e5', 'Cinq'), place(6, 'e6', 'Six')];
    expect(
      swissCurrentRoundPairs(six, [match('e1', 'e2', 1), match('e3', 'e4', 1)]),
    ).toBeNull();
  });

  it('returns null when a match side is empty', () => {
    const incomplete: MatchSummary = {
      ...match('e1', 'e2', 1),
      away: { entryId: null, displayName: null },
    };
    expect(swissCurrentRoundPairs(cases, [incomplete])).toBeNull();
  });

  it('returns null when a match references an unknown phase team', () => {
    expect(swissCurrentRoundPairs(cases, [match('e1', 'e9', 1)])).toBeNull();
  });

  it('returns null when a team appears in two pairings', () => {
    expect(
      swissCurrentRoundPairs(cases, [
        match('e1', 'e2', 1),
        match('e1', 'e3', 1, 'm-dup'),
      ]),
    ).toBeNull();
  });

  it('returns null when there are no matches', () => {
    expect(swissCurrentRoundPairs(cases, [])).toBeNull();
  });
});

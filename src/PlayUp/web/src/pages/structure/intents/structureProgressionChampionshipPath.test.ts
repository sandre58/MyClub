import { describe, expect, it } from 'vitest';
import {
  championshipTerminalRound,
  roundsWithFixtures,
  shapedCupTerminalRoundNumber,
} from './structureProgressionChampionshipPath';

function round(id: string, fixtureCount: number) {
  return {
    id,
    name: id,
    fixtures: Array.from({ length: fixtureCount }, (_, i) => ({
      id: `${id}-${i}`,
    })),
  };
}

describe('championshipTerminalRound', () => {
  it('returns the only round even without fixtures', () => {
    expect(
      championshipTerminalRound([{ id: 'entry', name: 'entry', fixtures: [] }])
        ?.id,
    ).toBe('entry');
  });

  it('returns the only round with fixtures', () => {
    expect(championshipTerminalRound([round('F', 1)])?.id).toBe('F');
  });

  it('ends the KO prefix at Finale before 3e place', () => {
    const rounds = [
      round('QF', 4),
      round('SF', 2),
      round('F', 1),
      round('3e', 1),
    ];
    expect(championshipTerminalRound(rounds)?.id).toBe('F');
  });

  it('uses the last round of a pure halving chain', () => {
    expect(
      championshipTerminalRound([
        round('R16', 8),
        round('QF', 4),
        round('SF', 2),
        round('F', 1),
      ])?.id,
    ).toBe('F');
  });

  it('skips empty rounds when multi-round', () => {
    expect(
      championshipTerminalRound([
        { id: 'empty', name: 'empty', fixtures: [] },
        round('F', 1),
      ])?.id,
    ).toBe('F');
  });

  it('returns null when multi-round and no fixtures', () => {
    expect(
      championshipTerminalRound([
        { id: 'a', name: 'a', fixtures: [] },
        { id: 'b', name: 'b', fixtures: [] },
      ]),
    ).toBeNull();
  });
});

describe('shapedCupTerminalRoundNumber', () => {
  it('returns competitive round count from cup shape', () => {
    expect(shapedCupTerminalRoundNumber({ roundCount: 4 })).toBe(4);
  });
});

describe('championshipTerminalRound shaped cup', () => {
  it('locks Winner to last competitive round without fixtures', () => {
    const rounds = [
      { id: 'r1', name: 'Tour 1', fixtures: [] },
      { id: 'r4', name: 'Finale', fixtures: [] },
    ];
    const map = new Map([
      ['r1', 1],
      ['r4', 4],
    ]);
    expect(
      championshipTerminalRound(rounds, {
        cupShape: { roundCount: 4 },
        cupTreeRoundNumberByRoundId: map,
      })?.id,
    ).toBe('r4');
  });
});

describe('roundsWithFixtures', () => {
  it('keeps mono-round without fixtures', () => {
    expect(
      roundsWithFixtures([{ id: 'only', name: 'only', fixtures: [] }]).map(
        (r) => r.id,
      ),
    ).toEqual(['only']);
  });

  it('filters empty rounds when multi-round', () => {
    expect(
      roundsWithFixtures([
        round('A', 2),
        { id: 'b', name: 'b', fixtures: [] },
      ]).map((r) => r.id),
    ).toEqual(['A']);
  });
});

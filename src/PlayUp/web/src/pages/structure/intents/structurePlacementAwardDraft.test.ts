import { describe, expect, it } from 'vitest';
import {
  areCardsComplete,
  awardedRankCount,
  cardsFromApiPaths,
  cardsToApiPaths,
  emptyPlacementCard,
  groupCardsByRound,
  hasNonContiguousRanks,
  incompleteCardReason,
  listPlacementSourceOptions,
  serializeCards,
  createNextPlacementCard,
} from './structurePlacementAwardDraft';

const known = new Set(['fix-1', 'fix-2']);

describe('structurePlacementAwardDraft', () => {
  it('catalogues BracketPair keys only (fixtures are not required)', () => {
    const options = listPlacementSourceOptions(
      [
        { pairKey: 'FINAL', slotAKey: 'F-A', slotBKey: 'F-B' },
        { pairKey: 'BRONZE', slotAKey: 'B-A', slotBKey: 'B-B' },
      ],
      [],
      (n) => `M${n}`,
    );
    expect(options.map((o) => o.id)).toEqual(['BRONZE', 'FINAL']);
    expect(
      listPlacementSourceOptions(
        [],
        [{ id: 'r1', name: 'F', fixtures: [] }],
        (n) => `M${n}`,
      ),
    ).toEqual([]);
  });

  it('catalogues BracketPairs in natural pair key order', () => {
    const options = listPlacementSourceOptions(
      [
        { pairKey: 'P10', slotAKey: 'S10-A', slotBKey: 'S10-B' },
        { pairKey: 'P2', slotAKey: 'S2-A', slotBKey: 'S2-B' },
        { pairKey: 'P1', slotAKey: 'S1-A', slotBKey: 'S1-B' },
        { pairKey: 'P11', slotAKey: 'S11-A', slotBKey: 'S11-B' },
      ],
      [],
      (n) => `M${n}`,
    );
    expect(options.map((o) => o.id)).toEqual(['P1', 'P2', 'P10', 'P11']);
  });

  it('groups Winner+Loser paths for the same fixture into one card', () => {
    const cards = cardsFromApiPaths([
      { sourcePairKey: 'fix-1', outcome: 'Winner', rank: 1 },
      { sourcePairKey: 'fix-1', outcome: 'Loser', rank: 2 },
      { sourcePairKey: 'fix-2', outcome: 'Winner', rank: 3 },
    ]);
    expect(cards).toHaveLength(2);
    expect(cards[0].sourcePairKey).toBe('fix-1');
    expect(cards[0].winnerRank).toBe('1');
    expect(cards[0].loserRank).toBe('2');
    expect(cards[1].sourcePairKey).toBe('fix-2');
    expect(cards[1].winnerRank).toBe('3');
    expect(cards[1].loserRank).toBe('');
  });

  it('expands cards to 0..2 Domain paths', () => {
    const card = emptyPlacementCard();
    card.sourcePairKey = 'fix-1';
    card.winnerRank = '1';
    card.loserRank = '2';
    expect(cardsToApiPaths([card])).toEqual([
      { sourcePairKey: 'fix-1', outcome: 'Winner', rank: 1 },
      { sourcePairKey: 'fix-1', outcome: 'Loser', rank: 2 },
    ]);

    card.loserRank = '';
    expect(cardsToApiPaths([card])).toEqual([
      { sourcePairKey: 'fix-1', outcome: 'Winner', rank: 1 },
    ]);
  });

  it('requires fixture and at least one rank for completeness', () => {
    const a = emptyPlacementCard();
    expect(incompleteCardReason(a, [a], known)).toBe('Fixture');

    a.sourcePairKey = 'fix-1';
    expect(incompleteCardReason(a, [a], known)).toBe('Placement');

    a.winnerRank = '1';
    expect(incompleteCardReason(a, [a], known)).toBeNull();
    expect(areCardsComplete([a], known)).toBe(true);
  });

  it('rejects unknown source even when the catalogue is empty (orphan awards)', () => {
    const emptyKnown = new Set<string>();
    const a = emptyPlacementCard();
    a.sourcePairKey = 'P2';
    a.winnerRank = '1';
    expect(incompleteCardReason(a, [a], emptyKnown)).toBe('UnknownFixture');
    expect(areCardsComplete([a], emptyKnown)).toBe(false);
    expect(areCardsComplete([], emptyKnown)).toBe(true);
  });

  it('rejects unknown source while other pairs remain (Cas B)', () => {
    const knownPartial = new Set(['P1']);
    const a = emptyPlacementCard();
    a.sourcePairKey = 'P2';
    a.winnerRank = '1';
    expect(incompleteCardReason(a, [a], knownPartial)).toBe('UnknownFixture');
  });

  it('rejects invalid ranks and unknown fixtures', () => {
    const a = emptyPlacementCard();
    a.sourcePairKey = 'fix-1';
    a.winnerRank = '0';
    expect(incompleteCardReason(a, [a], known)).toBe('Rank');

    a.winnerRank = '1';
    a.sourcePairKey = 'missing';
    expect(incompleteCardReason(a, [a], known)).toBe('UnknownFixture');
  });

  it('hard-blocks duplicate fixtures and duplicate ranks', () => {
    const a = emptyPlacementCard();
    a.sourcePairKey = 'fix-1';
    a.winnerRank = '1';
    const b = emptyPlacementCard();
    b.sourcePairKey = 'fix-1';
    b.loserRank = '2';
    expect(incompleteCardReason(a, [a, b], known)).toBe('DuplicateFixture');

    b.sourcePairKey = 'fix-2';
    b.winnerRank = '1';
    b.loserRank = '';
    expect(incompleteCardReason(a, [a, b], known)).toBe('DuplicateRank');
    expect(incompleteCardReason(b, [a, b], known)).toBe('DuplicateRank');
  });

  it('flags Winner and Loser sharing the same rank on one card', () => {
    const a = emptyPlacementCard();
    a.sourcePairKey = 'fix-1';
    a.winnerRank = '3';
    a.loserRank = '3';
    expect(incompleteCardReason(a, [a], known)).toBe('DuplicateRank');
  });

  it('counts awarded ranks and detects gaps between ranks (not missing 1)', () => {
    const a = emptyPlacementCard();
    a.sourcePairKey = 'fix-1';
    a.winnerRank = '1';
    a.loserRank = '2';
    const b = emptyPlacementCard();
    b.sourcePairKey = 'fix-2';
    b.winnerRank = '4';
    expect(awardedRankCount([a, b])).toBe(3);
    expect(hasNonContiguousRanks([a, b])).toBe(true);
    expect(hasNonContiguousRanks([a])).toBe(false);

    const bronze = emptyPlacementCard();
    bronze.sourcePairKey = 'fix-bronze';
    bronze.winnerRank = '3';
    bronze.loserRank = '4';
    expect(hasNonContiguousRanks([bronze])).toBe(false);
  });

  it('serializes for dirty detection without card ids', () => {
    const a = emptyPlacementCard();
    a.sourcePairKey = 'fix-1';
    a.winnerRank = '1';
    const b = { ...a, id: 'other' };
    expect(serializeCards([a])).toBe(serializeCards([b]));
  });

  it('groups cards by BracketPair keys; orphans at the end', () => {
    const rounds = [
      {
        id: 'r-final',
        name: 'Finale',
        fixtures: [],
      },
    ];

    const pairs = [
      { pairKey: 'P-bronze', slotAKey: 'B-A', slotBKey: 'B-B' },
      { pairKey: 'P-final', slotAKey: 'F-A', slotBKey: 'F-B' },
    ];

    const final = emptyPlacementCard();
    final.sourcePairKey = 'P-final';
    final.winnerRank = '1';
    final.loserRank = '2';

    const bronze = emptyPlacementCard();
    bronze.sourcePairKey = 'P-bronze';
    bronze.winnerRank = '3';
    bronze.loserRank = '4';

    const empty = emptyPlacementCard();
    const unknown = emptyPlacementCard();
    unknown.sourcePairKey = 'gone';
    unknown.winnerRank = '5';

    const sections = groupCardsByRound(
      [bronze, empty, final, unknown],
      rounds,
      pairs,
    );

    expect(sections).toHaveLength(2);
    expect(sections[0].roundName).toBe('Finale');
    expect(sections[0].cards.map((c) => c.sourcePairKey)).toEqual([
      'P-bronze',
      'P-final',
    ]);
    expect(sections[1].roundId).toBeNull();
    expect(sections[1].cards.map((c) => c.id)).toEqual([empty.id, unknown.id]);
  });

  it('prefills next card with first free fixture and lowest free ranks', () => {
    const fixtures = ['P1', 'P2', 'P3'];
    const first = createNextPlacementCard([], fixtures);
    expect(first.sourcePairKey).toBe('P1');
    expect(first.winnerRank).toBe('1');
    expect(first.loserRank).toBe('2');

    const second = createNextPlacementCard([first], fixtures);
    expect(second.sourcePairKey).toBe('P2');
    expect(second.winnerRank).toBe('3');
    expect(second.loserRank).toBe('4');

    const withGap = emptyPlacementCard();
    withGap.sourcePairKey = 'P1';
    withGap.winnerRank = '1';
    withGap.loserRank = '3';
    const afterGap = createNextPlacementCard([withGap], fixtures);
    expect(afterGap.sourcePairKey).toBe('P2');
    expect(afterGap.winnerRank).toBe('2');
    expect(afterGap.loserRank).toBe('4');

    const full = createNextPlacementCard(
      [
        { ...first, sourcePairKey: 'P1' },
        { ...second, sourcePairKey: 'P2' },
        {
          id: 'x',
          sourcePairKey: 'P3',
          winnerRank: '5',
          loserRank: '6',
        },
      ],
      fixtures,
    );
    expect(full.sourcePairKey).toBe('');
    expect(full.winnerRank).toBe('7');
    expect(full.loserRank).toBe('8');
  });
});

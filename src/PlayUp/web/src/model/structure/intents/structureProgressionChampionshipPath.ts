// -----------------------------------------------------------------------
// Championship-path terminal round for Prog Winner Sorties.
// Mirrors Domain ProgressionChampionshipPath (halving KO prefix).
// SoT: Winner = championship exit — not max(round list order).
// -----------------------------------------------------------------------

export type ChampionshipPathRound = {
  id: string;
  name: string;
  fixtures: readonly unknown[];
};

export type ShapedCupTerminalContext = {
  roundCount: number;
};

export function shapedCupTerminalRoundNumber(
  cupShape: ShapedCupTerminalContext,
): number {
  return cupShape.roundCount;
}

/**
 * Mono-round form: that round is terminal without fixtures.
 * Multi-round without fixtures → null (expected until fixtures exist).
 * Multi-round interim: longest classic KO prefix among rounds with fixtures
 * (halving). Remaining rounds (e.g. 3rd place after Final) excluded.
 * Shaped cup trees: terminal is the last competitive round even without fixtures.
 */
export function championshipTerminalRound<T extends ChampionshipPathRound>(
  rounds: readonly T[],
  context?: {
    cupShape?: ShapedCupTerminalContext | null;
    cupTreeRoundNumberByRoundId?: ReadonlyMap<
      string,
      number | null | undefined
    >;
  },
): T | null {
  if (context?.cupShape && context.cupTreeRoundNumberByRoundId) {
    const terminalNumber = shapedCupTerminalRoundNumber(context.cupShape);
    const terminal = rounds.find(
      (round) =>
        context.cupTreeRoundNumberByRoundId!.get(round.id) === terminalNumber,
    );
    if (terminal) {
      return terminal;
    }
  }
  if (rounds.length === 0) {
    return null;
  }
  if (rounds.length === 1) {
    return rounds[0]!;
  }

  const withFixtures = rounds.filter((r) => r.fixtures.length > 0);
  if (withFixtures.length === 0) {
    return null;
  }
  if (withFixtures.length === 1) {
    return withFixtures[0]!;
  }

  const prefix: T[] = [withFixtures[0]!];
  for (let i = 1; i < withFixtures.length; i++) {
    const previousCount = prefix[prefix.length - 1]!.fixtures.length;
    const current = withFixtures[i]!;
    if (previousCount > 1 && current.fixtures.length === previousCount / 2) {
      prefix.push(current);
      continue;
    }
    break;
  }
  return prefix[prefix.length - 1]!;
}

/** Rounds that can expand Sorties — fixtures and/or structural (all rounds when mono). */
export function roundsWithFixtures<T extends ChampionshipPathRound>(
  rounds: readonly T[],
): T[] {
  if (rounds.length === 1) {
    return [...rounds];
  }
  return rounds.filter((r) => r.fixtures.length > 0);
}

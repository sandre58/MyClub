import type {
  SchematicCase,
  SchematicConnection,
  StageSchematic,
} from '../../../types';
import { compareBracketPairKeys } from '../structureNaturalCompare';

export type PairLabel = {
  pairKey: string;
  matchNumber?: number;
};

/** Overlay from Structure materialize read (Cup only). */
export type CupPairProductionState = 'eligible' | 'incomplete';

/** Wire ordinal styling — materialized from schematic connection overlay. */
export type CupPairOrdinalState = CupPairProductionState | 'materialized';

export function cupChampionPairTerminal(
  columns: (SchematicCase | null)[][] | null | undefined,
  terminal: boolean,
): boolean {
  if (!terminal || !columns?.length) {
    return false;
  }
  const lastCol = columns[columns.length - 1];
  return (lastCol?.length ?? 0) === 2;
}

/**
 * Prefer authoritative round count (API / structure hub / fixtures).
 * Only infer from slot total when it matches a full multi-round tree
 * (14→3, 6→2) — never treat 8 first-round slots as 3 imaginary rounds.
 */
export function resolveCupRoundCount(
  cupShapeRoundCount: number | null | undefined,
  cupRoundCount: number | null | undefined,
  roundHint: number | null | undefined,
  connections: SchematicConnection[],
  slotTotal: number,
): number {
  if (cupShapeRoundCount != null && cupShapeRoundCount >= 1) {
    return cupShapeRoundCount;
  }
  if (cupRoundCount != null && cupRoundCount >= 1) {
    return cupRoundCount;
  }
  if (roundHint != null && roundHint >= 1) {
    return roundHint;
  }
  const fromConnections = new Set(connections.map((c) => c.roundOrder)).size;
  if (fromConnections >= 1) {
    return fromConnections;
  }
  return inferFullTreeCupRoundCount(slotTotal) ?? 1;
}

/** Full KO tree only: n = 2^(R+1) − 2 ⇒ R = log2(n+2) − 1. */
function inferFullTreeCupRoundCount(slotTotal: number): number | null {
  if (slotTotal < 2) {
    return null;
  }
  const power = Math.log2(slotTotal + 2);
  if (Number.isInteger(power) && power >= 2) {
    return power - 1;
  }
  return null;
}

/**
 * Classic KO: R rounds ⇒ first round has 2^R slots, then half each round
 * (total slots = 2^(R+1) − 2 when every round has slots).
 * Returns null when the case count does not match that structure.
 */
function slotKeySort(a: SchematicCase, b: SchematicCase): number {
  const keyA = a.formPosition.slotKey ?? '';
  const keyB = b.formPosition.slotKey ?? '';
  return keyA.localeCompare(keyB, undefined, { numeric: true });
}

/** Group cases by schematic roundOrder (shaped cup trees). */
export function partitionShapedCupColumns(
  cases: SchematicCase[],
): SchematicCase[][] | null {
  const byOrder = new Map<number, SchematicCase[]>();
  for (const c of cases) {
    const order = c.formPosition.roundOrder;
    if (order == null) {
      continue;
    }
    const list = byOrder.get(order) ?? [];
    list.push(c);
    byOrder.set(order, list);
  }
  const orders = [...byOrder.keys()].sort((a, b) => a - b);
  if (orders.length < 1) {
    return null;
  }
  return orders.map((order) => (byOrder.get(order) ?? []).sort(slotKeySort));
}

export function partitionCupRoundCases(
  cases: SchematicCase[],
  roundCount: number,
): (SchematicCase | null)[][] | null {
  if (roundCount < 1 || cases.length === 0) {
    return null;
  }

  const firstRoundSlots = 2 ** roundCount;
  const allRoundsSlots = 2 * firstRoundSlots - 2;

  if (cases.length === allRoundsSlots) {
    const columns: (SchematicCase | null)[][] = [];
    let offset = 0;
    let size = firstRoundSlots;
    for (let r = 0; r < roundCount; r += 1) {
      columns.push(cases.slice(offset, offset + size));
      offset += size;
      size /= 2;
    }
    return columns;
  }

  if (cases.length === firstRoundSlots) {
    const columns: (SchematicCase | null)[][] = [cases];
    let size = firstRoundSlots / 2;
    for (let r = 1; r < roundCount; r += 1) {
      columns.push(Array.from({ length: size }, () => null));
      size /= 2;
    }
    return columns;
  }

  return null;
}

/** Domain label from a schematic connection — never invent ordinals. */
export function labelFromConnection(
  conn: SchematicConnection | undefined,
): PairLabel | null {
  if (!conn) {
    return null;
  }
  if (conn.pairKey?.trim()) {
    return { pairKey: conn.pairKey.trim() };
  }
  return null;
}

/**
 * Read-model structural relation for two leaves — never invent from case order.
 */
export function connectionForLeaves(
  roundConns: SchematicConnection[],
  caseA: SchematicCase | null,
  caseB: SchematicCase | null,
): SchematicConnection | undefined {
  const fixtureId = caseA?.formPosition.fixtureId;
  if (fixtureId && fixtureId === caseB?.formPosition.fixtureId) {
    const byFixture = roundConns.find((c) => c.fixtureId === fixtureId);
    if (byFixture) {
      return byFixture;
    }
  }
  const keyA = caseA?.formPosition.slotKey;
  const keyB = caseB?.formPosition.slotKey;
  if (!keyA || !keyB) {
    return undefined;
  }
  return roundConns.find(
    (c) =>
      (c.slotAKey === keyA && c.slotBKey === keyB) ||
      (c.slotAKey === keyB && c.slotBKey === keyA),
  );
}

function pairProductionState(
  label: PairLabel,
  states?: Readonly<Record<string, CupPairProductionState>>,
): CupPairProductionState | undefined {
  if (!states) {
    return undefined;
  }
  return states[label.pairKey];
}

export function resolvePairOrdinalState(
  conn: SchematicConnection | undefined,
  label: PairLabel,
  states?: Readonly<Record<string, CupPairProductionState>>,
): CupPairOrdinalState | undefined {
  if (conn?.fixtureId) {
    return 'materialized';
  }
  return pairProductionState(label, states);
}

/**
 * Orders bracket leaves by real first-round pairings (match number order),
 * appending unpaired cases in their original order. No pairing is invented.
 */
function orderLeafCases(
  cases: SchematicCase[],
  firstRoundConnections: SchematicConnection[],
): SchematicCase[] {
  if (firstRoundConnections.length === 0) return cases;

  const bySlotKey = new Map<string, SchematicCase>();
  const byFixtureSide = new Map<string, SchematicCase>();
  for (const c of cases) {
    if (c.formPosition.slotKey) bySlotKey.set(c.formPosition.slotKey, c);
    if (c.formPosition.fixtureId && c.formPosition.side) {
      byFixtureSide.set(
        `${c.formPosition.fixtureId}|${c.formPosition.side}`,
        c,
      );
    }
  }

  const ordered: SchematicCase[] = [];
  const used = new Set<SchematicCase>();
  const sorted = [...firstRoundConnections].sort((a, b) => {
    const byMatch = a.matchNumber - b.matchNumber;
    if (byMatch !== 0) {
      return byMatch;
    }
    return compareBracketPairKeys(a.pairKey ?? '', b.pairKey ?? '');
  });
  for (const conn of sorted) {
    const a =
      (conn.slotAKey ? bySlotKey.get(conn.slotAKey) : undefined) ??
      (conn.fixtureId ? byFixtureSide.get(`${conn.fixtureId}|A`) : undefined);
    const b =
      (conn.slotBKey ? bySlotKey.get(conn.slotBKey) : undefined) ??
      (conn.fixtureId ? byFixtureSide.get(`${conn.fixtureId}|B`) : undefined);
    if (!a || !b || used.has(a) || used.has(b)) continue;
    ordered.push(a, b);
    used.add(a);
    used.add(b);
  }

  if (ordered.length === 0) return cases;
  for (const c of cases) {
    if (!used.has(c)) ordered.push(c);
  }
  return ordered;
}

export function buildSingleColumnFromSchematic(
  schematic: StageSchematic,
): (SchematicCase | null)[][] | null {
  const roundOrders = [
    ...new Set(schematic.connections.map((c) => c.roundOrder)),
  ].sort((a, b) => a - b);
  const firstRoundOrder = roundOrders[0] ?? 0;
  const ordered = orderLeafCases(
    schematic.cases,
    schematic.connections.filter((c) => c.roundOrder === firstRoundOrder),
  );
  if (ordered.length < 1) {
    return null;
  }
  return [ordered];
}

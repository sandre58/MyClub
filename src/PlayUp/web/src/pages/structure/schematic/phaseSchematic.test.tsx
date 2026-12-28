import { act, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import { TOOLTIP_DELAY_OPEN_MS } from '@myclub/design-system';
import i18n from '../../../i18n';
import type {
  StageSchematic,
  StructureResolutionOccupant,
} from '../../../types';
import { CascadeReplaceContext } from '../resolution/structureCascadeReplaceContext';
import { buildStructureResolutionOccupantIndex } from '../../../model/structure/resolution/structureResolutionOccupants';
import { buildCupColumnYsForColumns } from '../../../model/structure/schematic/cupSchematicColumnGeometry';
import {
  cupPairOrdinalAnchorX,
  cupJunctionX,
  cupSchematicPairOrdinalShortLabel,
  CUP_PAIR_ORDINAL_JUNCTION_MARGIN,
  cupPairWireExitEndX,
  cupTerminalWireEndX,
  lastHorizontalWireSegment,
  parseWirePath,
  pathHasHorizontalToX,
} from '../../../model/structure/schematic/cupSchematicFeedWireGeometry';
import hostFixture from './fixtures/cup-schematic-8-4-draft.host.json';
import {
  cupColumnYsWithHeaderOffset,
  cupMetrics,
  measureCupMultiSize,
} from '../../../model/structure/schematic/cupSchematicCupMetrics';
import { PhaseSchematic } from './phaseSchematic';
import { buildSchematicCaseTooltipModel } from '../../../model/structure/schematic/phaseSchematicTooltip';

await i18n.changeLanguage('fr');

class ResizeObserverStub {
  observe() {}
  unobserve() {}
  disconnect() {}
}
globalThis.ResizeObserver =
  globalThis.ResizeObserver ?? (ResizeObserverStub as typeof ResizeObserver);

function cupSlot(slotKey: string, roundOrder: number) {
  return {
    formPosition: {
      kind: 'CupSlot' as const,
      slotKey,
      roundOrder,
    },
    entry: null,
    assignment: null,
  };
}

function cupConnection(
  roundOrder: number,
  slotAKey: string,
  slotBKey: string,
  pairKey: string,
) {
  return {
    fixtureId: null,
    roundOrder,
    slotAKey,
    slotBKey,
    matchNumber: 0,
    pairKey,
  };
}

function visibleFeedWires(feedWires: NonNullable<StageSchematic['feedWires']>) {
  return feedWires.filter((wire) => wire.outcome !== 'Loser');
}

function renderFeedWireCount(
  cupShape: NonNullable<StageSchematic['cupShape']>,
  cases: StageSchematic['cases'],
  connections: StageSchematic['connections'],
  feedWires: NonNullable<StageSchematic['feedWires']>,
) {
  const { container } = render(
    <PhaseSchematic
      schematic={cupSchematic({ cupShape, cases, connections, feedWires })}
    />,
  );
  expect(container.querySelectorAll('.schematic-cup__feed-wire')).toHaveLength(
    visibleFeedWires(feedWires).length,
  );
  expect(
    container.querySelectorAll(
      '.schematic-cup__feed-wire[data-feed-outcome="Loser"]',
    ),
  ).toHaveLength(0);
}

function cupOrdinalVisibleText(el: Element): string {
  return [...el.childNodes]
    .filter((node) => node.nodeType === Node.TEXT_NODE)
    .map((node) => node.textContent ?? '')
    .join('')
    .trim();
}

function cupWireOrdinal(pairKey: string): Element | null {
  return document.querySelector(
    `.schematic-cup__pair-ordinal[aria-label="${pairKey}"]`,
  );
}

/** Mirror server `placeable` on multi-round cup tree host fixtures. */
function withCupPlaceableFlags(schematic: StageSchematic): StageSchematic {
  return {
    ...schematic,
    cases: schematic.cases.map((place) => {
      if (place.formPosition.kind !== 'CupSlot') {
        return place;
      }
      const slotKey = place.formPosition.slotKey?.trim() ?? '';
      if (/^S\d+$/.test(slotKey)) {
        return place;
      }
      if (
        slotKey.startsWith('T2-') ||
        slotKey.startsWith('T3-') ||
        slotKey.startsWith('PF-')
      ) {
        return { ...place, placeable: false };
      }
      return place;
    }),
  };
}

function cupSchematic(overrides?: Partial<StageSchematic>): StageSchematic {
  return {
    stageId: 's1',
    competitionId: 'c1',
    name: 'KO',
    status: 'Draft',
    formatKind: 'Cup',
    cases: [
      {
        formPosition: { kind: 'CupSlot', slotKey: 'A' },
        entry: null,
        assignment: null,
      },
      {
        formPosition: { kind: 'CupSlot', slotKey: 'B' },
        entry: { entryId: 'e1', displayName: 'Alpha' },
        assignment: {
          entryId: 'e1',
          displayName: 'Alpha',
        },
      },
    ],
    connections: [],
    ...overrides,
  };
}

describe('PhaseSchematic', () => {
  it('does not invent pair labels without connections', () => {
    const { container } = render(<PhaseSchematic schematic={cupSchematic()} />);
    expect(container.querySelector('.schematic-cup__match-n')).toBeNull();
    expect(container.querySelector('.schematic-cup__pair-ordinal')).toBeNull();
  });

  it('draws a terminal wire from the single-round junction toward the trophy', () => {
    const metrics = {
      slotH: 48,
      pairGap: 6,
      groupGap: 16,
      colGap: 88,
      slotColW: 148,
    };
    const expectedEnd = cupTerminalWireEndX(0, metrics);
    const { container } = render(
      <PhaseSchematic
        terminal
        schematic={cupSchematic({
          cupShape: {
            firstRoundConfrontations: 1,
            roundCount: 1,
            thirdPlace: false,
          },
          cases: [cupSlot('S1', 0), cupSlot('S2', 0)],
          connections: [cupConnection(0, 'S1', 'S2', 'P1')],
        })}
      />,
    );
    expect(container.querySelector('.schematic-cup__trophy')).not.toBeNull();
    const line = container.querySelector('.schematic-cup__wire-line');
    expect(line).not.toBeNull();
    const d = line!.getAttribute('d') ?? '';
    let lastX = 0;
    for (const seg of parseWirePath(d)) {
      if (seg.kind === 'M') {
        lastX = seg.x;
      } else if (seg.kind === 'H') {
        lastX = seg.x2;
      }
    }
    expect(lastX).toBe(expectedEnd);
  });

  it('keeps separate junctions without trophy when one round has several pairs', () => {
    const metrics = {
      slotH: 48,
      pairGap: 6,
      groupGap: 16,
      colGap: 88,
      slotColW: 148,
    };
    const expectedEnd = cupTerminalWireEndX(0, metrics);
    const exitEnd = cupPairWireExitEndX(0, 0, metrics, false);
    const cases = Array.from({ length: 8 }, (_, i) => cupSlot(`S${i + 1}`, 0));
    const connections = [
      cupConnection(0, 'S1', 'S2', 'P1'),
      cupConnection(0, 'S3', 'S4', 'P2'),
      cupConnection(0, 'S5', 'S6', 'P3'),
      cupConnection(0, 'S7', 'S8', 'P4'),
    ];
    const { container } = render(
      <PhaseSchematic
        terminal
        schematic={cupSchematic({
          cupShape: {
            firstRoundConfrontations: 4,
            roundCount: 1,
            thirdPlace: false,
          },
          cases,
          connections,
        })}
      />,
    );
    expect(container.querySelector('.schematic-cup__trophy')).toBeNull();
    expect(cupWireOrdinal('P1')).not.toBeNull();
    expect(cupWireOrdinal('P4')).not.toBeNull();
    const wireDs = [
      ...container.querySelectorAll('.schematic-cup__wire-line'),
    ].map((el) => el.getAttribute('d') ?? '');
    expect(wireDs.some((d) => pathHasHorizontalToX(d, expectedEnd))).toBe(
      false,
    );
    expect(wireDs.length).toBe(4);
    for (const d of wireDs) {
      expect((d.match(/V/g) ?? []).length).toBe(1);
      const outgoing = lastHorizontalWireSegment(d);
      expect(outgoing?.x2).toBeCloseTo(exitEnd, 0);
    }
    const p1 = cupWireOrdinal('P1')!;
    expect(p1).not.toBeNull();
    const junction = cupJunctionX(0, metrics, 0);
    const labelX = Number(p1.getAttribute('x'));
    expect(labelX).toBeCloseTo(cupPairOrdinalAnchorX(junction), 0);
    expect(p1.getAttribute('text-anchor')).toBe('end');
    expect(p1.getAttribute('dominant-baseline')).toBe('middle');
  });

  it('shows trophy wire only for a single terminal pair', () => {
    const metrics = {
      slotH: 48,
      pairGap: 6,
      groupGap: 16,
      colGap: 88,
      slotColW: 148,
    };
    const expectedEnd = cupTerminalWireEndX(0, metrics);
    const { container } = render(
      <PhaseSchematic
        terminal
        schematic={cupSchematic({
          cupShape: {
            firstRoundConfrontations: 1,
            roundCount: 1,
            thirdPlace: false,
          },
          cases: [cupSlot('S1', 0), cupSlot('S2', 0)],
          connections: [cupConnection(0, 'S1', 'S2', 'P1')],
        })}
      />,
    );
    expect(container.querySelector('.schematic-cup__trophy')).not.toBeNull();
    const wireDs = [
      ...container.querySelectorAll('.schematic-cup__wire-line'),
    ].map((el) => el.getAttribute('d') ?? '');
    expect(wireDs.some((d) => pathHasHorizontalToX(d, expectedEnd))).toBe(true);
  });

  it('shows PairKey on wire when connection is materialized (no redundant Match #)', () => {
    render(
      <PhaseSchematic
        schematic={cupSchematic({
          connections: [
            {
              fixtureId: 'f1',
              roundOrder: 0,
              slotAKey: 'A',
              slotBKey: 'B',
              matchNumber: 7,
              pairKey: 'P1',
            },
          ],
        })}
      />,
    );
    expect(cupWireOrdinal('P1')).not.toBeNull();
    expect(screen.queryByText('#7')).toBeNull();
    expect(
      document.querySelector(
        '.schematic-cup__pair-ordinal[data-production-state="materialized"]',
      ),
    ).not.toBeNull();
  });

  it('shows Domain pairKey when connection has no fixture', () => {
    const { container } = render(
      <PhaseSchematic
        schematic={cupSchematic({
          connections: [
            {
              fixtureId: null,
              roundOrder: 0,
              slotAKey: 'A',
              slotBKey: 'B',
              matchNumber: 0,
              pairKey: 'P1',
            },
          ],
        })}
      />,
    );
    expect(container.querySelector('.schematic-cup__match-n')).toBeNull();
    expect(cupWireOrdinal('P1')).not.toBeNull();
  });

  it('shows match number for pairing-draw sides without slot keys', () => {
    render(
      <PhaseSchematic
        schematic={cupSchematic({
          cases: [
            {
              formPosition: { kind: 'CupSlot', fixtureId: 'f1', side: 'A' },
              entry: { entryId: 'e1', displayName: 'Alpha' },
              assignment: { entryId: 'e1', displayName: 'Alpha' },
            },
            {
              formPosition: { kind: 'CupSlot', fixtureId: 'f1', side: 'B' },
              entry: { entryId: 'e2', displayName: 'Beta' },
              assignment: { entryId: 'e2', displayName: 'Beta' },
            },
          ],
          connections: [
            {
              fixtureId: 'f1',
              roundOrder: 0,
              slotAKey: null,
              slotBKey: null,
              matchNumber: 3,
              pairKey: 'P1',
            },
          ],
        })}
      />,
    );
    expect(cupWireOrdinal('P1')).not.toBeNull();
    expect(screen.queryByText(/#3/)).toBeNull();
    expect(screen.getByText('Alpha')).toBeInTheDocument();
    expect(screen.getByText('Beta')).toBeInTheDocument();
  });

  it('marks withdrawn occupant with muted slot chrome and inline forfait icon', () => {
    const { container } = render(
      <PhaseSchematic
        schematic={cupSchematic({
          cases: [
            {
              formPosition: { kind: 'CupSlot', slotKey: 'A' },
              entry: {
                entryId: 'e1',
                displayName: 'Alpha',
                status: 'Withdrawn',
              },
              assignment: {
                entryId: 'e1',
                displayName: 'Alpha',
              },
            },
            {
              formPosition: { kind: 'CupSlot', slotKey: 'B' },
              entry: { entryId: 'e2', displayName: 'Beta', status: 'Active' },
              assignment: { entryId: 'e2', displayName: 'Beta' },
            },
          ],
        })}
      />,
    );
    const slots = container.querySelectorAll('.schematic-slot');
    expect(slots[0]).toHaveClass('schematic-slot--withdrawn');
    expect(slots[1]).not.toHaveClass('schematic-slot--withdrawn');
    expect(
      container.querySelector('.schematic-slot__withdrawn-marker'),
    ).toBeTruthy();
    expect(screen.getByText('Alpha')).toBeInTheDocument();
  });

  it('championship roster shows composition entries without league ranks', () => {
    const schematic: StageSchematic = {
      stageId: 's1',
      competitionId: 'c1',
      name: 'Ligue',
      status: 'Draft',
      formatKind: 'Championship',
      cases: [
        {
          formPosition: { kind: 'RosterPlace', index: 1 },
          entry: { entryId: 'e1', displayName: 'Alpha' },
          assignment: { entryId: 'e1', displayName: 'Alpha' },
        },
        { formPosition: { kind: 'RosterPlace', index: 2 } },
      ],
      connections: [],
    };
    const { container } = render(<PhaseSchematic schematic={schematic} />);
    expect(container.querySelectorAll('.schematic-slot')).toHaveLength(2);
    expect(screen.getByText('Alpha')).toBeInTheDocument();
    expect(container.querySelectorAll('.schematic-slot--empty')).toHaveLength(
      1,
    );
    expect(
      container.querySelector('.regulation-schematic__league-rank'),
    ).toBeNull();
  });

  it('swiss shows place pool without a structural title caption', () => {
    const schematic: StageSchematic = {
      stageId: 's1',
      competitionId: 'c1',
      name: 'Suisse',
      status: 'Draft',
      formatKind: 'Swiss',
      cases: [
        { formPosition: { kind: 'RosterPlace', index: 1 } },
        { formPosition: { kind: 'RosterPlace', index: 2 } },
      ],
      connections: [],
      swissRoundCount: 5,
    };
    const { container } = render(<PhaseSchematic schematic={schematic} />);
    expect(
      container.querySelector('.regulation-schematic--swiss'),
    ).not.toBeNull();
    expect(
      container.querySelector('.regulation-schematic__swiss-caption'),
    ).toBeNull();
    expect(screen.queryByText(/Système suisse · 5 tours/i)).toBeNull();
    expect(
      container.querySelector('.regulation-schematic__league-rank'),
    ).toBeNull();
  });

  it('swiss with current-round pairs uses group cards and a bye card', () => {
    const schematic: StageSchematic = {
      stageId: 's1',
      competitionId: 'c1',
      name: 'Suisse',
      status: 'Draft',
      formatKind: 'Swiss',
      swissRoundCount: 3,
      connections: [],
      cases: [
        {
          formPosition: { kind: 'RosterPlace', index: 1 },
          entry: { entryId: 'e1', displayName: 'Alpha' },
          assignment: { entryId: 'e1', displayName: 'Alpha' },
        },
        {
          formPosition: { kind: 'RosterPlace', index: 2 },
          entry: { entryId: 'e2', displayName: 'Beta' },
          assignment: { entryId: 'e2', displayName: 'Beta' },
        },
        {
          formPosition: { kind: 'RosterPlace', index: 3 },
          entry: { entryId: 'e3', displayName: 'Gamma' },
          assignment: { entryId: 'e3', displayName: 'Gamma' },
        },
      ],
    };
    const { container } = render(
      <PhaseSchematic
        schematic={schematic}
        swissCurrentRoundPairs={{
          currentRoundNumber: 1,
          pairs: [[schematic.cases[0]!, schematic.cases[1]!]],
          bye: schematic.cases[2]!,
        }}
      />,
    );
    expect(
      container.querySelector('.regulation-schematic--swiss-pairs'),
    ).not.toBeNull();
    expect(
      container.querySelectorAll('.regulation-schematic__card'),
    ).toHaveLength(2);
    expect(
      container.querySelector('.regulation-schematic__cards--pairs'),
    ).not.toBeNull();
    expect(
      container.querySelector('.regulation-schematic__pair-row'),
    ).not.toBeNull();
    expect(
      container.querySelector('.regulation-schematic__pair-vs'),
    ).toHaveAttribute('aria-hidden', 'true');
    expect(
      container.querySelector('.regulation-schematic__swiss-places'),
    ).toBeNull();
    expect(screen.getByText('Alpha')).toBeInTheDocument();
    expect(screen.getByText('Beta')).toBeInTheDocument();
    expect(screen.getByText('Gamma')).toBeInTheDocument();
    expect(screen.getByText(/Exempt/i)).toBeInTheDocument();
    expect(
      container.querySelector('[aria-label*="tour 1 en cours"]'),
    ).not.toBeNull();
  });

  it('swiss falls back to the place grid without a generated round', () => {
    const schematic: StageSchematic = {
      stageId: 's1',
      competitionId: 'c1',
      name: 'Suisse',
      status: 'Draft',
      formatKind: 'Swiss',
      swissRoundCount: 3,
      connections: [],
      cases: [
        { formPosition: { kind: 'RosterPlace', index: 1 } },
        { formPosition: { kind: 'RosterPlace', index: 2 } },
      ],
    };
    const { container } = render(<PhaseSchematic schematic={schematic} />);
    expect(
      container.querySelector('.regulation-schematic__swiss-places'),
    ).not.toBeNull();
    expect(
      container.querySelector('.regulation-schematic--swiss-pairs'),
    ).toBeNull();
  });

  it('swiss falls back to the place grid when pair projection is null', () => {
    const schematic: StageSchematic = {
      stageId: 's1',
      competitionId: 'c1',
      name: 'Suisse',
      status: 'Draft',
      formatKind: 'Swiss',
      connections: [],
      cases: [{ formPosition: { kind: 'RosterPlace', index: 1 } }],
    };
    const { container } = render(
      <PhaseSchematic schematic={schematic} swissCurrentRoundPairs={null} />,
    );
    expect(
      container.querySelector('.regulation-schematic__swiss-places'),
    ).not.toBeNull();
  });

  it('F2: non-placeable empty T2 slot stays dashed with tree tooltip and hidden winner', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    Object.defineProperty(window, 'matchMedia', {
      writable: true,
      value: (query: string) => ({
        matches:
          query.includes('hover: hover') && query.includes('pointer: fine'),
        media: query,
        onchange: null,
        addListener: () => undefined,
        removeListener: () => undefined,
        addEventListener: () => undefined,
        removeEventListener: () => undefined,
        dispatchEvent: () => false,
      }),
    });
    const user = userEvent.setup({ advanceTimers: vi.advanceTimersByTime });
    const schematic = withCupPlaceableFlags(hostFixture as StageSchematic);
    const { container } = render(<PhaseSchematic schematic={schematic} />);
    const t2Slot = container.querySelector('[data-slot-key="T2-S1"]');
    expect(t2Slot).not.toBeNull();
    expect(t2Slot).toHaveClass('schematic-slot--empty');
    expect(t2Slot!.querySelector('.schematic-slot__primary')).toBeNull();
    const hidden = t2Slot!.querySelector('.ds-visually-hidden');
    expect(hidden?.textContent).toMatch(/^Vainqueur de P1$/);
    const trigger = t2Slot!
      .closest('.schematic-slot-tip')
      ?.querySelector('.ds-tooltip-trigger');
    expect(trigger).not.toBeNull();
    await user.hover(trigger!);
    await act(async () => {
      vi.advanceTimersByTime(TOOLTIP_DELAY_OPEN_MS);
    });
    const tip = await screen.findByRole('tooltip');
    expect(tip).toHaveTextContent("Se remplit par la progression de l'arbre");
    expect(tip).not.toHaveTextContent('Placer une équipe');
    vi.useRealTimers();
  });

  it('F1: non-placeable occupied T2 shows team name without placement affordance', () => {
    const schematic = withCupPlaceableFlags(hostFixture as StageSchematic);
    const occupied = {
      ...schematic,
      cases: schematic.cases.map((place) =>
        place.formPosition.slotKey === 'T2-S1'
          ? {
              ...place,
              placeable: false,
              entry: { entryId: 'adv', displayName: 'Équipe qualifiée' },
              assignment: {
                entryId: 'adv',
                displayName: 'Équipe qualifiée',
              },
            }
          : place,
      ),
    };
    const onPlaceActivate = vi.fn();
    const { container } = render(
      <PhaseSchematic schematic={occupied} onPlaceActivate={onPlaceActivate} />,
    );
    const t2Slot = container.querySelector('[data-slot-key="T2-S1"]');
    expect(t2Slot).not.toBeNull();
    expect(screen.getByText('Équipe qualifiée')).toBeInTheDocument();
    expect(t2Slot).not.toHaveClass('schematic-slot--interactive');
    expect(t2Slot!.querySelector('.schematic-slot__hit')).toBeNull();
    expect(onPlaceActivate).not.toHaveBeenCalled();
  });

  it('shows short wire ordinals with full pair keys in title and aria-label', () => {
    const { container } = render(
      <PhaseSchematic schematic={hostFixture as StageSchematic} terminal />,
    );
    const cases: Array<{ full: string; short: string }> = [
      { full: 'T2-P1', short: 'P1' },
      { full: 'T4-P1', short: 'P1' },
      { full: 'PF-P1', short: 'P1' },
    ];
    for (const { full, short } of cases) {
      expect(cupSchematicPairOrdinalShortLabel(full)).toBe(short);
      const ordinal = container.querySelector(
        `.schematic-cup__pair-ordinal[aria-label="${full}"]`,
      );
      expect(ordinal).not.toBeNull();
      expect(ordinal?.querySelector('title')?.textContent).toBe(full);
      expect(cupOrdinalVisibleText(ordinal!)).toBe(short);
      const junctionMatch = ordinal?.parentElement
        ?.querySelector('.schematic-cup__wire-line')
        ?.getAttribute('d')
        ?.match(/M\s+([\d.]+)\s+[\d.]+\s+V/);
      const junctionX = Number(junctionMatch?.[1]);
      const labelX = Number(ordinal?.getAttribute('x'));
      expect(labelX).toBeLessThanOrEqual(
        junctionX - CUP_PAIR_ORDINAL_JUNCTION_MARGIN,
      );
    }
  });

  it('cup slot shows progression origin with source match number', () => {
    const { container } = render(
      <PhaseSchematic
        schematic={cupSchematic({
          cases: [
            {
              formPosition: { kind: 'CupSlot', slotKey: 'A' },
              feedOrigin: {
                kind: 'Progression',
                outcome: 'Winner',
                sourcePairKey: 'P1',
                sourceFixtureNumber: 4,
              },
              entry: null,
              assignment: null,
            },
            {
              formPosition: { kind: 'CupSlot', slotKey: 'B' },
              entry: null,
              assignment: null,
            },
          ],
        })}
      />,
    );
    expect(screen.getByText(/^Vainqueur de P1$/)).toBeInTheDocument();
    expect(screen.queryByText(/Match #4/)).toBeNull();
    expect(screen.queryByText('À déterminer')).toBeNull();
    expect(container.querySelectorAll('.schematic-slot--empty')).toHaveLength(
      1,
    );
  });

  it('cup slot shows Winner de P1 before fixtures exist', () => {
    render(
      <PhaseSchematic
        schematic={cupSchematic({
          cases: [
            {
              formPosition: { kind: 'CupSlot', slotKey: 'SF1-A' },
              feedOrigin: {
                kind: 'Progression',
                outcome: 'Winner',
                sourcePairKey: 'P1',
              },
              entry: null,
              assignment: null,
            },
          ],
        })}
      />,
    );
    expect(screen.getByText(/^Vainqueur de P1$/)).toBeInTheDocument();
    expect(screen.queryByText(/Match #/)).toBeNull();
    expect(screen.queryByText('À déterminer')).toBeNull();
  });

  it('empty cup slot stays dashed and a qualification feed stays the path label', () => {
    const { container } = render(
      <PhaseSchematic
        schematic={cupSchematic({
          cases: [
            {
              formPosition: { kind: 'CupSlot', slotKey: 'A' },
              entry: null,
              assignment: null,
            },
            {
              formPosition: { kind: 'CupSlot', slotKey: 'B' },
              feedOrigin: {
                kind: 'Qualification',
                selectionMode: 'Position',
                selectionValue: 1,
                groupName: 'A',
              },
              entry: null,
              assignment: null,
            },
          ],
        })}
      />,
    );
    expect(screen.queryByText('À déterminer')).toBeNull();
    expect(screen.getByText('1er du groupe A')).toBeInTheDocument();
    expect(container.querySelectorAll('.schematic-slot--empty')).toHaveLength(
      1,
    );
  });

  it('cup Qual/Prog shows the resolved participant as primary and the path in the tooltip', () => {
    const { container } = render(
      <PhaseSchematic
        schematic={cupSchematic({
          cases: [
            {
              formPosition: { kind: 'CupSlot', slotKey: 'A' },
              feedOrigin: {
                kind: 'Progression',
                outcome: 'Winner',
                sourceFixtureNumber: 2,
                sourceStageName: 'Demi-finales',
              },
              entry: { entryId: 'e1', displayName: 'FC Nice' },
              assignment: {
                entryId: 'e1',
                displayName: 'FC Nice',
                logoMediaId: 'logo-nice',
              },
            },
          ],
        })}
      />,
    );
    expect(
      container.querySelector('.schematic-slot__primary')?.textContent,
    ).toBe('FC Nice');
    expect(container.querySelector('.schematic-slot__crest')).toBeTruthy();
    expect(container.querySelector('.schematic-slot__secondary')).toBeNull();
    expect(screen.queryByText(/Vainqueur · Match #2/)).toBeNull();
    expect(container.querySelector('.ds-tooltip-trigger')).toBeTruthy();
  });

  it('cup Draw with occupant shows occupant primary (Published resolution provenance)', () => {
    const { container } = render(
      <PhaseSchematic
        schematic={cupSchematic({
          cases: [
            {
              formPosition: { kind: 'CupSlot', slotKey: 'A' },
              feedOrigin: { kind: 'Draw', drawId: 'd1' },
              entry: { entryId: 'e1', displayName: 'Alpha' },
              assignment: { entryId: 'e1', displayName: 'Alpha' },
            },
          ],
        })}
      />,
    );
    expect(
      container.querySelector('.schematic-slot__primary')?.textContent,
    ).toBe('Alpha');
    expect(container.querySelector('.schematic-slot-tip')).toBeTruthy();
  });

  it('cup Direct feed does not show Affectation over the occupant', () => {
    render(
      <PhaseSchematic
        schematic={cupSchematic({
          cases: [
            {
              formPosition: { kind: 'CupSlot', slotKey: 'A' },
              feedOrigin: {
                kind: 'Direct',
                configuredEntryId: 'e1',
              },
              entry: { entryId: 'e1', displayName: 'FC Nice' },
              assignment: { entryId: 'e1', displayName: 'FC Nice' },
            },
          ],
        })}
      />,
    );
    expect(screen.getByText('FC Nice')).toBeInTheDocument();
    expect(screen.queryByText(/Affectation|affectation/i)).toBeNull();
  });

  it('buildSchematicCaseTooltipModel omits duplicate identity for Affectation', () => {
    const model = buildSchematicCaseTooltipModel({
      address: '1·A',
      primary: 'FC Nice',
      resolvedName: 'FC Nice',
      feed: { kind: 'Direct', configuredEntryId: 'e1' },
      t: (key: string) => {
        if (key === 'structure:fiche.schematicTooltipFrom') return 'Vient de';
        if (key === 'structure:fiche.schematicTooltipByDraw')
          return 'Placé par tirage';
        if (key === 'structure:fiche.schematicTooltipByAffectation')
          return 'Affectation manuelle';
        return key;
      },
    });
    expect(model).toEqual({
      address: '1·A',
      subject: { kind: 'team', name: 'FC Nice' },
      resolvedTeam: null,
      origin: { kind: 'manualEntries', text: 'Affectation manuelle' },
      action: null,
      withdrawnTeamRow: null,
      withdrawnNotice: null,
      treeProgressionHint: null,
    });
  });

  it('buildSchematicCaseTooltipModel adds forfeit line under team subject', () => {
    const model = buildSchematicCaseTooltipModel({
      address: '1·A',
      primary: 'FC Nice',
      resolvedName: 'FC Nice',
      entryWithdrawn: true,
      t: (key: string) => (key === 'teams:withdrawnBadge' ? 'Forfait' : key),
    });
    expect(model?.withdrawnNotice).toBe('Forfait');
    expect(model?.withdrawnTeamRow).toBeNull();
    expect(model?.subject).toEqual({ kind: 'team', name: 'FC Nice' });
  });

  it('buildSchematicCaseTooltipModel tips filled placeable with edit affordance', () => {
    const model = buildSchematicCaseTooltipModel({
      address: '1·A',
      primary: 'FC Nice',
      resolvedName: 'FC Nice',
      feed: { kind: 'Direct', configuredEntryId: 'e1' },
      canManualPlace: true,
      t: (key: string) => {
        if (key === 'structure:fiche.schematicTooltipManualPlaceEdit')
          return 'Affectation manuelle · Modifier';
        return key;
      },
    });
    expect(model).toEqual({
      address: '1·A',
      subject: { kind: 'team', name: 'FC Nice' },
      resolvedTeam: null,
      origin: {
        kind: 'manualEntries',
        text: 'Affectation manuelle · Modifier',
      },
      action: null,
      withdrawnTeamRow: null,
      withdrawnNotice: null,
      treeProgressionHint: null,
    });
  });

  it('buildSchematicCaseTooltipModel tips empty non-placeable cup slot (F2)', () => {
    const model = buildSchematicCaseTooltipModel({
      address: 'T2-P1-A',
      primary: null,
      resolvedName: null,
      feed: {
        kind: 'Progression',
        outcome: 'Winner',
        sourceFixtureNumber: 1,
      },
      treeProgressionHint: "Se remplit par la progression de l'arbre",
      t: (key: string) => key,
    });
    expect(model?.treeProgressionHint).toBe(
      "Se remplit par la progression de l'arbre",
    );
    expect(model?.origin).toBeNull();
  });

  it('buildSchematicCaseTooltipModel omits manual invite on occupied non-placeable (F1)', () => {
    const model = buildSchematicCaseTooltipModel({
      address: 'T2-P1-A',
      primary: 'Advancer',
      resolvedName: 'Advancer',
      feed: { kind: 'Progression', outcome: 'Winner', sourceFixtureNumber: 1 },
      canManualPlace: false,
      t: (key: string) => key,
    });
    expect(model?.subject?.name).toBe('Advancer');
    expect(model?.origin?.kind).not.toBe('manualEntries');
    expect(model?.action).toBeNull();
  });

  it('buildSchematicCaseTooltipModel skips address-only empty chrome', () => {
    expect(
      buildSchematicCaseTooltipModel({
        address: '1·A',
        primary: null,
        resolvedName: null,
        feed: null,
        t: (key: string) => key,
      }),
    ).toBeNull();
  });

  it('buildSchematicCaseTooltipModel tips empty placeable chrome', () => {
    const model = buildSchematicCaseTooltipModel({
      address: '1·A',
      primary: null,
      resolvedName: null,
      feed: null,
      canManualPlace: true,
      t: (key: string) => {
        if (key === 'structure:fiche.schematicTooltipManualPlace')
          return 'Placer une équipe manuellement';
        return key;
      },
    });
    expect(model).toEqual({
      address: '1·A',
      subject: null,
      resolvedTeam: null,
      origin: {
        kind: 'manualEntries',
        text: 'Placer une équipe manuellement',
      },
      action: null,
      withdrawnTeamRow: null,
      withdrawnNotice: null,
      treeProgressionHint: null,
    });
  });

  it('buildSchematicCaseTooltipModel Qual/Prog resolved: path in tip, team on case', () => {
    const model = buildSchematicCaseTooltipModel({
      address: '1·A',
      primary: 'FC Nice',
      resolvedName: 'FC Nice',
      constructionPathLabel: 'Vainqueur · Match #2',
      feed: {
        kind: 'Progression',
        sourceStageName: 'Demi-finales',
        outcome: 'Winner',
        sourceFixtureNumber: 2,
      },
      crest: { logoMediaId: 'logo-1', primaryColor: '#123' },
      t: (key: string) => {
        if (key === 'structure:fiche.schematicTooltipFrom') return 'Vient de';
        if (key === 'structure:fiche.schematicTooltipByDraw')
          return 'Placé par tirage';
        if (key === 'structure:fiche.schematicTooltipByAffectation')
          return 'Affectation manuelle';
        return key;
      },
    });
    expect(model).toEqual({
      address: '1·A',
      subject: { kind: 'label', name: 'Vainqueur · Match #2' },
      resolvedTeam: null,
      origin: {
        kind: 'from',
        lead: 'Vient de',
        text: 'Demi-finales',
      },
      action: null,
      withdrawnTeamRow: null,
      withdrawnNotice: null,
      treeProgressionHint: null,
    });
  });

  it('buildSchematicCaseTooltipModel uses path label when team unresolved', () => {
    const model = buildSchematicCaseTooltipModel({
      address: 'B-A',
      primary: 'Perdant · Match #1',
      resolvedName: null,
      feed: {
        kind: 'Progression',
        sourceStageName: 'Tour 1',
        outcome: 'Loser',
        sourceFixtureNumber: 1,
      },
      t: (key: string) => {
        if (key === 'structure:fiche.schematicTooltipFrom') return 'Vient de';
        return key;
      },
    });
    expect(model).toEqual({
      address: 'B-A',
      subject: { kind: 'label', name: 'Perdant · Match #1' },
      resolvedTeam: null,
      origin: { kind: 'from', lead: 'Vient de', text: 'Tour 1' },
      action: null,
      withdrawnTeamRow: null,
      withdrawnNotice: null,
      treeProgressionHint: null,
    });
  });

  it('buildSchematicCaseTooltipModel marks draw placement', () => {
    const model = buildSchematicCaseTooltipModel({
      address: 'R16-1-A',
      primary: 'OGC Nice',
      resolvedName: 'OGC Nice',
      feed: { kind: 'Draw', drawId: 'd1' },
      t: (key: string) => {
        if (key === 'structure:fiche.schematicTooltipByDraw')
          return 'Placé par tirage';
        return key;
      },
    });
    expect(model).toEqual({
      address: 'R16-1-A',
      subject: { kind: 'team', name: 'OGC Nice' },
      resolvedTeam: null,
      origin: { kind: 'draw', text: 'Placé par tirage' },
      action: null,
      withdrawnTeamRow: null,
      withdrawnNotice: null,
      treeProgressionHint: null,
    });
  });

  it('championship bag projects resolved occupant and pending ForForm into cases', () => {
    render(
      <PhaseSchematic
        schematic={{
          stageId: 'champ',
          competitionId: 'c1',
          name: 'Ligue',
          status: 'Draft',
          formatKind: 'Championship',
          cases: [
            {
              formPosition: { kind: 'RosterPlace', index: 1 },
              entry: { entryId: 'e1', displayName: 'Alpha' },
              assignment: { entryId: 'e1', displayName: 'Alpha' },
            },
            {
              formPosition: { kind: 'RosterPlace', index: 2 },
              entry: null,
              assignment: null,
              feedOrigin: {
                kind: 'Qualification',
                selectionMode: 'Position',
                selectionValue: 1,
                rankingScope: 'Overall',
              },
            },
          ],
          connections: [],
        }}
      />,
    );
    expect(screen.getByText('Alpha')).toBeInTheDocument();
    expect(screen.getByText(/classement|général|1/i)).toBeInTheDocument();
  });

  it('championship has no separate alimentation zone — pending lives on cases', () => {
    const { container } = render(
      <PhaseSchematic
        schematic={{
          stageId: 'champ',
          competitionId: 'c1',
          name: 'Ligue',
          status: 'Draft',
          formatKind: 'Championship',
          cases: [
            {
              formPosition: { kind: 'RosterPlace', index: 1 },
              entry: { entryId: 'e1', displayName: 'Alpha' },
              assignment: { entryId: 'e1', displayName: 'Alpha' },
            },
            {
              formPosition: { kind: 'RosterPlace', index: 2 },
              entry: null,
              assignment: null,
              feedOrigin: {
                kind: 'Qualification',
                selectionMode: 'Position',
                selectionValue: 1,
                rankingScope: 'Group',
                groupName: 'A',
                pathOrder: 1,
              },
            },
            {
              formPosition: { kind: 'RosterPlace', index: 3 },
              entry: null,
              assignment: null,
              feedOrigin: {
                kind: 'Qualification',
                selectionMode: 'Position',
                selectionValue: 1,
                rankingScope: 'Group',
                groupName: 'B',
                pathOrder: 2,
              },
            },
            {
              formPosition: { kind: 'RosterPlace', index: 4 },
              entry: null,
              assignment: null,
            },
          ],
          connections: [],
        }}
      />,
    );
    const root = container.querySelector('.regulation-schematic--championship');
    expect(root).not.toBeNull();
    expect(root!.querySelector('.regulation-schematic__form-feeds')).toBeNull();
    expect(root!.querySelector('.regulation-schematic__league')).not.toBeNull();
    expect(screen.getByText(/1er du groupe A/i)).toBeInTheDocument();
    expect(screen.getByText(/1er du groupe B/i)).toBeInTheDocument();
    expect(screen.getByText('Alpha')).toBeInTheDocument();
    // WhoFeeds pending = solid chrome; only the blank cell is dashed empty.
    expect(root!.querySelectorAll('.schematic-slot--empty')).toHaveLength(1);

    const pendingPrimaries = root!.querySelectorAll(
      '.schematic-slot__primary--pending',
    );
    expect(pendingPrimaries).toHaveLength(2);
    expect(pendingPrimaries[0]?.textContent).toMatch(/1er du groupe A/i);
    expect(
      screen
        .getByText('Alpha')
        .classList.contains('schematic-slot__primary--pending'),
    ).toBe(false);
    expect(
      root!.querySelector(
        '.schematic-slot--empty .schematic-slot__primary--pending',
      ),
    ).toBeNull();
  });

  it('orders group cards by group name (A before B)', () => {
    const { container } = render(
      <PhaseSchematic
        schematic={{
          stageId: 'groups',
          competitionId: 'c1',
          name: 'Poules',
          status: 'Draft',
          formatKind: 'Groups',
          cases: [
            {
              formPosition: {
                kind: 'GroupPlace',
                groupId: 'gb',
                groupName: 'B',
                index: 1,
              },
              entry: { entryId: 'e1', displayName: 'Bravo' },
              assignment: { entryId: 'e1', displayName: 'Bravo' },
            },
            {
              formPosition: {
                kind: 'GroupPlace',
                groupId: 'ga',
                groupName: 'A',
                index: 1,
              },
              entry: { entryId: 'e2', displayName: 'Alpha' },
              assignment: { entryId: 'e2', displayName: 'Alpha' },
            },
          ],
          connections: [],
        }}
      />,
    );
    const labels = container.querySelectorAll(
      '.regulation-schematic__card-label',
    );
    expect(labels).toHaveLength(2);
    expect(labels[0]).toHaveTextContent('Groupe A');
    expect(labels[1]).toHaveTextContent('Groupe B');
  });

  it('groups ForGroup WhoFeeds fills seats — no title chrome under poule name', () => {
    const { container } = render(
      <PhaseSchematic
        schematic={{
          stageId: 'groups',
          competitionId: 'c1',
          name: 'Poules',
          status: 'Draft',
          formatKind: 'Groups',
          cases: [
            {
              formPosition: {
                kind: 'GroupPlace',
                groupId: 'ga',
                groupName: 'A',
                index: 1,
              },
              entry: null,
              assignment: null,
              feedOrigin: {
                kind: 'Progression',
                outcome: 'Winner',
                sourceFixtureNumber: 1,
                destinationGroupId: 'ga',
              },
            },
            {
              formPosition: {
                kind: 'GroupPlace',
                groupId: 'ga',
                groupName: 'A',
                index: 2,
              },
              entry: null,
              assignment: null,
            },
          ],
          connections: [],
          groupFeeds: [
            {
              groupId: 'ga',
              feedOrigin: {
                kind: 'Progression',
                outcome: 'Winner',
                sourceFixtureNumber: 1,
                destinationGroupId: 'ga',
              },
            },
          ],
        }}
      />,
    );
    const card = container.querySelector('.regulation-schematic__card');
    expect(card).not.toBeNull();
    expect(
      card!.querySelector('.regulation-schematic__card-feed'),
    ).toHaveTextContent('0/2');
    expect(screen.getByText('Groupe A')).toBeInTheDocument();
    expect(screen.getByText(/Vainqueur · Match #1/)).toBeInTheDocument();
    expect(card!.querySelectorAll('.schematic-slot--empty')).toHaveLength(1);
  });

  it('cup multi-round shows one slot column per round (8+4+2)', () => {
    const cases = Array.from({ length: 14 }, (_, i) => ({
      formPosition: { kind: 'CupSlot' as const, slotKey: `S${i + 1}` },
      entry: null,
      assignment: null,
    }));
    const { container } = render(
      <PhaseSchematic
        schematic={cupSchematic({
          cases,
          cupRoundCount: 3,
          connections: [],
        })}
      />,
    );
    expect(container.querySelector('.schematic-cup--multi')).not.toBeNull();
    expect(container.querySelectorAll('.schematic-cup__round')).toHaveLength(3);
    expect(container.querySelectorAll('.schematic-slot')).toHaveLength(14);
    expect(screen.getByLabelText(/tableau|bracket|3/i)).toBeInTheDocument();
  });

  it('cup multi-round shows no invented pair ordinals without connections', () => {
    const cases = Array.from({ length: 14 }, (_, i) => ({
      formPosition: { kind: 'CupSlot' as const, slotKey: `S${i + 1}` },
      entry: null,
      assignment: null,
    }));
    const { container } = render(
      <PhaseSchematic
        schematic={cupSchematic({
          cases,
          cupRoundCount: 3,
          connections: [],
        })}
      />,
    );
    expect(container.querySelector('.schematic-cup__pair-ordinal')).toBeNull();
    expect(container.querySelector('.schematic-cup__match-n')).toBeNull();
  });

  it('cup multi-round shows Domain pairKeys from structural connections', () => {
    const cases = Array.from({ length: 14 }, (_, i) => ({
      formPosition: { kind: 'CupSlot' as const, slotKey: `S${i + 1}` },
      entry: null,
      assignment: null,
    }));
    const connections = [
      {
        fixtureId: null,
        roundOrder: 0,
        slotAKey: 'S1',
        slotBKey: 'S2',
        matchNumber: 0,
        pairKey: 'P1',
      },
      {
        fixtureId: null,
        roundOrder: 0,
        slotAKey: 'S3',
        slotBKey: 'S4',
        matchNumber: 0,
        pairKey: 'P2',
      },
    ];
    const { container } = render(
      <PhaseSchematic
        schematic={cupSchematic({
          cases,
          cupRoundCount: 3,
          connections,
        })}
      />,
    );
    expect(cupWireOrdinal('P1')).not.toBeNull();
    expect(cupWireOrdinal('P2')).not.toBeNull();
    expect(container.querySelector('.schematic-cup__match-n')).toBeNull();
  });

  it('cup multi-round infers 3 columns from 14 slots without cupRoundCount', () => {
    const cases = Array.from({ length: 14 }, (_, i) => ({
      formPosition: { kind: 'CupSlot' as const, slotKey: `S${i + 1}` },
      entry: null,
      assignment: null,
    }));
    const { container } = render(
      <PhaseSchematic
        schematic={cupSchematic({
          cases,
          connections: [],
        })}
      />,
    );
    expect(container.querySelector('.schematic-cup--multi')).not.toBeNull();
    expect(container.querySelectorAll('.schematic-cup__round')).toHaveLength(3);
  });

  it('cup single-round with 8 slots stays single (no imaginary later rounds)', () => {
    const cases = Array.from({ length: 8 }, (_, i) => ({
      formPosition: { kind: 'CupSlot' as const, slotKey: `S${i + 1}` },
      entry: null,
      assignment: null,
    }));
    const { container } = render(
      <PhaseSchematic
        schematic={cupSchematic({
          cases,
          cupRoundCount: 1,
          connections: [],
        })}
        cupRoundCount={1}
      />,
    );
    expect(container.querySelector('.schematic-cup--multi')).not.toBeNull();
    expect(container.querySelectorAll('.schematic-cup__round')).toHaveLength(1);
    // No read-model connections → no wires (geometry alone never invents pairs).
    expect(
      container.querySelectorAll('.schematic-cup__wire-line'),
    ).toHaveLength(0);
  });

  it('draws zero wires when connections are empty', () => {
    const cases = Array.from({ length: 4 }, (_, i) => ({
      formPosition: { kind: 'CupSlot' as const, slotKey: `S${i + 1}` },
      entry: null,
      assignment: null,
    }));
    const { container } = render(
      <PhaseSchematic
        schematic={cupSchematic({ cases, cupRoundCount: 1, connections: [] })}
        cupRoundCount={1}
      />,
    );
    expect(
      container.querySelectorAll('.schematic-cup__wire-line'),
    ).toHaveLength(0);
  });

  it('draws exactly one wire for connection P1', () => {
    const cases = Array.from({ length: 4 }, (_, i) => ({
      formPosition: { kind: 'CupSlot' as const, slotKey: `S${i + 1}` },
      entry: null,
      assignment: null,
    }));
    const { container } = render(
      <PhaseSchematic
        schematic={cupSchematic({
          cases,
          cupRoundCount: 1,
          connections: [
            {
              fixtureId: null,
              roundOrder: 0,
              slotAKey: 'S1',
              slotBKey: 'S2',
              matchNumber: 0,
              pairKey: 'P1',
            },
          ],
        })}
        cupRoundCount={1}
      />,
    );
    expect(
      container.querySelectorAll('.schematic-cup__wire-line'),
    ).toHaveLength(1);
    expect(cupWireOrdinal('P1')).not.toBeNull();
  });

  it('draws exactly two wires for connections P1 and P3', () => {
    const cases = Array.from({ length: 6 }, (_, i) => ({
      formPosition: { kind: 'CupSlot' as const, slotKey: `S${i + 1}` },
      entry: null,
      assignment: null,
    }));
    const { container } = render(
      <PhaseSchematic
        schematic={cupSchematic({
          cases,
          cupRoundCount: 1,
          connections: [
            {
              fixtureId: null,
              roundOrder: 0,
              slotAKey: 'S1',
              slotBKey: 'S2',
              matchNumber: 0,
              pairKey: 'P1',
            },
            {
              fixtureId: null,
              roundOrder: 0,
              slotAKey: 'S5',
              slotBKey: 'S6',
              matchNumber: 0,
              pairKey: 'P3',
            },
          ],
        })}
        cupRoundCount={1}
      />,
    );
    expect(
      container.querySelectorAll('.schematic-cup__wire-line'),
    ).toHaveLength(2);
    expect(cupWireOrdinal('P1')).not.toBeNull();
    expect(cupWireOrdinal('P3')).not.toBeNull();
  });

  it('cup multi-round uses round hint from structure hub', () => {
    const cases = Array.from({ length: 14 }, (_, i) => ({
      formPosition: { kind: 'CupSlot' as const, slotKey: `S${i + 1}` },
      entry: null,
      assignment: null,
    }));
    const { container } = render(
      <PhaseSchematic
        schematic={cupSchematic({ cases, connections: [] })}
        cupRoundCount={3}
      />,
    );
    expect(container.querySelectorAll('.schematic-cup__round')).toHaveLength(3);
  });

  it('shaped cup uses cupShape.roundCount and roundOrder columns', () => {
    const cases = [
      ...Array.from({ length: 8 }, (_, i) => ({
        formPosition: {
          kind: 'CupSlot' as const,
          slotKey: `S${i + 1}`,
          roundOrder: 0,
        },
        entry: null,
        assignment: null,
      })),
      ...Array.from({ length: 4 }, (_, i) => ({
        formPosition: {
          kind: 'CupSlot' as const,
          slotKey: `T2-S${i + 1}`,
          roundOrder: 1,
        },
        entry: null,
        assignment: null,
      })),
    ];
    const { container } = render(
      <PhaseSchematic
        schematic={cupSchematic({
          cupShape: {
            firstRoundConfrontations: 4,
            roundCount: 2,
            thirdPlace: false,
          },
          cupRoundCount: 3,
          cases,
          connections: [],
        })}
      />,
    );
    expect(container.querySelectorAll('.schematic-cup__round')).toHaveLength(2);
  });

  it('cupColumnYsWithHeaderOffset shifts slot positions below the header band', () => {
    const columns = [
      Array.from({ length: 4 }, () => null),
      Array.from({ length: 2 }, () => null),
    ];
    const m = cupMetrics('full');
    const withoutHeaders = cupColumnYsWithHeaderOffset(columns, m, false);
    const withHeaders = cupColumnYsWithHeaderOffset(columns, m, true);
    expect(withHeaders[0]![0]).toBe(withoutHeaders[0]![0]! + m.roundHeaderH);
    expect(withHeaders[0]![0]).toBeGreaterThanOrEqual(m.roundHeaderH);
  });

  it('measureCupMultiSize adds roundHeaderH when includeRoundHeaders is true', () => {
    const m = cupMetrics('full');
    expect(
      measureCupMultiSize(2, 4, m, false, false, true).height -
        measureCupMultiSize(2, 4, m, false, false, false).height,
    ).toBe(m.roundHeaderH);
    expect(cupColumnYsWithHeaderOffset([[null, null]], m, false)).toEqual(
      buildCupColumnYsForColumns([[null, null]], m),
    );
  });

  it.each([
    { density: 'crest', width: 360 },
    { density: 'compact', width: 120 },
  ] as const)(
    'multi-round cup renders column headers at $density density',
    async ({ density, width }) => {
      const PreviousResizeObserver = globalThis.ResizeObserver;
      class ViewportResizeObserver {
        private callback: ResizeObserverCallback;

        constructor(callback: ResizeObserverCallback) {
          this.callback = callback;
        }

        observe(element: Element) {
          Object.defineProperty(element, 'clientWidth', {
            configurable: true,
            value: width,
          });
          this.callback([], this);
        }

        unobserve() {}

        disconnect() {}
      }
      globalThis.ResizeObserver =
        ViewportResizeObserver as unknown as typeof ResizeObserver;
      try {
        const cases = [
          ...Array.from({ length: 8 }, (_, i) => cupSlot(`S${i + 1}`, 0)),
          ...Array.from({ length: 4 }, (_, i) => cupSlot(`T2-S${i + 1}`, 1)),
        ];
        const { container } = render(
          <div style={{ width }}>
            <PhaseSchematic
              schematic={cupSchematic({
                cupShape: {
                  firstRoundConfrontations: 4,
                  roundCount: 2,
                  thirdPlace: false,
                },
                cases,
                connections: [],
              })}
            />
          </div>,
        );
        expect(
          container.querySelector(`.schematic-cup--${density}`),
        ).not.toBeNull();
        expect(
          container.querySelectorAll('.schematic-cup__round-header'),
        ).toHaveLength(2);
      } finally {
        globalThis.ResizeObserver = PreviousResizeObserver;
      }
    },
  );

  it('renders third-place header band on shaped cup with third place', () => {
    const schematic = hostFixture as StageSchematic;
    const { container } = render(
      <PhaseSchematic schematic={schematic} terminal />,
    );
    expect(
      container.querySelector('.schematic-cup__round-header--third-place'),
    ).not.toBeNull();
    expect(screen.getByText('Petite finale')).toBeInTheDocument();
  });

  it('cup multi-round renders localized column headers with accessibility text', () => {
    const cases = [
      ...Array.from({ length: 8 }, (_, i) => cupSlot(`S${i + 1}`, 0)),
      ...Array.from({ length: 4 }, (_, i) => cupSlot(`T2-S${i + 1}`, 1)),
      ...Array.from({ length: 2 }, (_, i) => cupSlot(`T3-S${i + 1}`, 2)),
    ];
    const { container } = render(
      <PhaseSchematic
        schematic={cupSchematic({
          cupShape: {
            firstRoundConfrontations: 4,
            roundCount: 3,
            thirdPlace: false,
          },
          cases,
          connections: [],
        })}
      />,
    );
    const headers = container.querySelectorAll('.schematic-cup__round-header');
    expect(headers).toHaveLength(3);
    expect(headers[0]?.textContent).toBe('Quarts de finale');
    expect(headers[1]?.textContent).toBe('Demi-finales');
    expect(headers[2]?.textContent).toBe('Finale');
    expect(headers[0]?.getAttribute('title')).toBe('Quarts de finale');
    expect(
      container.querySelector('.regulation-schematic--cup'),
    ).toHaveAttribute(
      'aria-label',
      expect.stringContaining('Quarts de finale'),
    );
  });

  it('buildCupColumnYsForColumns uses two Y values when a column has two slots', () => {
    const columns = [
      Array.from({ length: 8 }, () => null),
      Array.from({ length: 4 }, () => null),
      Array.from({ length: 2 }, () => null),
      Array.from({ length: 2 }, () => null),
    ];
    const ys = buildCupColumnYsForColumns(columns, {
      slotH: 48,
      pairGap: 6,
      groupGap: 16,
      colGap: 88,
      slotColW: 148,
    });
    expect(ys[3]).toHaveLength(2);
    expect(ys[3]![0]).not.toBe(ys[3]![1]);
  });

  it('renders one feed wire per feedWire for 4 confrontations and 3 rounds', () => {
    const cases = [
      ...Array.from({ length: 8 }, (_, i) => cupSlot(`S${i + 1}`, 0)),
      ...Array.from({ length: 4 }, (_, i) => cupSlot(`T2-S${i + 1}`, 1)),
      ...Array.from({ length: 2 }, (_, i) => cupSlot(`T3-S${i + 1}`, 2)),
    ];
    const connections = [
      cupConnection(0, 'S1', 'S2', 'P1'),
      cupConnection(0, 'S3', 'S4', 'P2'),
      cupConnection(1, 'T2-S1', 'T2-S2', 'T2-P1'),
    ];
    const feedWires = [
      {
        sourcePairKey: 'P1',
        targetSlotKey: 'T2-S1',
        outcome: 'Winner' as const,
        targetPairKey: 'T2-P1',
      },
      {
        sourcePairKey: 'P2',
        targetSlotKey: 'T2-S2',
        outcome: 'Winner' as const,
        targetPairKey: 'T2-P2',
      },
      {
        sourcePairKey: 'T2-P1',
        targetSlotKey: 'T3-S1',
        outcome: 'Winner' as const,
        targetPairKey: 'T3-P1',
      },
    ];
    renderFeedWireCount(
      { firstRoundConfrontations: 4, roundCount: 3, thirdPlace: false },
      cases,
      connections,
      feedWires,
    );
  });

  it('renders one feed wire per feedWire for 12 to 6 to 3 tree', () => {
    const cases = [
      ...Array.from({ length: 24 }, (_, i) => cupSlot(`S${i + 1}`, 0)),
      ...Array.from({ length: 12 }, (_, i) => cupSlot(`T2-S${i + 1}`, 1)),
      ...Array.from({ length: 6 }, (_, i) => cupSlot(`T3-S${i + 1}`, 2)),
    ];
    const connections = [
      cupConnection(0, 'S1', 'S2', 'P1'),
      cupConnection(0, 'S3', 'S4', 'P2'),
      cupConnection(1, 'T2-S1', 'T2-S2', 'T2-P1'),
    ];
    const feedWires = [
      {
        sourcePairKey: 'P1',
        targetSlotKey: 'T2-S1',
        outcome: 'Winner' as const,
        targetPairKey: 'T2-P1',
      },
      {
        sourcePairKey: 'P2',
        targetSlotKey: 'T2-S2',
        outcome: 'Winner' as const,
        targetPairKey: 'T2-P2',
      },
      {
        sourcePairKey: 'T2-P1',
        targetSlotKey: 'T3-S1',
        outcome: 'Winner' as const,
        targetPairKey: 'T3-P1',
      },
    ];
    renderFeedWireCount(
      { firstRoundConfrontations: 12, roundCount: 3, thirdPlace: false },
      cases,
      connections,
      feedWires,
    );
  });

  it('renders one feed wire per feedWire when third place column is present', () => {
    const cases = [
      ...Array.from({ length: 8 }, (_, i) => cupSlot(`S${i + 1}`, 0)),
      ...Array.from({ length: 4 }, (_, i) => cupSlot(`T2-S${i + 1}`, 1)),
      ...Array.from({ length: 2 }, (_, i) => cupSlot(`T3-S${i + 1}`, 2)),
      ...Array.from({ length: 2 }, (_, i) => cupSlot(`T4-S${i + 1}`, 3)),
      cupSlot('PF-S1', 4),
      cupSlot('PF-S2', 4),
    ];
    const connections = [
      cupConnection(0, 'S1', 'S2', 'P1'),
      cupConnection(1, 'T2-S1', 'T2-S2', 'T2-P1'),
      cupConnection(1, 'T2-S3', 'T2-S4', 'T2-P2'),
      cupConnection(3, 'T4-S1', 'T4-S2', 'T4-P1'),
      cupConnection(4, 'PF-S1', 'PF-S2', 'PF-P1'),
    ];
    const feedWires = [
      {
        sourcePairKey: 'T2-P1',
        targetSlotKey: 'PF-S1',
        outcome: 'Loser' as const,
        targetPairKey: 'PF-P1',
      },
      {
        sourcePairKey: 'T2-P2',
        targetSlotKey: 'PF-S2',
        outcome: 'Loser' as const,
        targetPairKey: 'PF-P1',
      },
    ];
    renderFeedWireCount(
      { firstRoundConfrontations: 4, roundCount: 3, thirdPlace: true },
      cases,
      connections,
      feedWires,
    );
  });

  it('renders intra-tree feed wires when provided', () => {
    const cases = [
      {
        formPosition: {
          kind: 'CupSlot' as const,
          slotKey: 'S1',
          roundOrder: 0,
        },
        entry: null,
        assignment: null,
      },
      {
        formPosition: {
          kind: 'CupSlot' as const,
          slotKey: 'S2',
          roundOrder: 0,
        },
        entry: null,
        assignment: null,
      },
      {
        formPosition: {
          kind: 'CupSlot' as const,
          slotKey: 'T2-S1',
          roundOrder: 1,
        },
        entry: null,
        assignment: null,
      },
      {
        formPosition: {
          kind: 'CupSlot' as const,
          slotKey: 'T2-S2',
          roundOrder: 1,
        },
        entry: null,
        assignment: null,
      },
    ];
    const { container } = render(
      <PhaseSchematic
        schematic={cupSchematic({
          cupShape: {
            firstRoundConfrontations: 1,
            roundCount: 2,
            thirdPlace: false,
          },
          cases,
          connections: [
            {
              fixtureId: null,
              roundOrder: 0,
              slotAKey: 'S1',
              slotBKey: 'S2',
              matchNumber: 0,
              pairKey: 'P1',
            },
          ],
          feedWires: [
            {
              sourcePairKey: 'P1',
              targetSlotKey: 'T2-S1',
              outcome: 'Winner',
              targetPairKey: 'P2',
            },
          ],
        })}
      />,
    );
    expect(container.querySelector('.schematic-cup__feed-wire')).not.toBeNull();
    const feedWire = container.querySelector('.schematic-cup__feed-wire');
    expect(feedWire).toHaveAttribute('data-feed-outcome', 'Winner');
  });

  it('keeps a replayable stale badge beside the placement hit target', async () => {
    const user = userEvent.setup();
    const onActivate = vi.fn();
    const requestReplace = vi.fn();
    const stale: StructureResolutionOccupant = {
      target: 'Slot',
      entryId: 'e1',
      provenanceKind: 'Qualification',
      sourcePathId: 'p1',
      state: 'Perime',
      slotKey: 'A',
      stalenessCause: 'ResultatAmont',
      cascadeReplaceable: true,
    };
    const unverified: StructureResolutionOccupant = {
      ...stale,
      entryId: 'e2',
      slotKey: 'B',
      provenanceKind: 'Unverified',
      state: 'NonVerifiee',
      stalenessCause: null,
      cascadeReplaceable: false,
    };
    render(
      <CascadeReplaceContext.Provider value={{ requestReplace }}>
        <PhaseSchematic
          schematic={cupSchematic({
            cases: [
              {
                formPosition: { kind: 'CupSlot', slotKey: 'A' },
                entry: { entryId: 'e1', displayName: 'Alpha' },
                assignment: { entryId: 'e1', displayName: 'Alpha' },
                feedOrigin: { kind: 'Direct', configuredEntryId: 'e1' },
              },
              {
                formPosition: { kind: 'CupSlot', slotKey: 'B' },
                entry: { entryId: 'e2', displayName: 'Beta' },
                assignment: { entryId: 'e2', displayName: 'Beta' },
                feedOrigin: { kind: 'Direct', configuredEntryId: 'e2' },
              },
            ],
          })}
          onPlaceActivate={onActivate}
          resolutionIndex={buildStructureResolutionOccupantIndex([
            stale,
            unverified,
          ])}
        />
      </CascadeReplaceContext.Provider>,
    );

    expect(document.querySelector('button button')).toBeNull();
    const badge = screen.getByRole('button', { name: /Périmé/ });
    expect(badge.closest('.schematic-slot__body')).not.toBeNull();
    expect(
      badge.querySelector('.structure-freshness-badge__icon'),
    ).not.toBeNull();
    await user.click(badge);
    expect(requestReplace).toHaveBeenCalledOnce();
    expect(onActivate).not.toHaveBeenCalled();

    await user.click(screen.getByRole('button', { name: /^A$/ }));
    expect(onActivate).toHaveBeenCalledOnce();
    expect(requestReplace).toHaveBeenCalledOnce();

    expect(screen.queryByLabelText(/Non vérifiée/)).toBeNull();
    expect(screen.queryByText('Non vérifiée')).toBeNull();
    await user.click(screen.getByRole('button', { name: /^B$/ }));
    expect(onActivate).toHaveBeenCalledTimes(2);
  });

  it('navigates from an upstream-stale badge on an editable place', async () => {
    const user = userEvent.setup();
    const onActivate = vi.fn();
    function Spy() {
      const location = useLocation();
      return (
        <div
          data-testid="slot-nav"
          data-path={`${location.pathname}${location.search}`}
        />
      );
    }
    render(
      <MemoryRouter initialEntries={['/competitions/comp/structure']}>
        <Routes>
          <Route
            path="/competitions/:competitionId/structure"
            element={
              <>
                <Spy />
                <PhaseSchematic
                  schematic={cupSchematic({
                    cases: [
                      {
                        formPosition: { kind: 'CupSlot', slotKey: 'A' },
                        entry: { entryId: 'e1', displayName: 'Alpha' },
                        assignment: { entryId: 'e1', displayName: 'Alpha' },
                        feedOrigin: { kind: 'Direct', configuredEntryId: 'e1' },
                      },
                      {
                        formPosition: { kind: 'CupSlot', slotKey: 'B' },
                        entry: null,
                        assignment: null,
                      },
                    ],
                  })}
                  onPlaceActivate={onActivate}
                  resolutionIndex={buildStructureResolutionOccupantIndex([
                    {
                      target: 'Slot',
                      entryId: 'e1',
                      provenanceKind: 'Progression',
                      sourcePathId: 'p1',
                      state: 'Perime',
                      slotKey: 'A',
                      stalenessCause: 'AmontPerime',
                      upstreamStageId: 'phase-a',
                      cascadeReplaceable: false,
                    },
                  ])}
                />
              </>
            }
          />
        </Routes>
      </MemoryRouter>,
    );

    await user.click(
      screen.getByRole('link', {
        name: /Périmé.*Phase amont périmée.*Aller à la phase amont/,
      }),
    );
    expect(screen.getByTestId('slot-nav')).toHaveAttribute(
      'data-path',
      '/competitions/comp/structure?stage=phase-a',
    );
    expect(onActivate).not.toHaveBeenCalled();
  });
});

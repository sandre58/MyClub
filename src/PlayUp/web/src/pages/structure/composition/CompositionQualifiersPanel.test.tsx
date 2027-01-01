import { fireEvent, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import type {
  StructureBlockedInboundReason,
  StructureInboundComposition,
  StructureInboundFeedRule,
  StructureResolutionOccupant,
} from '../../../types';
import { renderWithI18n } from '../../../test/renderWithI18n';
import { CompositionQualifiersPanel } from './CompositionQualifiersPanel';
import { InboundSourceState } from './InboundSourceState';
import { inboundTeamReasonsByFeedKey } from '../../../model/structure/composition/inboundSourceState';
import { inboundFeedSeatsFromHub } from '../../../model/structure/composition/structureCompositionInboundHub';
import { CompositionQualifierRuleRow } from './CompositionQualifierRuleRow';
import type { CompositionQualifierFeedGroup } from '../../../model/structure/composition/structureCompositionQualifierFeeds';
import { ResolutionReleaseContext } from '../resolution/structureResolutionReleaseContext';
import { CascadeReplaceContext } from '../resolution/structureCascadeReplaceContext';

const sourcePathId = 'Q|poules|1';

function releasableSlotOccupant(
  overrides: Partial<StructureResolutionOccupant> = {},
): StructureResolutionOccupant {
  return {
    target: 'Slot',
    entryId: 'e1',
    provenanceKind: 'Qualification',
    sourcePathId,
    state: 'Indetermine',
    slotKey: 'Tete',
    indeterminacyCause: 'SelectionVide',
    releasable: true,
    cascadeReplaceable: false,
    ...overrides,
  };
}

function populationOccupant(
  overrides: Partial<StructureResolutionOccupant> = {},
): StructureResolutionOccupant {
  return {
    target: 'Population',
    entryId: 'e1',
    provenanceKind: 'Qualification',
    sourcePathId,
    state: 'Indetermine',
    indeterminacyCause: 'SelectionVide',
    releasable: false,
    cascadeReplaceable: false,
    ...overrides,
  };
}

function qualifierGroup(placed: boolean): CompositionQualifierFeedGroup {
  return {
    peerId: 'src',
    peerName: 'Poules',
    peerOrder: 0,
    volume: 1,
    rules: [
      {
        key: 'q-src-1',
        volume: 1,
        badge: '1er',
        badgeTone: 'accent',
        context: 'Poule A',
        family: 'place',
        sortPrimary: 1,
        sortSecondary: '1',
        qualPathOrder: 1,
        hubSeats: [
          {
            entryId: 'e1',
            teamName: 'Nord',
            placed,
            resolved: true,
          },
        ],
      },
    ],
  };
}

function renderPanel(
  resolutionOccupants: StructureResolutionOccupant[],
  requestRelease = vi.fn(),
  entryPlaceProjections: ReadonlyMap<
    string,
    {
      labels: readonly string[];
      details: readonly (string | null)[];
      kinds: readonly ('cup' | 'group')[];
    }
  > = new Map(),
) {
  return renderWithI18n(
    <MemoryRouter initialEntries={['/competitions/comp/structure']}>
      <ResolutionReleaseContext.Provider value={{ requestRelease }}>
        <CompositionQualifiersPanel
          groups={[qualifierGroup(true)]}
          inboundComposition={undefined}
          entries={[{ entryId: 'e1', displayName: 'Nord', status: 'Active' }]}
          formatKind="Cup"
          entryPlaceProjections={entryPlaceProjections}
          schematic={undefined}
          resolutionOccupants={resolutionOccupants}
        />
      </ResolutionReleaseContext.Provider>
    </MemoryRouter>,
  );
}

describe('CompositionQualifiersPanel équipes rule source', () => {
  beforeEach(() => {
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
  });

  it('renders source phase format icon with accessible name, not visible phase text', async () => {
    renderWithI18n(
      <MemoryRouter>
        <CompositionQualifierRuleRow
          rule={{
            key: 'q1',
            volume: 1,
            badge: '1er',
            badgeTone: 'accent',
            context: 'Poule A',
            family: 'place',
            sortPrimary: 1,
            sortSecondary: '1',
            hubSeats: [
              {
                resolved: false,
                placed: false,
                teamName: null,
                entryId: null,
              },
            ],
          }}
          seat={{
            resolved: false,
            placed: false,
            teamName: null,
            entryId: null,
          }}
          entry={undefined}
          inboundRule={undefined}
          schematic={undefined}
          entryPlaceProjections={new Map()}
          listedResolution={null}
          sourcePhaseName="Poules"
          sourcePhaseFormatKind="Groups"
        />
      </MemoryRouter>,
    );
    expect(screen.queryByText('Poules')).toBeNull();
    const trigger = screen.getByLabelText('Poules');
    expect(trigger).toBeInTheDocument();
    fireEvent.focus(trigger);
    expect(await screen.findByRole('tooltip')).toHaveTextContent('Poules');
  });
});

describe('CompositionQualifiersPanel freshness badge', () => {
  it('uses the place occupant when the team is placed and releasable on Slot', async () => {
    const requestRelease = vi.fn();
    const user = userEvent.setup();
    renderPanel(
      [populationOccupant(), releasableSlotOccupant()],
      requestRelease,
    );

    await user.click(
      screen.getByRole('button', {
        name: /Non déterminé.*Libérer la place/,
      }),
    );
    expect(requestRelease).toHaveBeenCalledWith(
      expect.objectContaining({ target: 'Slot', slotKey: 'Tete' }),
    );
  });

  it('keeps Population when the team is not placed', async () => {
    const requestRelease = vi.fn();
    const user = userEvent.setup();
    renderWithI18n(
      <MemoryRouter initialEntries={['/competitions/comp/structure']}>
        <ResolutionReleaseContext.Provider value={{ requestRelease }}>
          <CompositionQualifiersPanel
            groups={[qualifierGroup(false)]}
            inboundComposition={undefined}
            entries={[{ entryId: 'e1', displayName: 'Nord', status: 'Active' }]}
            formatKind="Cup"
            entryPlaceProjections={new Map()}
            schematic={undefined}
            resolutionOccupants={[populationOccupant({ releasable: true })]}
          />
        </ResolutionReleaseContext.Provider>
      </MemoryRouter>,
    );

    await user.click(
      screen.getByRole('button', {
        name: /Non déterminé.*Libérer la place/,
      }),
    );
    expect(requestRelease).toHaveBeenCalledWith(
      expect.objectContaining({ target: 'Population' }),
    );
  });

  it('uses the place occupant for replace on Slot when the team is placed', async () => {
    const requestReplace = vi.fn();
    const user = userEvent.setup();
    renderWithI18n(
      <MemoryRouter initialEntries={['/competitions/comp/structure']}>
        <CascadeReplaceContext.Provider value={{ requestReplace }}>
          <CompositionQualifiersPanel
            groups={[qualifierGroup(true)]}
            inboundComposition={undefined}
            entries={[{ entryId: 'e1', displayName: 'Nord', status: 'Active' }]}
            formatKind="Cup"
            entryPlaceProjections={new Map()}
            schematic={undefined}
            resolutionOccupants={[
              populationOccupant(),
              {
                ...releasableSlotOccupant(),
                state: 'Perime',
                stalenessCause: 'ResultatAmont',
                cascadeReplaceable: true,
                releasable: false,
              },
            ]}
          />
        </CascadeReplaceContext.Provider>
      </MemoryRouter>,
    );

    await user.click(
      screen.getByRole('button', {
        name: /Périmé.*remplacer/i,
      }),
    );
    expect(requestReplace).toHaveBeenCalledWith(
      expect.objectContaining({ target: 'Slot', slotKey: 'Tete' }),
    );
  });

  it('stacks the rule label before the team hint and spans the full width', () => {
    const { container } = renderPanel([
      populationOccupant(),
      releasableSlotOccupant(),
    ]);

    const line = container.querySelector(
      '.structure-composition-qualifiers__rule-line--after',
    );
    expect(line).not.toBeNull();
    const rulePrimary = line!.querySelector(
      '.structure-composition-qualifiers__rule-primary',
    );
    const outcome = line!.querySelector(
      '.structure-composition-qualifiers__outcome',
    );
    expect(rulePrimary).not.toBeNull();
    expect(outcome).not.toBeNull();
    expect(
      rulePrimary!.compareDocumentPosition(outcome!) &
        Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(
      line!.querySelector('.structure-entries__team-name'),
    ).toHaveTextContent('Nord');
    expect(line!.querySelector('.team-crest--sm')).not.toBeNull();
    const outcomeAction = outcome!.querySelector('.structure-entries__action');
    expect(outcomeAction).toBeNull();
    expect(
      line!.querySelector(
        '.structure-composition-qualifiers__rule-grid > .structure-entries__action',
      ),
    ).not.toBeNull();
  });

  it('renders cup place with Placée, short label and detail in tooltip and sr-only text', () => {
    const { container } = renderWithI18n(
      <MemoryRouter>
        <CompositionQualifiersPanel
          groups={[
            {
              ...qualifierGroup(true),
              rules: [
                {
                  ...qualifierGroup(true).rules[0],
                  hubSeats: [
                    {
                      entryId: 'e1',
                      teamName: 'Nord',
                      placed: true,
                      resolved: true,
                    },
                  ],
                },
              ],
            },
          ]}
          inboundComposition={undefined}
          entries={[{ entryId: 'e1', displayName: 'Nord', status: 'Active' }]}
          formatKind="Cup"
          entryPlaceProjections={
            new Map([
              [
                'e1',
                {
                  labels: ['Tête'],
                  details: ['Demi-finale 1 · côté A'],
                  kinds: ['cup'],
                },
              ],
            ])
          }
          schematic={undefined}
        />
      </MemoryRouter>,
    );
    const hint = container.querySelector('.structure-entries__placed-hint');
    expect(hint).toHaveAttribute('aria-label', 'Placée : Tête');
    expect(hint).not.toHaveAttribute('title');
  });

  it('renders group place chip with short visible label and full Placée en phrase for assistive tech', () => {
    const { container } = renderWithI18n(
      <MemoryRouter>
        <CompositionQualifiersPanel
          groups={[
            {
              ...qualifierGroup(true),
              rules: [
                {
                  ...qualifierGroup(true).rules[0],
                  hubSeats: [
                    {
                      entryId: 'e1',
                      teamName: 'Nord',
                      placed: true,
                      resolved: true,
                    },
                  ],
                },
              ],
            },
          ]}
          inboundComposition={undefined}
          entries={[{ entryId: 'e1', displayName: 'Nord', status: 'Active' }]}
          formatKind="Groups"
          entryPlaceProjections={
            new Map([
              [
                'e1',
                {
                  labels: ['Groupe A'],
                  details: ['Groupe A, place 2'],
                  kinds: ['group'],
                },
              ],
            ])
          }
          schematic={undefined}
        />
      </MemoryRouter>,
    );
    const hint = container.querySelector('.structure-entries__placed-hint');
    expect(hint).toHaveAttribute('aria-label', 'Placée : Groupe A, place 2');
    expect(hint).not.toHaveAttribute('title');
  });

  it('does not show place on unresolved unplaced qualifier seats', () => {
    const { container } = renderWithI18n(
      <MemoryRouter>
        <CompositionQualifiersPanel
          groups={[
            {
              peerId: 'src',
              peerName: 'Barrage',
              peerOrder: 0,
              volume: 1,
              rules: [
                {
                  key: 'p1',
                  volume: 1,
                  badge: 'Vainqueur',
                  badgeTone: 'win',
                  context: 'P1',
                  family: 'place',
                  sortPrimary: 1,
                  sortSecondary: '1',
                  hubSeats: [
                    {
                      resolved: false,
                      placed: false,
                      teamName: null,
                      entryId: null,
                    },
                  ],
                },
              ],
            },
          ]}
          inboundComposition={undefined}
          entries={[]}
          formatKind="Cup"
          entryPlaceProjections={new Map()}
          schematic={undefined}
        />
      </MemoryRouter>,
    );
    expect(screen.getByText('Non résolue')).toBeInTheDocument();
    expect(
      container.querySelector('.structure-entries__placed-hint'),
    ).toBeNull();
    expect(
      container.querySelectorAll('.structure-composition-qualifiers__hint-sep'),
    ).toHaveLength(0);
  });

  it('shows unresolved seats as hourglass hint under the rule', () => {
    renderWithI18n(
      <MemoryRouter>
        <CompositionQualifiersPanel
          groups={[
            {
              peerId: 'src',
              peerName: 'Barrage',
              peerOrder: 0,
              volume: 1,
              rules: [
                {
                  key: 'p1',
                  volume: 1,
                  badge: 'Vainqueur',
                  badgeTone: 'win',
                  context: 'P1',
                  family: 'place',
                  sortPrimary: 1,
                  sortSecondary: '1',
                  hubSeats: [
                    {
                      resolved: false,
                      placed: false,
                      teamName: null,
                      entryId: null,
                    },
                  ],
                },
              ],
            },
          ]}
          inboundComposition={undefined}
          entries={[]}
          formatKind="Cup"
          entryPlaceProjections={new Map()}
          schematic={undefined}
        />
      </MemoryRouter>,
    );
    expect(screen.getByText('Non résolue')).toBeInTheDocument();
    expect(screen.getByText('Vainqueur')).toBeInTheDocument();
  });

  it('shows placed chrome on unresolved seats when the hub marks them placed', () => {
    const { container } = renderWithI18n(
      <MemoryRouter>
        <CompositionQualifiersPanel
          groups={[
            {
              peerId: 'src',
              peerName: 'Poules',
              peerOrder: 0,
              volume: 1,
              rules: [
                {
                  key: 'q-src-1',
                  volume: 1,
                  badge: '1er',
                  badgeTone: 'accent',
                  context: 'Poule A',
                  family: 'place',
                  sortPrimary: 1,
                  sortSecondary: '1',
                  qualPathOrder: 1,
                  hubSeats: [
                    {
                      resolved: false,
                      placed: true,
                      teamName: null,
                      entryId: null,
                    },
                  ],
                },
              ],
            },
          ]}
          inboundComposition={{
            configuredVolume: 1,
            resolvedCount: 0,
            rules: [
              {
                feedKey: 'q-src-1',
                sourceStageId: 'src',
                seats: [{ entryId: null, displayName: null, placed: true }],
                qualificationPath: {
                  order: 1,
                  selectionMode: 'Position' as const,
                  selectionValue: 1,
                  destinationStageId: 'dest',
                  destinationSlotKey: 'Tete',
                },
              },
            ],
          }}
          entries={[]}
          formatKind="Cup"
          entryPlaceProjections={new Map()}
          schematic={{
            stageId: 'dest',
            competitionId: 'c1',
            name: 'Tableau',
            status: 'Ready',
            formatKind: 'Cup',
            cases: [
              {
                formPosition: {
                  kind: 'CupSlot',
                  slotKey: 'Tete',
                  roundName: 'Finale',
                  pairOrdinal: null,
                  side: 'A',
                },
                assignment: null,
                entry: null,
              },
            ],
            connections: [],
          }}
        />
      </MemoryRouter>,
    );
    expect(screen.getByText('Non résolue')).toBeInTheDocument();
    expect(screen.getByText('Tete')).toBeInTheDocument();
    expect(
      container.querySelectorAll('.structure-composition-qualifiers__hint-sep'),
    ).toHaveLength(0);
    expect(
      container.querySelectorAll('.structure-entries__meta-unit').length,
    ).toBeGreaterThanOrEqual(1);
    expect(
      container.querySelector('.structure-entries__placed-hint'),
    ).not.toBeNull();
  });

  it('renders the placed reminder in the qualifier hint meta', () => {
    const { container } = renderPanel(
      [populationOccupant(), releasableSlotOccupant()],
      vi.fn(),
      new Map([
        ['e1', { labels: ['Tête'], details: [null], kinds: ['cup'] as const }],
      ]),
    );
    expect(
      container.querySelector('.structure-entries__placed-hint'),
    ).toHaveTextContent('Tête');
    expect(screen.getByText('Non déterminé')).toBeInTheDocument();
    expect(
      screen.getByRole('button', { name: /Non déterminé.*Libérer la place/ }),
    ).toBeInTheDocument();
  });

  it('shows an inert badge without release when several places match', () => {
    const requestRelease = vi.fn();
    renderPanel(
      [
        populationOccupant(),
        releasableSlotOccupant({ slotKey: 'A' }),
        releasableSlotOccupant({ slotKey: 'B' }),
      ],
      requestRelease,
    );

    expect(screen.queryByRole('button', { name: /Libérer/ })).toBeNull();
    expect(screen.getByText('Non déterminé')).toBeInTheDocument();
  });

  it('keeps the apply button when no outgoing rule can be edited', () => {
    renderWithI18n(
      <MemoryRouter>
        <CompositionQualifiersPanel
          groups={[qualifierGroup(false)]}
          inboundComposition={undefined}
          entries={[{ entryId: 'e1', displayName: 'Nord', status: 'Active' }]}
          formatKind="Cup"
          entryPlaceProjections={new Map()}
          schematic={undefined}
          destinationStageId="dest"
          renderSourceState={() => (
            <button type="button">Appliquer la qualification — Poules</button>
          )}
        />
      </MemoryRouter>,
    );

    expect(
      screen.getByRole('button', {
        name: 'Appliquer la qualification — Poules',
      }),
    ).toBeInTheDocument();
    expect(screen.queryByText('Modifier les sorties')).toBeNull();
  });

  it('shows a blocked progression reason on the source line', () => {
    renderBlockedPanel({
      ...blockedReason,
      code: 'SourceCupCompleted',
      blockedStageId: 'src',
      blockedStageName: 'Poules',
      fixtureIds: ['fx-1'],
    });

    expect(
      screen.getByRole('button', {
        name: 'Poules est terminée : plus rien à appliquer',
      }),
    ).toBeInTheDocument();
  });

  it('shows a blocked qualification reason once, under the expected team', async () => {
    const user = userEvent.setup();
    const onViewPlace = vi.fn();
    renderBlockedPanel(
      {
        ...blockedReason,
        code: 'ManualAssignment',
        slotKey: 'S1',
        occupantEntryId: 'e2',
        occupantName: 'Sud',
        correction: 'ClearManualSlot',
        feedKeys: ['q-src-1'],
      },
      onViewPlace,
      {
        seats: [{ entryId: 'e2', displayName: 'Sud', placed: true }],
        arrival: { entryId: 'e1', displayName: 'Nord', state: 'Blocked' },
      },
    );

    expect(screen.getByText('1 place à libérer')).toBeInTheDocument();
    const reason = screen.getByText(/S1 est occupée par Sud, placée à la main/);
    expect(reason.closest('li')).toHaveTextContent('Nord');
    expect(screen.getByText('bloquée')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Voir la place S1' }));
    expect(onViewPlace).toHaveBeenCalledWith('S1');
  });

  it('offers no link to a place that cannot be corrected', () => {
    renderBlockedPanel({
      ...blockedReason,
      code: 'OtherPathOccupant',
      slotKey: 'S1',
      occupantEntryId: 'e2',
      occupantName: 'Sud',
      correction: 'None',
      feedKeys: ['q-src-1'],
    });

    expect(
      screen.getByText(
        'S1 est déjà occupée par Sud. Aucune correction possible pour le moment.',
      ),
    ).toBeInTheDocument();
    expect(
      screen.queryByRole('button', { name: /Voir la place/ }),
    ).not.toBeInTheDocument();
  });

  it('keeps only the freshness badge when the stale team can be replaced', () => {
    renderBlockedPanel(
      {
        ...blockedReason,
        code: 'SlotResultChanged',
        slotKey: 'S1',
        occupantEntryId: 'e1',
        occupantName: 'Nord',
        correction: 'ReplaceInPlace',
        feedKeys: ['q-src-1'],
      },
      vi.fn(),
      {
        seats: [{ entryId: 'e1', displayName: 'Nord', placed: true }],
        arrival: { entryId: 'e2', displayName: 'Sud', state: 'Blocked' },
      },
      [
        populationOccupant({ state: 'Perime', cascadeReplaceable: true }),
        releasableSlotOccupant({
          state: 'Perime',
          releasable: false,
          cascadeReplaceable: true,
        }),
      ],
    );

    expect(
      screen.getByText("1 équipe à remplacer avant d'appliquer"),
    ).toBeInTheDocument();
    expect(screen.getByText('Périmé')).toBeInTheDocument();
    expect(screen.getByText('Nord')).toBeInTheDocument();
    expect(screen.queryByText('Sud')).not.toBeInTheDocument();
    expect(screen.queryByText(/dont le résultat a changé/)).toBeNull();
  });
});

const blockedReason: StructureBlockedInboundReason = {
  code: 'ManualAssignment',
  blockedStageId: 'dest',
  blockedStageName: 'Coupe',
  fixtureIds: [],
  slotKey: null,
  groupId: null,
  occupantEntryId: null,
  occupantName: null,
  occupantOrigin: null,
  occupantSourceName: 'Poules',
  correction: 'None',
  drawCancelRequired: false,
};

function renderBlockedPanel(
  reason: StructureBlockedInboundReason,
  onViewPlace = vi.fn(),
  rule: Partial<StructureInboundFeedRule> = {
    seats: [{ entryId: null, displayName: null, placed: false }],
    arrival: { entryId: 'e1', displayName: 'Nord', state: 'Blocked' },
  },
  resolutionOccupants: StructureResolutionOccupant[] = [],
) {
  const inboundComposition: StructureInboundComposition = {
    configuredVolume: 1,
    resolvedCount: 0,
    rules: [{ feedKey: 'q-src-1', sourceStageId: 'src', seats: [], ...rule }],
  };
  const stage = {
    stageId: 'dest',
    name: 'Coupe',
    status: 'Ready' as const,
    inboundComposition,
    blockedInboundSources: [
      {
        stageId: 'src',
        stageName: 'Poules',
        kind: 'Qualification' as const,
        reasons: [reason],
      },
    ],
  };
  const group = qualifierGroup(false);
  return renderWithI18n(
    <QueryClientProvider client={new QueryClient()}>
      <MemoryRouter>
        <CompositionQualifiersPanel
          groups={[
            {
              ...group,
              rules: group.rules.map((row) => ({
                ...row,
                hubSeats: inboundFeedSeatsFromHub(
                  inboundComposition.rules[0].seats,
                ),
              })),
            },
          ]}
          inboundComposition={inboundComposition}
          entries={[
            { entryId: 'e1', displayName: 'Nord', status: 'Active' },
            { entryId: 'e2', displayName: 'Sud', status: 'Active' },
          ]}
          formatKind="Cup"
          entryPlaceProjections={new Map()}
          schematic={undefined}
          resolutionOccupants={resolutionOccupants}
          destinationStageId="dest"
          teamReasonsByFeedKey={inboundTeamReasonsByFeedKey(stage)}
          onViewPlace={onViewPlace}
          renderSourceState={(sourceStageId) => (
            <InboundSourceState
              competitionId="comp"
              stage={stage}
              sourceStageId={sourceStageId}
              shownFeedKeys={new Set(['q-src-1'])}
              schematic={undefined}
              onViewPhase={vi.fn()}
              onViewPlace={onViewPlace}
            />
          )}
        />
      </MemoryRouter>
    </QueryClientProvider>,
  );
}

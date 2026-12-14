import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import {
  createConfigureGenerateSwissDraw,
  fetchStageOverview,
  publishDraw,
} from '../../../api';
import type {
  StageDraw,
  StageOverview,
  StructureStageHubSummary,
} from '../../../types';
import { StructureSwissDrawDialog } from './StructureSwissDrawDialog';
import { withDrawActions } from '../../../test/withDrawActions';

vi.mock('../../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../../api')>();
  return {
    ...actual,
    fetchStageOverview: vi.fn(),
    createConfigureGenerateSwissDraw: vi.fn(),
    beginSwissManualDraw: vi.fn(),
    publishDraw: vi.fn(),
    rerunSwissDrawGeneration: vi.fn(),
    cancelDraw: vi.fn(),
    redoDraw: vi.fn(),
  };
});

const css = readFileSync(
  join(dirname(fileURLToPath(import.meta.url)), '../structure-dialogs.css'),
  'utf8',
);
const style = document.createElement('style');
style.textContent = css;
document.head.appendChild(style);

const stageId = 'dddddddd-dddd-dddd-dddd-dddddddddddd';
const competitionId = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa';

function swissStage(): StructureStageHubSummary {
  return {
    stageId,
    name: 'Suisse',
    status: 'Ready',
    teamCount: 4,
    matchCount: 0,
    numberOfPeriods: 2,
    durationPerPeriod: 45,
    hasExtraTime: false,
    hasPenaltyShootout: false,
    hasDrawRules: true,
    hasQualificationRules: false,
    qualificationPathCount: 0,
    hasProgressionRules: false,
    progressionPathCount: 0,
    hasTieFormat: false,
    formatKind: 'Swiss',
    compositionEntryCount: 4,
    drawCreateLaunch: { allowed: true, blockReasonCode: null },
  };
}

function swissDraw(overrides: Partial<StageDraw> = {}): StageDraw {
  return {
    id: 'draw-swiss-1',
    kind: 'Swiss',
    status: 'Draft',
    resolutionState: 'Resolved',
    slotPlacements: [],
    groupPlacements: [],
    swissCasePlacements: [
      { caseKey: 'M1-H', entryId: 'e1', displayName: 'Team 1' },
      { caseKey: 'M1-A', entryId: 'e2', displayName: 'Team 2' },
      { caseKey: 'M2-H', entryId: 'e3', displayName: 'Team 3' },
      { caseKey: 'M2-A', entryId: 'e4', displayName: 'Team 4' },
    ],
    swissResolution: {
      origin: 'Random',
      generatedAt: '2026-11-01T12:00:00Z',
    },
    actions: {
      cancel: { state: 'Available' },
      release: { state: 'Hidden', releasableCount: 0 },
      apply: { state: 'Hidden' },
      publishAndApply: { state: 'Hidden' },
      redo: { state: 'Hidden' },
    },
    ...overrides,
  };
}

function overview(draws: StageDraw[]): StageOverview {
  return withDrawActions({
    id: stageId,
    competitionId,
    name: 'Suisse',
    status: 'Ready',
    slots: [],
    rounds: [],
    draws,
    bracketPairs: [],
  });
}

function renderDialog(draws: StageDraw[] = []) {
  vi.mocked(fetchStageOverview).mockResolvedValue(overview(draws));
  const client = new QueryClient({
    defaultOptions: { queries: { retry: false } },
  });
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter>
        <StructureSwissDrawDialog
          open
          onClose={vi.fn()}
          competitionId={competitionId}
          competitionStatus="Ready"
          stage={swissStage()}
          structureStages={[swissStage()]}
          blockDetailRoster={[
            { entryId: 'e1', displayName: 'Team 1' },
            { entryId: 'e2', displayName: 'Team 2' },
            { entryId: 'e3', displayName: 'Team 3' },
            { entryId: 'e4', displayName: 'Team 4' },
          ]}
        />
      </MemoryRouter>
    </QueryClientProvider>,
  );
}

describe('StructureSwissDrawDialog', () => {
  beforeEach(() => {
    vi.mocked(createConfigureGenerateSwissDraw).mockReset();
    vi.mocked(publishDraw).mockReset();
  });

  it('shows launch actions when only cancelled Swiss draws exist', async () => {
    renderDialog([
      swissDraw({
        id: 'cancelled-draw',
        status: 'Cancelled',
        swissCasePlacements: [],
        swissResolution: undefined,
      }),
    ]);
    await screen.findByRole('button', { name: /Tirer au sort|Random draw/i });
    expect(
      screen.getByRole('button', { name: /Placer à la main|Place manually/i }),
    ).toBeInTheDocument();
  });

  it('shows empty state with random and manual actions', async () => {
    renderDialog([]);
    expect(
      await screen.findByText(/Tirage du tour 1|Round 1 draw/i),
    ).toBeInTheDocument();
    await screen.findByRole('button', { name: /Tirer au sort|Random draw/i });
    expect(
      screen.getByRole('button', { name: /Placer à la main|Place manually/i }),
    ).toBeInTheDocument();
  });

  it('shows draft random grid and publish', async () => {
    renderDialog([swissDraw()]);
    expect(await screen.findByText('Team 1')).toBeInTheDocument();
    expect(
      screen.getByRole('button', { name: /Publier|Publish/i }),
    ).toBeInTheDocument();
    expect(
      screen.getByRole('button', { name: /Retirer au sort|Redraw/i }),
    ).toBeInTheDocument();
  });

  it('shows published read-only grid', async () => {
    renderDialog([
      swissDraw({
        status: 'Published',
        actions: {
          cancel: { state: 'Available' },
          release: { state: 'Hidden', releasableCount: 0 },
          apply: { state: 'Hidden' },
          publishAndApply: { state: 'Hidden' },
          redo: { state: 'Available' },
        },
      }),
    ]);
    expect(await screen.findByText('Team 1')).toBeInTheDocument();
    expect(
      screen.queryByRole('button', { name: /Publier|Publish/i }),
    ).not.toBeInTheDocument();
    expect(
      screen.getByRole('button', { name: /Refaire le tirage|Redo draw/i }),
    ).toBeInTheDocument();
  });

  it('runs random create from empty state', async () => {
    vi.mocked(createConfigureGenerateSwissDraw).mockResolvedValue({
      drawId: 'new',
      isResolved: true,
      isNoSolution: false,
    });
    const user = userEvent.setup();
    renderDialog([]);
    const randomBtn = await screen.findByRole('button', {
      name: /Tirer au sort|Random draw/i,
    });
    await user.click(randomBtn);
    await waitFor(() => {
      expect(createConfigureGenerateSwissDraw).toHaveBeenCalledWith(stageId);
    });
  });
});

import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { assignSwissDrawCase, clearSwissDrawCase } from '../../../api';
import type { StageDraw, StructureStageHubSummary } from '../../../types';
import { StructureSwissManualPlacementDialog } from './StructureSwissManualPlacementDialog';

vi.mock('../../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../../api')>();
  return {
    ...actual,
    assignSwissDrawCase: vi.fn(),
    clearSwissDrawCase: vi.fn(),
  };
});

const stageId = 'stage-swiss';

function hubStage(): StructureStageHubSummary {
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
    compositionEntryIds: ['e1', 'e2', 'e3', 'e4'],
    compositionEntryCount: 4,
  };
}

function manualDraw(): StageDraw {
  return {
    id: 'draw-1',
    kind: 'Swiss',
    status: 'Draft',
    resolutionState: 'Resolved',
    slotPlacements: [],
    groupPlacements: [],
    swissCasePlacements: [
      { caseKey: 'M1-H', entryId: null, displayName: null },
      { caseKey: 'M1-A', entryId: null, displayName: null },
      { caseKey: 'M2-H', entryId: null, displayName: null },
      { caseKey: 'M2-A', entryId: null, displayName: null },
    ],
    swissResolution: {
      origin: 'Manual',
      generatedAt: '2026-11-01T12:00:00Z',
    },
  };
}

describe('StructureSwissManualPlacementDialog', () => {
  beforeEach(() => {
    vi.mocked(assignSwissDrawCase).mockReset();
    vi.mocked(clearSwissDrawCase).mockReset();
  });

  it('renders team ChoiceTiles without tabIndex=-1 on the list', () => {
    const client = new QueryClient({
      defaultOptions: { queries: { retry: false } },
    });
    render(
      <QueryClientProvider client={client}>
        <MemoryRouter>
          <StructureSwissManualPlacementDialog
            open
            onClose={vi.fn()}
            competitionId="comp"
            stage={hubStage()}
            entries={[
              { entryId: 'e1', displayName: 'Alpha', status: 'Active' },
              { entryId: 'e2', displayName: 'Beta', status: 'Active' },
            ]}
            draw={manualDraw()}
            structureStages={[hubStage()]}
            initialCaseKey="M1-H"
          />
        </MemoryRouter>
      </QueryClientProvider>,
    );
    const radios = screen.getAllByRole('radio');
    expect(radios.length).toBeGreaterThan(0);
    const list = screen
      .getByRole('radiogroup', { name: /Équipe|Team/i })
      .closest('.structure-manual-placement__teams');
    expect(list?.getAttribute('tabindex')).not.toBe('-1');
  });
});

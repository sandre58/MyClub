import { screen, within } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { fetchCompetitionOverview } from '../../api';
import {
  inProgressLayoutBase,
  overviewView,
  renderOverviewPage,
  setupDefaultStructureMock,
} from './competitionOverviewPageTestHelpers';

vi.mock('../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../api')>();
  return {
    ...actual,
    fetchCompetitionOverview: vi.fn(),
    fetchStructureView: vi.fn(),
  };
});

const sourceA = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1';
const sourceB = 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2';

describe('CompetitionOverviewPage — Apply qualification', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    setupDefaultStructureMock();
  });

  it('shows one qualification button per source, labelled with the source name, in received order', async () => {
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      inProgressLayoutBase({
        naturalProgression: { code: 'ApplyQualification' },
        availableActions: [
          {
            code: 'ApplyQualification',
            guaranteed: false,
            stageId: sourceA,
            params: { stageName: 'Poules A' },
          },
          {
            code: 'ApplyQualification',
            guaranteed: false,
            stageId: sourceB,
            params: { stageName: 'Poules B' },
          },
        ],
      }),
    );

    renderOverviewPage();

    const progression = await screen.findByTestId(
      'overview-region-progression',
    );
    const buttons = within(progression).getAllByRole('button', {
      name: /Appliquer la qualification/,
    });
    expect(buttons).toHaveLength(2);
    expect(buttons[0]).toHaveTextContent(
      'Appliquer la qualification — Poules A',
    );
    expect(buttons[1]).toHaveTextContent(
      'Appliquer la qualification — Poules B',
    );
  });

  it('shows the qualification button in Draft when it is the next action', async () => {
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      overviewView({
        status: 'Draft',
        cycleReading: { code: 'Construction' },
        naturalProgression: { code: 'ApplyQualification' },
        availableActions: [
          {
            code: 'ApplyQualification',
            guaranteed: false,
            stageId: sourceA,
            params: { stageName: 'Poules' },
          },
        ],
      }),
    );

    renderOverviewPage();

    const progression = await screen.findByTestId(
      'overview-region-progression',
    );
    expect(
      within(progression).getByRole('button', {
        name: 'Appliquer la qualification — Poules',
      }),
    ).toBeVisible();
  });

  it('hides qualification buttons when a higher-priority next action is selected', async () => {
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      inProgressLayoutBase({
        naturalProgression: { code: 'ApplyProgression' },
        availableActions: [
          {
            code: 'ApplyProgression',
            guaranteed: false,
            stageId: sourceA,
            fixtureId: 'ffffffff-ffff-ffff-ffff-ffffffffffff',
          },
          {
            code: 'ApplyQualification',
            guaranteed: false,
            stageId: sourceB,
            params: { stageName: 'Poules B' },
          },
        ],
      }),
    );

    renderOverviewPage();

    const progression = await screen.findByTestId(
      'overview-region-progression',
    );
    expect(
      within(progression).getByRole('button', {
        name: 'Appliquer la progression',
      }),
    ).toBeVisible();
    expect(
      within(progression).queryByRole('button', {
        name: /Appliquer la qualification/,
      }),
    ).not.toBeInTheDocument();
  });
});

import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import {
  ApiError,
  deleteCompetition,
  fetchCompetitionOverview,
} from '../../api';
import {
  competitionId,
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
    deleteCompetition: vi.fn(),
  };
});

const action = 'Supprimer la compétition';

describe('CompetitionOverviewPage — deletion', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    setupDefaultStructureMock();
  });

  async function openDialog() {
    const user = userEvent.setup();
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      overviewView({ canDelete: true }),
    );
    renderOverviewPage();
    await user.click(await screen.findByRole('button', { name: action }));
    return { user, dialog: screen.getByRole('dialog', { name: action }) };
  }

  it('offers no deletion when the Read does not allow it', async () => {
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(overviewView({}));

    renderOverviewPage();

    await screen.findByTestId('overview-page');
    expect(
      screen.queryByRole('button', { name: action }),
    ).not.toBeInTheDocument();
  });

  it('deletes nothing when the confirmation is cancelled', async () => {
    const { user, dialog } = await openDialog();

    await user.click(within(dialog).getByRole('button', { name: 'Annuler' }));

    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(deleteCompetition).not.toHaveBeenCalled();
  });

  it('deletes after confirmation and leaves the competition', async () => {
    vi.mocked(deleteCompetition).mockResolvedValue();
    const { user, dialog } = await openDialog();

    await user.click(
      within(dialog).getByRole('button', { name: 'Supprimer définitivement' }),
    );

    await waitFor(() =>
      expect(screen.queryByTestId('overview-page')).not.toBeInTheDocument(),
    );
    expect(deleteCompetition).toHaveBeenCalledWith(competitionId);
  });

  it('keeps the dialog open and explains a refusal', async () => {
    vi.mocked(deleteCompetition).mockRejectedValue(
      new ApiError(
        409,
        'Conflict',
        undefined,
        'Competition.DeletionNotAllowed',
      ),
    );
    const { user, dialog } = await openDialog();
    // The refetch that follows the refusal no longer allows deletion.
    vi.mocked(fetchCompetitionOverview).mockResolvedValue(
      overviewView({ canDelete: false }),
    );

    await user.click(
      within(dialog).getByRole('button', { name: 'Supprimer définitivement' }),
    );

    // Behind the dialog the page is hidden from the accessibility tree.
    await waitFor(() =>
      expect(
        screen.queryByRole('button', { name: action, hidden: true }),
      ).not.toBeInTheDocument(),
    );
    expect(screen.getByRole('alert')).toHaveTextContent(
      'ne peut plus être supprimée',
    );
  });
});

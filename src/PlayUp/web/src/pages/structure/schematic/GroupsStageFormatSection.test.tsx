import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import i18n from '../../../i18n';
import { defaultSkeletonForm } from './structureSkeletonForm';
import { GroupsStageFormatSection } from './GroupsStageFormatSection';

beforeEach(async () => {
  await i18n.changeLanguage('fr');
});

function renderSection(
  overrides: Partial<ReturnType<typeof defaultSkeletonForm>> = {},
  onChange = vi.fn(),
) {
  const state = {
    ...defaultSkeletonForm('Groups'),
    groupInputTeamCount: 13,
    groupCount: 3,
    autoDistributeGroups: true,
    ...overrides,
  };
  render(
    <GroupsStageFormatSection
      state={state}
      onChange={onChange}
      competitionMaximumTeams={32}
    />,
  );
  return { state, onChange };
}

describe('GroupsStageFormatSection', () => {
  it('previews balanced groups when automatic distribution is on', () => {
    renderSection();
    expect(screen.getByText('13 équipes · 3 groupes')).toBeInTheDocument();
    expect(screen.getByText('Groupe A · 5')).toBeInTheDocument();
    expect(screen.getByText('Groupe B · 4')).toBeInTheDocument();
    expect(screen.getByText('Groupe C · 4')).toBeInTheDocument();
  });

  it('blocks submit state on manual total mismatch and offers auto distribute', async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    renderSection(
      {
        autoDistributeGroups: false,
        groupCapacities: [6, 4, 4],
      },
      onChange,
    );

    expect(screen.getByText('14 / 13 équipes')).toBeInTheDocument();
    expect(
      screen.getByText('14 places définies pour 13 équipes en entrée'),
    ).toBeInTheDocument();

    await user.click(
      screen.getByRole('button', { name: 'Répartir automatiquement' }),
    );
    expect(onChange).toHaveBeenCalled();
  });

  it('shows a non-blocking spread warning with auto distribute in manual mode', async () => {
    const onChange = vi.fn();
    renderSection(
      {
        autoDistributeGroups: false,
        groupCapacities: [6, 4, 3],
      },
      onChange,
    );

    expect(
      screen.getByText(/tailles très différentes \(de 3 à 6 places\)/i),
    ).toBeInTheDocument();
    expect(
      screen.getByRole('button', { name: 'Répartir automatiquement' }),
    ).toBeInTheDocument();
  });
});

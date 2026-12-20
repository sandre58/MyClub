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
    customizeGroupDistribution: false,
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
  it('uses the same team-count label as Swiss and previews mini cards when customize is off', () => {
    renderSection();
    expect(screen.getByLabelText(/Nombre d.équipes/)).toBeInTheDocument();
    expect(
      screen.queryByText('13 équipes · 3 groupes'),
    ).not.toBeInTheDocument();
    expect(screen.getByText('Groupe A')).toBeInTheDocument();
    expect(screen.getByText('5')).toBeInTheDocument();
    expect(screen.queryByRole('status')).toBeNull();
  });

  it('shows mismatch counter and danger alert only in customize mode', async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    renderSection(
      {
        customizeGroupDistribution: true,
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

  it('shows spread warning and auto distribute in customize mode', () => {
    renderSection({
      customizeGroupDistribution: true,
      groupCapacities: [6, 4, 3],
    });

    expect(
      screen.getByText(/tailles très différentes \(de 3 à 6 places\)/i),
    ).toBeInTheDocument();
    expect(
      screen.getByRole('button', { name: 'Répartir automatiquement' }),
    ).toBeInTheDocument();
  });

  it('caps mini-schematic slots at eight with overflow label', () => {
    renderSection({
      groupInputTeamCount: 24,
      groupCount: 2,
      customizeGroupDistribution: false,
    });

    expect(screen.getAllByText('+4')).toHaveLength(2);
    const slots = document.querySelectorAll('.structure-group-mini-card__slot');
    expect(slots).toHaveLength(16);
  });

  it('keeps group cards inside the customize panel container', () => {
    renderSection();
    const panel = document.querySelector('.structure-groups-distribution');
    const card = document.querySelector('.structure-group-mini-card');
    expect(panel?.contains(card ?? null)).toBe(true);
  });
});

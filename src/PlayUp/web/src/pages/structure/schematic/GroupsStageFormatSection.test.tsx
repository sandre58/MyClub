import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import i18n from '../../../i18n';
import {
  applyAutomaticGroupDistribution,
  defaultSkeletonForm,
} from './structureSkeletonForm';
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
  it('shows a read-only mini-schematic preview below the customize panel when toggle is off', () => {
    renderSection();
    expect(screen.getByLabelText(/Nombre d.équipes/)).toBeInTheDocument();
    expect(screen.getByText('Groupe A')).toBeInTheDocument();
    expect(screen.getByText('5')).toBeInTheDocument();

    const panel = document.querySelector('.structure-groups-customize');
    const preview = document.querySelector('.structure-groups-preview');
    const card = preview?.querySelector('.structure-group-mini-card');
    expect(preview?.contains(card ?? null)).toBe(true);
    expect(panel?.contains(card ?? null)).toBe(false);
    expect(
      preview?.querySelector('.structure-group-mini-card__capacity-input'),
    ).toBeNull();
  });

  it('shows editable inputs and alerts inside the panel while preview updates below', async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    renderSection(
      {
        customizeGroupDistribution: true,
        groupCapacities: [6, 4, 4],
      },
      onChange,
    );

    const panel = document.querySelector('.structure-groups-customize');
    expect(
      panel?.querySelector('.structure-groups-customize__inputs'),
    ).not.toBeNull();
    expect(screen.getByLabelText('Groupe A')).toBeInTheDocument();
    expect(
      document.querySelector('.structure-groups-customize__sum'),
    ).toBeNull();
    const mismatchAlert = screen.getByRole('alert');
    expect(mismatchAlert).toHaveTextContent('14 / 13 équipes');
    expect(mismatchAlert).toHaveTextContent('retirez 1 place');
    expect(document.querySelector('.structure-groups-preview')).not.toBeNull();

    await user.click(
      screen.getByRole('button', { name: 'Répartir automatiquement' }),
    );
    expect(onChange).toHaveBeenCalled();
    const next = onChange.mock.calls[0]?.[0];
    expect(next.customizeGroupDistribution).toBe(true);
    expect(next.groupCapacities).toEqual([5, 4, 4]);
  });

  it('shows under-capacity guidance in the mismatch alert', () => {
    renderSection({
      customizeGroupDistribution: true,
      groupInputTeamCount: 20,
      groupCapacities: [8, 6, 4],
    });

    const mismatchAlert = screen.getByRole('alert');
    expect(mismatchAlert).toHaveTextContent('18 / 20 équipes');
    expect(mismatchAlert).toHaveTextContent('ajoutez 2 places');
  });

  it('shows spread warning inside the customize panel', () => {
    renderSection({
      customizeGroupDistribution: true,
      groupCapacities: [6, 4, 3],
    });

    expect(
      screen.getByText(/tailles très différentes \(de 3 à 6 places\)/i),
    ).toBeInTheDocument();
    expect(
      document
        .querySelector('.structure-groups-customize')
        ?.contains(screen.getByRole('status')),
    ).toBe(true);
  });

  it('keeps customize on when auto-distributing from spread warning', async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    const state = {
      ...defaultSkeletonForm('Groups'),
      groupInputTeamCount: 13,
      groupCount: 3,
      customizeGroupDistribution: true,
      groupCapacities: [6, 4, 3],
    };
    render(
      <GroupsStageFormatSection
        state={state}
        onChange={onChange}
        competitionMaximumTeams={32}
      />,
    );

    await user.click(
      screen.getByRole('button', { name: 'Répartir automatiquement' }),
    );
    expect(onChange).toHaveBeenCalledWith(
      applyAutomaticGroupDistribution(state),
    );
  });

  it('caps mini-schematic slots at eight with overflow label in the preview', () => {
    renderSection({
      groupInputTeamCount: 24,
      groupCount: 2,
      customizeGroupDistribution: false,
    });

    const preview = document.querySelector('.structure-groups-preview');
    expect(screen.getAllByText('+4')).toHaveLength(2);
    const slots = preview?.querySelectorAll('.structure-group-mini-card__slot');
    expect(slots).toHaveLength(16);
  });
});

import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import i18n from '../../../i18n';
import { defaultSkeletonForm } from './structureSkeletonForm';
import { HeterogeneousGroupCapacitiesFields } from './HeterogeneousGroupCapacitiesFields';

beforeEach(async () => {
  await i18n.changeLanguage('fr');
});

function renderFields(
  overrides: Partial<ReturnType<typeof defaultSkeletonForm>> = {},
  onChange = vi.fn(),
) {
  const state = {
    ...defaultSkeletonForm('Groups'),
    groupCount: 3,
    heterogeneousGroupSizes: true,
    groupCapacities: [6, 4, 3],
    participantsPerGroup: 4,
    ...overrides,
  };
  render(
    <HeterogeneousGroupCapacitiesFields state={state} onChange={onChange} />,
  );
  return { state, onChange };
}

describe('HeterogeneousGroupCapacitiesFields', () => {
  it('shows a spread warning and keeps editing available', () => {
    renderFields();
    expect(screen.getByRole('status')).toHaveTextContent(/de 3 à 6 places/i);
    expect(screen.getByLabelText('Places du groupe A')).toBeEnabled();
  });

  it('hides the spread warning when max − min is at most 1', () => {
    renderFields({ groupCapacities: [5, 5, 4] });
    expect(screen.queryByRole('status')).toBeNull();
  });

  it('applies an even distribution from the current total', async () => {
    const user = userEvent.setup();
    const onChange = vi.fn();
    renderFields({ groupCapacities: [5, 3, 3] }, onChange);

    await user.click(
      screen.getByRole('button', { name: 'Répartir équitablement' }),
    );

    expect(onChange).toHaveBeenCalledWith(
      expect.objectContaining({ groupCapacities: [4, 4, 3] }),
    );
  });

  it('hides the distribute action when capacities are already balanced', () => {
    renderFields({ groupCapacities: [5, 5, 4] });
    expect(
      screen.queryByRole('button', { name: 'Répartir équitablement' }),
    ).toBeNull();
  });
});

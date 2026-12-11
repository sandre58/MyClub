import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';

import { GroupsSchematicView } from './GroupsSchematicView';
import type { GroupsSchematicGroup } from './groupsSchematic';

function group(overrides: Partial<GroupsSchematicGroup>): GroupsSchematicGroup {
  return {
    id: 'g1',
    name: 'Groupe A',
    capacity: 2,
    entries: [],
    ...overrides,
  };
}

describe('GroupsSchematicView', () => {
  it('renders a card without a title when the group name is empty', () => {
    const { container } = render(
      <GroupsSchematicView
        groups={[group({ id: 'pair-0', name: '', capacity: 2 })]}
        renderSeat={() => <span>slot</span>}
      />,
    );
    expect(
      container.querySelector('.regulation-schematic__card-head'),
    ).toBeNull();
    expect(screen.getAllByText('slot')).toHaveLength(2);
  });

  it('keeps the titled card head for named groups', () => {
    const { container } = render(
      <GroupsSchematicView
        groups={[group({ name: 'Groupe A' })]}
        renderSeat={() => <span>slot</span>}
      />,
    );
    expect(
      container.querySelector('.regulation-schematic__card-head'),
    ).not.toBeNull();
    expect(screen.getByText('Groupe A')).toBeInTheDocument();
  });
});

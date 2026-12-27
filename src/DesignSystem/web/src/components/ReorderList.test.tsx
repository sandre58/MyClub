import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { DEFAULT_DESIGN_SYSTEM_LABELS } from '../labels/defaultLabels';
import { LabelsProvider } from '../labels/LabelsProvider';
import { FRENCH_DESIGN_SYSTEM_LABELS } from '../labels/frenchLabels';
import { ReorderList } from './ReorderList';

const items = ['alpha', 'beta', 'gamma'];

describe('ReorderList', () => {
  it('moves an item down when the move-down control is clicked', async () => {
    const user = userEvent.setup();
    const onReorder = vi.fn();
    render(
      <ReorderList
        items={items}
        getKey={(item) => item}
        onReorder={onReorder}
        renderContent={(item) => item}
      />,
    );

    const moveDownButtons = screen.getAllByRole('button', {
      name: DEFAULT_DESIGN_SYSTEM_LABELS.moveDown,
    });
    await user.click(moveDownButtons[0]);

    expect(onReorder).toHaveBeenCalledWith(['beta', 'alpha', 'gamma']);
    expect(screen.getByRole('status')).toHaveTextContent(
      DEFAULT_DESIGN_SYSTEM_LABELS.formatReorderMoved(2, 3),
    );
  });

  it('disables move up at minMoveIndex and keeps pinned rows without move controls', () => {
    render(
      <ReorderList
        items={['pinned', 'beta', 'gamma']}
        getKey={(item) => item}
        minMoveIndex={1}
        canDrag={(item) => item !== 'pinned'}
        onReorder={() => undefined}
        renderContent={(item) => item}
      />,
    );

    expect(
      screen.queryAllByRole('button', {
        name: DEFAULT_DESIGN_SYSTEM_LABELS.moveUp,
      }),
    ).toHaveLength(2);
    const moveUpForBeta = screen.getAllByRole('button', {
      name: DEFAULT_DESIGN_SYSTEM_LABELS.moveUp,
    })[0];
    expect(moveUpForBeta).toBeDisabled();
  });

  it('moves with Alt+ArrowDown and announces the new position', async () => {
    const user = userEvent.setup();
    const onReorder = vi.fn();
    render(
      <ReorderList
        items={items}
        getKey={(item) => item}
        onReorder={onReorder}
        renderContent={(item) => item}
      />,
    );

    const rows = screen.getAllByRole('listitem');
    await user.click(rows[0]);
    await user.keyboard('{Alt>}{ArrowDown}{/Alt}');

    expect(onReorder).toHaveBeenCalledWith(['beta', 'alpha', 'gamma']);
    expect(screen.getByRole('status')).toHaveTextContent(
      DEFAULT_DESIGN_SYSTEM_LABELS.formatReorderMoved(2, 3),
    );
  });

  it('uses provider labels for move controls', async () => {
    const user = userEvent.setup();
    const onReorder = vi.fn();
    render(
      <LabelsProvider labels={FRENCH_DESIGN_SYSTEM_LABELS}>
        <ReorderList
          items={items}
          getKey={(item) => item}
          onReorder={onReorder}
          renderContent={(item) => item}
        />
      </LabelsProvider>,
    );

    await user.click(
      screen.getAllByRole('button', {
        name: FRENCH_DESIGN_SYSTEM_LABELS.moveDown,
      })[0],
    );

    expect(screen.getByRole('status')).toHaveTextContent(
      FRENCH_DESIGN_SYSTEM_LABELS.formatReorderMoved(2, 3),
    );
  });
});

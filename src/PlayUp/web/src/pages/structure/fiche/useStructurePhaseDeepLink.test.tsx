import { render, screen, waitFor } from '@testing-library/react';
import type { ReactNode } from 'react';
import { describe, expect, it, vi } from 'vitest';
import type { StructureStageHubSummary } from '../../../types';
import { useStructurePhaseDeepLink } from './useStructurePhaseDeepLink';

const stage = { stageId: 'dest' } as StructureStageHubSummary;

function Target({ children }: { children: ReactNode }) {
  useStructurePhaseDeepLink({
    stage,
    initialFocus: 'composition-qualifiers',
    openDialog: vi.fn(),
  } as unknown as Parameters<typeof useStructurePhaseDeepLink>[0]);
  return <section id="composition-qualifiers">{children}</section>;
}

describe('useStructurePhaseDeepLink', () => {
  it('focuses the apply button when an alert opens the phase', async () => {
    render(
      <Target>
        <button data-view-phase="">Voir la phase</button>
        <button data-inbound-apply="">Appliquer</button>
      </Target>,
    );
    await waitFor(() => expect(screen.getByText('Appliquer')).toHaveFocus());
  });

  it('focuses the link to the source phase when nothing can be applied', async () => {
    render(
      <Target>
        <button data-view-phase="">Voir la phase</button>
      </Target>,
    );
    await waitFor(() =>
      expect(screen.getByText('Voir la phase')).toHaveFocus(),
    );
  });
});

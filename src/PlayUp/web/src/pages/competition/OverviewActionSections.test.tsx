import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { renderWithI18n } from '../../test/renderWithI18n';
import type { OverviewView } from '../../types';
import { NaturalProgressionSection } from './OverviewActionSections';
import type { ActionRunner } from './useOverviewActionRunner';

const noopRunner = {
  mutation: { isPending: false },
  activeKey: null,
  resolveIntent: () => ({ kind: 'unsupported' as const }),
  onActionClick: () => undefined,
} as unknown as ActionRunner;

describe('NaturalProgressionSection', () => {
  it('interpolates PrepareStage name in the next-action title', () => {
    const stageName = 'Phase finale';
    const data = {
      competitionId: 'comp-1',
      availableActions: [
        {
          code: 'PrepareStage',
          guaranteed: false,
          stageId: 'stage-1',
          params: { stageName },
        },
      ],
    } as unknown as OverviewView;

    renderWithI18n(
      <NaturalProgressionSection
        data={data}
        actionRunner={noopRunner}
        lifecycleActions={[
          {
            code: 'PrepareStage',
            guaranteed: false,
            stageId: 'stage-1',
            params: { stageName },
          },
        ]}
        competitionCycleActions={[]}
      />,
    );

    const section = screen
      .getByRole('heading', { name: 'Prochaine action' })
      .closest('section');
    expect(section).toHaveTextContent(
      `Marquer la phase « ${stageName} » comme prête`,
    );
  });

  it('shows alsoAdvancesInSourceCup hint on grouped progression actions', () => {
    const data = {
      competitionId: 'comp-1',
      naturalProgression: { code: 'ApplyProgression' },
      availableActions: [
        {
          code: 'ApplyProgression',
          guaranteed: false,
          stageId: 'stage-1',
          fixtureId: 'fx-1',
          fixtureIds: ['fx-1', 'fx-2'],
          params: {
            stageName: 'Quarts',
            alsoAdvancesInSourceCup: 'true',
          },
        },
      ],
    } as unknown as OverviewView;

    renderWithI18n(
      <NaturalProgressionSection
        data={data}
        actionRunner={noopRunner}
        lifecycleActions={[]}
        competitionCycleActions={[]}
      />,
    );

    expect(
      screen.getByText('Avance aussi une équipe dans Quarts'),
    ).toBeInTheDocument();
    expect(
      screen.getByRole('button', {
        name: 'Appliquer la progression — Quarts',
      }),
    ).toBeInTheDocument();
  });
});

import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { renderWithI18n } from '../../../test/renderWithI18n';
import { InboundQualificationActions } from './InboundQualificationActions';

describe('InboundQualificationActions', () => {
  it('renders one apply button per source and the other destination mention', () => {
    const queryClient = new QueryClient({
      defaultOptions: { queries: { retry: false } },
    });
    renderWithI18n(
      <QueryClientProvider client={queryClient}>
        <InboundQualificationActions
          competitionId="comp-1"
          destinationStageId="dest"
          applicable={[
            {
              stageId: 'src',
              stageName: 'Poules',
              alsoAppliesToStageNames: ['Finale'],
            },
          ]}
          blocked={[]}
        />
      </QueryClientProvider>,
    );

    expect(
      screen.getByRole('button', {
        name: 'Appliquer la qualification — Poules',
      }),
    ).toBeInTheDocument();
    expect(screen.getByText('Applique aussi vers Finale')).toBeInTheDocument();
  });

  it('renders blocked explanations without an apply button', () => {
    const queryClient = new QueryClient({
      defaultOptions: { queries: { retry: false } },
    });
    renderWithI18n(
      <QueryClientProvider client={queryClient}>
        <InboundQualificationActions
          competitionId="comp-1"
          destinationStageId="dest"
          applicable={[]}
          blocked={[
            {
              stageId: 'src',
              stageName: 'Poules',
              kind: 'Qualification',
              reasons: [
                {
                  code: 'SourceMatchesIncomplete',
                  blockedStageId: 'src',
                  blockedStageName: 'Poules',
                  fixtureIds: [],
                  slotKey: null,
                  groupId: null,
                  occupantEntryId: null,
                  occupantName: null,
                  occupantOrigin: null,
                  occupantSourceName: 'Poules',
                  correction: 'FinishSourceMatches',
                  drawCancelRequired: false,
                },
              ],
            },
          ]}
        />
      </QueryClientProvider>,
    );

    expect(
      screen.queryByRole('button', {
        name: 'Appliquer la qualification — Poules',
      }),
    ).not.toBeInTheDocument();
    expect(
      screen.getByText(
        /Terminez tous les matchs prévus de Poules avant d'appliquer/,
      ),
    ).toBeInTheDocument();
  });
});

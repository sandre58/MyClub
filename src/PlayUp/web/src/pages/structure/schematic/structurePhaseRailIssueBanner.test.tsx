import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';

import type { StructureStageHubSummary, StructureView } from '../../../types';
import { renderWithI18n } from '../../../test/renderWithI18n';
import { StructurePhaseRailIssueBanner } from './structurePhaseRailIssueBanner';

const stage: StructureStageHubSummary = {
  stageId: 'cccccccc-cccc-cccc-cccc-cccccccccccc',
  name: 'Phase',
  status: 'Draft',
  teamCount: 4,
  matchCount: 0,
  numberOfPeriods: 2,
  durationPerPeriod: 45,
  hasExtraTime: false,
  hasPenaltyShootout: false,
  hasDrawRules: false,
  hasQualificationRules: false,
  qualificationPathCount: 0,
  hasProgressionRules: false,
  progressionPathCount: 0,
  hasTieFormat: false,
  formatKind: 'Cup',
};

const data = {
  competitionId: 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa',
  status: 'Draft',
  format: { primaryStageId: stage.stageId },
  stages: [stage],
  participants: { entries: [] },
} as unknown as StructureView;

describe('StructurePhaseRailIssueBanner', () => {
  it('renders nothing when codes are empty', () => {
    const { container } = render(
      <StructurePhaseRailIssueBanner codes={[]} data={data} stage={stage} />,
    );
    expect(container.firstChild).toBeNull();
  });

  it('renders a status row per diagnostic code', () => {
    render(
      <StructurePhaseRailIssueBanner
        codes={['PopulationShortfall']}
        data={data}
        stage={stage}
      />,
    );
    expect(screen.getByRole('list')).toBeTruthy();
    expect(screen.getByRole('status')).toBeTruthy();
  });

  it('uses full-composition PopulationShortfall copy when band is full', () => {
    const fullStage = {
      ...stage,
      compositionEntryCount: 8,
      compositionCapacity: 8,
    };
    render(
      <StructurePhaseRailIssueBanner
        codes={['PopulationShortfall']}
        data={{ ...data, stages: [fullStage] }}
        stage={fullStage}
      />,
    );
    expect(screen.getByText(/écart de population attendue/i)).toBeTruthy();
    expect(screen.getByText(/composition est complète/i)).toBeTruthy();
  });

  it('requests paused issue copy when stage is Suspended', () => {
    const suspendedStage = { ...stage, status: 'Suspended' as const };
    render(
      <StructurePhaseRailIssueBanner
        codes={['PopulationShortfall']}
        data={{ ...data, stages: [suspendedStage] }}
        stage={suspendedStage}
      />,
    );
    expect(screen.getByText(/constat en pause/i)).toBeTruthy();
  });

  it('shows cancel-start CTA on CupExploitationIncompleteEntry when revert is possible', async () => {
    const user = userEvent.setup();
    const onCancelStart = vi.fn();
    const runningStage = {
      ...stage,
      status: 'Running' as const,
      lifecycle: {
        transition: { code: 'CompleteStage', enabled: false },
        cupExploitationEntryIntegrity: {
          placementIncomplete: true,
          materializedEntryMatchesIncomplete: false,
          revertToReadyPossible: true,
        },
        cancelStartTransition: { code: 'RevertToReadyStage', enabled: true },
      },
    } as StructureStageHubSummary;

    renderWithI18n(
      <StructurePhaseRailIssueBanner
        codes={['CupExploitationIncompleteEntry']}
        data={{ ...data, stages: [runningStage] }}
        stage={runningStage}
        onCancelStart={onCancelStart}
      />,
    );

    const cancel = screen.getByRole('button', {
      name: /annuler le démarrage/i,
    });
    expect(cancel).toBeEnabled();
    expect(
      screen.getByText(/annulez le démarrage pour compléter le tour d.entrée/i),
    ).toBeTruthy();
    await user.click(cancel);
    expect(onCancelStart).toHaveBeenCalledTimes(1);
  });

  it('hides cancel-start CTA when revert is blocked and shows blocked copy', () => {
    const runningStage = {
      ...stage,
      status: 'Running' as const,
      lifecycle: {
        transition: { code: 'CompleteStage', enabled: true },
        cupExploitationEntryIntegrity: {
          placementIncomplete: false,
          materializedEntryMatchesIncomplete: true,
          revertToReadyPossible: false,
          revertBlockedReasonCode: 'MatchLifecycleStarted',
        },
        cancelStartTransition: { code: 'RevertToReadyStage', enabled: false },
      },
    } as StructureStageHubSummary;

    renderWithI18n(
      <StructurePhaseRailIssueBanner
        codes={['CupExploitationIncompleteEntry']}
        data={{ ...data, stages: [runningStage] }}
        stage={runningStage}
        onCancelStart={vi.fn()}
      />,
    );

    expect(
      screen.queryByRole('button', { name: /annuler le démarrage/i }),
    ).toBeNull();
    expect(
      screen.getByText(
        /annulation du démarrage et le retour en préparation ne sont plus possibles/i,
      ),
    ).toBeTruthy();
  });
});

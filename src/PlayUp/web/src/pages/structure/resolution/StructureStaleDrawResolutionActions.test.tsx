import type { ComponentProps } from 'react';
import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';

import type { StageDraw, StructureStageHubSummary } from '../../../types';
import { drawActions, hiddenDrawActions } from '../../../test/withDrawActions';
import i18n from '../../../i18n';
import { renderWithI18n } from '../../../test/renderWithI18n';
import { DRAW_RELEASE_ATTACHED_MATCHES } from '../../../model/structure/draw/drawActions';
import { StructureStaleDrawResolutionActions } from './StructureStaleDrawResolutionActions';

const structureStages: readonly StructureStageHubSummary[] = [
  {
    stageId: '11111111-1111-1111-1111-111111111111',
    name: 'Cup',
    status: 'Draft',
    teamCount: 4,
    matchCount: 0,
    groupCount: 0,
    roundCount: 0,
    numberOfPeriods: 2,
    durationPerPeriod: 45,
    hasExtraTime: false,
    hasPenaltyShootout: false,
    hasStandingRules: false,
    hasDrawRules: true,
    hasQualificationRules: false,
    qualificationPathCount: 0,
    hasProgressionRules: false,
    progressionPathCount: 0,
    hasTieFormat: false,
    formatKind: 'Cup',
    compositionCapacity: null,
    manualEntryCount: 0,
    actions: [],
  },
];

function appliedDraw(actions: ReturnType<typeof drawActions>): StageDraw {
  return {
    id: 'draw-1',
    kind: 'Slot',
    status: 'Published',
    resolutionState: 'Resolved',
    slotPlacements: [],
    actions,
  };
}

const noop = () => {};

type Props = ComponentProps<typeof StructureStaleDrawResolutionActions>;

function renderActions(overrides: Partial<Props> = {}) {
  const activeDraw = appliedDraw(
    drawActions({
      redo: { state: 'Available' },
      release: { state: 'Available', releasableCount: 2, drawnTargetCount: 2 },
    }),
  );
  const resolvedActive =
    overrides.activeDraw === undefined ? activeDraw : overrides.activeDraw;
  const props: Props = {
    releaseCta: {
      draw: null,
      aligned: 0,
      total: 0,
      disabled: true,
      disabledReason: null,
    },
    redoPending: false,
    releasePending: false,
    redoError: null,
    releaseError: null,
    confirmRedoOpen: false,
    confirmReleaseOpen: false,
    structureStages,
    onOpenConfirmRedo: noop,
    onOpenConfirmRelease: noop,
    onCancelConfirmRedo: noop,
    onCancelConfirmRelease: noop,
    onConfirmRedo: noop,
    onConfirmRelease: noop,
    ...overrides,
    activeDraw: resolvedActive,
    stageDraws:
      overrides.stageDraws ?? (resolvedActive != null ? [resolvedActive] : []),
  };

  return renderWithI18n(<StructureStaleDrawResolutionActions {...props} />);
}

describe('StructureStaleDrawResolutionActions', () => {
  it('shows Refaire and Libérer when server allows both', () => {
    renderActions();

    expect(
      screen.getByRole('button', { name: 'Refaire le tirage' }),
    ).toBeEnabled();
    expect(
      screen.getByRole('button', { name: 'Libérer les 2 équipes tirées' }),
    ).toBeEnabled();
  });

  it('disables Refaire when redo is blocked by server guard', () => {
    renderActions({
      activeDraw: appliedDraw(
        drawActions({
          redo: {
            state: 'Blocked',
            blockCode: DRAW_RELEASE_ATTACHED_MATCHES,
          },
          release: { state: 'Available', releasableCount: 1 },
        }),
      ),
    });

    expect(
      screen.getByRole('button', { name: 'Refaire le tirage' }),
    ).toBeDisabled();
  });

  it('shows group redo detail lines on the banner', () => {
    const groupId = 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa';
    const alpha = 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb';
    const beta = 'cccccccc-cccc-4ccc-8ccc-cccccccccccc';
    renderActions({
      activeDraw: {
        ...appliedDraw(
          drawActions({
            redo: {
              state: 'Blocked',
              blockCode: 'Application.DrawFixedPotConflict',
              blockDetail: [`group:${groupId}:pot:1:entries:${alpha},${beta}`],
            },
          }),
        ),
        kind: 'Group',
      },
      detailGroups: [{ id: groupId, name: 'A' }],
      detailRoster: [
        { entryId: alpha, displayName: 'Alpha' },
        { entryId: beta, displayName: 'Beta' },
      ],
    });

    expect(
      screen.getByText('Groupe A, pot 1 : Alpha et Beta'),
    ).toBeInTheDocument();
  });

  it('hides Libérer from server CTA when release is not Available', () => {
    renderActions({
      activeDraw: null,
      releaseCta: {
        draw: null,
        aligned: 1,
        total: 2,
        disabled: true,
        disabledReason: 'Application.DrawReleaseFailure',
      },
    });

    expect(
      screen.queryByRole('button', { name: /Libérer les placements/i }),
    ).not.toBeInTheDocument();
  });

  it('disables Libérer when release action is blocked', () => {
    renderActions({
      activeDraw: appliedDraw(
        drawActions({
          redo: { state: 'Available' },
          release: {
            state: 'Blocked',
            releasableCount: 3,
            blockCode: DRAW_RELEASE_ATTACHED_MATCHES,
          },
        }),
      ),
    });

    expect(
      screen.getByRole('button', { name: 'Libérer les 3 équipes tirées' }),
    ).toBeDisabled();
  });

  it('requests redo confirmation before mutating', async () => {
    const user = userEvent.setup();
    const onOpenConfirmRedo = vi.fn();
    renderActions({ onOpenConfirmRedo });

    await user.click(screen.getByRole('button', { name: 'Refaire le tirage' }));
    expect(onOpenConfirmRedo).toHaveBeenCalledTimes(1);
  });

  it('confirms redo from dialog', async () => {
    const user = userEvent.setup();
    const onConfirmRedo = vi.fn();
    renderActions({ confirmRedoOpen: true, onConfirmRedo });

    const dialog = screen.getByRole('dialog');
    expect(dialog).toHaveTextContent(
      'Cela annule l’exécution, libère les placements encore alignés, puis lance un nouvel aperçu, en une seule opération : si une étape échoue, rien n’est modifié.',
    );
    await user.click(
      within(dialog).getByRole('button', { name: 'Refaire le tirage' }),
    );
    expect(onConfirmRedo).toHaveBeenCalledTimes(1);
  });

  it('uses the Partial cup redo confirmation when inputsIntent is Partial', () => {
    renderActions({
      confirmRedoOpen: true,
      activeDraw: {
        ...appliedDraw(
          drawActions({
            redo: { state: 'Available' },
            release: { state: 'Available', releasableCount: 2 },
          }),
        ),
        inputsIntent: 'Partial',
      },
    });

    expect(screen.getByRole('dialog')).toHaveTextContent(
      'Cela annule l’exécution, libère seulement les emplacements placés par le tirage, puis lance un nouvel aperçu. Les équipes placées à la main ou qualifiées restent à leur place. Si une étape échoue, rien n’est modifié.',
    );
  });

  it('shows English confirmRedoCup for partial cup draws', async () => {
    await i18n.changeLanguage('en');
    renderActions({
      confirmRedoOpen: true,
      activeDraw: {
        ...appliedDraw(
          drawActions({
            redo: { state: 'Available' },
            release: { state: 'Available', releasableCount: 2 },
          }),
        ),
        inputsIntent: 'Partial',
      },
    });

    expect(screen.getByRole('dialog')).toHaveTextContent(
      'This cancels the execution, releases only the slots the draw placed, then starts a new preview.',
    );
    await i18n.changeLanguage('fr');
  });

  it('uses confirmRedo when cup draw inputs intent is not Partial', () => {
    renderActions({
      confirmRedoOpen: true,
      activeDraw: {
        ...appliedDraw(
          drawActions({
            redo: { state: 'Available' },
            release: { state: 'Available', releasableCount: 2 },
          }),
        ),
        inputsIntent: 'Rerun',
      },
    });

    expect(screen.getByRole('dialog')).toHaveTextContent(
      'libère les placements encore alignés',
    );
  });

  it('uses the Groups redo confirmation when the draw is a group draw', () => {
    renderActions({
      confirmRedoOpen: true,
      activeDraw: {
        ...appliedDraw(
          drawActions({
            redo: { state: 'Available' },
            release: { state: 'Available', releasableCount: 2 },
          }),
        ),
        kind: 'Group',
      },
    });

    expect(screen.getByRole('dialog')).toHaveTextContent(
      'Cela annule l’exécution, retire seulement les équipes placées par le tirage, puis lance un nouvel aperçu. Les équipes placées à la main ou qualifiées restent à leur place. Si une étape échoue, rien n’est modifié.',
    );
  });

  it('requests release confirmation before mutating', async () => {
    const user = userEvent.setup();
    const onOpenConfirmRelease = vi.fn();
    renderActions({ onOpenConfirmRelease });

    await user.click(
      screen.getByRole('button', { name: 'Libérer les 2 équipes tirées' }),
    );
    expect(onOpenConfirmRelease).toHaveBeenCalledTimes(1);
  });

  it('hides Refaire when redo action is hidden', () => {
    renderActions({
      activeDraw: appliedDraw(hiddenDrawActions()),
    });

    expect(
      screen.queryByRole('button', { name: 'Refaire le tirage' }),
    ).not.toBeInTheDocument();
  });
});

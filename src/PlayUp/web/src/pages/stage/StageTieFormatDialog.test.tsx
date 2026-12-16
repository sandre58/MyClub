import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, waitFor } from '@testing-library/react';
import type { RenderResult } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { ApiError, applyStageTieFormatEdits } from '../../api';
import { notify } from '@myclub/design-system';
import i18n from '../../i18n';
import enRegulation from '../../i18n/locales/en/regulation.json';
import enStructure from '../../i18n/locales/en/structure.json';
import frRegulation from '../../i18n/locales/fr/regulation.json';
import frStructure from '../../i18n/locales/fr/structure.json';
import type { StructureStageHubSummary } from '../../types';
import { TieFormatDialog } from './StageTieFormatDialog';

vi.mock('../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../api')>();
  return {
    ...actual,
    applyStageTieFormatEdits: vi.fn().mockResolvedValue(undefined),
  };
});

vi.mock('@myclub/design-system', async (importOriginal) => ({
  ...(await importOriginal<typeof import('@myclub/design-system')>()),
  notify: {
    success: vi.fn(),
    attention: vi.fn(),
    error: vi.fn(),
  },
}));

const competitionId = 'comp-tie-dialog';

function escapeRegExp(value: string): string {
  return value.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
}

function cupStage(
  overrides: Partial<StructureStageHubSummary> = {},
): StructureStageHubSummary {
  return {
    stageId: 'stage-cup',
    name: 'Phase KO',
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
    hasTieFormat: true,
    formatKind: 'Cup',
    actions: ['ReplaceDefaultTieFormat', 'ReplaceRoundTieFormat'],
    defaultTieFormat: {
      numberOfLegs: 2,
      aggregateScoring: true,
      hasAwayGoalsRule: false,
      hasTieExtraTime: false,
      hasTiePenaltyShootout: true,
    },
    confrontationSegments: [
      {
        rounds: [
          {
            roundId: 'qf',
            name: 'Quarts',
            sortOrder: 0,
            inheritsDefaultTieFormat: false,
          },
          {
            roundId: 'sf',
            name: 'Demis',
            sortOrder: 1,
            inheritsDefaultTieFormat: false,
          },
        ],
        numberOfLegs: 1,
        aggregateScoring: false,
        hasAwayGoalsRule: false,
        hasTieExtraTime: false,
        hasTiePenaltyShootout: true,
      },
    ],
    ...overrides,
  } as StructureStageHubSummary;
}

function renderDialog(stage: StructureStageHubSummary) {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  return render(
    <QueryClientProvider client={queryClient}>
      <TieFormatDialog
        competitionId={competitionId}
        stage={stage}
        structureStages={[stage]}
        open
        onClose={vi.fn()}
      />
    </QueryClientProvider>,
  );
}

function saveLabel(lng: 'fr' | 'en') {
  return lng === 'fr' ? frRegulation.editor.save : enRegulation.editor.save;
}

async function openRoundOverrideTab(
  user: ReturnType<typeof userEvent.setup>,
  roundName: string,
  lng: 'fr' | 'en',
) {
  await user.click(
    screen.getByRole('button', { name: new RegExp(roundName, 'i') }),
  );
  return screen.getByRole('switch', {
    name:
      lng === 'fr'
        ? frStructure.regulation.tieOverrideRound
        : enStructure.regulation.tieOverrideRound,
  });
}

describe.each(['fr', 'en'] as const)(
  'TieFormatDialog cup round labels (%s)',
  (lng) => {
    const labels =
      lng === 'fr'
        ? { quarter: 'Quarts de finale', semi: 'Demi-finales', stored: 'Demis' }
        : { quarter: 'Quarter-finals', semi: 'Semi-finals', stored: 'Demis' };

    beforeEach(async () => {
      await i18n.changeLanguage(lng);
    });

    afterEach(async () => {
      await i18n.changeLanguage('fr');
    });

    it('shows computed round names for multi-round cup trees', () => {
      renderDialog(
        cupStage({
          cupShape: {
            firstRoundConfrontations: 4,
            roundCount: 3,
            thirdPlace: false,
          },
          cupTreeRounds: [
            {
              roundId: 'qf',
              cupTreeRoundNumber: 1,
              name: 'Quarts',
              tieFormat: cupStage().defaultTieFormat!,
              materializeEligibleCount: 0,
              materializeCommandEnabled: false,
            },
            {
              roundId: 'sf',
              cupTreeRoundNumber: 2,
              name: 'Demis',
              tieFormat: cupStage().defaultTieFormat!,
              materializeEligibleCount: 0,
              materializeCommandEnabled: false,
            },
          ],
        }),
      );

      expect(
        screen.getByRole('button', {
          name: new RegExp(`^${escapeRegExp(labels.quarter)}`),
        }),
      ).toBeInTheDocument();
      expect(
        screen.getByRole('button', {
          name: new RegExp(`^${escapeRegExp(labels.semi)}`),
        }),
      ).toBeInTheDocument();
      expect(
        screen.queryByRole('button', {
          name: new RegExp(`^${escapeRegExp(labels.stored)}`),
        }),
      ).not.toBeInTheDocument();
    });
  },
);

describe.each(['fr', 'en'] as const)(
  'TieFormatDialog override revert (%s)',
  (lng) => {
    const copy = lng === 'fr' ? frStructure : enStructure;

    beforeEach(async () => {
      await i18n.changeLanguage(lng);
      vi.mocked(applyStageTieFormatEdits).mockClear();
    });

    afterEach(async () => {
      await i18n.changeLanguage('fr');
    });

    it('decocher un override différent active Enregistrer et envoie clear', async () => {
      const user = userEvent.setup();
      renderDialog(cupStage());
      expect(
        screen.getByRole('button', { name: saveLabel(lng) }),
      ).toBeDisabled();

      const switchControl = await openRoundOverrideTab(user, 'Quarts', lng);
      expect(switchControl).toBeChecked();
      await user.click(switchControl);
      expect(switchControl).not.toBeChecked();
      expect(
        screen.queryByLabelText(copy.regulation.tieNavCustom),
      ).not.toBeInTheDocument();
      expect(
        screen.getByRole('button', { name: saveLabel(lng) }),
      ).toBeEnabled();

      await user.click(screen.getByRole('button', { name: saveLabel(lng) }));

      expect(applyStageTieFormatEdits).toHaveBeenCalledTimes(1);
      const payload = vi.mocked(applyStageTieFormatEdits).mock.calls[0]![1];
      expect(payload.roundEdits).toEqual(
        expect.arrayContaining([
          expect.objectContaining({ roundId: 'qf', clear: true }),
        ]),
      );
    });

    it('decocher un override égal à la phase active Enregistrer et envoie clear', async () => {
      const user = userEvent.setup();
      const stage = cupStage({
        defaultTieFormat: {
          numberOfLegs: 2,
          aggregateScoring: true,
          hasAwayGoalsRule: false,
          hasTieExtraTime: false,
          hasTiePenaltyShootout: true,
        },
        confrontationSegments: [
          {
            rounds: [
              {
                roundId: 'eq',
                name: 'Égal phase',
                sortOrder: 0,
                inheritsDefaultTieFormat: false,
              },
              {
                roundId: 'other',
                name: 'Autre',
                sortOrder: 1,
                inheritsDefaultTieFormat: true,
              },
            ],
            numberOfLegs: 2,
            aggregateScoring: true,
            hasAwayGoalsRule: false,
            hasTieExtraTime: false,
            hasTiePenaltyShootout: true,
          },
        ],
      });
      renderDialog(stage);

      const switchControl = await openRoundOverrideTab(user, 'Égal phase', lng);
      await user.click(switchControl);
      await user.click(screen.getByRole('button', { name: saveLabel(lng) }));

      const payload = vi.mocked(applyStageTieFormatEdits).mock.calls[0]![1];
      expect(payload.roundEdits).toEqual([
        expect.objectContaining({ roundId: 'eq', clear: true }),
      ]);
    });

    it('héritier au chargement ne produit pas clear après check puis uncheck', async () => {
      const user = userEvent.setup();
      const stage = cupStage({
        confrontationSegments: [
          {
            rounds: [
              {
                roundId: 'inh',
                name: 'Héritant',
                sortOrder: 0,
                inheritsDefaultTieFormat: true,
              },
              {
                roundId: 'other',
                name: 'Autre',
                sortOrder: 1,
                inheritsDefaultTieFormat: false,
              },
            ],
            numberOfLegs: 2,
            aggregateScoring: true,
            hasAwayGoalsRule: false,
            hasTieExtraTime: false,
            hasTiePenaltyShootout: true,
          },
        ],
      });
      renderDialog(stage);

      const switchControl = await openRoundOverrideTab(user, 'Héritant', lng);
      expect(switchControl).not.toBeChecked();
      await user.click(switchControl);
      await user.click(switchControl);
      expect(switchControl).not.toBeChecked();
      expect(
        screen.getByRole('button', { name: saveLabel(lng) }),
      ).toBeDisabled();
    });

    it('re-cocher restaure les valeurs baseline de l’override', async () => {
      const user = userEvent.setup();
      renderDialog(cupStage());
      await openRoundOverrideTab(user, 'Quarts', lng);
      const legsTwo = screen.getByRole('radio', {
        name: copy.regulation.legsTwo,
      });
      await user.click(legsTwo);
      const switchControl = screen.getByRole('switch', {
        name: copy.regulation.tieOverrideRound,
      });
      await user.click(switchControl);
      await user.click(switchControl);
      expect(switchControl).toBeChecked();
      const legsOne = screen.getByRole('radio', {
        name: copy.regulation.legsOne,
      });
      expect(legsOne).toBeChecked();
    });
  },
);

describe.each(['fr', 'en'] as const)(
  'TieFormatDialog save conflicts (%s)',
  (lng) => {
    const copy = lng === 'fr' ? frStructure : enStructure;

    beforeEach(async () => {
      await i18n.changeLanguage(lng);
      vi.mocked(applyStageTieFormatEdits).mockReset();
      vi.mocked(notify.attention).mockClear();
      vi.mocked(notify.success).mockClear();
    });

    afterEach(async () => {
      await i18n.changeLanguage('fr');
    });

    it('affiche le refus Ready et garde la boîte ouverte sans toast', async () => {
      vi.mocked(applyStageTieFormatEdits).mockRejectedValue(
        new ApiError(409, 'Conflict', 'locked', 'Stage.StructureLocked'),
      );
      const user = userEvent.setup();
      const onCloseSpy = vi.fn();
      const queryClient = new QueryClient({
        defaultOptions: {
          queries: { retry: false },
          mutations: { retry: false },
        },
      });
      render(
        <QueryClientProvider client={queryClient}>
          <TieFormatDialog
            competitionId={competitionId}
            stage={cupStage()}
            structureStages={[cupStage()]}
            open
            onClose={onCloseSpy}
          />
        </QueryClientProvider>,
      );

      await user.click(
        screen.getByRole('radio', { name: copy.regulation.legsOne }),
      );
      await user.click(screen.getByRole('button', { name: saveLabel(lng) }));

      expect(
        await screen.findByText(copy.regulation.tieFormatReadyLocked),
      ).toBeInTheDocument();
      expect(
        screen.getByRole('button', { name: saveLabel(lng) }),
      ).toBeDisabled();
      expect(onCloseSpy).not.toHaveBeenCalled();
      expect(notify.attention).not.toHaveBeenCalled();
      expect(notify.success).not.toHaveBeenCalled();
    });

    it('affiche le refus matchs générés', async () => {
      vi.mocked(applyStageTieFormatEdits).mockRejectedValue(
        new ApiError(
          409,
          'Conflict',
          'frozen',
          'Application.TieFormatFrozenByMatches',
        ),
      );
      const user = userEvent.setup();
      const onCloseSpy = vi.fn();
      const queryClient = new QueryClient({
        defaultOptions: {
          queries: { retry: false },
          mutations: { retry: false },
        },
      });
      render(
        <QueryClientProvider client={queryClient}>
          <TieFormatDialog
            competitionId={competitionId}
            stage={cupStage()}
            structureStages={[cupStage()]}
            open
            onClose={onCloseSpy}
          />
        </QueryClientProvider>,
      );

      await user.click(
        screen.getByRole('radio', { name: copy.regulation.legsOne }),
      );
      await user.click(screen.getByRole('button', { name: saveLabel(lng) }));

      await waitFor(() => {
        expect(
          screen
            .getAllByRole('alert')
            .some((el) =>
              el.textContent?.includes(
                lng === 'fr'
                  ? 'matchs sont déjà générés'
                  : 'already been generated',
              ),
            ),
        ).toBe(true);
      });
    });

    it('affiche le bandeau si les actions disparaissent pendant une édition dirty', async () => {
      const user = userEvent.setup();
      const queryClient = new QueryClient({
        defaultOptions: {
          queries: { retry: false },
          mutations: { retry: false },
        },
      });
      let view: RenderResult;
      const onCloseSpy = vi.fn();
      view = render(
        <QueryClientProvider client={queryClient}>
          <TieFormatDialog
            competitionId={competitionId}
            stage={cupStage()}
            structureStages={[cupStage()]}
            open
            onClose={onCloseSpy}
          />
        </QueryClientProvider>,
      );
      await user.click(
        screen.getByRole('radio', { name: copy.regulation.legsOne }),
      );
      view.rerender(
        <QueryClientProvider client={queryClient}>
          <TieFormatDialog
            competitionId={competitionId}
            stage={cupStage({ actions: [] })}
            structureStages={[cupStage({ actions: [] })]}
            open
            onClose={onCloseSpy}
          />
        </QueryClientProvider>,
      );
      expect(
        screen.getByText(copy.regulation.tieFormatActionsLost),
      ).toBeInTheDocument();
      expect(
        screen.getByRole('button', { name: saveLabel(lng) }),
      ).toBeDisabled();
    });

    it('affiche le bandeau si les actions disparaissent pendant une édition dirty sur un tour seul', async () => {
      const user = userEvent.setup();
      const queryClient = new QueryClient({
        defaultOptions: {
          queries: { retry: false },
          mutations: { retry: false },
        },
      });
      const readyRoundOnlyActions = cupStage({
        status: 'Ready',
        actions: ['ReplaceRoundTieFormat'],
      });
      let view: RenderResult;
      const onCloseSpy = vi.fn();
      view = render(
        <QueryClientProvider client={queryClient}>
          <TieFormatDialog
            competitionId={competitionId}
            stage={readyRoundOnlyActions}
            structureStages={[readyRoundOnlyActions]}
            open
            onClose={onCloseSpy}
          />
        </QueryClientProvider>,
      );
      const switchControl = await openRoundOverrideTab(user, 'Quarts', lng);
      await user.click(switchControl);
      await user.click(
        screen.getByRole('radio', { name: copy.regulation.legsOne }),
      );
      view.rerender(
        <QueryClientProvider client={queryClient}>
          <TieFormatDialog
            competitionId={competitionId}
            stage={cupStage({
              status: 'Ready',
              actions: [],
            })}
            structureStages={[
              cupStage({
                status: 'Ready',
                actions: [],
              }),
            ]}
            open
            onClose={onCloseSpy}
          />
        </QueryClientProvider>,
      );
      expect(
        screen.getByText(copy.regulation.tieFormatActionsLost),
      ).toBeInTheDocument();
      expect(
        screen.getByRole('button', { name: saveLabel(lng) }),
      ).toBeDisabled();
    });

    it('ferme la boîte sur 204', async () => {
      vi.mocked(applyStageTieFormatEdits).mockResolvedValue(undefined);
      const user = userEvent.setup();
      const onCloseSpy = vi.fn();
      const queryClient = new QueryClient({
        defaultOptions: {
          queries: { retry: false },
          mutations: { retry: false },
        },
      });
      render(
        <QueryClientProvider client={queryClient}>
          <TieFormatDialog
            competitionId={competitionId}
            stage={cupStage()}
            structureStages={[cupStage()]}
            open
            onClose={onCloseSpy}
          />
        </QueryClientProvider>,
      );

      await user.click(
        screen.getByRole('radio', { name: copy.regulation.legsOne }),
      );
      await user.click(screen.getByRole('button', { name: saveLabel(lng) }));

      await vi.waitFor(() => expect(onCloseSpy).toHaveBeenCalled());
    });
  },
);

import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import type { ReactNode } from 'react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fetchStageOverview } from '../../../api';
import i18n from '../../../i18n';
import enStructure from '../../../i18n/locales/en/structure.json';
import frStructure from '../../../i18n/locales/fr/structure.json';
import { structureReadiness } from '../../../test/structureTestFixtures';
import type {
  StageOverview,
  StructureStageHubSummary,
  StructureView,
} from '../../../types';
import { StructureDrawDialog } from '../draw/StructureDrawDialog';
import {
  MatchRulesDialog,
  StandingRulesDialog,
} from '../../stage/StageMatchStandingDialogs';
import { TieFormatDialog } from '../../stage/StageTieFormatDialog';
import { DrawRulesDialog } from './StructureRegulationDialogs';
import { EditSkeletonDialog } from '../schematic/StructureGraphDialogs';

vi.mock('../../../api', async (importOriginal) => {
  const actual = await importOriginal<typeof import('../../../api')>();
  return {
    ...actual,
    fetchStageOverview: vi.fn(),
  };
});

const phaseName = 'Demi-finales';
const stageId = 'stage-headers';
const competitionId = 'comp-headers';

const stage = {
  stageId,
  name: phaseName,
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
  formatKind: 'Groups',
  groupCapacities: [4, 4],
} as StructureStageHubSummary;

const data = {
  competitionId,
  name: 'Coupe',
  status: 'Draft',
  participants: { activeCount: 0, occupyingCount: 0, entries: [] },
  format: {
    kind: 'Groups',
    primaryStageId: stageId,
    primaryStageName: phaseName,
    primaryStageStatus: 'Draft',
  },
  regulation: {
    version: 'regulation-v1',
    minimumTeams: 2,
    maximumTeams: 32,
    durationPerPeriod: 45,
    numberOfPeriods: 2,
    winPoints: 3,
    drawPoints: 1,
    lossPoints: 0,
  },
  structure: {
    groupCount: 2,
    roundCount: 0,
    matchdayCount: 0,
    slotCount: 0,
    hasDrawRules: false,
    numberOfPots: null,
    matchGenerationFormat: 'SingleRoundRobin',
  },
  actions: [],
  readiness: structureReadiness(),
  stages: [stage],
} as StructureView;

function overview(): StageOverview {
  return {
    id: stageId,
    competitionId,
    name: phaseName,
    status: 'Draft',
    slots: [],
    rounds: [],
    draws: [],
    bracketPairs: [],
  };
}

function renderDialog(ui: ReactNode) {
  const queryClient = new QueryClient({
    defaultOptions: { queries: { retry: false }, mutations: { retry: false } },
  });
  return render(
    <QueryClientProvider client={queryClient}>{ui}</QueryClientProvider>,
  );
}

function withPhase(template: string) {
  return template.replaceAll('{{phase}}', phaseName);
}

function expectHeader(title: string, hint: string) {
  const dialog = screen.getByRole('dialog', { name: title });
  const titleId = dialog.getAttribute('aria-labelledby');
  const hintId = dialog.getAttribute('aria-describedby');
  expect(titleId).toBeTruthy();
  expect(hintId).toBeTruthy();
  const titleNode = document.getElementById(titleId!);
  const hintNode = document.getElementById(hintId!);
  expect(titleNode?.textContent).toBe(title);
  expect(titleNode?.textContent).toContain(`— ${phaseName}`);
  expect(hintNode?.textContent).toBe(hint);
  expect(hintNode?.textContent).not.toContain(phaseName);
}

const catalogs = { fr: frStructure, en: enStructure } as const;

describe.each(['fr', 'en'] as const)(
  'regulation dialog headers (%s)',
  (lng) => {
    const copy = catalogs[lng];

    beforeEach(async () => {
      await i18n.changeLanguage(lng);
      vi.mocked(fetchStageOverview).mockResolvedValue(overview());
    });

    afterEach(async () => {
      await i18n.changeLanguage('fr');
    });

    it('puts the phase in the match rules title and a hint under it', () => {
      renderDialog(
        <MatchRulesDialog data={data} stage={stage} open onClose={vi.fn()} />,
      );

      expectHeader(
        withPhase(copy.regulation.matchTitle),
        copy.regulation.matchHeaderHint,
      );
    });

    it('puts the phase in the standing rules title and a hint under it', () => {
      renderDialog(
        <StandingRulesDialog
          data={data}
          stage={stage}
          open
          onClose={vi.fn()}
        />,
      );

      expectHeader(
        withPhase(copy.regulation.standingTitle),
        copy.regulation.standingHeaderHint,
      );
    });

    it('puts the phase in the tie format title and a hint under it', () => {
      renderDialog(
        <TieFormatDialog
          competitionId={competitionId}
          stage={stage}
          structureStages={[stage]}
          open
          onClose={vi.fn()}
        />,
      );

      expectHeader(
        withPhase(copy.regulation.tieTitle),
        copy.regulation.tieHeaderHint,
      );
    });

    it('puts the phase in the draw settings title and a hint under it', () => {
      renderDialog(
        <DrawRulesDialog
          competitionId={competitionId}
          stage={stage}
          structureStages={[stage]}
          intent="params"
          open
          onClose={vi.fn()}
        />,
      );

      expectHeader(
        withPhase(copy.regulation.drawParamsTitle),
        copy.regulation.drawParamsHeaderHint,
      );
    });

    it('puts the phase in the activate-draw title and a hint under it', () => {
      renderDialog(
        <DrawRulesDialog
          competitionId={competitionId}
          stage={stage}
          structureStages={[stage]}
          intent="activate"
          open
          onClose={vi.fn()}
        />,
      );

      expectHeader(
        withPhase(copy.regulation.drawActivateTitle),
        copy.regulation.drawActivateHeaderHint,
      );
    });

    it('puts the phase in the draw executions title and a hint under it', async () => {
      renderDialog(
        <StructureDrawDialog
          open
          onClose={vi.fn()}
          competitionId={competitionId}
          competitionStatus="Draft"
          stage={stage}
          structureStages={[stage]}
          blockDetailRoster={[]}
        />,
      );

      expect(
        await screen.findByRole('heading', {
          name: withPhase(copy.fiche.drawWorkflow.title),
        }),
      ).toBeInTheDocument();
      expectHeader(
        withPhase(copy.fiche.drawWorkflow.title),
        copy.regulation.drawExecHeaderHint,
      );
    });

    it('puts the phase in the edit-structure title and a lede hint under it', () => {
      renderDialog(
        <EditSkeletonDialog data={data} stage={stage} open onClose={vi.fn()} />,
      );

      expectHeader(withPhase(copy.skeleton.editTitle), copy.skeleton.editLede);
    });

    it('cup without tree keeps rebuild disabled until the form changes', () => {
      const cupLegacy = {
        ...stage,
        formatKind: 'Cup' as const,
        slotCount: 8,
        cupShape: null,
        matchCount: 0,
      } as StructureStageHubSummary;
      const cupData = {
        ...data,
        format: {
          kind: 'Cup' as const,
          primaryStageId: stageId,
          primaryStageName: phaseName,
          primaryStageStatus: 'Draft',
        },
      } as StructureView;

      renderDialog(
        <EditSkeletonDialog
          data={cupData}
          stage={cupLegacy}
          open
          onClose={vi.fn()}
        />,
      );

      expect(
        screen.getByRole('button', { name: copy.cupShape.rebuildSubmit }),
      ).toBeDisabled();
    });

    it('cup without tree re-enables rebuild after a confrontation change', async () => {
      const user = userEvent.setup();
      const cupLegacy = {
        ...stage,
        formatKind: 'Cup' as const,
        slotCount: 8,
        cupEntryRoundConfrontationCount: 4,
        cupShape: null,
        matchCount: 0,
      } as StructureStageHubSummary;
      const cupData = {
        ...data,
        format: {
          kind: 'Cup' as const,
          primaryStageId: stageId,
          primaryStageName: phaseName,
          primaryStageStatus: 'Draft',
        },
      } as StructureView;

      renderDialog(
        <EditSkeletonDialog
          data={cupData}
          stage={cupLegacy}
          open
          onClose={vi.fn()}
        />,
      );

      const rebuild = screen.getByRole('button', {
        name: copy.cupShape.rebuildSubmit,
      });
      expect(rebuild).toBeDisabled();
      await user.click(screen.getByRole('radio', { name: /4 · 2/ }));
      expect(rebuild).toBeEnabled();
    });

    it('championship edit keeps rebuild enabled when the form is pristine', () => {
      const champStage = {
        ...stage,
        formatKind: 'Championship' as const,
        matchdayCount: 2,
        matchCount: 0,
      } as StructureStageHubSummary;
      const champData = {
        ...data,
        format: {
          kind: 'Championship' as const,
          primaryStageId: stageId,
          primaryStageName: phaseName,
          primaryStageStatus: 'Draft',
        },
      } as StructureView;

      renderDialog(
        <EditSkeletonDialog
          data={champData}
          stage={champStage}
          open
          onClose={vi.fn()}
        />,
      );

      expect(
        screen.getByRole('button', { name: copy.cupShape.rebuildSubmit }),
      ).toBeEnabled();
    });

    it('cup-shape draft edit shows save footer and editable tour 1 tiles', () => {
      const cupStage = {
        ...stage,
        formatKind: 'Cup' as const,
        cupShape: {
          firstRoundConfrontations: 8,
          roundCount: 3,
          thirdPlace: false,
        },
        matchCount: 0,
      } as StructureStageHubSummary;

      renderDialog(
        <EditSkeletonDialog
          data={data}
          stage={cupStage}
          open
          onClose={vi.fn()}
        />,
      );

      expect(
        screen.getByRole('button', { name: copy.cupShape.saveSubmit }),
      ).toBeInTheDocument();
      const confrontationGroup = screen.getByRole('radiogroup', {
        name: copy.cupShape.firstRoundTeamCount,
      });
      const selected = within(confrontationGroup)
        .getAllByRole('radio')
        .find((radio) => radio.getAttribute('aria-checked') === 'true');
      expect(selected).toBeDefined();
      expect(selected).not.toBeDisabled();
    });

    it('cup-shape draft edit keeps save enabled without form changes', () => {
      const cupStage = {
        ...stage,
        formatKind: 'Cup' as const,
        cupShape: {
          firstRoundConfrontations: 8,
          roundCount: 3,
          thirdPlace: false,
        },
        matchCount: 0,
      } as StructureStageHubSummary;

      renderDialog(
        <EditSkeletonDialog
          data={data}
          stage={cupStage}
          open
          onClose={vi.fn()}
        />,
      );

      expect(
        screen.getByRole('button', { name: copy.cupShape.saveSubmit }),
      ).toBeEnabled();
    });
  },
);

describe('DrawRulesDialog heterogeneous pots', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('fr');
    vi.mocked(fetchStageOverview).mockResolvedValue(overview());
  });

  it('initializes the pot count from the largest group capacity', async () => {
    const heterogeneous = {
      ...stage,
      groupCount: 2,
      groupCapacities: [3, 5],
      hasHeterogeneousGroupCapacities: true,
    } as StructureStageHubSummary;

    renderDialog(
      <DrawRulesDialog
        competitionId={competitionId}
        stage={heterogeneous}
        structureStages={[heterogeneous]}
        intent="activate"
        open
        onClose={vi.fn()}
      />,
    );

    expect(
      screen.queryByRole('switch', { name: 'Utiliser des pots' }),
    ).not.toBeInTheDocument();
    expect(screen.getByDisplayValue('5')).toBeInTheDocument();
  });

  it.each([
    ['no pots', null, true],
    ['an outdated pot count', 3, true],
    ['the expected pot count', 4, false],
  ])('offers saving a phase with %s', (_, numberOfPots, expected) => {
    const groups = { ...stage, numberOfPots } as StructureStageHubSummary;

    renderDialog(
      <DrawRulesDialog
        competitionId={competitionId}
        stage={groups}
        structureStages={[groups]}
        intent="params"
        open
        onClose={vi.fn()}
      />,
    );

    const save = screen.getByRole('button', {
      name: frStructure.regulation.save,
    });
    if (expected) {
      expect(save).toBeEnabled();
    } else {
      expect(save).toBeDisabled();
    }
  });
});

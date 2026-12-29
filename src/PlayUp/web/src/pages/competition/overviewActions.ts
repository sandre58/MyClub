import {
  publishAndApplyDraw,
  applyDraw,
  applyProgressionOutcome,
  applyQualification,
  archiveCompetition,
  completeCompetition,
  materializeCupFromOccupiedSlots,
  materializeMatches,
  prepareCompetition,
  prepareStage,
  publishDraw,
  resumeCompetition,
  startCompetition,
  startMatch,
  startStage,
  suspendCompetition,
  ApiError,
} from '../../api';
import type { OverviewAction, OverviewView } from '../../types';
import { structureDeepLink } from '../../model/structure/structureNavigation';
import i18n from '../../i18n';
import { apiErrorLabel } from '../../i18n/apiErrorLabel';

/**
 * Outcome of a Overview action click.
 * - execute: call an existing Host command, then invalidate overview
 * - navigate: open a specialized space (params insufficient for a safe POST)
 * - unsupported: show as label only (should not happen for projected actions)
 */
export type OverviewActionIntent =
  | { kind: 'execute'; run: () => Promise<unknown> }
  | { kind: 'openSwissNextRoundPreview'; stageId: string }
  | { kind: 'navigate'; to: string }
  | { kind: 'unsupported' };

/**
 * Map a backend-projected action to execute vs navigate.
 * Availability is decided by the Read; this only chooses how to carry it out.
 * Cup materialize plans the whole round only when the action sends planEntireRound.
 */
function navigateToStageStructure(
  competitionId: string,
  stageId: string,
): OverviewActionIntent {
  return {
    kind: 'navigate',
    to: structureDeepLink({ competitionId, stageId }),
  };
}

export function resolveOverviewActionIntent(
  action: OverviewAction,
  view: OverviewView,
): OverviewActionIntent {
  const competitionId = view.competitionId;
  const stageId = action.stageId ?? undefined;
  const drawId = action.drawId ?? undefined;
  const matchId = action.matchId ?? undefined;
  const fixtureId = action.fixtureId ?? undefined;

  switch (action.code) {
    case 'PrepareStage':
      return stageId
        ? { kind: 'execute', run: () => prepareStage(stageId) }
        : { kind: 'unsupported' };

    case 'StartStage':
      return stageId
        ? { kind: 'execute', run: () => startStage(stageId) }
        : { kind: 'unsupported' };

    case 'PublishDraw':
      return stageId && drawId
        ? { kind: 'execute', run: () => publishDraw(stageId, drawId) }
        : stageId
          ? navigateToStageStructure(competitionId, stageId)
          : { kind: 'unsupported' };

    case 'PublishAndApplyDraw': {
      if (!stageId || !drawId) {
        return stageId
          ? navigateToStageStructure(competitionId, stageId)
          : { kind: 'unsupported' };
      }
      return {
        kind: 'execute',
        run: () => publishAndApplyDraw(stageId, drawId),
      };
    }

    case 'ApplyDraw': {
      if (!stageId || !drawId) {
        return stageId
          ? navigateToStageStructure(competitionId, stageId)
          : { kind: 'unsupported' };
      }
      return {
        kind: 'execute',
        run: () => applyDraw(stageId, drawId),
      };
    }

    case 'MaterializeMatches':
      return stageId
        ? { kind: 'execute', run: () => materializeMatches(stageId) }
        : { kind: 'unsupported' };

    case 'GenerateNextRound':
      return stageId
        ? { kind: 'openSwissNextRoundPreview', stageId }
        : { kind: 'unsupported' };

    case 'MaterializeFromOccupiedSlots':
      return stageId
        ? {
            kind: 'execute',
            run: () =>
              materializeCupFromOccupiedSlots(stageId, {
                planEntireRound: true,
              }),
          }
        : { kind: 'unsupported' };

    case 'StartMatch':
      return matchId
        ? { kind: 'execute', run: () => startMatch(matchId) }
        : { kind: 'unsupported' };

    case 'FinishMatch':
      return matchId
        ? { kind: 'navigate', to: `/matches/${matchId}` }
        : { kind: 'unsupported' };

    case 'ApplyProgression': {
      const fixtureIds =
        action.fixtureIds && action.fixtureIds.length > 0
          ? action.fixtureIds
          : fixtureId
            ? [fixtureId]
            : [];
      return stageId && fixtureIds.length > 0
        ? {
            kind: 'execute',
            run: () => applyProgressionFixtures(stageId, fixtureIds),
          }
        : matchId
          ? { kind: 'navigate', to: `/matches/${matchId}` }
          : stageId
            ? navigateToStageStructure(competitionId, stageId)
            : { kind: 'unsupported' };
    }

    case 'ApplyQualification':
      return stageId
        ? { kind: 'execute', run: () => applyQualification(stageId) }
        : { kind: 'unsupported' };

    case 'PrepareCompetition':
      return {
        kind: 'execute',
        run: () => prepareCompetition(competitionId),
      };

    case 'StartCompetition':
      return {
        kind: 'execute',
        run: () => startCompetition(competitionId),
      };

    case 'SuspendCompetition':
      return {
        kind: 'execute',
        run: () => suspendCompetition(competitionId),
      };

    case 'ResumeCompetition':
      return {
        kind: 'execute',
        run: () => resumeCompetition(competitionId),
      };

    case 'CompleteCompetition':
      return {
        kind: 'execute',
        run: () => completeCompetition(competitionId, 'Normal'),
      };

    case 'ArchiveCompetition':
      return {
        kind: 'execute',
        run: () => archiveCompetition(competitionId),
      };

    case 'AddEntry':
    case 'RenameEntry':
    case 'WithdrawEntry':
    case 'DeleteEntry':
      return {
        kind: 'navigate',
        to: `/competitions/${competitionId}/teams`,
      };

    case 'ConfigureStructure':
    case 'ReplaceRegulation':
    case 'ContinueStructure':
      return {
        kind: 'navigate',
        to: `/competitions/${competitionId}/structure`,
      };

    case 'OpenMatches':
      return {
        kind: 'navigate',
        to: `/competitions/${competitionId}/matches`,
      };

    case 'OpenConsultation':
      return {
        kind: 'navigate',
        to: `/competitions/${competitionId}/classements`,
      };

    default:
      return { kind: 'unsupported' };
  }
}

async function applyProgressionFixtures(
  stageId: string,
  fixtureIds: readonly string[],
): Promise<void> {
  let applied = 0;
  for (const nextFixtureId of fixtureIds) {
    try {
      await applyProgressionOutcome(stageId, nextFixtureId);
      applied += 1;
    } catch (error) {
      if (applied === 0) {
        throw error;
      }
      const reason =
        error instanceof ApiError
          ? (apiErrorLabel(error) ?? error.message)
          : error instanceof Error
            ? error.message
            : String(error);
      throw new Error(
        i18n.t('progressionPartialFailure', {
          ns: 'actions',
          applied,
          reason,
        }),
      );
    }
  }
}

/** Stable React key for an action row (code + optional ids). */
export function overviewActionKey(action: OverviewAction): string {
  const parts = [
    action.code,
    action.stageId ?? '',
    action.drawId ?? '',
    action.matchId ?? '',
    action.fixtureId ?? '',
  ];
  if (action.fixtureIds && action.fixtureIds.length > 0) {
    parts.push(action.fixtureIds.join(','));
  }
  return parts.join(':');
}

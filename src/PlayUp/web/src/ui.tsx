import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import type { ReactNode } from 'react';
import { ApiError } from './api';
import {
  apiErrorLabel,
  genericNetworkLabel,
  isGenericNetworkFailure,
} from './i18n/apiErrorLabel';
import { formatStructureMutationMessage } from './model/structure/problems/formatStructureMutationMessage';
import {
  Alert,
  BackLink,
  EmptyState,
  PendingLabel,
  Status,
  statusToneFromBadgeTone,
} from '@myclub/design-system';
import { WaitMark, type WaitSize } from './playup-ui/components/WaitMark';
import type {
  CompetitionStatus,
  DrawResolutionState,
  DrawStatus,
  EntryStatus,
  MatchStatus,
  StageStatus,
  StructureStageHubSummary,
} from './types';
import {
  competitionStatusLabel,
  drawResolutionStateLabel,
  drawStatusLabel,
  entryStatusLabel,
  matchStatusLabel,
  stageStatusLabel,
} from './i18n/enumLabels';
import type { TFunction } from 'i18next';
/**
 * Shared page primitives: status badges and loading / error / empty / pending
 * states. Prefer design-system PageHead / Status / Alert / WaitMark at call
 * sites when the mapping is 1:1; this module keeps product adapters
 * (domain badges, i18n error formatting, unlabeled loading).
 */

export type {
  EmptyStateIconSize,
  EmptyStateProps,
  EmptyStateSize,
  EmptyStateVariant,
} from '@myclub/design-system';
export { BackLink, EmptyState, PendingLabel };

/** Visual meaning of a state, shared by every status family. */
export type StatusTone =
  'neutral' | 'info' | 'ok' | 'live' | 'done' | 'warn' | 'danger';

/** Thin Status adapter for domain badges — not for new call sites (use Status). */
function StatusBadge({
  tone,
  children,
  variant = 'soft',
  shape = 'rounded',
  density = 'context',
  ...rest
}: {
  tone: StatusTone;
  children: ReactNode;
  variant?: 'soft' | 'outline';
  shape?: 'rounded' | 'pill';
  density?: 'context' | 'compact';
} & Omit<
  import('react').HTMLAttributes<HTMLSpanElement>,
  'children' | 'title' | 'className'
>) {
  return (
    <Status
      density={density}
      tone={statusToneFromBadgeTone(tone)}
      variant={variant}
      shape={shape}
      {...rest}
    >
      {children}
    </Status>
  );
}

export function CompetitionStatusBadge({
  status,
  density = 'context',
}: {
  status: CompetitionStatus;
  density?: 'context' | 'compact';
}) {
  return (
    <StatusBadge density={density} tone={competitionStatusTone[status]}>
      {competitionStatusLabel(status)}
    </StatusBadge>
  );
}

export function StageStatusBadge({
  status,
  density = 'context',
}: {
  status: StageStatus;
  density?: 'context' | 'compact';
}) {
  return (
    <StatusBadge tone={stageStatusTone[status]} density={density}>
      {stageStatusLabel(status)}
    </StatusBadge>
  );
}

export function MatchStatusBadge({ status }: { status: MatchStatus }) {
  return (
    <StatusBadge tone={matchStatusTone[status]}>
      {matchStatusLabel(status)}
    </StatusBadge>
  );
}

export function EntryStatusBadge({ status }: { status: EntryStatus }) {
  return (
    <StatusBadge tone={entryStatusTone[status]}>
      {entryStatusLabel(status)}
    </StatusBadge>
  );
}

export function DrawStatusBadge({
  status,
  density = 'context',
  variant = 'soft',
}: {
  status: DrawStatus;
  density?: 'context' | 'compact';
  variant?: 'soft' | 'outline';
}) {
  return (
    <StatusBadge
      tone={drawStatusTone[status]}
      density={density}
      variant={variant}
    >
      {drawStatusLabel(status)}
    </StatusBadge>
  );
}

export function DrawResolutionBadge({
  state,
  density = 'context',
}: {
  state: DrawResolutionState;
  density?: 'context' | 'compact';
}) {
  return (
    <StatusBadge tone={drawResolutionTone[state]} density={density}>
      {drawResolutionStateLabel(state)}
    </StatusBadge>
  );
}

/** One colour vocabulary for every status family across the app. */
const competitionStatusTone: Record<CompetitionStatus, StatusTone> = {
  Draft: 'info',
  Ready: 'info',
  Running: 'live',
  Suspended: 'warn',
  Completed: 'done',
  Archived: 'neutral',
};

const stageStatusTone: Record<StageStatus, StatusTone> = {
  Draft: 'neutral',
  Ready: 'info',
  Running: 'live',
  Suspended: 'warn',
  Completed: 'done',
};

const matchStatusTone: Record<MatchStatus, StatusTone> = {
  Scheduled: 'neutral',
  Live: 'live',
  Finished: 'done',
  Postponed: 'warn',
  Cancelled: 'danger',
};

const entryStatusTone: Record<EntryStatus, StatusTone> = {
  Active: 'ok',
  Withdrawn: 'warn',
};

const drawStatusTone: Record<DrawStatus, StatusTone> = {
  Draft: 'neutral',
  Published: 'info',
  Cancelled: 'danger',
};

const drawResolutionTone: Record<DrawResolutionState, StatusTone> = {
  NotResolved: 'neutral',
  Resolved: 'ok',
  NoSolution: 'danger',
};

export function LoadingState({
  label,
  size = 'page',
}: {
  label?: string;
  size?: WaitSize;
}) {
  const { t } = useTranslation('common');
  const text = label ?? t('loading');

  return <WaitMark size={size}>{text}</WaitMark>;
}

export function ErrorState({ error }: { error: unknown }) {
  const { t } = useTranslation('common');
  const notFound = error instanceof ApiError && error.status === 404;

  return (
    <Alert tone="danger" role="alert">
      {notFound ? t('notFound') : formatError(error, t)}
    </Alert>
  );
}

/** Dialog footer status failure of a write — next to the save actions. */
export function MutationError({
  error,
  sotHref,
  structureStages,
}: {
  error: unknown;
  /** When the failure reveals a persistent Structure problem, link to its SoT. */
  sotHref?: string | null;
  /** When set, downstream-consumer failures list blocking phase names. */
  structureStages?: readonly StructureStageHubSummary[];
}) {
  const { t } = useTranslation('common');

  const message =
    structureStages !== undefined ? (
      <StructureMutationMessage error={error} stages={structureStages} />
    ) : (
      formatError(error, t)
    );

  return (
    <Alert tone="danger" role="alert">
      <span>{message}</span>
      {sotHref ? (
        <>
          {' '}
          <Link className="ds-text-link" to={sotHref}>
            {t('fixOnStructure')}
          </Link>
        </>
      ) : null}
    </Alert>
  );
}

/** Separate so that only structure callers need the `structure` namespace. */
function StructureMutationMessage({
  error,
  stages,
}: {
  error: unknown;
  stages: readonly StructureStageHubSummary[];
}) {
  const { t } = useTranslation('structure');
  return formatStructureMutationMessage(t, error, stages);
}

function formatError(error: unknown, t: TFunction<'common'>): string {
  if (isGenericNetworkFailure(error)) {
    return genericNetworkLabel();
  }

  if (error instanceof ApiError) {
    const localized = apiErrorLabel(error);
    return t('errorWithStatus', {
      message: localized ?? error.detail ?? error.message,
      status: error.status,
    });
  }

  if (error instanceof Error) {
    return error.message;
  }

  return t('unknownError');
}

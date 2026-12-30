import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { Alert } from '@myclub/design-system';
import { PanelHead } from '@myclub/design-system';
import {
  CheckCircleIcon,
  CheckIcon,
  NextActionIcon,
  PauseIcon,
  PlayIcon,
  TrashIcon,
} from '../../playup-ui/icons/contentIcons';
import { CloseIcon } from '../../playup-ui/icons/shellIcons';
import { actionLabel } from '../../i18n/actionLabels';
import type {
  OverviewAction,
  OverviewClosureHint,
  OverviewView,
} from '../../types';
import { PendingLabel } from '../../ui';
import { closureBlockerLabel } from './closureHintCopy';
import { overviewActionKey } from './overviewActions';
import { findActionByCode } from './overviewComposition';
import type {
  ActionRunner,
  MaterializeFollowUp,
} from './useOverviewActionRunner';

export function MaterializeFollowUpBanner({
  competitionId,
  followUp,
  onDismiss,
}: {
  competitionId: string;
  followUp: MaterializeFollowUp;
  onDismiss: () => void;
}) {
  const { t } = useTranslation('overview');
  const matchesHref = `/competitions/${competitionId}/matches`;
  const hasMatches = followUp.attachedCount > 0;

  return (
    <section
      className="ds-panel"
      aria-labelledby="overview-materialize-followup"
      role="status"
    >
      <PanelHead
        id="overview-materialize-followup"
        title={t('materializeFollowUp.heading')}
        icon={<NextActionIcon size="md" />}
      />
      <p className="caption">
        {followUp.alreadyComplete && followUp.createdCount === 0
          ? t('materializeFollowUp.alreadyComplete', {
              count: followUp.attachedCount,
            })
          : t('materializeFollowUp.created', {
              created: followUp.createdCount,
              total: followUp.attachedCount,
            })}
      </p>
      {hasMatches && (
        <p>
          <Link className="ds-btn ds-btn--primary" to={matchesHref}>
            {t('materializeFollowUp.openMatches')}
          </Link>{' '}
          <button
            type="button"
            className="ds-btn ds-btn--secondary"
            onClick={onDismiss}
          >
            <CloseIcon size="sm" />
            {t('materializeFollowUp.dismiss')}
          </button>
        </p>
      )}
    </section>
  );
}

function overviewActionLabelParams(
  action: OverviewAction,
): Record<string, string | number | undefined> | undefined {
  if (!action.params) {
    return undefined;
  }
  return {
    name: action.params.stageName,
    ...action.params,
  };
}

export function ActionButtons({
  actions,
  actionRunner,
  emphasizeFirst = false,
}: {
  actions: OverviewAction[];
  actionRunner: ActionRunner;
  /** Primary only when this region owns the single CTA. */
  emphasizeFirst?: boolean;
}) {
  const { t } = useTranslation('overview');
  const { t: tStructure } = useTranslation('structure');
  if (actions.length === 0) {
    return null;
  }

  return (
    <div className="plain-row" aria-busy={actionRunner.mutation.isPending}>
      {actions.map((action, index) => {
        const key = overviewActionKey(action);
        const busy =
          actionRunner.mutation.isPending && actionRunner.activeKey === key;
        const label = actionLabel(
          action.code,
          overviewActionLabelParams(action),
        );
        const showAlsoAdvancesInSourceCup =
          action.code === 'ApplyProgression' &&
          action.params?.alsoAdvancesInSourceCup === 'true' &&
          action.params.stageName;
        const intent = actionRunner.resolveIntent(action);
        const variant =
          emphasizeFirst && index === 0
            ? 'ds-btn--primary'
            : 'ds-btn--secondary';
        const hint = showAlsoAdvancesInSourceCup ? (
          <p className="caption">
            {tStructure('composition.qualifiers.alsoAdvancesInSourceCup', {
              source: action.params!.stageName!,
            })}
          </p>
        ) : null;
        if (intent.kind === 'navigate') {
          return (
            <div key={key} className="plain-row__item">
              <Link
                className={`ds-btn ${variant}`}
                to={intent.to}
                aria-label={`${label} — ${t('actions.openSpace')}`}
              >
                {label}
              </Link>
              {hint}
            </div>
          );
        }
        if (intent.kind === 'openSwissNextRoundPreview') {
          return (
            <div key={key} className="plain-row__item">
              <button
                type="button"
                className={`ds-btn ${variant}`}
                onClick={() => actionRunner.onActionClick(action)}
              >
                {label}
              </button>
              {hint}
            </div>
          );
        }
        return (
          <div key={key} className="plain-row__item">
            <button
              type="button"
              className={`ds-btn ${variant}`}
              disabled={actionRunner.mutation.isPending}
              onClick={() => actionRunner.onActionClick(action)}
            >
              {busy ? (
                <PendingLabel>{t('actions.busy')}</PendingLabel>
              ) : (
                <>
                  {action.code === 'SuspendCompetition' ? (
                    <PauseIcon size="sm" />
                  ) : action.code === 'ResumeCompetition' ? (
                    <PlayIcon size="sm" />
                  ) : action.code.includes('Archive') ? (
                    <TrashIcon size="sm" />
                  ) : (
                    <CheckIcon size="sm" />
                  )}
                  {label}
                </>
              )}
            </button>
            {hint}
          </div>
        );
      })}
    </div>
  );
}

export function ClosureSection({
  hint,
  actions,
  actionRunner,
  emphasizeFirst,
}: {
  hint: OverviewClosureHint;
  actions: OverviewAction[];
  actionRunner: ActionRunner;
  emphasizeFirst: boolean;
}) {
  const { t } = useTranslation('overview');
  const blockers = hint.blockerCodes.filter((code) => code.trim().length > 0);
  const showReady = hint.canCompleteNormally;
  const showBlockers = blockers.length > 0;
  if (!showReady && !showBlockers && actions.length === 0) {
    return null;
  }

  return (
    <section className="ds-panel" aria-labelledby="overview-closure">
      <PanelHead
        id="overview-closure"
        title={t('closure.heading')}
        icon={<CheckCircleIcon size="md" />}
      />
      {(showReady || showBlockers) && (
        <Alert
          tone={showBlockers ? 'warning' : 'success'}
          role="status"
          id="overview-closure-hint"
        >
          {showReady ? (
            <p data-testid="overview-closure-ready">
              {t('closure.canCompleteNormally')}
            </p>
          ) : null}
          {showBlockers ? (
            <>
              <p>{t('closure.blockersLabel')}</p>
              <ul
                className="plain-list"
                data-testid="overview-closure-blockers"
              >
                {blockers.map((code) => (
                  <li key={code}>{closureBlockerLabel(code)}</li>
                ))}
              </ul>
            </>
          ) : null}
        </Alert>
      )}
      <ActionButtons
        actions={actions}
        actionRunner={actionRunner}
        emphasizeFirst={emphasizeFirst}
      />
    </section>
  );
}

export function NaturalProgressionSection({
  data,
  actionRunner,
  lifecycleActions,
  competitionCycleActions,
}: {
  data: OverviewView;
  actionRunner: ActionRunner;
  /**
   * PrepareCompetition / StartCompetition leftovers — occupy Next action only when
   * naturalProgression is null (never stacked with a structural tip).
   */
  lifecycleActions: OverviewAction[];
  /**
   * SuspendCompetition / ResumeCompetition — rendered whenever projected,
   * including beside a structural tip.
   */
  competitionCycleActions: OverviewAction[];
}) {
  const { t } = useTranslation('overview');
  const code = data.naturalProgression?.code;
  const matched = code
    ? findActionByCode(data.availableActions, code)
    : undefined;
  const lifecycle = lifecycleActions[0];
  const cycle = competitionCycleActions[0];
  const hasPrimary = Boolean(code);

  const whyKey =
    matched?.params?.labelVariant === 'complete'
      ? `progression.codes.${code}Complete`
      : matched?.params?.labelVariant === 'roundOne' &&
          code === 'GenerateNextRound'
        ? 'progression.codes.GenerateNextRoundRoundOne'
        : `progression.codes.${code}`;

  // Structural tip XOR Prepare/Start. Suspend/Resume still render beside the tip.
  if (hasPrimary) {
    const materializeSecondary =
      code === 'ApplyProgression'
        ? findActionByCode(
            data.availableActions,
            'MaterializeFromOccupiedSlots',
          )
        : undefined;
    const qualificationActions =
      code === 'ApplyQualification'
        ? data.availableActions.filter(
            (action) => action.code === 'ApplyQualification',
          )
        : [];
    const progressionActions =
      code === 'ApplyProgression'
        ? data.availableActions.filter(
            (action) => action.code === 'ApplyProgression',
          )
        : [];
    const actions = [
      ...(code === 'ApplyQualification'
        ? qualificationActions
        : code === 'ApplyProgression'
          ? progressionActions
          : matched
            ? [matched]
            : []),
      ...(materializeSecondary ? [materializeSecondary] : []),
      ...(cycle ? [cycle] : []),
    ];
    return (
      <NextActionPanel
        title={actionLabel(
          code!,
          matched ? overviewActionLabelParams(matched) : undefined,
        )}
        why={t(whyKey, {
          defaultValue: actionLabel(
            code!,
            matched ? overviewActionLabelParams(matched) : undefined,
          ),
          ...(matched ? overviewActionLabelParams(matched) : {}),
        })}
        actions={actions}
        actionRunner={actionRunner}
      />
    );
  }

  const calm = lifecycle ?? cycle;
  if (!calm) {
    return null;
  }

  return (
    <NextActionPanel
      title={actionLabel(calm.code, overviewActionLabelParams(calm))}
      why={t(`progression.codes.${calm.code}`, {
        defaultValue: actionLabel(calm.code, overviewActionLabelParams(calm)),
        ...overviewActionLabelParams(calm),
      })}
      actions={[calm]}
      actionRunner={actionRunner}
    />
  );
}

function NextActionPanel({
  title,
  why,
  actions,
  actionRunner,
}: {
  title: string;
  why: string;
  actions: OverviewAction[];
  actionRunner: ActionRunner;
}) {
  const { t } = useTranslation('overview');

  return (
    <section className="ds-panel" aria-labelledby="overview-progression">
      <PanelHead
        id="overview-progression"
        title={t('progression.heading')}
        icon={<NextActionIcon size="md" />}
      />
      <p>
        <strong>{title}</strong>
      </p>
      <p className="caption">{why}</p>
      <ActionButtons
        actions={actions}
        actionRunner={actionRunner}
        emphasizeFirst
      />
    </section>
  );
}

import type { ReactNode, SyntheticEvent } from 'react';
import { useInRouterContext, useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import type { DynamicTranslate } from '../../../i18n/dynamicTranslate';

import { Button, Tooltip } from '@myclub/design-system';
import {
  HourglassIcon,
  RefreshIcon,
  UnconfirmableIcon,
  UnlockIcon,
  UpstreamIcon,
} from '../../../playup-ui/icons/contentIcons';
import { ChevronRightIcon } from '../../../playup-ui/icons/shellIcons';
import type { StructureResolutionOccupant } from '../../../types';
import {
  freshnessAction,
  indeterminacyExplanation,
  type FreshnessAction,
  type FreshnessNavigateIcon,
} from '../../../model/structure/resolution/freshnessGuidance';
import {
  isDefinitivelyUnconfirmed,
  resolutionOccupantNeedsBadge,
} from '../../../model/structure/resolution/structureResolutionOccupants';

type FreshnessControl = 'replace' | 'release' | 'navigate';

type StructureResolutionFreshnessBadgeProps = {
  occupant: StructureResolutionOccupant | null | undefined;
  /** Team listed on several Qual/Prog places — informational only. */
  multiplePlacements?: boolean;
  /** Opens the cascade preview. Ignored unless the occupant is replayable. */
  onReplace?: (occupant: StructureResolutionOccupant) => void;
  /** Opens the release preview. Ignored unless the occupant is releasable. */
  onRelease?: (occupant: StructureResolutionOccupant) => void;
  /** Stored team, used to name who is no longer confirmed. */
  entryName?: string | null;
  /** Show the manual-placement hint on inert Périmé cascade badges (schematic slots only). */
  manualPlacementHint?: boolean;
  /** Team list layout: render only actionable controls; inert state lives on the row meta. */
  actionOnly?: boolean;
};

function capitalizeClause(clause: string): string {
  const trimmed = clause.trim();
  if (!trimmed) {
    return trimmed;
  }
  return trimmed.charAt(0).toLocaleUpperCase('fr-FR') + trimmed.slice(1);
}

function stateIcon(
  occupant: StructureResolutionOccupant,
  className: string,
): ReactNode {
  if (occupant.state === 'Perime') {
    return <RefreshIcon size="xs" className={className} aria-hidden="true" />;
  }
  if (isDefinitivelyUnconfirmed(occupant)) {
    return (
      <UnconfirmableIcon size="xs" className={className} aria-hidden="true" />
    );
  }
  return <HourglassIcon size="xs" className={className} aria-hidden="true" />;
}

function controlIcon(
  occupant: StructureResolutionOccupant,
  control: FreshnessControl,
  navigateIcon: FreshnessNavigateIcon | undefined,
  className: string,
): ReactNode {
  if (control === 'release') {
    return <UnlockIcon size="xs" className={className} aria-hidden="true" />;
  }
  if (control === 'replace') {
    return <RefreshIcon size="xs" className={className} aria-hidden="true" />;
  }
  if (control === 'navigate') {
    return navigateIcon === 'upstream' ? (
      <UpstreamIcon size="xs" className={className} aria-hidden="true" />
    ) : (
      <ChevronRightIcon size="xs" className={className} aria-hidden="true" />
    );
  }
  return stateIcon(occupant, className);
}

function stopSlotActivation(event: SyntheticEvent) {
  event.stopPropagation();
}

/** Stops schematic slot hit / case tooltip from seeing the event; sits above Tooltip. */
function BadgeActivationGuard({ children }: { children: ReactNode }) {
  return (
    <span
      className="structure-freshness-badge"
      onPointerDown={stopSlotActivation}
      onTouchStart={stopSlotActivation}
    >
      {children}
    </span>
  );
}

export function StructureResolutionFreshnessBadge(
  props: StructureResolutionFreshnessBadgeProps,
) {
  const inRouter = useInRouterContext();
  if (!inRouter) {
    return (
      <FreshnessBadgeBody {...props} competitionId={null} linked={false} />
    );
  }
  return <FreshnessBadgeInRouter {...props} />;
}

function FreshnessBadgeInRouter(props: StructureResolutionFreshnessBadgeProps) {
  const { competitionId } = useParams();
  return (
    <FreshnessBadgeBody
      {...props}
      competitionId={competitionId ?? null}
      linked
    />
  );
}

function FreshnessBadgeBody({
  occupant,
  multiplePlacements = false,
  onReplace,
  onRelease,
  entryName,
  manualPlacementHint = false,
  actionOnly = false,
  competitionId,
  linked,
}: StructureResolutionFreshnessBadgeProps & {
  competitionId: string | null;
  linked: boolean;
}) {
  const { t } = useTranslation('structure');

  if (!resolutionOccupantNeedsBadge(occupant)) {
    return null;
  }

  const action = freshnessAction(occupant, competitionId, {
    canReplace: !!onReplace,
    canRelease: !!onRelease,
  });
  const control = multiplePlacements
    ? null
    : action?.kind === 'replace'
      ? 'replace'
      : action?.kind === 'release'
        ? 'release'
        : action?.kind === 'navigate' && linked
          ? 'navigate'
          : null;
  const labelKey = `resolution.freshness.state.${occupant.state}` as const;
  const label = t(labelKey);
  const explanation = indeterminacyExplanation(occupant, entryName);
  const sentence = explanation
    ? t('resolution.freshness.unconfirmedSentence', {
        team: explanation.team,
        detail: explanation.detailParams
          ? t(explanation.detailKey, explanation.detailParams)
          : t(explanation.detailKey),
      })
    : null;
  const indeterminacyClause =
    occupant.state === 'Indetermine' && occupant.indeterminacyCause && !sentence
      ? (() => {
          const cause = occupant.indeterminacyCause;
          const matchLabel = occupant.actionMatchLabel?.trim();
          const useNamed =
            cause === 'MatchNonJoue' && matchLabel && matchLabel.length > 0;
          const clauseKey = useNamed
            ? (`resolution.freshness.indeterminacy.${cause}.clauseNamed` as const)
            : (`resolution.freshness.indeterminacy.${cause}.clause` as const);
          const clause = useNamed
            ? t(clauseKey, { match: matchLabel })
            : t(clauseKey);
          return capitalizeClause(clause);
        })()
      : null;
  const stalenessCauseLabel =
    occupant.state === 'Perime' && occupant.stalenessCause
      ? t(`resolution.freshness.cause.${occupant.stalenessCause}` as const)
      : null;
  const explained = sentence ?? indeterminacyClause ?? stalenessCauseLabel;
  const definitiveLabel = isDefinitivelyUnconfirmed(occupant)
    ? t('resolution.freshness.definitive')
    : null;
  const multiplePlacementsNote = multiplePlacements
    ? t('resolution.freshness.multiplePlacements')
    : null;
  const cascadeBlockedNote =
    occupant.state === 'Perime' &&
    !action &&
    !multiplePlacements &&
    !occupant.cascadeReplaceable &&
    (occupant.stalenessCause === 'ResultatAmont' ||
      occupant.stalenessCause === 'RegleQualification')
      ? t('resolution.freshness.cascadeNotReplaceable')
      : null;
  const cascadeBlockedHint =
    cascadeBlockedNote != null && manualPlacementHint
      ? t('resolution.freshness.cascadeNotReplaceableHint')
      : null;
  const causeText = [
    explained,
    definitiveLabel,
    cascadeBlockedNote,
    cascadeBlockedHint,
    multiplePlacementsNote,
  ]
    .filter(Boolean)
    .join(' — ');
  const actionLabel =
    multiplePlacements || !action ? null : actionText(t, action);

  const ariaLabel =
    control && actionLabel
      ? causeText
        ? t('resolution.freshness.ariaAction', {
            label,
            cause: causeText,
            action: actionLabel,
          })
        : t('resolution.freshness.ariaActionNoCause', {
            label,
            action: actionLabel,
          })
      : causeText
        ? t('resolution.freshness.ariaWithCause', {
            label,
            cause: causeText,
          })
        : label;

  const navigateIcon = action?.kind === 'navigate' ? action.icon : undefined;
  const icon =
    control === 'replace' || control === 'release' || control === 'navigate'
      ? controlIcon(
          occupant,
          control,
          navigateIcon,
          'structure-freshness-badge__icon',
        )
      : stateIcon(occupant, 'structure-freshness-badge__icon');

  const tip = (
    <span className="structure-freshness-replace__tip">
      <span className="structure-freshness-replace__state">{label}</span>
      {explained ? (
        <span className="structure-freshness-replace__cause">{explained}</span>
      ) : null}
      {definitiveLabel ? (
        <span className="structure-freshness-replace__cause">
          {definitiveLabel}
        </span>
      ) : null}
      {cascadeBlockedNote ? (
        <span className="structure-freshness-replace__cause">
          {cascadeBlockedNote}
        </span>
      ) : null}
      {cascadeBlockedHint ? (
        <span className="structure-freshness-replace__cause">
          {cascadeBlockedHint}
        </span>
      ) : null}
      {multiplePlacementsNote ? (
        <span className="structure-freshness-replace__cause">
          {multiplePlacementsNote}
        </span>
      ) : null}
      {actionLabel ? (
        <span className="structure-freshness-replace__action">
          {actionLabel}
        </span>
      ) : null}
    </span>
  );

  if (control === 'replace' || control === 'release') {
    return (
      <BadgeActivationGuard>
        <Tooltip content={tip}>
          <Button
            variant="ghost"
            iconOnly
            iconDensity="xs"
            className="structure-freshness-badge__action"
            aria-label={ariaLabel}
            onClick={(event) => {
              stopSlotActivation(event);
              if (control === 'release') {
                onRelease?.(occupant);
                return;
              }
              onReplace?.(occupant);
            }}
            icon={icon}
          />
        </Tooltip>
      </BadgeActivationGuard>
    );
  }

  if (control === 'navigate' && action?.kind === 'navigate') {
    return (
      <BadgeActivationGuard>
        <Tooltip content={tip}>
          <span onClick={stopSlotActivation} onPointerDown={stopSlotActivation}>
            <Button
              to={action.href}
              variant="ghost"
              iconOnly
              iconDensity="xs"
              className="structure-freshness-badge__action"
              aria-label={ariaLabel}
              icon={icon}
            />
          </span>
        </Tooltip>
      </BadgeActivationGuard>
    );
  }

  if (actionOnly) {
    return null;
  }

  return (
    <BadgeActivationGuard>
      <Tooltip content={tip}>
        <span
          className="structure-freshness-badge__glyph"
          role="img"
          tabIndex={0}
          aria-label={ariaLabel}
        >
          {icon}
        </span>
      </Tooltip>
    </BadgeActivationGuard>
  );
}

function actionText(
  t: DynamicTranslate,
  action: FreshnessAction | null,
): string | null {
  if (action?.kind === 'replace') {
    return t('resolution.cascade.replaceHint');
  }
  if (action?.kind === 'release') {
    return t('resolution.release.action');
  }
  if (action?.kind === 'navigate') {
    return action.labelParams
      ? t(action.labelKey, action.labelParams)
      : t(action.labelKey);
  }
  return null;
}

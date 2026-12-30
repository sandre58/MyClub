import { useId, useState, type SubmitEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { Field, Switch } from '@myclub/design-system';
import { CheckIcon } from '../../playup-ui/icons/contentIcons';
import { resultTypeLabel } from '../../i18n/enumLabels';
import { PendingLabel } from '../../ui';
import type {
  FinishMatchRequest,
  MatchResult,
  MatchResultEntryOptions,
  MatchShootoutCondition,
} from '../../types';

function parseNonNegativeInt(raw: string): number | null {
  if (raw.trim() === '') {
    return null;
  }
  const value = Number(raw);
  return Number.isInteger(value) && value >= 0 ? value : null;
}

function leavesConfrontationLevel(
  condition: MatchShootoutCondition | null | undefined,
  home: number | null,
  away: number | null,
): boolean {
  if (condition == null || home == null || away == null) {
    return false;
  }
  const exact = condition.exactScore;
  return exact
    ? home === exact.homeGoals && away === exact.awayGoals
    : home - away === condition.goalDifference;
}

/**
 * Official score entry, shared by finishing a match and correcting its result.
 * The Host stays the authority on what a result may record.
 */
export function MatchResultForm({
  homeName,
  awayName,
  initial,
  options,
  pending,
  submitLabel,
  pendingLabel,
  hint,
  onSubmit,
  onCancel,
}: {
  homeName: string;
  awayName: string;
  initial: MatchResult;
  options: MatchResultEntryOptions | null;
  pending: boolean;
  submitLabel: string;
  pendingLabel: string;
  hint: string;
  onSubmit: (request: FinishMatchRequest) => void;
  onCancel?: () => void;
}) {
  const { t } = useTranslation('matches');
  const id = useId();
  const [homeGoals, setHomeGoals] = useState(String(initial.homeGoals));
  const [awayGoals, setAwayGoals] = useState(String(initial.awayGoals));
  const [extraTime, setExtraTime] = useState(initial.extraTimePlayed);
  const [homeKicks, setHomeKicks] = useState(
    String(initial.shootout?.homeGoals ?? ''),
  );
  const [awayKicks, setAwayKicks] = useState(
    String(initial.shootout?.awayGoals ?? ''),
  );
  const [localError, setLocalError] = useState<string | null>(null);

  // A forfeit or walkover keeps what it recorded: only its goals are editable.
  const played = initial.type === 'Played';
  const withdrawalResult =
    initial.type === 'Forfeit' || initial.type === 'WalkOver';
  const home = parseNonNegativeInt(homeGoals);
  const away = parseNonNegativeInt(awayGoals);

  const offersExtraTime =
    played && ((options?.extraTimeAllowed ?? false) || initial.extraTimePlayed);
  const level = leavesConfrontationLevel(options?.shootoutWhen, home, away);
  const scoreUnchanged =
    home === initial.homeGoals && away === initial.awayGoals;
  const keepsRecordedShootout = initial.shootout != null && scoreUnchanged;
  const needsExtraTime = (options?.extraTimeAllowed ?? false) && !extraTime;
  const callsForShootout = level || keepsRecordedShootout;
  const offersShootout = played && callsForShootout && !needsExtraTime;

  function handleSubmit(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault();
    if (home == null || away == null) {
      setLocalError(t('detail.errorGoals'));
      return;
    }

    if (withdrawalResult && home === away) {
      setLocalError(t('detail.errorForfeitEqualScore'));
      return;
    }

    let shootout = played ? null : initial.shootout;
    if (offersShootout && (homeKicks !== '' || awayKicks !== '')) {
      const homeScored = parseNonNegativeInt(homeKicks);
      const awayScored = parseNonNegativeInt(awayKicks);
      if (homeScored == null || awayScored == null) {
        setLocalError(t('detail.errorShootout'));
        return;
      }
      shootout = { homeGoals: homeScored, awayGoals: awayScored };
    }

    setLocalError(null);
    onSubmit({
      type: initial.type,
      homeGoals: home,
      awayGoals: away,
      extraTimePlayed: played
        ? offersExtraTime && extraTime
        : initial.extraTimePlayed,
      ...(shootout
        ? {
            penaltyShootoutHomeGoals: shootout.homeGoals,
            penaltyShootoutAwayGoals: shootout.awayGoals,
          }
        : {}),
    });
  }

  function goalsField(
    suffix: string,
    label: string,
    value: string,
    onChange: (next: string) => void,
  ) {
    return (
      <Field label={label} htmlFor={`${id}-${suffix}`}>
        <input
          id={`${id}-${suffix}`}
          type="number"
          min={0}
          step={1}
          inputMode="numeric"
          value={value}
          onChange={(e) => onChange(e.target.value)}
        />
      </Field>
    );
  }

  return (
    <form className="ds-form" onSubmit={handleSubmit} noValidate>
      <fieldset disabled={pending}>
        <legend className="fieldset__legend">{t('detail.finalScore')}</legend>
        {!played ? (
          <p className="caption">
            {t('detail.resultTypeKept', {
              type: resultTypeLabel(initial.type),
            })}
          </p>
        ) : null}
        <div className="form-row">
          {goalsField(
            'official-home',
            t('detail.goalsOfficial', { name: homeName }),
            homeGoals,
            setHomeGoals,
          )}
          {goalsField(
            'official-away',
            t('detail.goalsOfficial', { name: awayName }),
            awayGoals,
            setAwayGoals,
          )}
        </div>
        {offersExtraTime ? (
          <div className="plain-row">
            <Switch
              id={`${id}-extra-time`}
              checked={extraTime}
              onChange={setExtraTime}
              disabled={pending}
              label={t('detail.extraTimePlayed')}
            />
            <span aria-hidden="true">{t('detail.extraTimePlayed')}</span>
          </div>
        ) : null}
        {played && callsForShootout && needsExtraTime ? (
          <p className="caption">{t('detail.shootoutNeedsExtraTime')}</p>
        ) : null}
        {offersShootout ? (
          <>
            <div className="form-row">
              {goalsField(
                'shootout-home',
                t('detail.shootoutGoals', { name: homeName }),
                homeKicks,
                setHomeKicks,
              )}
              {goalsField(
                'shootout-away',
                t('detail.shootoutGoals', { name: awayName }),
                awayKicks,
                setAwayKicks,
              )}
            </div>
            <p className="caption">{t('detail.shootoutHint')}</p>
          </>
        ) : null}
      </fieldset>

      {localError && (
        <p className="ds-notice ds-notice--danger" role="alert">
          {localError}
        </p>
      )}

      <div className="button-row">
        <button
          type="submit"
          className="ds-btn ds-btn--primary"
          disabled={pending}
        >
          {pending ? (
            <PendingLabel>{pendingLabel}</PendingLabel>
          ) : (
            <>
              <CheckIcon size="sm" />
              {submitLabel}
            </>
          )}
        </button>
        {onCancel ? (
          <button
            type="button"
            className="ds-btn ds-btn--secondary"
            disabled={pending}
            onClick={onCancel}
          >
            {t('detail.cancelCorrection')}
          </button>
        ) : null}
        <span className="caption">{hint}</span>
      </div>
    </form>
  );
}

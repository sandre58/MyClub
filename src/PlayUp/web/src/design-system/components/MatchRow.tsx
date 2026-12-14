import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { ChevronRightIcon } from '../icons/shellIcons';

/**
 * Match row — state-driven score cell + aside (Design Lab grammar).
 */
export function MatchRow({
  home,
  away,
  score,
  aside,
  className,
  to,
  ariaLabel,
  scoreMuted = false,
  density,
  variant = 'default',
}: {
  home: { name: ReactNode; crest: ReactNode; mark?: ReactNode };
  away: { name: ReactNode; crest: ReactNode; mark?: ReactNode };
  score: ReactNode;
  aside?: ReactNode;
  className?: string;
  to?: string;
  ariaLabel?: string;
  scoreMuted?: boolean;
  /** Optional compact type. Omitted density keeps the default row. */
  density?: 'compact';
  /** Teams-only rows omit score and aside; teamsVs shows aligned teams with a vs cell. */
  variant?: 'default' | 'teamsOnly' | 'teamsVs';
}) {
  const teamsOnly = variant === 'teamsOnly';
  const teamsVs = variant === 'teamsVs';
  const classes = [
    'ds-match-row',
    teamsVs && 'ds-match-row--teams-vs',
    to && 'ds-interactive-row',
    className,
  ]
    .filter(Boolean)
    .join(' ');
  const body = (
    <>
      <span className="ds-match-row__team ds-match-row__team--home">
        {teamsVs ? (
          <span className="ds-match-row__team-stack">
            <span className="ds-match-row__name">{home.name}</span>
            {home.mark}
          </span>
        ) : (
          <>
            <span className="ds-match-row__name">{home.name}</span>
            {home.mark}
          </>
        )}
        {home.crest}
      </span>

      {teamsOnly ? null : (
        <span
          className={
            teamsVs || scoreMuted
              ? 'ds-match-row__score'
              : 'ds-match-row__score ds-num ds-num-row-score'
          }
          data-muted={teamsVs || scoreMuted ? 'true' : undefined}
        >
          {score}
        </span>
      )}

      <span className="ds-match-row__team ds-match-row__team--away">
        {away.crest}
        {teamsVs ? (
          <span className="ds-match-row__team-stack">
            <span className="ds-match-row__name">{away.name}</span>
            {away.mark}
          </span>
        ) : (
          <>
            <span className="ds-match-row__name">{away.name}</span>
            {away.mark}
          </>
        )}
      </span>

      {teamsOnly || teamsVs ? null : aside ? (
        <span className="ds-match-row__aside">{aside}</span>
      ) : (
        <span
          className="ds-match-row__aside ds-interactive-row__chevron"
          aria-hidden="true"
        >
          <ChevronRightIcon size="sm" />
        </span>
      )}
    </>
  );

  if (to) {
    return (
      <Link
        className={classes}
        to={to}
        aria-label={ariaLabel}
        data-density={density}
      >
        {body}
      </Link>
    );
  }

  return (
    <div className={classes} data-density={density}>
      {body}
    </div>
  );
}

export function MatchRowScore({
  home,
  away,
  muted = false,
}: {
  home: string | number;
  away: string | number;
  muted?: boolean;
}) {
  if (muted) {
    return <>{home}</>;
  }

  return `${home}–${away}`;
}

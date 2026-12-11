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
  /** Teams-only rows omit score and aside (e.g. Swiss next-round preview). */
  variant?: 'default' | 'teamsOnly';
}) {
  const teamsOnly = variant === 'teamsOnly';
  const classes = ['ds-match-row', to && 'ds-interactive-row', className]
    .filter(Boolean)
    .join(' ');
  const body = (
    <>
      <span className="ds-match-row__team ds-match-row__team--home">
        <span className="ds-match-row__name">{home.name}</span>
        {home.mark}
        {home.crest}
      </span>

      {teamsOnly ? null : (
        <span
          className={
            scoreMuted
              ? 'ds-match-row__score'
              : 'ds-match-row__score ds-num ds-num-row-score'
          }
          data-muted={scoreMuted ? 'true' : undefined}
        >
          {score}
        </span>
      )}

      <span className="ds-match-row__team ds-match-row__team--away">
        {away.crest}
        <span className="ds-match-row__name">{away.name}</span>
        {away.mark}
      </span>

      {teamsOnly ? null : aside ? (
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

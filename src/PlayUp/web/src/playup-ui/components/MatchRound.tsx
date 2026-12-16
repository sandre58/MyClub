import type { ReactNode } from 'react';

export function MatchRound({
  id,
  label,
  date,
  status,
  sub,
  children,
  className,
}: {
  id?: string;
  label: ReactNode;
  date?: ReactNode;
  status?: ReactNode;
  sub?: ReactNode;
  children: ReactNode;
  className?: string;
}) {
  const classes = ['pu-match-round', className].filter(Boolean).join(' ');

  return (
    <section className={classes} aria-labelledby={id}>
      <div className="pu-match-round__head">
        {typeof label === 'string' ? (
          <span id={id} className="pu-match-round__label">
            {label}
          </span>
        ) : (
          label
        )}
        {date != null ? (
          <span className="pu-match-round__date">{date}</span>
        ) : null}
        {status}
      </div>
      {sub != null ? <p className="pu-match-round__sub">{sub}</p> : null}
      <div>{children}</div>
    </section>
  );
}

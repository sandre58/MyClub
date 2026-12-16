import type { ReactNode } from 'react';

/**
 * D9 attention recipe — count + icon + title + detail + optional action.
 * Lab / Match Hub. Not the product triage row (`AttentionSituationRow` in shell/).
 */
export function AttentionRow({
  count,
  icon,
  title,
  detail,
  action,
  tone = 'attention',
}: {
  count: ReactNode;
  icon: ReactNode;
  title: string;
  detail?: string;
  action?: ReactNode;
  tone?: 'attention' | 'info';
}) {
  return (
    <div className="pu-overview-attention__row" data-tone={tone}>
      <span className="pu-overview-attention__count ds-num">{count}</span>
      <span className="pu-overview-attention__icon" aria-hidden="true">
        {icon}
      </span>
      <span className="pu-overview-attention__text">
        <span className="pu-overview-attention__title">{title}</span>
        {detail ? (
          <span className="pu-overview-attention__detail">{detail}</span>
        ) : null}
      </span>
      {action}
    </div>
  );
}

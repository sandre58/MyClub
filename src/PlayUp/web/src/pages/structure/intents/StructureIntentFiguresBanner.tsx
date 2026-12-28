import type { ReactNode } from 'react';

export type StructureDialogFactTone = 'primary' | 'secondary';

export type StructureDialogFact = {
  value: ReactNode;
  label: string;
  tone: StructureDialogFactTone;
};

type StructureIntentFiguresBannerProps = {
  facts: readonly [StructureDialogFact, StructureDialogFact];
  addAction: ReactNode;
};

export function StructureIntentFiguresBanner({
  facts,
  addAction,
}: StructureIntentFiguresBannerProps) {
  const [secondary, primary] = facts;
  return (
    <div className="structure-dialog-facts" aria-live="polite">
      <div className="structure-dialog-facts__facts">
        <div
          className={`structure-dialog-facts__fact structure-dialog-facts__fact--${secondary.tone}`}
        >
          <span className="structure-dialog-facts__fact-value">
            {secondary.value}
          </span>
          <span className="structure-dialog-facts__fact-label">
            {secondary.label}
          </span>
        </div>
        <span
          className="structure-dialog-facts__fact-rule"
          aria-hidden="true"
        />
        <div
          className={`structure-dialog-facts__fact structure-dialog-facts__fact--${primary.tone}`}
        >
          <span className="structure-dialog-facts__fact-value">
            {primary.value}
          </span>
          <span className="structure-dialog-facts__fact-label">
            {primary.label}
          </span>
        </div>
      </div>
      {addAction}
    </div>
  );
}

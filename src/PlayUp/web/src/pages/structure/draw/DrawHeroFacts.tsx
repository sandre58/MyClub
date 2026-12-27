import { type ReactElement } from 'react';
import { useTranslation } from 'react-i18next';
import {
  resolveDrawHeroModel,
  type DrawHeroLabel,
} from '../../../model/structure/draw/drawUi';

function drawHeroFactClass(label: DrawHeroLabel): string {
  const base = 'structure-qualification__fact';
  const emphasis =
    label === 'heroTeams' || label === 'heroToPlace'
      ? `${base}--primary`
      : `${base}--secondary`;
  return `${base} ${emphasis}`;
}

export function DrawHeroFacts({
  model,
}: {
  model: ReturnType<typeof resolveDrawHeroModel>;
}): ReactElement {
  const { t } = useTranslation('draw');
  return (
    <div
      className="structure-qualification__summary structure-draw-dialog__facts"
      aria-live="polite"
    >
      <div className="structure-qualification__facts">
        <div
          className={drawHeroFactClass(model.secondary.label)}
          data-fact={model.secondary.label}
        >
          <span className="structure-qualification__fact-value">
            {model.secondary.value}
          </span>
          <span className="structure-qualification__fact-label">
            {t(model.secondary.label)}
          </span>
        </div>
        <span
          className="structure-qualification__fact-rule"
          aria-hidden="true"
        />
        <div
          className={drawHeroFactClass(model.primary.label)}
          data-fact={model.primary.label}
        >
          <span className="structure-qualification__fact-value">
            {model.primary.value}
          </span>
          <span className="structure-qualification__fact-label">
            {t(model.primary.label)}
          </span>
        </div>
      </div>
    </div>
  );
}

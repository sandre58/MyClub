import { useTranslation } from 'react-i18next';
import { displayCupRoundLabel } from '../../../model/structure/schematic/cupRoundDisplayLabel';
import {
  cupMiniSchematicBrickCount,
  cupMiniSchematicRoundColumns,
} from '../../../model/structure/schematic/cupMiniSchematicDisplay';
import {
  cupMiniSchematicUsesNamedRoundLabels,
  thirdPlaceIsAvailable,
} from '../../../model/structure/schematic/cupTreeShapeHelpers';

type Props = {
  firstRoundConfrontations: number;
  roundCount: number;
  thirdPlace: boolean;
};

export function CupMiniSchematicPreview({
  firstRoundConfrontations,
  roundCount,
  thirdPlace,
}: Props) {
  const { t } = useTranslation('structure');
  const columns = cupMiniSchematicRoundColumns(
    firstRoundConfrontations,
    roundCount,
  );
  const namedLabels = cupMiniSchematicUsesNamedRoundLabels(
    firstRoundConfrontations,
    roundCount,
  );
  const thirdPlaceVisible =
    thirdPlace && thirdPlaceIsAvailable(firstRoundConfrontations, roundCount);
  const finaleRoundNumber = namedLabels ? roundCount : null;

  return (
    <div
      className="structure-cup-mini-preview"
      role="img"
      aria-label={t('cupShape.miniSchematicAria')}
    >
      <div className="structure-cup-mini-preview__row">
        {columns.map(({ roundNumber, confrontations }) => {
          const { visibleBricks, overflow } =
            cupMiniSchematicBrickCount(confrontations);
          const roundLabel = namedLabels
            ? displayCupRoundLabel(
                {
                  competitiveRoundCount: roundCount,
                  cupTreeRoundNumber: roundNumber,
                },
                t,
              )
            : t('cupRound.numbered', { number: roundNumber });

          return (
            <article
              key={roundNumber}
              className="structure-cup-mini-column structure-mini-schematic__tile"
              data-round={roundNumber}
            >
              <header className="structure-cup-mini-column__header">
                <span className="structure-cup-mini-column__name">
                  {roundLabel}
                </span>
                <span className="structure-mini-schematic__metric ds-num">
                  {confrontations}
                </span>
              </header>
              <div className="structure-cup-mini-column__body">
                <div
                  className="structure-cup-mini-column__matches"
                  aria-hidden={confrontations <= 0 ? true : undefined}
                >
                  {Array.from({ length: visibleBricks }, (_, index) => (
                    <div
                      key={index}
                      className="structure-cup-mini-column__match"
                    >
                      <span className="structure-cup-mini-column__slot" />
                      <span className="structure-cup-mini-column__slot" />
                    </div>
                  ))}
                </div>
                <div className="structure-cup-mini-column__footer">
                  {overflow > 0 ? (
                    <span className="structure-cup-mini-column__overflow ds-num">
                      {t('structure.groupMiniSchematicOverflow', {
                        count: overflow,
                      })}
                    </span>
                  ) : null}
                  {thirdPlaceVisible && finaleRoundNumber === roundNumber ? (
                    <span className="structure-cup-mini-column__third-place ds-num">
                      {t('cupShape.thirdPlaceMini')}
                    </span>
                  ) : null}
                </div>
              </div>
            </article>
          );
        })}
      </div>
    </div>
  );
}

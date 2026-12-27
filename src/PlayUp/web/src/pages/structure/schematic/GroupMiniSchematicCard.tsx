import { useTranslation } from 'react-i18next';
import { groupMiniSchematicSlotCount } from '../../../model/structure/schematic/groupMiniSchematicDisplay';

type Props = {
  name: string;
  capacity: number;
};

export function GroupMiniSchematicCard({ name, capacity }: Props) {
  const { t } = useTranslation('structure');
  const { visibleSlots, overflow } = groupMiniSchematicSlotCount(capacity);

  return (
    <article className="structure-group-mini-card structure-mini-schematic__tile">
      <header className="structure-group-mini-card__header">
        <span className="structure-group-mini-card__name">
          {t('structure.groupMiniCardName', { name })}
        </span>
        <span className="structure-mini-schematic__metric ds-num">
          {capacity}
        </span>
      </header>
      <div className="structure-group-mini-card__body">
        <div
          className="structure-group-mini-card__slots"
          aria-hidden={capacity <= 0 ? true : undefined}
        >
          {Array.from({ length: visibleSlots }, (_, index) => (
            <span key={index} className="structure-group-mini-card__slot" />
          ))}
        </div>
        <div className="structure-group-mini-card__footer">
          {overflow > 0 ? (
            <span className="structure-group-mini-card__overflow ds-num">
              {t('structure.groupMiniSchematicOverflow', { count: overflow })}
            </span>
          ) : null}
        </div>
      </div>
    </article>
  );
}

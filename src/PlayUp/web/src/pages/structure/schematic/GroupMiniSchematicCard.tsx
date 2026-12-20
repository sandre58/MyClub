import { useTranslation } from 'react-i18next';
import { InputNumber } from '@myclub/design-system';
import { groupMiniSchematicSlotCount } from './groupMiniSchematicDisplay';

type Props = {
  name: string;
  capacity: number;
  customize: boolean;
  onCapacityChange?: (value: number) => void;
};

export function GroupMiniSchematicCard({
  name,
  capacity,
  customize,
  onCapacityChange,
}: Props) {
  const { t } = useTranslation('structure');
  const { visibleSlots, overflow } = groupMiniSchematicSlotCount(capacity);

  return (
    <article className="structure-group-mini-card">
      <header className="structure-group-mini-card__header">
        <span className="structure-group-mini-card__name">
          {t('structure.groupMiniCardName', { name })}
        </span>
        <div className="structure-group-mini-card__capacity-slot">
          {customize ? (
            <div className="structure-group-mini-card__capacity-input">
              <InputNumber
                min={2}
                value={capacity}
                controls={false}
                aria-label={t('structure.groupMiniCardName', { name })}
                onChange={(value) => onCapacityChange?.(value ?? 2)}
              />
            </div>
          ) : (
            <span className="structure-group-mini-card__capacity ds-num">
              {capacity}
            </span>
          )}
        </div>
      </header>
      <div
        className="structure-group-mini-card__slots"
        aria-hidden={capacity <= 0 ? true : undefined}
      >
        {Array.from({ length: visibleSlots }, (_, index) => (
          <span key={index} className="structure-group-mini-card__slot" />
        ))}
        {overflow > 0 ? (
          <span className="structure-group-mini-card__overflow ds-num">
            {t('structure.groupMiniSchematicOverflow', { count: overflow })}
          </span>
        ) : null}
      </div>
    </article>
  );
}

import { useTranslation } from 'react-i18next';
import { placeChromeForDestinationSlotKey } from '../../../model/structure/draw/structurePlaceLabel';
import type {
  StageSchematic,
  StructureBlockedInboundReason,
} from '../../../types';
import { blockedInboundReasonText } from './blockedInboundCopy';

/** Why an expected team cannot take its place, with a link to that place when it can be corrected. */
export function InboundTeamReasons({
  reasons,
  destinationStageId,
  schematic,
  onViewPlace,
}: {
  reasons: readonly StructureBlockedInboundReason[];
  destinationStageId: string;
  schematic: StageSchematic | null | undefined;
  onViewPlace?: (slotKey: string) => void;
}) {
  const { t } = useTranslation('structure');
  return reasons.map((reason) => {
    const slotKey = reason.slotKey;
    const place = slotKey
      ? placeChromeForDestinationSlotKey(schematic, slotKey)
      : null;
    const text = blockedInboundReasonText(t, reason, destinationStageId, place);
    const linked = slotKey && onViewPlace && reason.correction !== 'None';
    return (
      <p
        key={`${reason.code}-${slotKey}-${reason.groupId}-${reason.occupantEntryId}`}
        className="structure-inbound-source__reason"
      >
        {linked && !text.endsWith('.') ? `${text}.` : text}
        {linked ? (
          <>
            {' '}
            <button
              type="button"
              className="ds-text-link structure-inbound-source__link"
              aria-label={t('composition.qualifiers.viewPlaceNamed', {
                place: place ?? slotKey,
              })}
              onClick={() => onViewPlace(slotKey)}
            >
              {t('composition.qualifiers.viewPlace')}
            </button>
          </>
        ) : null}
      </p>
    );
  });
}

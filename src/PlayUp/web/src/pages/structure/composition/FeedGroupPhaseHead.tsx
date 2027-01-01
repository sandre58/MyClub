import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { ViewIcon } from '../../../playup-ui/icons/contentIcons';
import type { FeedGroup } from '../../../model/structure/composition/structurePhaseFeeds';

export function FeedGroupPhaseHead({
  group,
  onViewPhase,
  renderGroupAction,
  state,
}: {
  group: FeedGroup;
  onViewPhase?: (peerId: string) => void;
  renderGroupAction?: (group: FeedGroup) => ReactNode;
  /** Right-aligned state of the phase; its details wrap under the line. */
  state?: ReactNode;
}) {
  const { t } = useTranslation('structure');

  const title = (
    <h4 className="structure-feed-group__phase-title">{group.peerName}</h4>
  );
  const trail = (
    <div className="structure-feed-group__phase-trail">
      {renderGroupAction ? (
        <div className="structure-feed-group__phase-actions">
          {renderGroupAction(group)}
        </div>
      ) : null}
      {onViewPhase ? (
        <button
          type="button"
          className="ds-text-link ds-text-link--icon"
          data-view-phase=""
          aria-label={t('composition.qualifiers.viewPhase')}
          onClick={() => onViewPhase(group.peerId)}
        >
          <ViewIcon size="sm" aria-hidden="true" />
        </button>
      ) : null}
    </div>
  );

  if (state == null) {
    return (
      <div className="structure-feed-group__phase-head">
        {title}
        {trail}
      </div>
    );
  }
  return (
    <div className="structure-feed-group__phase-head structure-inbound-source">
      <div className="structure-inbound-source__phase">
        {title}
        {trail}
      </div>
      {state}
    </div>
  );
}

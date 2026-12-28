import type { ReactNode } from 'react';
import { Button } from '@myclub/design-system';
import { ChevronDownIcon } from '../../../playup-ui/icons/shellIcons';
import { TrashIcon } from '../../../playup-ui/icons/contentIcons';

type StructureIntentExpandableRowProps = {
  isExpanded: boolean;
  onToggle: () => void;
  scopeIcon: ReactNode;
  whoRow: ReactNode;
  where?: ReactNode;
  whereMissing?: boolean;
  missingDestinationTile?: boolean;
  trashLabel: string;
  trashDisabled: boolean;
  onRemove: () => void;
  expandedPanel?: ReactNode;
};

export function StructureIntentExpandableRow({
  isExpanded,
  onToggle,
  scopeIcon,
  whoRow,
  where,
  whereMissing = false,
  missingDestinationTile = false,
  trashLabel,
  trashDisabled,
  onRemove,
  expandedPanel,
}: StructureIntentExpandableRowProps) {
  return (
    <div
      className={[
        'structure-intent-editor__tile',
        'ds-selectable-tile',
        missingDestinationTile
          ? 'structure-intent-editor__tile--missing-dest'
          : null,
      ]
        .filter(Boolean)
        .join(' ')}
      data-selected={isExpanded ? 'true' : 'false'}
    >
      <div className="structure-intent-editor__hit">
        <button
          type="button"
          className="structure-intent-editor__row"
          onClick={onToggle}
          aria-expanded={isExpanded}
        >
          <span
            className="structure-intent-editor__scope-icon"
            aria-hidden="true"
          >
            {scopeIcon}
          </span>
          <span className="structure-intent-editor__copy">
            <span className="structure-intent-editor__who-row">{whoRow}</span>
            {where ? (
              <span
                className={[
                  'structure-intent-editor__where',
                  whereMissing
                    ? 'structure-intent-editor__where--missing'
                    : null,
                ]
                  .filter(Boolean)
                  .join(' ')}
              >
                {where}
              </span>
            ) : null}
          </span>
          <span
            className={[
              'structure-intent-editor__chevron',
              isExpanded ? 'structure-intent-editor__chevron--open' : null,
            ]
              .filter(Boolean)
              .join(' ')}
            aria-hidden="true"
          >
            <ChevronDownIcon size="sm" />
          </span>
        </button>
        <Button
          variant="ghost"
          className="ds-btn--destructive structure-intent-editor__trash"
          iconOnly
          aria-label={trashLabel}
          disabled={trashDisabled}
          onClick={(event) => {
            event.stopPropagation();
            onRemove();
          }}
          icon={<TrashIcon size="sm" />}
        />
      </div>

      {isExpanded && expandedPanel != null ? (
        <div className="structure-intent-editor__panel">{expandedPanel}</div>
      ) : null}
    </div>
  );
}

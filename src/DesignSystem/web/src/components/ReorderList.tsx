import {
  useRef,
  useState,
  type DragEvent,
  type KeyboardEvent,
  type ReactNode,
} from 'react';
import {
  ChevronDownIcon,
  ChevronUpIcon,
  CloseIcon,
  GripIcon,
} from '../icons/coreIcons';
import { useDesignSystemLabels } from '../labels';
import { Tooltip } from './Tooltip';

export type ReorderListProps<T> = {
  items: T[];
  getKey: (item: T) => string;
  onReorder: (next: T[]) => void;
  onRemove?: (item: T, index: number) => void;
  /** When false, row cannot be dragged or keyboard-moved (e.g. pinned Points). */
  canDrag?: (item: T, index: number) => boolean;
  /** When false, hide remove control for that row. */
  canRemove?: (item: T, index: number) => boolean;
  /**
   * Lowest index a movable item may occupy (default 0).
   * Use 1 to keep a pinned head slot (e.g. Points always #1).
   */
  minMoveIndex?: number;
  /** When true, rows are not focusable and drag/remove are inert. */
  disabled?: boolean;
  renderContent: (item: T, index: number) => ReactNode;
  removeLabel?: string;
  dragLabel?: string;
  moveUpLabel?: string;
  moveDownLabel?: string;
  'aria-label'?: string;
};

function moveItem<T>(list: T[], from: number, to: number): T[] {
  if (
    from === to ||
    from < 0 ||
    to < 0 ||
    from >= list.length ||
    to >= list.length
  ) {
    return list;
  }
  const next = [...list];
  const [item] = next.splice(from, 1);
  next.splice(to, 0, item);
  return next;
}

/**
 * Ordered list with move controls + remove. HTML5 DnD on the row (no extra lib).
 * Keyboard: Alt+ArrowUp / Alt+ArrowDown on the row.
 */
export function ReorderList<T>({
  items,
  getKey,
  onReorder,
  onRemove,
  canDrag = () => true,
  canRemove = () => true,
  minMoveIndex = 0,
  disabled = false,
  renderContent,
  removeLabel,
  dragLabel,
  moveUpLabel,
  moveDownLabel,
  'aria-label': ariaLabel,
}: ReorderListProps<T>) {
  const dsLabels = useDesignSystemLabels();
  const resolvedRemoveLabel = removeLabel ?? dsLabels.remove;
  const resolvedDragLabel = dragLabel ?? dsLabels.reorder;
  const resolvedMoveUpLabel = moveUpLabel ?? dsLabels.moveUp;
  const resolvedMoveDownLabel = moveDownLabel ?? dsLabels.moveDown;

  const dragFrom = useRef<number | null>(null);
  const [dropIndex, setDropIndex] = useState<number | null>(null);
  const [moveAnnouncement, setMoveAnnouncement] = useState('');

  function isDraggable(item: T, index: number): boolean {
    return !disabled && canDrag(item, index);
  }

  function isRemovable(item: T, index: number): boolean {
    return !disabled && onRemove != null && canRemove(item, index);
  }

  function clampTarget(index: number): number {
    return Math.max(minMoveIndex, Math.min(index, items.length - 1));
  }

  function announcePosition(newIndex: number) {
    setMoveAnnouncement(
      dsLabels.formatReorderMoved(newIndex + 1, items.length),
    );
  }

  function tryMove(from: number, rawTo: number) {
    if (!isDraggable(items[from], from)) {
      return;
    }
    const to = clampTarget(rawTo);
    if (to === from) {
      return;
    }
    onReorder(moveItem(items, from, to));
    announcePosition(to);
  }

  function handleDragStart(index: number, event: DragEvent) {
    const target = event.target;
    if (target instanceof Element && target.closest('button')) {
      event.preventDefault();
      return;
    }
    if (!isDraggable(items[index], index)) {
      event.preventDefault();
      return;
    }
    dragFrom.current = index;
    event.dataTransfer.effectAllowed = 'move';
    event.dataTransfer.setData('text/plain', String(index));
  }

  function handleDragOver(index: number, event: DragEvent) {
    event.preventDefault();
    event.dataTransfer.dropEffect = 'move';
    if (dropIndex !== index) {
      setDropIndex(index);
    }
  }

  function handleDrop(index: number, event: DragEvent) {
    event.preventDefault();
    const from = dragFrom.current;
    dragFrom.current = null;
    setDropIndex(null);
    if (from == null || disabled) {
      return;
    }
    tryMove(from, index);
  }

  function handleDragEnd() {
    dragFrom.current = null;
    setDropIndex(null);
  }

  function handleKeyDown(index: number, event: KeyboardEvent) {
    if (disabled || !event.altKey || !isDraggable(items[index], index)) {
      return;
    }
    if (event.key === 'ArrowUp') {
      event.preventDefault();
      tryMove(index, index - 1);
    } else if (event.key === 'ArrowDown') {
      event.preventDefault();
      tryMove(index, index + 1);
    }
  }

  function canMoveUp(index: number): boolean {
    return isDraggable(items[index], index) && index > minMoveIndex;
  }

  function canMoveDown(index: number): boolean {
    return isDraggable(items[index], index) && index < items.length - 1;
  }

  return (
    <>
      <ul
        className="ds-reorder"
        aria-label={ariaLabel}
        aria-disabled={disabled || undefined}
        {...(disabled ? { inert: true } : {})}
      >
        {items.map((item, index) => {
          const key = getKey(item);
          const draggable = isDraggable(item, index);
          const removable = isRemovable(item, index);
          return (
            <li
              key={key}
              className="ds-reorder__item"
              data-drop={dropIndex === index ? 'true' : 'false'}
              data-pinned={draggable ? 'false' : 'true'}
              draggable={draggable}
              onDragStart={(event) => handleDragStart(index, event)}
              onDragOver={(event) => handleDragOver(index, event)}
              onDrop={(event) => handleDrop(index, event)}
              onDragEnd={handleDragEnd}
              onKeyDown={(event) => handleKeyDown(index, event)}
              tabIndex={disabled ? -1 : 0}
            >
              {draggable ? (
                <MoveControls
                  moveUpLabel={resolvedMoveUpLabel}
                  moveDownLabel={resolvedMoveDownLabel}
                  canMoveUp={canMoveUp(index)}
                  canMoveDown={canMoveDown(index)}
                  onMoveUp={() => tryMove(index, index - 1)}
                  onMoveDown={() => tryMove(index, index + 1)}
                />
              ) : (
                <span
                  className="ds-reorder__handle"
                  aria-hidden="true"
                  data-disabled="true"
                  title={resolvedDragLabel}
                >
                  <GripIcon size="sm" />
                </span>
              )}
              <span className="ds-reorder__index" aria-hidden="true">
                {index + 1}
              </span>
              <div className="ds-reorder__content">
                {renderContent(item, index)}
              </div>
              {removable ? (
                <Tooltip content={resolvedRemoveLabel}>
                  <button
                    type="button"
                    className="ds-reorder__remove"
                    aria-label={resolvedRemoveLabel}
                    onClick={() => onRemove?.(item, index)}
                  >
                    <CloseIcon size="sm" aria-hidden="true" />
                  </button>
                </Tooltip>
              ) : null}
            </li>
          );
        })}
      </ul>
      <div
        className="ds-visually-hidden"
        role="status"
        aria-live="polite"
        aria-atomic="true"
      >
        {moveAnnouncement}
      </div>
    </>
  );
}

type MoveControlsProps = {
  moveUpLabel: string;
  moveDownLabel: string;
  canMoveUp: boolean;
  canMoveDown: boolean;
  onMoveUp: () => void;
  onMoveDown: () => void;
};

function MoveControls({
  moveUpLabel,
  moveDownLabel,
  canMoveUp,
  canMoveDown,
  onMoveUp,
  onMoveDown,
}: MoveControlsProps) {
  return (
    <div className="ds-reorder__move" data-disabled="false">
      <Tooltip content={moveUpLabel}>
        <button
          type="button"
          className="ds-reorder__move-btn"
          aria-label={moveUpLabel}
          aria-disabled={canMoveUp ? undefined : true}
          onClick={() => {
            if (canMoveUp) {
              onMoveUp();
            }
          }}
        >
          <ChevronUpIcon size="sm" aria-hidden="true" />
        </button>
      </Tooltip>
      <Tooltip content={moveDownLabel}>
        <button
          type="button"
          className="ds-reorder__move-btn"
          aria-label={moveDownLabel}
          aria-disabled={canMoveDown ? undefined : true}
          onClick={() => {
            if (canMoveDown) {
              onMoveDown();
            }
          }}
        >
          <ChevronDownIcon size="sm" aria-hidden="true" />
        </button>
      </Tooltip>
    </div>
  );
}

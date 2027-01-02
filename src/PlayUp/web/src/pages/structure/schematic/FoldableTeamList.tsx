import { useId, useState, type ReactNode } from 'react';
import type { PanelHeadDisclosure } from '@myclub/design-system';

/** Longer lists start folded, so that the schematic below stays reachable. */
const TEAM_LIST_FOLD_ABOVE = 8;

export function FoldableTeamList({
  count,
  openByDefault,
  className,
  wrapperClassName,
  renderHead,
  children,
}: {
  count: number;
  /** A row that needs an action must not start hidden. */
  openByDefault: boolean;
  className: string;
  wrapperClassName: string;
  /** Section head above the list; it carries the fold control of a long list. */
  renderHead?: (disclosure?: PanelHeadDisclosure) => ReactNode;
  children: ReactNode;
}) {
  const listId = useId();
  const [choice, setChoice] = useState<boolean | null>(null);
  const foldable = count > TEAM_LIST_FOLD_ABOVE;
  const open = !foldable || (choice ?? openByDefault);

  return (
    <>
      {renderHead?.(
        foldable
          ? {
              open,
              controlsId: listId,
              count,
              onToggle: () => setChoice(!open),
            }
          : undefined,
      )}
      <div className={wrapperClassName}>
        <ul id={listId} className={className} hidden={!open}>
          {children}
        </ul>
      </div>
    </>
  );
}

import { useId, useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Button } from '@myclub/design-system';

/** Longer lists start folded, so that the schematic below stays reachable. */
const TEAM_LIST_FOLD_ABOVE = 8;

export function FoldableTeamList({
  count,
  openByDefault,
  className,
  children,
}: {
  count: number;
  /** A row that needs an action must not start hidden. */
  openByDefault: boolean;
  className: string;
  children: ReactNode;
}) {
  const { t } = useTranslation('structure');
  const listId = useId();
  const [choice, setChoice] = useState<boolean | null>(null);
  const foldable = count > TEAM_LIST_FOLD_ABOVE;
  const open = !foldable || (choice ?? openByDefault);

  return (
    <>
      {foldable ? (
        <Button
          variant="ghost"
          size="sm"
          className="structure-entries__fold"
          aria-expanded={open}
          aria-controls={listId}
          onClick={() => setChoice(!open)}
        >
          {open ? t('entries.hideTeams') : t('entries.showTeams', { count })}
        </Button>
      ) : null}
      <ul id={listId} className={className} hidden={!open}>
        {children}
      </ul>
    </>
  );
}

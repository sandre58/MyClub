import type { SchematicCase } from '../../../types';

export type EditTarget =
  | 'qualification'
  | 'progression'
  | 'placement'
  | 'tirage-activate'
  | 'tirage-params'
  | 'confrontation'
  | 'matchs'
  | 'classement'
  | 'rebind-match'
  | 'rebind-standing'
  | null;

/** The dialog open on the phase fiche. Only one can be open at a time. */
export type PhaseDialog =
  | {
      kind: 'edit';
      target: NonNullable<EditTarget>;
      /**
       * Stage whose rules are edited, when not the selected one. Only the id is
       * kept, so the editor always reads the latest content of that stage.
       */
      sourceStageId: string | null;
    }
  | { kind: 'skeleton' }
  | { kind: 'draw' }
  | { kind: 'deactivate-draw' }
  | { kind: 'release' }
  | { kind: 'stale-redo' }
  | { kind: 'stale-release' }
  | { kind: 'compose'; focusSearch: boolean }
  | { kind: 'manual'; slotKey: string }
  | { kind: 'group'; place: SchematicCase | null; fixedGroupId: string | null };

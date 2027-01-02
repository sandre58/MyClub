import { useEffect, useRef, type Dispatch, type SetStateAction } from 'react';
import type { EditTarget, PhaseDialog } from './phaseDialog';
import { useSyncWhen } from '@myclub/design-system';
import type { StructureStageHubSummary } from '../../../types';
import { canAuthorStageDrawRules } from '../../../model/structure/draw/drawUi';
import type { StructureSectionId } from '../../../model/structure/structureHubSections';
import type { StructureFocusId } from '../../../model/structure/structureNavigation';

export type { EditTarget };

/** Applies the fiche deep-link props: opens the matching surface and scrolls to focus. */
export function useStructurePhaseDeepLink({
  stage,
  initialEdit,
  initialCompose,
  initialFocus,
  initialManual,
  initialDrawWorkflow,
  initialHighlightSlotKey,
  onInitialEditConsumed,
  openDialog,
  setManualPlacementMenuOpen,
}: {
  stage: StructureStageHubSummary | null;
  initialEdit?: StructureSectionId | null;
  initialCompose?: boolean;
  initialFocus?: StructureFocusId | null;
  initialManual?: boolean;
  initialDrawWorkflow?: boolean;
  initialHighlightSlotKey?: string | null;
  onInitialEditConsumed?: () => void;
  openDialog: (dialog: PhaseDialog) => void;
  setManualPlacementMenuOpen: Dispatch<SetStateAction<boolean>>;
}) {
  const initialNavigationKey = [
    stage?.stageId ?? '',
    initialEdit ?? '',
    initialCompose ? '1' : '0',
    initialManual ? '1' : '0',
    initialDrawWorkflow ? '1' : '0',
    stage?.hasDrawRules ? '1' : '0',
    stage?.status ?? '',
  ].join('|');

  useSyncWhen(Boolean(stage), initialNavigationKey, () => {
    if (!stage) {
      return;
    }
    if (initialManual) {
      setManualPlacementMenuOpen(true);
      onInitialEditConsumed?.();
      return;
    }
    if (initialDrawWorkflow && stage.hasDrawRules) {
      openDialog({ kind: 'draw' });
      onInitialEditConsumed?.();
      return;
    }
    if (initialCompose) {
      openDialog({ kind: 'compose', focusSearch: true });
      onInitialEditConsumed?.();
      return;
    }
    if (!initialEdit) {
      return;
    }
    const map: Partial<Record<StructureSectionId, EditTarget>> = {
      qualification: 'qualification',
      progression: 'progression',
      confrontation: 'confrontation',
      matchs: 'matchs',
      classement: 'classement',
      construction: null,
    };
    if (initialEdit === 'tirage') {
      const canAuthor = canAuthorStageDrawRules(
        stage.status,
        (stage.actions ?? []).includes('ReplaceDrawRules'),
      );
      if (canAuthor) {
        openDialog({
          kind: 'edit',
          target: stage.hasDrawRules ? 'tirage-params' : 'tirage-activate',
          sourceStageId: stage.stageId,
        });
      }
      onInitialEditConsumed?.();
      return;
    }
    const target = map[initialEdit];
    if (target) {
      openDialog({ kind: 'edit', target, sourceStageId: stage.stageId });
    } else if (initialEdit === 'construction') {
      if ((stage.actions ?? []).includes('RebuildStructure')) {
        openDialog({ kind: 'skeleton' });
      }
    }
    onInitialEditConsumed?.();
  });

  const onInitialEditConsumedRef = useRef(onInitialEditConsumed);
  useEffect(() => {
    onInitialEditConsumedRef.current = onInitialEditConsumed;
  });

  useEffect(() => {
    if (!stage || !initialFocus || initialHighlightSlotKey) {
      return;
    }
    const id = initialFocus;
    const frame = requestAnimationFrame(() => {
      const target = document.getElementById(id);
      target?.scrollIntoView({
        behavior: 'smooth',
        block: 'nearest',
      });
      if (id === 'composition-qualifiers' && target) {
        const control =
          target.querySelector<HTMLElement>('[data-inbound-apply]') ??
          target.querySelector<HTMLElement>('[data-view-phase]');
        control?.focus({ preventScroll: true });
      }
      if (
        !initialEdit &&
        !initialCompose &&
        !initialManual &&
        !initialDrawWorkflow &&
        !initialHighlightSlotKey
      ) {
        onInitialEditConsumedRef.current?.();
      }
    });
    return () => cancelAnimationFrame(frame);
  }, [
    stage,
    initialFocus,
    initialEdit,
    initialCompose,
    initialManual,
    initialDrawWorkflow,
    initialHighlightSlotKey,
  ]);
}

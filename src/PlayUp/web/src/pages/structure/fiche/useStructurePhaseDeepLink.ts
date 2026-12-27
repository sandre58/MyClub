import { useEffect, useRef, type Dispatch, type SetStateAction } from 'react';
import { useSyncWhen } from '@myclub/design-system';
import type { StructureStageHubSummary } from '../../../types';
import { canAuthorStageDrawRules } from '../../../model/structure/draw/drawUi';
import type { StructureSectionId } from '../../../model/structure/structureHubSections';
import type { StructureFocusId } from '../../../model/structure/structureNavigation';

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
  setEdit,
  setRulesEditStage,
  setSkeletonOpen,
  setDrawWorkflowOpen,
  setComposeOpen,
  setComposeFocusSearch,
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
  setEdit: Dispatch<SetStateAction<EditTarget>>;
  setRulesEditStage: Dispatch<SetStateAction<StructureStageHubSummary | null>>;
  setSkeletonOpen: Dispatch<SetStateAction<boolean>>;
  setDrawWorkflowOpen: Dispatch<SetStateAction<boolean>>;
  setComposeOpen: Dispatch<SetStateAction<boolean>>;
  setComposeFocusSearch: Dispatch<SetStateAction<boolean>>;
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
      setDrawWorkflowOpen(true);
      onInitialEditConsumed?.();
      return;
    }
    if (initialCompose) {
      setComposeFocusSearch(true);
      setComposeOpen(true);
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
        setRulesEditStage(stage);
        setEdit(stage.hasDrawRules ? 'tirage-params' : 'tirage-activate');
      }
      onInitialEditConsumed?.();
      return;
    }
    const target = map[initialEdit];
    if (target) {
      setRulesEditStage(stage);
      setEdit(target);
    } else if (initialEdit === 'construction') {
      if ((stage.actions ?? []).includes('RebuildStructure')) {
        setSkeletonOpen(true);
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
      document.getElementById(id)?.scrollIntoView({
        behavior: 'smooth',
        block: 'nearest',
      });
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

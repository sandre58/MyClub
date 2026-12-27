import { useMemo, type ReactElement } from 'react';
import { useTranslation } from 'react-i18next';
import { Alert } from '@myclub/design-system';
import { RandomIcon } from '../../../playup-ui/icons/contentIcons';
import type {
  StageBracketPair,
  StageDraw,
  StageGroupOverview,
  StageSlot,
} from '../../../types';
import {
  buildCupDrawDisplayFromDto,
  getDrawUiProjection,
  projectSlotDrawResult,
  resolveDrawDetailGuidance,
  type CupDrawCellLabels,
} from '../../../model/structure/draw/drawUi';
import { DrawSlotConfrontationGrid } from './DrawSlotConfrontationGrid';
import { GroupsSchematicView } from '../schematic/GroupsSchematicView';
import { groupsSchematicFromDrawDraft } from '../../../model/structure/schematic/groupsSchematic';
import { EmptyState } from '../../../ui';
import { drawStageGroups } from '../../../model/structure/draw/drawGroupStages';

export function DrawExecutionView({
  draw,
  readOnly,
  omitResultAriaLabel = false,
  slots,
  groups,
  hubGroupCapacities,
  bracketPairs,
}: {
  draw: StageDraw;
  readOnly: boolean;
  omitResultAriaLabel?: boolean;
  slots: StageSlot[];
  groups: StageGroupOverview[];
  hubGroupCapacities: number[] | null;
  bracketPairs: StageBracketPair[];
}): ReactElement {
  const { t } = useTranslation('draw');
  const { t: tCommon } = useTranslation('common');
  const { t: tStructure } = useTranslation('structure');
  const ui = getDrawUiProjection(draw, slots);
  const guidance = readOnly ? null : resolveDrawDetailGuidance(ui);
  const showPhrase =
    guidance?.kind === 'phrase' && guidance.messageKey !== 'draftResolved';
  const groupModel = useMemo(() => {
    if (draw.kind !== 'Group' || (draw.groupPlacements?.length ?? 0) === 0) {
      return [];
    }
    return groupsSchematicFromDrawDraft({
      placements: draw.groupPlacements ?? [],
      stageGroups: drawStageGroups(
        groups,
        hubGroupCapacities,
        draw.groupPlacements,
      ),
      unknownEntry: tCommon('unknownEntry'),
      unknownGroup: t('unknownGroup'),
      groupLabel: (name) => tStructure('place.group', { name }),
    });
  }, [draw, groups, hubGroupCapacities, t, tCommon, tStructure]);

  const cellLabels: CupDrawCellLabels = {
    unknownEntry: tCommon('unknownEntry'),
    alreadyPlaced: t('alreadyPlaced'),
    freePlace: t('freePlace'),
    reserved: t('reserved'),
    withdrawn: t('withdrawn'),
    outsideDraw: t('outsideDraw'),
    originManualHint: t('originManualHint'),
  };
  // Cells are the cup read model. projectSlotDrawResult stays for payloads
  // that only carry resolution placements (no slotDisplayCells).
  const slotResult =
    draw.kind !== 'Slot'
      ? { confrontations: [], unpaired: [] }
      : draw.slotDisplayCells && draw.slotDisplayCells.length > 0
        ? buildCupDrawDisplayFromDto(
            draw.slotDisplayCells,
            bracketPairs,
            cellLabels,
          )
        : draw.slotPlacements.length > 0
          ? projectSlotDrawResult(
              draw.slotPlacements,
              bracketPairs,
              tCommon('unknownEntry'),
            )
          : { confrontations: [], unpaired: [] };
  const hasGroups = ui.showResults && groupModel.length > 0;
  const hasSlots =
    ui.showResults &&
    (slotResult.confrontations.length > 0 || slotResult.unpaired.length > 0);
  const showResults = hasGroups || hasSlots;
  const showEmptyResult = !showResults && guidance?.kind !== 'alert';

  return (
    <div className="structure-draw-execution">
      <div className="structure-draw-view">
        {showPhrase ? (
          <p className="structure-draw-detail__phrase" role="status">
            {t(guidance.messageKey)}
          </p>
        ) : null}
        {guidance?.kind === 'alert' ? (
          <Alert tone={guidance.tone} role="status">
            {guidance.bodyMessageKey ? (
              <>
                <p className="ds-body">
                  <strong>{t(guidance.messageKey)}</strong>
                </p>
                <p className="ds-body">{t(guidance.bodyMessageKey)}</p>
              </>
            ) : (
              t(guidance.messageKey)
            )}
          </Alert>
        ) : null}
        {showEmptyResult ? (
          <EmptyState
            variant="idle"
            icon={<RandomIcon size="lg" />}
            title={t('noResultTitle')}
          >
            {t('noResultBody')}
          </EmptyState>
        ) : null}
        {hasGroups ? (
          <div className="structure-schematic-viewport">
            <GroupsSchematicView
              groups={groupModel}
              ariaLabel={omitResultAriaLabel ? undefined : t('result')}
              ghostLabel={t('ghostPlace')}
              placedLabels={{
                alreadyPlaced: t('alreadyPlaced'),
                originManualHint: t('originManualHint'),
              }}
            />
          </div>
        ) : null}
        {hasSlots ? (
          <DrawSlotConfrontationGrid
            rows={slotResult.confrontations}
            unpaired={slotResult.unpaired}
            ariaLabel={omitResultAriaLabel ? undefined : t('result')}
            unpairedLabel={t('placements')}
          />
        ) : null}
      </div>
    </div>
  );
}

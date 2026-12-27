import type { Dispatch, SetStateAction } from 'react';
import { type ReactElement } from 'react';
import { useTranslation } from 'react-i18next';
import { Alert } from '@myclub/design-system';
import { Status } from '@myclub/design-system';
import { SelectableTile } from '@myclub/design-system';
import { ChevronDownIcon } from '../../../playup-ui/icons/shellIcons';
import { ToastToneIcon } from '@myclub/design-system';
import type {
  StageBracketPair,
  StageDraw,
  StageGroupOverview,
  StageSlot,
} from '../../../types';
import { drawExecutionNumber } from '../../../model/structure/draw/drawUi';
import {
  drawActionsOf,
  releaseDrawnTargetCount,
  releaseHoldForDraw,
} from '../../../model/structure/draw/drawActions';
import { DrawStatusBadge } from '../../../ui';
import type { TFunction } from 'i18next';
import { DrawExecutionView } from './DrawExecutionView';

function previousRunDetailId(prefix: string, drawId: string): string {
  return `${prefix}-detail-${drawId}`;
}

function cancelledDrawReleaseReason(
  executionNumber: number,
  activeDraw: StageDraw | null,
  releaseHold: 'publishedDraw' | 'attachedMatches' | null,
  tDraw: TFunction<'draw'>,
): string {
  if (releaseHold === 'publishedDraw') {
    return tDraw('releaseBlockedByPublishedDraw');
  }
  if (releaseHold === 'attachedMatches') {
    return tDraw('releaseBlockedAttachedMatches');
  }
  if (activeDraw != null) {
    return tDraw('releaseHeldByActive');
  }
  return tDraw('noActiveReleaseFirst', { n: executionNumber });
}

function CancelledDrawDetail({
  draw,
  executionNumber,
  activeDraw,
  aligned,
  releaseHold,
  slots,
  groups,
  hubGroupCapacities,
  bracketPairs,
}: {
  draw: StageDraw;
  executionNumber: number;
  activeDraw: StageDraw | null;
  aligned: number;
  releaseHold: 'publishedDraw' | 'attachedMatches' | null;
  slots: StageSlot[];
  groups: StageGroupOverview[];
  hubGroupCapacities: number[] | null;
  bracketPairs: StageBracketPair[];
}): ReactElement {
  const { t: tDraw } = useTranslation('draw');

  return (
    <div className="structure-draw-previous__body">
      {aligned > 0 ? (
        <Alert tone="info" role="status">
          <p className="ds-body">
            {cancelledDrawReleaseReason(
              executionNumber,
              activeDraw,
              releaseHold,
              tDraw,
            )}
          </p>
        </Alert>
      ) : null}
      <DrawExecutionView
        draw={draw}
        readOnly
        omitResultAriaLabel={Boolean(activeDraw)}
        slots={slots}
        groups={groups}
        hubGroupCapacities={hubGroupCapacities}
        bracketPairs={bracketPairs}
      />
    </div>
  );
}

export function StructureDrawPreviousRuns({
  cancelledDraws,
  drawList,
  activeDraw,
  expandedDrawId,
  setExpandedDrawId,
  runsDomId,
  slots,
  overviewGroups,
  hubGroupCapacities,
  bracketPairs,
}: {
  cancelledDraws: StageDraw[];
  drawList: StageDraw[];
  activeDraw: StageDraw | null;
  expandedDrawId: string | null;
  setExpandedDrawId: Dispatch<SetStateAction<string | null>>;
  runsDomId: string;
  slots: StageSlot[];
  overviewGroups: StageGroupOverview[];
  hubGroupCapacities: number[] | null;
  bracketPairs: StageBracketPair[];
}): ReactElement {
  const { t: tDraw } = useTranslation('draw');
  const previousRunsSectionId = `${runsDomId}-previous-runs`;

  function alignedCountFor(draw: StageDraw): number {
    return drawActionsOf(draw).release.releasableCount;
  }

  return (
    <section
      className="structure-draw-previous"
      id={previousRunsSectionId}
      aria-labelledby={`${previousRunsSectionId}-title`}
    >
      <h4
        className="structure-draw-previous__heading"
        id={`${previousRunsSectionId}-title`}
      >
        {tDraw('previousRunsTitle', { count: cancelledDraws.length })}
      </h4>
      <ul className="structure-draw-previous__list">
        {cancelledDraws.map((draw) => {
          const expanded = draw.id === expandedDrawId;
          const aligned = alignedCountFor(draw);
          const total = releaseDrawnTargetCount(draw);
          const panelId = previousRunDetailId(runsDomId, draw.id);
          const executionNumber = drawExecutionNumber(drawList, draw.id);
          return (
            <li key={draw.id} className="structure-draw-previous__item">
              <SelectableTile
                as="div"
                selected={expanded}
                className="structure-draw-previous__tile"
              >
                <h5 className="structure-draw-previous__header">
                  <button
                    type="button"
                    className="ds-selectable-tile__trigger structure-draw-previous__trigger"
                    data-draw-run-trigger={draw.id}
                    aria-expanded={expanded}
                    aria-controls={expanded ? panelId : undefined}
                    onClick={() =>
                      setExpandedDrawId((current) =>
                        current === draw.id ? null : draw.id,
                      )
                    }
                  >
                    <span className="structure-draw-previous__lead">
                      <span className="structure-draw-previous__title">
                        {tDraw('executionTitle', {
                          n: executionNumber,
                        })}
                      </span>
                      <span className="structure-draw-previous__meta">
                        {total > 0 && aligned === 0 ? (
                          <Status
                            density="compact"
                            tone="success"
                            variant="outline"
                            shape="pill"
                          >
                            <span className="ds-status-inline">
                              <span
                                className="ds-status-inline__icon"
                                aria-hidden="true"
                              >
                                <ToastToneIcon tone="success" size="sm" />
                              </span>
                              {tDraw('runMetaReleased')}
                            </span>
                          </Status>
                        ) : null}
                        {aligned > 0 ? (
                          <Status
                            density="compact"
                            tone="neutral"
                            variant="outline"
                            shape="pill"
                          >
                            {tDraw('runMetaUnreleased', {
                              aligned,
                              total,
                            })}
                          </Status>
                        ) : null}
                        <DrawStatusBadge
                          status="Cancelled"
                          density="compact"
                          variant="outline"
                        />
                      </span>
                    </span>
                    <span
                      className="ds-selectable-tile__chevron"
                      aria-hidden="true"
                    >
                      <ChevronDownIcon size="sm" />
                    </span>
                  </button>
                </h5>
                {expanded ? (
                  <div id={panelId} className="structure-draw-previous__panel">
                    <CancelledDrawDetail
                      draw={draw}
                      executionNumber={executionNumber}
                      activeDraw={activeDraw}
                      aligned={aligned}
                      releaseHold={releaseHoldForDraw(draw)}
                      slots={slots}
                      groups={overviewGroups}
                      hubGroupCapacities={hubGroupCapacities}
                      bracketPairs={bracketPairs}
                    />
                  </div>
                ) : null}
              </SelectableTile>
            </li>
          );
        })}
      </ul>
    </section>
  );
}

import { useMemo } from 'react';
import type { DynamicTranslate } from '../../../i18n/dynamicTranslate';
import type {
  SchematicCase,
  SchematicConnection,
  SchematicFeedWire,
  StageSchematic,
} from '../../../types';
import type { ManualPlacementStage } from '../../../model/structure/draw/manualPlacementUi';
import { TrophyIcon } from '../../../playup-ui/icons/contentIcons';
import { isSchematicPlacePlaceable } from '../../../model/structure/schematic/schematicPlaceable';
import {
  cupColumnYsWithHeaderOffset,
  type CupLayoutMetrics,
  type SchematicCupDensity,
} from '../../../model/structure/schematic/cupSchematicCupMetrics';
import {
  buildOrthoFeedWirePath,
  cupPairJunctionX,
  cupPairOrdinalAnchorX,
  cupPairOrdinalFontTier,
  cupSchematicPairOrdinalShortLabel,
  cupPairWireExitEndX,
  cupPairExitWireLength,
  cupSlotWireStartX,
  cupTerminalWireEndX,
  resolveFeedWireSourceAnchor,
  resolveFeedWireSourceColumn,
  resolveFeedWireTargetAnchor,
  CUP_SLOT_WIRE_INSET,
} from '../../../model/structure/schematic/cupSchematicFeedWireGeometry';
import {
  buildThirdPlaceLayout,
  measureThirdPlaceBlockHeight,
} from '../../../model/structure/schematic/cupSchematicThirdPlace';
import {
  competitiveRoundCountFromSchematic,
  displayCupRoundLabel,
} from '../../../model/structure/schematic/cupRoundDisplayLabel';
import type { StructureResolutionOccupantIndex } from '../../../model/structure/resolution/structureResolutionOccupants';
import {
  connectionForLeaves,
  cupChampionPairTerminal,
  labelFromConnection,
  resolvePairOrdinalState,
  type CupPairOrdinalState,
  type CupPairProductionState,
  type PairLabel,
} from '../../../model/structure/schematic/cupSchematicColumns';
import { SlotBox } from './SchematicSlotBox';

type CupMetrics = CupLayoutMetrics;

function PairOrdinalText({
  label,
  x,
  y,
  textAnchor = 'start',
  productionState,
  density,
  wireStartX,
  junctionX,
}: {
  label: PairLabel;
  x: number;
  y: number;
  textAnchor?: 'start' | 'middle' | 'end';
  productionState?: CupPairOrdinalState;
  density: SchematicCupDensity;
  wireStartX: number;
  junctionX: number;
}) {
  const shortLabel = cupSchematicPairOrdinalShortLabel(label.pairKey);
  const fontTier = cupPairOrdinalFontTier(
    density,
    shortLabel,
    junctionX,
    wireStartX,
  );
  return (
    <text
      x={x}
      y={y}
      textAnchor={textAnchor}
      dominantBaseline="middle"
      className={[
        'schematic-cup__pair-ordinal',
        fontTier === 'compactTight'
          ? 'schematic-cup__pair-ordinal--compact-tight'
          : '',
      ]
        .filter(Boolean)
        .join(' ')}
      data-production-state={productionState}
      aria-label={label.pairKey}
    >
      <title>{label.pairKey}</title>
      {shortLabel}
    </text>
  );
}

export function CupMultiRoundSchematic({
  columns,
  columnRoundOrders,
  entryRoundOrder,
  connections,
  feedWires,
  thirdPlaceCases,
  competitiveRoundCount,
  schematic,
  t,
  terminal,
  density,
  metrics: m,
  cupPairProductionStates,
  resolutionIndex,
  onPlaceActivate,
  manualPlacementStages,
}: {
  columns: (SchematicCase | null)[][];
  columnRoundOrders: number[];
  entryRoundOrder: number;
  connections: SchematicConnection[];
  feedWires: readonly SchematicFeedWire[];
  thirdPlaceCases: SchematicCase[] | null;
  competitiveRoundCount: number;
  schematic: StageSchematic;
  t: DynamicTranslate;
  terminal: boolean;
  density: SchematicCupDensity;
  metrics: CupMetrics;
  cupPairProductionStates?: Readonly<Record<string, CupPairProductionState>>;
  resolutionIndex?: StructureResolutionOccupantIndex | null;
  onPlaceActivate?: (place: SchematicCase) => void;
  manualPlacementStages?: readonly ManualPlacementStage[];
}) {
  const shapedRoundCount =
    competitiveRoundCountFromSchematic(schematic) ?? competitiveRoundCount;
  const showRoundHeaders = shapedRoundCount > 1;
  const headerOffset = showRoundHeaders ? m.roundHeaderH : 0;

  const columnLabels = useMemo(() => {
    if (!showRoundHeaders) {
      return [];
    }
    return columnRoundOrders.map((roundOrder, col) => {
      const sample = columns[col]?.find((c) => c != null);
      return displayCupRoundLabel(
        {
          competitiveRoundCount: shapedRoundCount,
          cupTreeRoundNumber: roundOrder + 1,
          storedRoundName: sample?.formPosition.roundName,
        },
        t,
      );
    });
  }, [columnRoundOrders, columns, shapedRoundCount, showRoundHeaders, t]);

  const columnYs = useMemo(
    () => cupColumnYsWithHeaderOffset(columns, m, showRoundHeaders),
    [columns, m, showRoundHeaders],
  );
  const leafCount = columns[0]?.length ?? 0;
  if (leafCount < 1 || (leafCount > 1 && leafCount % 2 !== 0)) {
    return (
      <div
        className="regulation-schematic regulation-schematic--cup"
        aria-label={t('regulation:schematic.bracket')}
      />
    );
  }

  const roundCount = competitiveRoundCount;
  const pairCount = Math.max(1, Math.ceil(leafCount / 2));
  const pairSpan = 2 * m.slotH + m.pairGap;
  const mainBracketHeight =
    leafCount === 1
      ? m.slotH
      : pairCount * pairSpan + (pairCount - 1) * m.groupGap;
  const thirdPlaceExtra =
    thirdPlaceCases && thirdPlaceCases.length > 0
      ? measureThirdPlaceBlockHeight(m)
      : 0;
  const height = headerOffset + mainBracketHeight + thirdPlaceExtra;
  const showTrophy = cupChampionPairTerminal(columns, terminal);
  const finalColIndex = columns.length - 1;
  const thirdPlaceLayout =
    thirdPlaceCases && thirdPlaceCases.length > 0
      ? buildThirdPlaceLayout(
          thirdPlaceCases,
          finalColIndex,
          headerOffset + mainBracketHeight,
          m,
        )
      : null;
  const thirdPlaceConn = connections.find(
    (c) =>
      c.slotAKey?.startsWith('PF-') ||
      c.slotBKey?.startsWith('PF-') ||
      c.pairKey?.startsWith('PF-'),
  );

  const connectionsByRound = new Map<number, SchematicConnection[]>();
  for (const conn of connections) {
    const list = connectionsByRound.get(conn.roundOrder) ?? [];
    list.push(conn);
    connectionsByRound.set(conn.roundOrder, list);
  }

  const lastCol = columns.length - 1;
  const lastYs = columnYs[lastCol] ?? [];
  const lastWireEndX = cupTerminalWireEndX(lastCol, m);
  const trophySize = 20;
  const trophyLeft = lastWireEndX + 6;
  const trophyTop =
    lastYs.length >= 2
      ? (lastYs[0]! + lastYs[lastYs.length - 1]!) / 2 - trophySize / 2
      : height / 2 - trophySize / 2;
  const width = lastWireEndX + (showTrophy ? trophySize + 12 : 0);

  const bracketAriaLabel =
    showRoundHeaders && columnLabels.length > 0
      ? t('regulation:schematic.bracketRoundNames', {
          names: columnLabels.join(', '),
        })
      : t('regulation:schematic.bracketRounds', {
          rounds: roundCount,
        });

  const thirdPlaceHeaderLabel = displayCupRoundLabel(
    {
      competitiveRoundCount: shapedRoundCount,
      cupTreeRoundNumber: 0,
    },
    t,
  );

  return (
    <div
      className="regulation-schematic regulation-schematic--cup"
      aria-label={bracketAriaLabel}
    >
      <div
        className={`schematic-cup schematic-cup--multi schematic-cup--${density}`}
        data-cup-density={density}
        style={{ height, width }}
      >
        {columns.map((colCases, col) => {
          const ys = columnYs[col] ?? [];
          const left = col * (m.slotColW + m.colGap);
          return (
            <div
              key={`col-${col}`}
              className="schematic-cup__round"
              style={{ left, width: m.slotColW, height }}
            >
              {showRoundHeaders && columnLabels[col] ? (
                <p
                  className="schematic-cup__round-header"
                  title={columnLabels[col]}
                  aria-label={columnLabels[col]}
                >
                  {columnLabels[col]}
                </p>
              ) : null}
              {colCases.map((c, i) => {
                const y = ys[i];
                if (y == null) {
                  return null;
                }
                return (
                  <SlotBox
                    key={`c-${col}-${i}`}
                    c={c}
                    t={t}
                    ghost={!c}
                    density={density}
                    onActivate={
                      onPlaceActivate && c && isSchematicPlacePlaceable(c)
                        ? onPlaceActivate
                        : undefined
                    }
                    resolutionIndex={resolutionIndex}
                    manualPlacementStages={manualPlacementStages}
                    cupEntryRoundOrder={entryRoundOrder}
                    formatKind="Cup"
                    style={{
                      position: 'absolute',
                      top: y - m.slotH / 2,
                      left: 0,
                      right: 0,
                      height: m.slotH,
                      minHeight: 0,
                      marginBottom: 0,
                    }}
                  />
                );
              })}
            </div>
          );
        })}

        {thirdPlaceLayout ? (
          <>
            <p
              className={
                showRoundHeaders
                  ? 'schematic-cup__round-header schematic-cup__round-header--third-place'
                  : 'schematic-cup__third-place-label'
              }
              style={{
                left: thirdPlaceLayout.left,
                top: showRoundHeaders
                  ? thirdPlaceLayout.blockTop - m.roundHeaderH
                  : thirdPlaceLayout.blockTop - 22,
                width: thirdPlaceLayout.width,
              }}
              title={thirdPlaceHeaderLabel}
              aria-label={thirdPlaceHeaderLabel}
            >
              {thirdPlaceHeaderLabel}
            </p>
            {thirdPlaceLayout.cases.map((c, i) => {
              const y = thirdPlaceLayout.ys[i];
              if (y == null) {
                return null;
              }
              return (
                <SlotBox
                  key={`pf-${c.formPosition.slotKey ?? i}`}
                  c={c}
                  t={t}
                  ghost={false}
                  density={density}
                  resolutionIndex={resolutionIndex}
                  manualPlacementStages={manualPlacementStages}
                  cupEntryRoundOrder={entryRoundOrder}
                  formatKind="Cup"
                  style={{
                    position: 'absolute',
                    top: y - m.slotH / 2,
                    left: thirdPlaceLayout.left,
                    width: m.slotColW,
                    height: m.slotH,
                    minHeight: 0,
                    marginBottom: 0,
                  }}
                />
              );
            })}
          </>
        ) : null}

        <svg
          className="schematic-cup__wires schematic-cup__wires--overlay"
          width={width}
          height={height}
          viewBox={`0 0 ${width} ${height}`}
          aria-hidden="true"
        >
          {feedWires
            .filter((wire) => wire.outcome !== 'Loser')
            .map((wire) => {
              const target = resolveFeedWireTargetAnchor(
                columns,
                columnYs,
                wire.targetSlotKey,
                m,
                thirdPlaceLayout,
              );
              const source = resolveFeedWireSourceAnchor(
                connections,
                columns,
                columnYs,
                wire.sourcePairKey,
                m,
              );
              const sourceCol = resolveFeedWireSourceColumn(
                connections,
                columns,
                wire.sourcePairKey,
              );
              if (!target || !source || sourceCol == null) {
                return null;
              }
              const sourceYs = columnYs[sourceCol] ?? [];
              const sourceTerminalTrophy =
                sourceCol === lastCol && showTrophy && sourceYs.length === 2;
              const junctionX = cupPairJunctionX(
                sourceCol,
                lastCol,
                m,
                sourceTerminalTrophy,
              );
              return (
                <path
                  key={`${wire.sourcePairKey}-${wire.targetSlotKey}-${wire.outcome}`}
                  d={buildOrthoFeedWirePath(source, target, junctionX)}
                  className="schematic-cup__feed-wire"
                  data-feed-outcome={wire.outcome}
                  aria-hidden="true"
                />
              );
            })}
          {columns.map((colCases, col) => {
            const ys = columnYs[col] ?? [];
            const xWire = cupSlotWireStartX(col, m);
            const roundOrder = columnRoundOrders[col] ?? col;
            const roundConns =
              connectionsByRound.get(roundOrder) ??
              connectionsByRound.get(col) ??
              [];
            const isLastCol = col === lastCol;
            const terminalSinglePair =
              isLastCol && showTrophy && ys.length === 2;
            const xMid = cupPairJunctionX(col, lastCol, m, terminalSinglePair);
            return (
              <g key={`wire-col-${col}`}>
                {Array.from({ length: ys.length / 2 }, (_, pair) => {
                  const caseA = colCases[pair * 2] ?? null;
                  const caseB = colCases[pair * 2 + 1] ?? null;
                  const conn = connectionForLeaves(roundConns, caseA, caseB);
                  if (!conn) {
                    return null;
                  }
                  const y1 = ys[pair * 2]!;
                  const y2 = ys[pair * 2 + 1]!;
                  const mid = (y1 + y2) / 2;
                  const label = labelFromConnection(conn);
                  const exitEndX = cupPairWireExitEndX(
                    col,
                    lastCol,
                    m,
                    terminalSinglePair,
                  );
                  const outgoingSegment = ` M ${xMid} ${mid} H ${exitEndX}`;
                  return (
                    <g key={`w-${col}-${pair}`}>
                      <path
                        d={`M ${xWire} ${y1} H ${xMid} M ${xWire} ${y2} H ${xMid} M ${xMid} ${y1} V ${y2}${outgoingSegment}`}
                        className="schematic-cup__wire-line"
                      />
                      {label ? (
                        <PairOrdinalText
                          label={label}
                          x={cupPairOrdinalAnchorX(xMid)}
                          y={mid}
                          textAnchor="end"
                          density={density}
                          wireStartX={xWire}
                          junctionX={xMid}
                          productionState={resolvePairOrdinalState(
                            conn,
                            label,
                            cupPairProductionStates,
                          )}
                        />
                      ) : null}
                    </g>
                  );
                })}
              </g>
            );
          })}
          {thirdPlaceLayout && thirdPlaceConn ? (
            <g key="wire-third-place">
              {(() => {
                const ys = thirdPlaceLayout.ys;
                const pfColumnLeft = thirdPlaceLayout.left;
                const xWire = pfColumnLeft + m.slotColW + CUP_SLOT_WIRE_INSET;
                const exitEndX =
                  pfColumnLeft + m.slotColW + m.colGap - CUP_SLOT_WIRE_INSET;
                const xMid = exitEndX - cupPairExitWireLength(m);
                const y1 = ys[0]!;
                const y2 = ys[1]!;
                const mid = (y1 + y2) / 2;
                const label = labelFromConnection(thirdPlaceConn);
                return (
                  <>
                    <path
                      d={`M ${xWire} ${y1} H ${xMid} M ${xWire} ${y2} H ${xMid} M ${xMid} ${y1} V ${y2} M ${xMid} ${mid} H ${exitEndX}`}
                      className="schematic-cup__wire-line"
                    />
                    {label ? (
                      <PairOrdinalText
                        label={label}
                        x={cupPairOrdinalAnchorX(xMid)}
                        y={mid}
                        textAnchor="end"
                        density={density}
                        wireStartX={xWire}
                        junctionX={xMid}
                        productionState={resolvePairOrdinalState(
                          thirdPlaceConn,
                          label,
                          cupPairProductionStates,
                        )}
                      />
                    ) : null}
                  </>
                );
              })()}
            </g>
          ) : null}
        </svg>

        {showTrophy ? (
          <span
            className="schematic-cup__trophy schematic-cup__trophy--absolute"
            style={{
              left: trophyLeft,
              top: trophyTop,
              width: trophySize,
              height: trophySize,
            }}
            aria-hidden="true"
          >
            <TrophyIcon size="md" strokeWidth={1.75} />
          </span>
        ) : null}
      </div>
    </div>
  );
}

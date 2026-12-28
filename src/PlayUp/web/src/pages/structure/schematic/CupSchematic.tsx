import { useLayoutEffect, useRef, useState } from 'react';
import type { DynamicTranslate } from '../../../i18n/dynamicTranslate';
import type { SchematicCase, StageSchematic } from '../../../types';
import type { ManualPlacementStage } from '../../../model/structure/draw/manualPlacementUi';
import {
  cupMetrics,
  measureCupMultiSize,
  type SchematicCupDensity,
} from '../../../model/structure/schematic/cupSchematicCupMetrics';
import { peelThirdPlaceColumn } from '../../../model/structure/schematic/cupSchematicThirdPlace';
import { competitiveRoundCountFromSchematic } from '../../../model/structure/schematic/cupRoundDisplayLabel';
import type { StructureResolutionOccupantIndex } from '../../../model/structure/resolution/structureResolutionOccupants';
import {
  buildSingleColumnFromSchematic,
  cupChampionPairTerminal,
  partitionCupRoundCases,
  partitionShapedCupColumns,
  resolveCupRoundCount,
  type CupPairProductionState,
} from '../../../model/structure/schematic/cupSchematicColumns';
import { CupMultiRoundSchematic } from './CupMultiRoundSchematic';

/* -- Cup: HTML slot columns + SVG bracket wires, shared pixel geometry. -- */

const CUP_MIN_FIT_SCALE = 0.72;

export function CupSchematic({
  schematic,
  t,
  terminal,
  competitiveRoundHint,
  cupPairProductionStates,
  resolutionIndex,
  onPlaceActivate,
  manualPlacementStages,
}: {
  schematic: StageSchematic;
  t: DynamicTranslate;
  terminal: boolean;
  competitiveRoundHint?: number | null;
  cupPairProductionStates?: Readonly<Record<string, CupPairProductionState>>;
  resolutionIndex?: StructureResolutionOccupantIndex | null;
  onPlaceActivate?: (place: SchematicCase) => void;
  manualPlacementStages?: readonly ManualPlacementStage[];
}) {
  const roundCount = resolveCupRoundCount(
    schematic.cupShape?.roundCount,
    schematic.cupRoundCount,
    competitiveRoundHint,
    schematic.connections,
    schematic.cases.length,
  );

  const shapedPartition = schematic.cupShape
    ? partitionShapedCupColumns(schematic.cases)
    : null;
  const peeled = shapedPartition ? peelThirdPlaceColumn(shapedPartition) : null;
  const shapedColumns = peeled?.columns ?? shapedPartition;
  const thirdPlaceCases = peeled?.thirdPlaceCases ?? null;
  const partitioned =
    shapedColumns ?? partitionCupRoundCases(schematic.cases, roundCount);
  const fallbackColumns = buildSingleColumnFromSchematic(schematic);
  const multiColumns = partitioned ?? fallbackColumns;
  const columnRoundOrders = shapedColumns
    ? shapedColumns.map((col) => col[0]?.formPosition.roundOrder ?? 0)
    : (multiColumns?.map(
        (col, index) => col[0]?.formPosition.roundOrder ?? index,
      ) ?? []);
  const entryRoundOrder =
    columnRoundOrders.length > 0 ? Math.min(...columnRoundOrders) : 0;
  const multiRoundCount = multiColumns?.length ?? 0;
  const multiLeafCount = multiColumns?.[0]?.length ?? 0;
  const championPairTerminal = cupChampionPairTerminal(multiColumns, terminal);
  const shapedRoundCount =
    competitiveRoundCountFromSchematic(schematic) ?? multiRoundCount;
  const includeRoundHeaders = shapedRoundCount > 1;
  const [density, setDensity] = useState<SchematicCupDensity>('full');
  const [scale, setScale] = useState(1);
  const [scroll, setScroll] = useState(false);
  const viewportRef = useRef<HTMLDivElement>(null);

  const metrics = cupMetrics(density);
  const hasThirdPlaceBlock =
    thirdPlaceCases != null && thirdPlaceCases.length > 0;
  const naturalSize = multiColumns
    ? measureCupMultiSize(
        multiRoundCount,
        multiLeafCount,
        metrics,
        championPairTerminal,
        hasThirdPlaceBlock,
        includeRoundHeaders,
      )
    : { width: metrics.slotColW, height: metrics.slotH };

  useLayoutEffect(() => {
    const el = viewportRef.current;
    if (!el) return;

    const apply = () => {
      const avail = el.clientWidth;
      // jsdom / first paint: no real width yet — keep full density.
      if (avail < 48) {
        setDensity((prev) => (prev === 'full' ? prev : 'full'));
        setScale((prev) => (prev === 1 ? prev : 1));
        setScroll((prev) => (prev ? false : prev));
        return;
      }
      const sizes: SchematicCupDensity[] = ['full', 'crest', 'compact'];
      for (const d of sizes) {
        const m = cupMetrics(d);
        const size = multiColumns
          ? measureCupMultiSize(
              multiRoundCount,
              multiLeafCount,
              m,
              championPairTerminal,
              hasThirdPlaceBlock,
              includeRoundHeaders,
            )
          : { width: m.slotColW, height: m.slotH };
        if (size.width <= avail + 1) {
          setDensity((prev) => (prev === d ? prev : d));
          setScale((prev) => (prev === 1 ? prev : 1));
          setScroll((prev) => (prev ? false : prev));
          return;
        }
      }

      const compact = cupMetrics('compact');
      const compactSize = multiColumns
        ? measureCupMultiSize(
            multiRoundCount,
            multiLeafCount,
            compact,
            championPairTerminal,
            hasThirdPlaceBlock,
            includeRoundHeaders,
          )
        : { width: compact.slotColW, height: compact.slotH };
      const raw = avail / compactSize.width;
      setDensity((prev) => (prev === 'compact' ? prev : 'compact'));
      if (raw >= CUP_MIN_FIT_SCALE) {
        const nextScale = Math.min(1, raw);
        setScale((prev) => (prev === nextScale ? prev : nextScale));
        setScroll((prev) => (prev ? false : prev));
      } else {
        setScale((prev) =>
          prev === CUP_MIN_FIT_SCALE ? prev : CUP_MIN_FIT_SCALE,
        );
        setScroll((prev) => (prev ? prev : true));
      }
    };

    apply();
    if (typeof ResizeObserver === 'undefined') {
      return;
    }
    const ro = new ResizeObserver(apply);
    ro.observe(el);
    return () => ro.disconnect();
  }, [
    multiColumns,
    multiRoundCount,
    multiLeafCount,
    hasThirdPlaceBlock,
    schematic.cases.length,
    championPairTerminal,
    includeRoundHeaders,
  ]);

  const body = multiColumns ? (
    <CupMultiRoundSchematic
      columns={multiColumns}
      columnRoundOrders={columnRoundOrders}
      entryRoundOrder={entryRoundOrder}
      connections={schematic.connections}
      feedWires={schematic.feedWires ?? []}
      thirdPlaceCases={thirdPlaceCases}
      competitiveRoundCount={Math.max(roundCount, multiRoundCount)}
      schematic={schematic}
      t={t}
      terminal={terminal}
      density={density}
      metrics={metrics}
      cupPairProductionStates={cupPairProductionStates}
      resolutionIndex={resolutionIndex}
      onPlaceActivate={onPlaceActivate}
      manualPlacementStages={manualPlacementStages}
    />
  ) : (
    <div
      className="regulation-schematic regulation-schematic--cup"
      aria-label={t('regulation:schematic.bracket')}
    />
  );

  const layoutWidth = naturalSize.width * scale;
  const layoutHeight = naturalSize.height * scale;

  return (
    <div
      ref={viewportRef}
      className={
        scroll
          ? 'schematic-cup-fit schematic-cup-fit--scroll'
          : 'schematic-cup-fit'
      }
      data-cup-density={density}
    >
      <div
        className="schematic-cup-fit__scale"
        style={{
          width: layoutWidth,
          height: layoutHeight,
        }}
      >
        <div
          className="schematic-cup-fit__inner"
          style={{
            width: naturalSize.width,
            height: naturalSize.height,
            transform: scale !== 1 ? `scale(${scale})` : undefined,
            transformOrigin: 'top left',
          }}
        >
          {body}
        </div>
      </div>
    </div>
  );
}

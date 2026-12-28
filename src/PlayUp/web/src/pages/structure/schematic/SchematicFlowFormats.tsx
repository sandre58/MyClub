import type { DynamicTranslate } from '../../../i18n/dynamicTranslate';
import type { SchematicCase, StageSchematic } from '../../../types';
import type { ManualPlacementStage } from '../../../model/structure/draw/manualPlacementUi';
import { groupSeatCounter } from '../../../model/structure/draw/manualGroupPlacementUi';
import { GroupsSchematicView } from './GroupsSchematicView';
import { groupsSchematicFromStageSchematic } from '../../../model/structure/schematic/groupsSchematic';
import type { SwissCurrentRoundPairs } from '../../../model/structure/schematic/swissCurrentRoundPairs';
import { swissEntryRoundLayout } from '../../../model/structure/schematic/swissEntryRoundLayout';
import type { StructureResolutionOccupantIndex } from '../../../model/structure/resolution/structureResolutionOccupants';
import type { CupPairProductionState } from '../../../model/structure/schematic/cupSchematicColumns';
import { SlotBox } from './SchematicSlotBox';

export function GroupsSchematic({
  schematic,
  t,
  resolutionIndex,
  onActivate,
  groupActions = [],
}: {
  schematic: StageSchematic;
  t: DynamicTranslate;
  resolutionIndex?: StructureResolutionOccupantIndex | null;
  onActivate?: (place: SchematicCase) => void;
  groupActions?: readonly string[];
}) {
  const { groups, casesByGroupId } = groupsSchematicFromStageSchematic(
    schematic,
    (name) => t('structure:place.group', { name }),
  );

  return (
    <GroupsSchematicView
      groups={groups}
      ariaLabel={t('regulation:schematic.groups', { count: groups.length })}
      seatSummary={(group) => {
        const cases = casesByGroupId.get(group.id) ?? [];
        const { occupied, capacity } = groupSeatCounter(group, cases);
        const excess = cases.some((place) => place.excess);
        return t(
          excess
            ? 'structure:groupPlacement.counterExcess'
            : 'structure:groupPlacement.counter',
          { occupied, capacity },
        );
      }}
      renderSeat={(group, seat) => {
        const place = casesByGroupId.get(group.id)?.[seat];
        if (!place) {
          return undefined;
        }
        return (
          <SlotBox
            c={place}
            t={t}
            resolutionIndex={resolutionIndex}
            onActivate={onActivate}
            groupActions={groupActions}
            formatKind="Groups"
          />
        );
      }}
    />
  );
}

/**
 * Championship = participant pool (same as Swiss on ranks): index is roster
 * order only, not standing — do not render 1…N as league ranks.
 */
export function ChampionshipSchematic({
  schematic,
  t,
  resolutionIndex,
}: {
  schematic: StageSchematic;
  t: DynamicTranslate;
  resolutionIndex?: StructureResolutionOccupantIndex | null;
}) {
  const rows = [...schematic.cases].sort(
    (a, b) => (a.formPosition.index ?? 0) - (b.formPosition.index ?? 0),
  );
  // Cases = ExpectedFormParticipants bag projected into N cells (no alimentation zone).
  return (
    <div
      className="regulation-schematic regulation-schematic--championship"
      aria-label={t('regulation:schematic.championship', {
        teams: rows.length,
      })}
    >
      <div className="regulation-schematic__league">
        {rows.map((c, i) => (
          <SlotBox
            key={c.formPosition.index ?? i}
            c={c}
            t={t}
            style={{ width: '100%' }}
            resolutionIndex={resolutionIndex}
            formatKind="Championship"
          />
        ))}
      </div>
    </div>
  );
}

/**
 * Swiss ≠ Championship: places are a participant pool (no structural ranks)
 * and the planned round count K is the format's structural signature.
 */
export function SwissSchematic({
  schematic,
  t,
  resolutionIndex,
  currentRoundPairs,
  cupPairProductionStates: _cupPairProductionStates,
  onPlaceActivate,
  manualPlacementStages,
}: {
  schematic: StageSchematic;
  t: DynamicTranslate;
  resolutionIndex?: StructureResolutionOccupantIndex | null;
  currentRoundPairs?: SwissCurrentRoundPairs | null;
  cupPairProductionStates?: Readonly<Record<string, CupPairProductionState>>;
  onPlaceActivate?: (place: SchematicCase) => void;
  manualPlacementStages?: readonly ManualPlacementStage[];
}) {
  const rounds = schematic.swissRoundCount ?? null;
  const pairLayout =
    currentRoundPairs != null && currentRoundPairs.pairs.length > 0
      ? currentRoundPairs
      : null;
  const entryLayout =
    pairLayout == null
      ? swissEntryRoundLayout(schematic.cases, schematic.connections)
      : null;

  const renderEntryPairsView = (
    pairs: ReadonlyArray<readonly [SchematicCase, SchematicCase]>,
    exempt: SchematicCase | null,
    ariaLabel: string,
  ) => {
    const pairCasesByGroupId = new Map<
      string,
      readonly [SchematicCase, SchematicCase]
    >(pairs.map((pair, index) => [`pair-${index}`, pair]));
    const groups = [
      ...pairs.map((_, index) => ({
        id: `pair-${index}`,
        name: '',
        capacity: 2,
        entries: [],
      })),
      ...(exempt
        ? [
            {
              id: 'bye',
              name: t('structure:fiche.swissNextRoundPreview.bye'),
              capacity: 1,
              entries: [],
            },
          ]
        : []),
    ];

    return (
      <div
        className="regulation-schematic regulation-schematic--swiss regulation-schematic--swiss-pairs"
        aria-label={ariaLabel}
      >
        <GroupsSchematicView
          groups={groups}
          layout="pairs"
          renderSeat={(group, seat) => {
            if (group.id === 'bye') {
              return seat === 0 && exempt ? (
                <SlotBox
                  c={exempt}
                  t={t}
                  resolutionIndex={resolutionIndex}
                  onActivate={onPlaceActivate}
                  manualPlacementStages={manualPlacementStages}
                  formatKind="Swiss"
                />
              ) : undefined;
            }
            const pair = pairCasesByGroupId.get(group.id);
            const place = pair?.[seat];
            return place ? (
              <SlotBox
                c={place}
                t={t}
                resolutionIndex={resolutionIndex}
                onActivate={onPlaceActivate}
                manualPlacementStages={manualPlacementStages}
                formatKind="Swiss"
              />
            ) : undefined;
          }}
        />
      </div>
    );
  };

  if (pairLayout) {
    const { currentRoundNumber, pairs, bye } = pairLayout;

    const ariaLabel =
      rounds != null
        ? t('regulation:schematic.swissCurrentRound', {
            round: currentRoundNumber,
            rounds,
          })
        : t('regulation:schematic.swissCurrentRoundGeneric', {
            round: currentRoundNumber,
          });

    return renderEntryPairsView(pairs, bye ?? null, ariaLabel);
  }

  if (entryLayout != null && entryLayout.pairs.length > 0) {
    const entryAria =
      rounds != null
        ? t('regulation:schematic.swissEntryRound', { rounds })
        : t('regulation:schematic.swissEntryRoundGeneric');
    return renderEntryPairsView(
      entryLayout.pairs,
      entryLayout.exempt,
      entryAria,
    );
  }

  // Legacy roster bag when slots are not yet projected.
  return (
    <div
      className="regulation-schematic regulation-schematic--swiss"
      aria-label={
        rounds
          ? t('regulation:schematic.swiss', { rounds })
          : t('regulation:schematic.swissGeneric')
      }
    >
      <div className="regulation-schematic__swiss-places">
        {schematic.cases.map((c, i) => (
          <SlotBox
            key={c.formPosition.index ?? i}
            c={c}
            t={t}
            resolutionIndex={resolutionIndex}
            onActivate={onPlaceActivate}
            manualPlacementStages={manualPlacementStages}
            formatKind="Swiss"
          />
        ))}
      </div>
    </div>
  );
}

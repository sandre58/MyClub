import type { CSSProperties, ReactElement, ReactNode } from 'react';
import { useId, useLayoutEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import type {
  SchematicCase,
  SchematicConnection,
  SchematicFeedOrigin,
  SchematicFeedWire,
  SelectionMode,
  StageSchematic,
} from '../../../types';
import type { ManualPlacementStage } from '../draw/manualPlacementUi';
import { TeamCrest } from '../../../design-system/TeamCrest';
import { Tooltip } from '../../../design-system/components/Tooltip';
import {
  ArrowRightIcon,
  DrawPendingIcon,
  PersonIcon,
  TrophyIcon,
  WithdrawIcon,
} from '../../../design-system/icons/contentIcons';
import { placeChromeLabel } from '../draw/structurePlaceLabel';
import { resolveManualPlaceMode } from '../draw/manualPlacementUi';
import {
  groupSeatCounter,
  resolveGroupSeatInteraction,
} from '../draw/manualGroupPlacementUi';
import '../phase-schematic.css';

import { buildCupColumnYsForColumns } from './cupSchematicColumnGeometry';
import {
  buildThirdPlaceLayout,
  measureThirdPlaceBlockHeight,
  peelThirdPlaceColumn,
  resolveThirdPlaceSlotCenter,
  type CupThirdPlaceLayout,
} from './cupSchematicThirdPlace';
import { GroupsSchematicView } from './GroupsSchematicView';
import { groupsSchematicFromStageSchematic } from './groupsSchematic';
import { useStructureCascadeReplace } from '../resolution/structureCascadeReplaceContext';
import { useStructureResolutionRelease } from '../resolution/structureResolutionReleaseContext';
import { StructureResolutionFreshnessBadge } from '../resolution/StructureResolutionFreshnessBadge';
import {
  lookupSchematicCaseResolutionOccupant,
  type StructureResolutionOccupantIndex,
} from '../resolution/structureResolutionOccupants';
import { buildSchematicCaseTooltipModel } from './phaseSchematicTooltip';

type Translate = (key: string, opts?: Record<string, unknown>) => string;
type SchematicDensity = 'full' | 'crest' | 'compact';

type PairLabel = {
  pairKey: string;
  matchNumber?: number;
};

/** Overlay from Structure materialize read (Cup only). */
export type CupPairProductionState = 'eligible' | 'incomplete';

/** Wire ordinal styling — materialized from schematic connection overlay. */
export type CupPairOrdinalState = CupPairProductionState | 'materialized';

function nextPowerOfTwo(n: number): number {
  let p = 1;
  while (p < n) p *= 2;
  return Math.max(p, 2);
}

function isSchematicCaseWithdrawn(c?: SchematicCase | null): boolean {
  return c?.entry?.status === 'Withdrawn';
}

/**
 * Phase form schematic driven by StageSchematic DTO.
 * One shared slot design (SlotBox) across formats; only the layout is format-driven.
 * `terminal` = the phase has no outgoing progression (trophy allowed on Cup).
 */
export function PhaseSchematic({
  schematic,
  terminal = false,
  /**
   * Competitive cup rounds when schematic.cupShape is absent (legacy hint).
   * Ignored when schematic.cupShape.roundCount is set.
   */
  cupRoundCount,
  cupPairProductionStates,
  /** Server resolution freshness for schematic places. */
  resolutionIndex,
  /** Cup manual placement — click a place to open the shared dialog. */
  onPlaceActivate,
  /** Groups manual placement — click a place or remove seat. */
  onGroupPlaceActivate,
  /** Server stage actions. Groups clicks require AssignEntryToGroup / ClearEntryFromGroup. */
  groupActions,
  placesPerGroup,
  manualPlacementStages,
}: {
  schematic: StageSchematic;
  terminal?: boolean;
  cupRoundCount?: number | null;
  cupPairProductionStates?: Readonly<Record<string, CupPairProductionState>>;
  resolutionIndex?: StructureResolutionOccupantIndex | null;
  onPlaceActivate?: (place: SchematicCase) => void;
  onGroupPlaceActivate?: (place: SchematicCase) => void;
  groupActions?: readonly string[];
  placesPerGroup?: number | null;
  manualPlacementStages?: readonly ManualPlacementStage[];
}): ReactElement {
  const { t } = useTranslation(['regulation', 'structure']);
  const format = schematic.formatKind;

  if (format === 'Groups') {
    return (
      <GroupsSchematic
        schematic={schematic}
        t={t}
        resolutionIndex={resolutionIndex}
        onActivate={onGroupPlaceActivate}
        groupActions={groupActions}
        placesPerGroup={placesPerGroup}
      />
    );
  }

  if (format === 'Cup') {
    return (
      <CupSchematic
        schematic={schematic}
        t={t}
        terminal={terminal}
        competitiveRoundHint={
          schematic.cupShape?.roundCount ?? cupRoundCount ?? null
        }
        cupPairProductionStates={cupPairProductionStates}
        resolutionIndex={resolutionIndex}
        onPlaceActivate={onPlaceActivate}
        manualPlacementStages={manualPlacementStages}
      />
    );
  }

  if (format === 'Championship') {
    return (
      <ChampionshipSchematic
        schematic={schematic}
        t={t}
        resolutionIndex={resolutionIndex}
      />
    );
  }

  if (format === 'Swiss') {
    return (
      <SwissSchematic
        schematic={schematic}
        t={t}
        resolutionIndex={resolutionIndex}
      />
    );
  }

  return (
    <div
      className="regulation-schematic"
      aria-label={t('regulation:schematic.championship', { teams: 0 })}
    />
  );
}

function SchematicSlotWithdrawnMarker({ label }: { label: string }) {
  return (
    <Tooltip content={label}>
      <span
        className="schematic-slot__withdrawn-marker"
        role="img"
        aria-label={label}
      >
        <WithdrawIcon size="sm" aria-hidden="true" />
      </span>
    </Tooltip>
  );
}

/** Shared slot design: slot-key chrome and primary content; team only when there is no feed. */
function SlotBox({
  c,
  t,
  ghost,
  density = 'full',
  style,
  onActivate,
  resolutionIndex,
  groupActions = [],
  manualPlacementStages,
}: {
  c?: SchematicCase | null;
  t: Translate;
  ghost?: boolean;
  density?: SchematicDensity;
  style?: CSSProperties;
  onActivate?: (place: SchematicCase) => void;
  resolutionIndex?: StructureResolutionOccupantIndex | null;
  groupActions?: readonly string[];
  manualPlacementStages?: readonly ManualPlacementStage[];
}) {
  const address = c ? placeChromeLabel(c.formPosition) : null;
  const { primary, secondary } = c
    ? structureCaseLabels(c, t)
    : { primary: null, secondary: null };
  const resolvedName =
    c?.assignment?.displayName?.trim() ||
    c?.assignment?.shortName?.trim() ||
    c?.entry?.displayName?.trim() ||
    null;
  const withdrawn = isSchematicCaseWithdrawn(c);
  // Solid chrome when the case shows a label (occupant or structural WhoFeeds).
  // Dashed `--empty` = blank cell only — not "no EntryId".
  const hasSurface = !!(primary || secondary);
  const groupInteraction =
    c?.formPosition.kind === 'GroupPlace'
      ? resolveGroupSeatInteraction(c, { actions: groupActions })
      : null;
  const canManualPlace =
    groupInteraction == null &&
    !!onActivate &&
    !!c &&
    !ghost &&
    resolveManualPlaceMode(c, manualPlacementStages) === 'editable';
  const groupInteractive =
    groupInteraction?.kind === 'place' || groupInteraction?.kind === 'edit';
  const interactive = canManualPlace || (!!onActivate && groupInteractive);
  const groupReason =
    groupInteraction && groupInteraction.kind !== 'none'
      ? t(`structure:groupPlacement.${groupInteraction.reasonKey}`)
      : null;
  const groupTipAddress =
    c?.formPosition.kind === 'GroupPlace'
      ? (() => {
          const name = c.formPosition.groupName?.trim();
          return name != null && name.length > 0
            ? t('structure:place.group', { name })
            : null;
        })()
      : null;
  const seatAddress = address ?? (c ? groupSeatAddress(c, t) : null);
  const groupManualTip =
    groupInteraction?.kind === 'place' || groupInteraction?.kind === 'edit';
  const tipCanManualPlace = canManualPlace || groupManualTip;
  const tipAction = groupInteraction?.kind === 'locked' ? groupReason : null;
  const groupAccessibleName =
    groupInteractive && groupReason
      ? seatAddress
        ? t('structure:groupPlacement.seatName', {
            address: seatAddress,
            reason: groupReason,
          })
        : groupReason
      : null;
  const lockDescriptionId = useId();
  const showLockReason =
    !ghost && groupInteraction?.kind === 'locked' && groupReason != null;
  const className = [
    'schematic-slot',
    `schematic-slot--${density}`,
    hasSurface ? '' : 'schematic-slot--empty',
    ghost ? 'schematic-slot--ghost' : '',
    interactive ? 'schematic-slot--interactive' : '',
    withdrawn && resolvedName ? 'schematic-slot--withdrawn' : '',
  ]
    .filter(Boolean)
    .join(' ');

  const constructionPathLabel =
    c?.feedOrigin?.kind === 'Qualification' ||
    c?.feedOrigin?.kind === 'Progression'
      ? feedOriginLabel(c.feedOrigin, t)
      : null;

  const tip =
    !ghost && c
      ? buildSchematicCaseTooltip({
          address: groupTipAddress ?? address,
          primary,
          resolvedName,
          constructionPathLabel,
          feed: c.feedOrigin,
          crest: c.assignment
            ? {
                logoMediaId: c.assignment.logoMediaId,
                primaryColor: c.assignment.primaryColor,
              }
            : null,
          canManualPlace: tipCanManualPlace,
          action: tipAction,
          entryWithdrawn: withdrawn,
          t,
        })
      : null;

  // Cup absolute hosts need the slot to fill the tip wrapper; flow formats
  // (Champ width:100%, Groups) must keep CSS min-height: 2rem.
  const cupAbsolute = style?.position === 'absolute';
  const fillStyle: CSSProperties | undefined = cupAbsolute
    ? { width: '100%', height: '100%', minHeight: 0 }
    : undefined;

  // Crest when case primary is the resolved participant (Draw, Direct).
  const showTeamCrest = !!resolvedName && !!primary && primary === resolvedName;
  const showSlotCrest = density === 'full' && showTeamCrest;
  const pendingConstructionLabel = !!(primary && !resolvedName);
  const primaryClassName = [
    'schematic-slot__primary',
    pendingConstructionLabel ? 'schematic-slot__primary--pending' : '',
    withdrawn ? 'schematic-slot__primary--withdrawn' : '',
  ]
    .filter(Boolean)
    .join(' ');
  const slotResolutionOccupant = lookupSchematicCaseResolutionOccupant(
    resolutionIndex,
    c?.formPosition ?? { kind: 'RosterPlace' },
    c?.assignment?.entryId ?? c?.entry?.entryId ?? null,
  );
  const cascade = useStructureCascadeReplace();
  const release = useStructureResolutionRelease();
  const withdrawnBadgeLabel = t('teams:withdrawnBadge');
  const showFullBody = density === 'full' && (primary || showSlotCrest);
  const freshnessBadge = slotResolutionOccupant ? (
    <span className="schematic-slot__freshness">
      <StructureResolutionFreshnessBadge
        occupant={slotResolutionOccupant}
        entryName={resolvedName}
        manualPlacementHint={canManualPlace}
        onReplace={cascade?.requestReplace}
        onRelease={release?.requestRelease}
      />
    </span>
  ) : null;
  const freshnessInNameRow =
    density === 'full' && !!primary && !!freshnessBadge;
  const slotInner = (
    <>
      {density === 'crest' && showTeamCrest ? (
        <TeamCrest
          name={resolvedName!}
          logoMediaId={c?.assignment?.logoMediaId}
          primaryColor={c?.assignment?.primaryColor}
          size="sm"
        />
      ) : null}
      {density === 'full' && address ? (
        <span className="schematic-slot__address">{address}</span>
      ) : null}
      {showFullBody || freshnessBadge ? (
        <span className="schematic-slot__body">
          {showFullBody && showSlotCrest ? (
            <TeamCrest
              name={resolvedName!}
              logoMediaId={c?.assignment?.logoMediaId}
              primaryColor={c?.assignment?.primaryColor}
              size="sm"
              className="schematic-slot__crest"
            />
          ) : null}
          {showFullBody ? (
            <span className="schematic-slot__copy">
              {primary ? (
                <span className="schematic-slot__name-row">
                  <span className={primaryClassName}>{primary}</span>
                  {withdrawn && resolvedName ? (
                    <SchematicSlotWithdrawnMarker label={withdrawnBadgeLabel} />
                  ) : null}
                  {freshnessInNameRow ? freshnessBadge : null}
                </span>
              ) : null}
              {secondary && secondary !== primary ? (
                <span className="schematic-slot__secondary">{secondary}</span>
              ) : null}
              {c?.excess ? (
                <span className="schematic-slot__secondary">
                  {t('structure:groupPlacement.excess')}
                </span>
              ) : null}
              {c?.outsideComposition ? (
                <span className="schematic-slot__secondary">
                  {t('structure:groupPlacement.outsideComposition')}
                </span>
              ) : null}
            </span>
          ) : null}
          {freshnessBadge && !freshnessInNameRow ? freshnessBadge : null}
        </span>
      ) : null}
    </>
  );

  const shellStyle: CSSProperties | undefined = interactive
    ? {
        ...((tip ? fillStyle : style) ?? {}),
        position:
          (tip ? fillStyle : style)?.position === 'absolute'
            ? 'absolute'
            : 'relative',
      }
    : tip
      ? fillStyle
      : style;
  const slotDataKey = c?.formPosition.slotKey?.trim();
  const slot = interactive ? (
    <div
      className={className}
      style={shellStyle}
      {...(slotDataKey ? { 'data-slot-key': slotDataKey } : {})}
    >
      <button
        type="button"
        className="schematic-slot__hit"
        aria-label={
          groupAccessibleName ?? address ?? c!.formPosition.slotKey ?? undefined
        }
        onClick={() => onActivate?.(c!)}
      />
      {slotInner}
    </div>
  ) : (
    <span
      className={className}
      style={shellStyle}
      aria-hidden={ghost || undefined}
      tabIndex={showLockReason ? 0 : undefined}
      aria-describedby={showLockReason ? lockDescriptionId : undefined}
      {...(slotDataKey ? { 'data-slot-key': slotDataKey } : {})}
    >
      {slotInner}
    </span>
  );
  const lockDescription = showLockReason ? (
    <span id={lockDescriptionId} className="ds-visually-hidden">
      {groupReason}
    </span>
  ) : null;

  if (!tip) {
    return (
      <>
        {slot}
        {lockDescription}
      </>
    );
  }

  // Geometry host OUTSIDE the DS Tooltip trigger — otherwise Cup absolute
  // top/height land on an inner node and slots collapse / drift vs wires.
  return (
    <span className="schematic-slot-tip" style={style}>
      <Tooltip
        content={tip}
        side="top"
        activation={interactive ? 'long-press' : 'auto'}
      >
        {slot}
      </Tooltip>
      {lockDescription}
    </span>
  );
}

/** Group seat address: group label and 1-based place index. */
function groupSeatAddress(place: SchematicCase, t: Translate): string | null {
  if (place.formPosition.kind !== 'GroupPlace') {
    return null;
  }
  const name = place.formPosition.groupName?.trim();
  const group =
    name != null && name.length > 0
      ? t('structure:place.group', { name })
      : null;
  const index =
    place.formPosition.index != null ? String(place.formPosition.index) : null;
  const address = [group, index].filter(Boolean).join(' · ');
  return address.length > 0 ? address : null;
}

/** Structured DS Tooltip body for a schematic case (all formats). */
function buildSchematicCaseTooltip(
  args: Parameters<typeof buildSchematicCaseTooltipModel>[0],
): ReactNode {
  const model = buildSchematicCaseTooltipModel(args);
  if (!model) return null;

  const OriginIcon =
    model.origin?.kind === 'draw'
      ? DrawPendingIcon
      : model.origin?.kind === 'affectation'
        ? PersonIcon
        : ArrowRightIcon;

  return (
    <div className="schematic-case-tip">
      {model.address ? (
        <p className="schematic-case-tip__address">{model.address}</p>
      ) : null}
      {model.subject ? (
        <div className="schematic-case-tip__subject">
          {model.subject.kind === 'team' ? (
            <TeamCrest
              name={model.subject.name}
              logoMediaId={model.subject.logoMediaId}
              primaryColor={model.subject.primaryColor}
              size="sm"
              className="schematic-case-tip__crest"
            />
          ) : null}
          <p
            className={
              model.subject.kind === 'label'
                ? 'schematic-case-tip__primary'
                : 'schematic-case-tip__subject-name'
            }
          >
            {model.subject.name}
          </p>
        </div>
      ) : null}
      {model.withdrawnTeamRow ? (
        <div className="schematic-case-tip__subject">
          <TeamCrest
            name={model.withdrawnTeamRow.name}
            logoMediaId={model.withdrawnTeamRow.logoMediaId}
            primaryColor={model.withdrawnTeamRow.primaryColor}
            size="sm"
            className="schematic-case-tip__crest"
          />
          <p className="schematic-case-tip__subject-name">
            {model.withdrawnTeamRow.name}
          </p>
        </div>
      ) : null}
      {model.withdrawnNotice ? (
        <p className="schematic-case-tip__withdrawn">
          <WithdrawIcon
            size="sm"
            className="schematic-case-tip__withdrawn-icon"
            aria-hidden
          />
          <span>{model.withdrawnNotice}</span>
        </p>
      ) : null}
      {model.resolvedTeam ? (
        <div className="schematic-case-tip__resolved">
          <TeamCrest
            name={model.resolvedTeam.name}
            logoMediaId={model.resolvedTeam.logoMediaId}
            primaryColor={model.resolvedTeam.primaryColor}
            size="sm"
            className="schematic-case-tip__crest"
          />
          <p className="schematic-case-tip__resolved-name">
            {model.resolvedTeam.name}
          </p>
        </div>
      ) : null}
      {model.origin ? (
        <>
          <div className="schematic-case-tip__rule" aria-hidden="true" />
          <p className="schematic-case-tip__origin">
            <OriginIcon
              size="sm"
              className="schematic-case-tip__origin-icon"
              aria-hidden
            />
            {model.origin.kind === 'from' && model.origin.lead ? (
              <span className="schematic-case-tip__origin-copy">
                <span className="schematic-case-tip__origin-lead">
                  {model.origin.lead}
                </span>{' '}
                <span className="schematic-case-tip__origin-emphasis">
                  {model.origin.text}
                </span>
              </span>
            ) : (
              <span className="schematic-case-tip__origin-copy">
                {model.origin.text}
              </span>
            )}
          </p>
        </>
      ) : null}
      {model.action ? (
        <>
          {model.subject || model.resolvedTeam || model.origin ? (
            <div className="schematic-case-tip__rule" aria-hidden="true" />
          ) : null}
          <p className="schematic-case-tip__action">{model.action}</p>
        </>
      ) : null}
    </div>
  );
}

function GroupsSchematic({
  schematic,
  t,
  resolutionIndex,
  onActivate,
  groupActions = [],
  placesPerGroup,
}: {
  schematic: StageSchematic;
  t: Translate;
  resolutionIndex?: StructureResolutionOccupantIndex | null;
  onActivate?: (place: SchematicCase) => void;
  groupActions?: readonly string[];
  placesPerGroup?: number | null;
}) {
  const { groups, casesByGroupId } = groupsSchematicFromStageSchematic(
    schematic,
    (name) => t('structure:place.group', { name }),
  );

  return (
    <GroupsSchematicView
      groups={groups}
      ariaLabel={t('regulation:schematic.groups', { count: groups.length })}
      seatSummary={
        placesPerGroup == null
          ? undefined
          : (group) => {
              const cases = casesByGroupId.get(group.id) ?? [];
              const { occupied, capacity } = groupSeatCounter(
                group,
                cases,
                placesPerGroup,
              );
              const excess = cases.some((place) => place.excess);
              return t(
                excess
                  ? 'structure:groupPlacement.counterExcess'
                  : 'structure:groupPlacement.counter',
                { occupied, capacity },
              );
            }
      }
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
function ChampionshipSchematic({
  schematic,
  t,
  resolutionIndex,
}: {
  schematic: StageSchematic;
  t: Translate;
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
function SwissSchematic({
  schematic,
  t,
  resolutionIndex,
}: {
  schematic: StageSchematic;
  t: Translate;
  resolutionIndex?: StructureResolutionOccupantIndex | null;
}) {
  const rounds = schematic.swissRoundCount ?? null;
  // Cases = ExpectedFormParticipants bag projected into N cells (no alimentation zone).
  return (
    <div
      className="regulation-schematic regulation-schematic--swiss"
      aria-label={
        rounds
          ? t('regulation:schematic.swiss', { rounds })
          : t('regulation:schematic.swissGeneric')
      }
    >
      <p className="regulation-schematic__swiss-caption">
        {rounds
          ? t('regulation:schematic.swiss', { rounds })
          : t('regulation:schematic.swissGeneric')}
      </p>
      <div className="regulation-schematic__swiss-places">
        {schematic.cases.map((c, i) => (
          <SlotBox
            key={c.formPosition.index ?? i}
            c={c}
            t={t}
            resolutionIndex={resolutionIndex}
          />
        ))}
      </div>
    </div>
  );
}

/* -- Cup: HTML slot columns + SVG bracket wires, shared pixel geometry. -- */

type CupMetrics = {
  slotH: number;
  pairGap: number;
  groupGap: number;
  colGap: number;
  slotColW: number;
};

function cupMetrics(density: SchematicDensity): CupMetrics {
  if (density === 'compact') {
    return { slotH: 28, pairGap: 4, groupGap: 10, colGap: 52, slotColW: 88 };
  }
  if (density === 'crest') {
    return { slotH: 34, pairGap: 5, groupGap: 12, colGap: 64, slotColW: 112 };
  }
  return { slotH: 48, pairGap: 6, groupGap: 16, colGap: 76, slotColW: 148 };
}

const CUP_MIN_FIT_SCALE = 0.72;

function CupSchematic({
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
  t: Translate;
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
  const multiColumns =
    shapedColumns ?? partitionCupRoundCases(schematic.cases, roundCount);
  const columnRoundOrders =
    shapedColumns?.map((col) => col[0]?.formPosition.roundOrder ?? 0) ?? [];
  const entryRoundOrder =
    columnRoundOrders.length > 0 ? Math.min(...columnRoundOrders) : 0;
  const isMulti = multiColumns != null;
  const multiRoundCount = multiColumns?.length ?? 0;
  const multiLeafCount = multiColumns?.[0]?.length ?? 0;
  const [density, setDensity] = useState<SchematicDensity>('full');
  const [scale, setScale] = useState(1);
  const [scroll, setScroll] = useState(false);
  const viewportRef = useRef<HTMLDivElement>(null);

  const metrics = cupMetrics(density);
  const hasThirdPlaceBlock =
    thirdPlaceCases != null && thirdPlaceCases.length > 0;
  const naturalSize = isMulti
    ? measureCupMultiSize(
        multiRoundCount,
        multiLeafCount,
        metrics,
        terminal,
        hasThirdPlaceBlock,
      )
    : measureCupSingleSize(
        nextPowerOfTwo(Math.max(schematic.cases.length, 2)),
        Math.max(roundCount, 1),
        metrics,
        terminal,
      );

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
      const leafFallback = nextPowerOfTwo(Math.max(schematic.cases.length, 2));
      const sizes: SchematicDensity[] = ['full', 'crest', 'compact'];
      for (const d of sizes) {
        const m = cupMetrics(d);
        const size = isMulti
          ? measureCupMultiSize(
              multiRoundCount,
              multiLeafCount,
              m,
              terminal,
              hasThirdPlaceBlock,
            )
          : measureCupSingleSize(
              leafFallback,
              Math.max(roundCount, 1),
              m,
              terminal,
            );
        if (size.width <= avail + 1) {
          setDensity((prev) => (prev === d ? prev : d));
          setScale((prev) => (prev === 1 ? prev : 1));
          setScroll((prev) => (prev ? false : prev));
          return;
        }
      }

      const compact = cupMetrics('compact');
      const compactSize = isMulti
        ? measureCupMultiSize(
            multiRoundCount,
            multiLeafCount,
            compact,
            terminal,
            hasThirdPlaceBlock,
          )
        : measureCupSingleSize(
            leafFallback,
            Math.max(roundCount, 1),
            compact,
            terminal,
          );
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
    isMulti,
    multiRoundCount,
    multiLeafCount,
    roundCount,
    hasThirdPlaceBlock,
    schematic.cases.length,
    terminal,
  ]);

  const body = multiColumns ? (
    <CupMultiRoundSchematic
      columns={multiColumns}
      columnRoundOrders={columnRoundOrders}
      entryRoundOrder={entryRoundOrder}
      connections={schematic.connections}
      feedWires={schematic.feedWires ?? []}
      thirdPlaceCases={thirdPlaceCases}
      competitiveRoundCount={roundCount}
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
    <CupSingleRoundSchematic
      schematic={schematic}
      t={t}
      terminal={terminal}
      wireRounds={roundCount}
      density={density}
      metrics={metrics}
      cupPairProductionStates={cupPairProductionStates}
      resolutionIndex={resolutionIndex}
      onPlaceActivate={onPlaceActivate}
      manualPlacementStages={manualPlacementStages}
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

function measureCupMultiSize(
  roundCount: number,
  leafCount: number,
  m: CupMetrics,
  terminal: boolean,
  withThirdPlaceBlock = false,
): { width: number; height: number } {
  const pairCount = Math.max(leafCount / 2, 1);
  const pairSpan = 2 * m.slotH + m.pairGap;
  const height =
    pairCount * pairSpan +
    (pairCount - 1) * m.groupGap +
    (withThirdPlaceBlock ? measureThirdPlaceBlockHeight(m) : 0);
  const lastWireEndX =
    (roundCount - 1) * (m.slotColW + m.colGap) + m.slotColW + m.colGap;
  const trophyW = terminal && leafCount >= 2 ? 20 + 12 : 0;
  return { width: lastWireEndX + trophyW, height };
}

function measureCupSingleSize(
  leafCount: number,
  wireRounds: number,
  m: CupMetrics,
  terminal: boolean,
): { width: number; height: number } {
  const pairCount = leafCount / 2;
  const pairSpan = 2 * m.slotH + m.pairGap;
  const height = pairCount * pairSpan + Math.max(0, pairCount - 1) * m.groupGap;
  const slotsW = m.slotColW;
  const wiresW = wireRounds * m.colGap + 12;
  const trophy = terminal && wireRounds >= Math.log2(leafCount) ? 36 : 0;
  return { width: slotsW + wiresW + trophy, height };
}

/**
 * Prefer authoritative round count (API / structure hub / fixtures).
 * Only infer from slot total when it matches a full multi-round tree
 * (14→3, 6→2) — never treat 8 first-round slots as 3 imaginary rounds.
 */
function resolveCupRoundCount(
  cupShapeRoundCount: number | null | undefined,
  cupRoundCount: number | null | undefined,
  roundHint: number | null | undefined,
  connections: SchematicConnection[],
  slotTotal: number,
): number {
  if (cupShapeRoundCount != null && cupShapeRoundCount >= 1) {
    return cupShapeRoundCount;
  }
  if (cupRoundCount != null && cupRoundCount >= 1) {
    return cupRoundCount;
  }
  if (roundHint != null && roundHint >= 1) {
    return roundHint;
  }
  const fromConnections = new Set(connections.map((c) => c.roundOrder)).size;
  if (fromConnections >= 1) {
    return fromConnections;
  }
  return inferFullTreeCupRoundCount(slotTotal) ?? 1;
}

/** Full KO tree only: n = 2^(R+1) − 2 ⇒ R = log2(n+2) − 1. */
function inferFullTreeCupRoundCount(slotTotal: number): number | null {
  if (slotTotal < 2) {
    return null;
  }
  const power = Math.log2(slotTotal + 2);
  if (Number.isInteger(power) && power >= 2) {
    return power - 1;
  }
  return null;
}

/**
 * Classic KO: R rounds ⇒ first round has 2^R slots, then half each round
 * (total slots = 2^(R+1) − 2 when every round has slots).
 * Returns null when the case count does not match that structure.
 */
function slotKeySort(a: SchematicCase, b: SchematicCase): number {
  const keyA = a.formPosition.slotKey ?? '';
  const keyB = b.formPosition.slotKey ?? '';
  return keyA.localeCompare(keyB, undefined, { numeric: true });
}

/** Group cases by schematic roundOrder (shaped cup trees). */
function partitionShapedCupColumns(
  cases: SchematicCase[],
): SchematicCase[][] | null {
  const byOrder = new Map<number, SchematicCase[]>();
  for (const c of cases) {
    const order = c.formPosition.roundOrder;
    if (order == null) {
      continue;
    }
    const list = byOrder.get(order) ?? [];
    list.push(c);
    byOrder.set(order, list);
  }
  const orders = [...byOrder.keys()].sort((a, b) => a - b);
  if (orders.length < 2) {
    return null;
  }
  return orders.map((order) => (byOrder.get(order) ?? []).sort(slotKeySort));
}

function partitionCupRoundCases(
  cases: SchematicCase[],
  roundCount: number,
): (SchematicCase | null)[][] | null {
  if (roundCount < 2 || cases.length === 0) {
    return null;
  }

  const firstRoundSlots = 2 ** roundCount;
  const allRoundsSlots = 2 * firstRoundSlots - 2;

  if (cases.length === allRoundsSlots) {
    const columns: (SchematicCase | null)[][] = [];
    let offset = 0;
    let size = firstRoundSlots;
    for (let r = 0; r < roundCount; r += 1) {
      columns.push(cases.slice(offset, offset + size));
      offset += size;
      size /= 2;
    }
    return columns;
  }

  if (cases.length === firstRoundSlots) {
    const columns: (SchematicCase | null)[][] = [cases];
    let size = firstRoundSlots / 2;
    for (let r = 1; r < roundCount; r += 1) {
      columns.push(Array.from({ length: size }, () => null));
      size /= 2;
    }
    return columns;
  }

  return null;
}

function resolveSlotCenter(
  columns: (SchematicCase | null)[][],
  columnYs: number[][],
  slotKey: string,
  m: CupMetrics,
  thirdPlaceLayout?: CupThirdPlaceLayout | null,
): { x: number; y: number } | null {
  const fromThird = thirdPlaceLayout
    ? resolveThirdPlaceSlotCenter(thirdPlaceLayout, slotKey, m)
    : null;
  if (fromThird) {
    return fromThird;
  }
  for (let col = 0; col < columns.length; col += 1) {
    const colCases = columns[col] ?? [];
    for (let i = 0; i < colCases.length; i += 1) {
      const place = colCases[i];
      if (place?.formPosition.slotKey === slotKey) {
        const y = columnYs[col]?.[i];
        if (y == null) {
          return null;
        }
        const x = col * (m.slotColW + m.colGap) + m.slotColW / 2;
        return { x, y };
      }
    }
  }
  return null;
}

function resolveFeedSourceCenter(
  connections: SchematicConnection[],
  columns: (SchematicCase | null)[][],
  columnYs: number[][],
  sourcePairKey: string,
  m: CupMetrics,
): { x: number; y: number } | null {
  const conn = connections.find((c) => c.pairKey === sourcePairKey);
  if (!conn) {
    return null;
  }
  const colIndex = columns.findIndex((colCases) =>
    colCases.some(
      (c) =>
        c?.formPosition.slotKey === conn.slotAKey ||
        c?.formPosition.slotKey === conn.slotBKey,
    ),
  );
  if (colIndex < 0) {
    return null;
  }
  const colCases = columns[colIndex] ?? [];
  const ys = columnYs[colIndex] ?? [];
  const indexA = colCases.findIndex(
    (c) => c?.formPosition.slotKey === conn.slotAKey,
  );
  const indexB = colCases.findIndex(
    (c) => c?.formPosition.slotKey === conn.slotBKey,
  );
  const yA = ys[indexA];
  const yB = ys[indexB];
  if (yA == null || yB == null) {
    return null;
  }
  const x = colIndex * (m.slotColW + m.colGap) + m.slotColW + m.colGap / 2;
  return { x, y: (yA + yB) / 2 };
}

function buildCupColumnYs(leafCount: number, m: CupMetrics): number[][] {
  const pairCount = leafCount / 2;
  const pairSpan = 2 * m.slotH + m.pairGap;
  const leafYs: number[] = [];
  for (let p = 0; p < pairCount; p += 1) {
    const top = p * (pairSpan + m.groupGap);
    leafYs.push(top + m.slotH / 2);
    leafYs.push(top + m.slotH + m.pairGap + m.slotH / 2);
  }

  const columns: number[][] = [leafYs];
  let prev = leafYs;
  while (prev.length > 1) {
    const next: number[] = [];
    for (let i = 0; i < prev.length / 2; i += 1) {
      next.push((prev[i * 2]! + prev[i * 2 + 1]!) / 2);
    }
    columns.push(next);
    prev = next;
  }
  return columns;
}

/** Domain label from a schematic connection — never invent ordinals. */
function labelFromConnection(
  conn: SchematicConnection | undefined,
): PairLabel | null {
  if (!conn) {
    return null;
  }
  if (conn.pairKey?.trim()) {
    return { pairKey: conn.pairKey.trim() };
  }
  return null;
}

/**
 * Read-model structural relation for two leaves — never invent from case order.
 */
function connectionForLeaves(
  roundConns: SchematicConnection[],
  caseA: SchematicCase | null,
  caseB: SchematicCase | null,
): SchematicConnection | undefined {
  const fixtureId = caseA?.formPosition.fixtureId;
  if (fixtureId && fixtureId === caseB?.formPosition.fixtureId) {
    const byFixture = roundConns.find((c) => c.fixtureId === fixtureId);
    if (byFixture) {
      return byFixture;
    }
  }
  const keyA = caseA?.formPosition.slotKey;
  const keyB = caseB?.formPosition.slotKey;
  if (!keyA || !keyB) {
    return undefined;
  }
  return roundConns.find(
    (c) =>
      (c.slotAKey === keyA && c.slotBKey === keyB) ||
      (c.slotAKey === keyB && c.slotBKey === keyA),
  );
}

function PairOrdinalText({
  label,
  x,
  y,
  productionState,
}: {
  label: PairLabel;
  x: number;
  y: number;
  productionState?: CupPairOrdinalState;
}) {
  return (
    <text
      x={x}
      y={y}
      textAnchor="start"
      className="schematic-cup__pair-ordinal"
      data-production-state={productionState}
    >
      {label.pairKey}
    </text>
  );
}

function pairProductionState(
  label: PairLabel,
  states?: Readonly<Record<string, CupPairProductionState>>,
): CupPairProductionState | undefined {
  if (!states) {
    return undefined;
  }
  return states[label.pairKey];
}

function resolvePairOrdinalState(
  conn: SchematicConnection | undefined,
  label: PairLabel,
  states?: Readonly<Record<string, CupPairProductionState>>,
): CupPairOrdinalState | undefined {
  if (conn?.fixtureId) {
    return 'materialized';
  }
  return pairProductionState(label, states);
}

function CupMultiRoundSchematic({
  columns,
  columnRoundOrders,
  entryRoundOrder,
  connections,
  feedWires,
  thirdPlaceCases,
  competitiveRoundCount,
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
  t: Translate;
  terminal: boolean;
  density: SchematicDensity;
  metrics: CupMetrics;
  cupPairProductionStates?: Readonly<Record<string, CupPairProductionState>>;
  resolutionIndex?: StructureResolutionOccupantIndex | null;
  onPlaceActivate?: (place: SchematicCase) => void;
  manualPlacementStages?: readonly ManualPlacementStage[];
}) {
  const leafCount = columns[0]?.length ?? 0;
  if (leafCount < 2 || leafCount % 2 !== 0) {
    return (
      <div
        className="regulation-schematic regulation-schematic--cup"
        aria-label={t('regulation:schematic.bracket')}
      />
    );
  }

  const roundCount = competitiveRoundCount;
  const pairCount = leafCount / 2;
  const pairSpan = 2 * m.slotH + m.pairGap;
  const mainBracketHeight = pairCount * pairSpan + (pairCount - 1) * m.groupGap;
  const thirdPlaceExtra =
    thirdPlaceCases && thirdPlaceCases.length > 0
      ? measureThirdPlaceBlockHeight(m)
      : 0;
  const height = mainBracketHeight + thirdPlaceExtra;
  const columnYs = buildCupColumnYsForColumns(columns, m);
  const showTrophy = terminal;
  const finalColIndex = columns.length - 1;
  const thirdPlaceLayout =
    thirdPlaceCases && thirdPlaceCases.length > 0
      ? buildThirdPlaceLayout(
          thirdPlaceCases,
          finalColIndex,
          mainBracketHeight,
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
  const lastWireEndX =
    lastCol * (m.slotColW + m.colGap) + m.slotColW + m.colGap;
  const trophySize = 20;
  const trophyLeft = lastWireEndX + 6;
  const trophyTop =
    lastYs.length >= 2
      ? (lastYs[0]! + lastYs[lastYs.length - 1]!) / 2 - trophySize / 2
      : height / 2 - trophySize / 2;
  const width = lastWireEndX + (showTrophy ? trophySize + 12 : 0);

  return (
    <div
      className="regulation-schematic regulation-schematic--cup"
      aria-label={t('regulation:schematic.bracketRounds', {
        rounds: roundCount,
      })}
    >
      <div
        className="schematic-cup schematic-cup--multi"
        style={{ height, width }}
      >
        {columns.map((colCases, col) => {
          const ys = columnYs[col] ?? [];
          const left = col * (m.slotColW + m.colGap);
          const roundOrder = columnRoundOrders[col] ?? col;
          const placeActivate =
            onPlaceActivate && roundOrder === entryRoundOrder
              ? onPlaceActivate
              : undefined;
          return (
            <div
              key={`col-${col}`}
              className="schematic-cup__round"
              style={{ left, width: m.slotColW, height }}
            >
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
                    onActivate={placeActivate}
                    resolutionIndex={resolutionIndex}
                    manualPlacementStages={manualPlacementStages}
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

        <svg
          className="schematic-cup__wires schematic-cup__wires--overlay"
          width={width}
          height={height}
          viewBox={`0 0 ${width} ${height}`}
          aria-hidden="true"
        >
          {feedWires.map((wire) => {
            const target = resolveSlotCenter(
              columns,
              columnYs,
              wire.targetSlotKey,
              m,
              thirdPlaceLayout,
            );
            const source = resolveFeedSourceCenter(
              connections,
              columns,
              columnYs,
              wire.sourcePairKey,
              m,
            );
            if (!target || !source) {
              return null;
            }
            return (
              <path
                key={`${wire.sourcePairKey}-${wire.targetSlotKey}-${wire.outcome}`}
                d={`M ${source.x} ${source.y} C ${(source.x + target.x) / 2} ${source.y}, ${(source.x + target.x) / 2} ${target.y}, ${target.x} ${target.y}`}
                className="schematic-cup__feed-wire"
                data-feed-outcome={wire.outcome}
                aria-hidden="true"
              />
            );
          })}
          {columns.map((colCases, col) => {
            const ys = columnYs[col] ?? [];
            const x0 = col * (m.slotColW + m.colGap) + m.slotColW;
            const x1 = x0 + m.colGap;
            const xMid = x0 + m.colGap / 2;
            const roundOrder = columnRoundOrders[col] ?? col;
            const roundConns =
              connectionsByRound.get(roundOrder) ??
              connectionsByRound.get(col) ??
              [];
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
                  return (
                    <g key={`w-${col}-${pair}`}>
                      <path
                        d={`M ${x0} ${y1} H ${xMid} M ${x0} ${y2} H ${xMid} M ${xMid} ${y1} V ${y2} M ${xMid} ${mid} H ${x1}`}
                        className="schematic-cup__wire-line"
                      />
                      {label ? (
                        <PairOrdinalText
                          label={label}
                          x={xMid + 6}
                          y={mid - 5}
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
                const x0 = thirdPlaceLayout.left + m.slotColW;
                const xMid = x0 + m.colGap / 2;
                const y1 = ys[0]!;
                const y2 = ys[1]!;
                const mid = (y1 + y2) / 2;
                const label = labelFromConnection(thirdPlaceConn);
                return (
                  <>
                    <path
                      d={`M ${x0} ${y1} H ${xMid} M ${x0} ${y2} H ${xMid} M ${xMid} ${y1} V ${y2}`}
                      className="schematic-cup__wire-line"
                    />
                    {label ? (
                      <PairOrdinalText
                        label={label}
                        x={xMid + 6}
                        y={mid - 5}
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

        {thirdPlaceLayout ? (
          <>
            <p
              className="schematic-cup__third-place-label"
              style={{
                left: thirdPlaceLayout.left,
                top: thirdPlaceLayout.blockTop - 18,
                width: thirdPlaceLayout.width,
              }}
            >
              {t('structure:cupShape.thirdPlace')}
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

function CupSingleRoundSchematic({
  schematic,
  t,
  terminal,
  wireRounds,
  density,
  metrics: m,
  cupPairProductionStates,
  resolutionIndex,
  onPlaceActivate,
  manualPlacementStages,
}: {
  schematic: StageSchematic;
  t: Translate;
  terminal: boolean;
  wireRounds: number;
  density: SchematicDensity;
  metrics: CupMetrics;
  cupPairProductionStates?: Readonly<Record<string, CupPairProductionState>>;
  resolutionIndex?: StructureResolutionOccupantIndex | null;
  onPlaceActivate?: (place: SchematicCase) => void;
  manualPlacementStages?: readonly ManualPlacementStage[];
}) {
  const roundOrders = [
    ...new Set(schematic.connections.map((c) => c.roundOrder)),
  ].sort((a, b) => a - b);
  const firstRoundOrder = roundOrders[0] ?? 0;
  const effectiveWires = Math.max(wireRounds, roundOrders.length, 1);

  const cases = orderLeafCases(
    schematic.cases,
    schematic.connections.filter((c) => c.roundOrder === firstRoundOrder),
  );
  const leafCount = nextPowerOfTwo(Math.max(cases.length, 2));
  const pairCount = leafCount / 2;
  const fullDepth = Math.log2(leafCount);
  const showTrophy = terminal && effectiveWires >= fullDepth;

  const pairSpan = 2 * m.slotH + m.pairGap;
  const height = pairCount * pairSpan + (pairCount - 1) * m.groupGap;
  const columnYs = buildCupColumnYs(leafCount, m);
  const leafYs = columnYs[0] ?? [];

  const bySlotPair = new Map<string, SchematicConnection>();
  const byFixture = new Map<string, SchematicConnection>();
  const firstRoundConns = schematic.connections.filter(
    (c) => c.roundOrder === firstRoundOrder,
  );
  for (const conn of firstRoundConns) {
    if (conn.fixtureId) {
      byFixture.set(conn.fixtureId, conn);
    }
    if (conn.slotAKey && conn.slotBKey) {
      bySlotPair.set(`${conn.slotAKey}|${conn.slotBKey}`, conn);
      bySlotPair.set(`${conn.slotBKey}|${conn.slotAKey}`, conn);
    }
  }

  const pairConnection = (p: number): SchematicConnection | undefined => {
    const a = cases[p * 2];
    const b = cases[p * 2 + 1];
    const fixtureId = a?.formPosition.fixtureId;
    if (fixtureId && fixtureId === b?.formPosition.fixtureId) {
      return byFixture.get(fixtureId);
    }
    const keyA = a?.formPosition.slotKey;
    const keyB = b?.formPosition.slotKey;
    return keyA && keyB ? bySlotPair.get(`${keyA}|${keyB}`) : undefined;
  };

  const svgWidth = effectiveWires * m.colGap + 12;

  return (
    <div
      className="regulation-schematic regulation-schematic--cup"
      aria-label={
        effectiveWires > 1
          ? t('regulation:schematic.bracketRounds', { rounds: effectiveWires })
          : t('regulation:schematic.bracket')
      }
    >
      <div className="schematic-cup">
        <div
          className="schematic-cup__slots"
          style={{ height, width: m.slotColW }}
        >
          {Array.from({ length: leafCount }, (_, i) => {
            const c = cases[i] ?? null;
            const pair = Math.floor(i / 2);
            const inPairGap = i % 2 === 1 ? 0 : m.pairGap;
            const afterPairGap =
              i % 2 === 1 && pair < pairCount - 1 ? m.groupGap : 0;
            return (
              <SlotBox
                key={i}
                c={c}
                t={t}
                ghost={!c && i >= cases.length}
                density={density}
                onActivate={onPlaceActivate}
                resolutionIndex={resolutionIndex}
                manualPlacementStages={manualPlacementStages}
                style={{
                  height: m.slotH,
                  minHeight: 0,
                  marginBottom: inPairGap + afterPairGap,
                }}
              />
            );
          })}
        </div>
        <svg
          className="schematic-cup__wires"
          width={svgWidth}
          height={height}
          viewBox={`0 0 ${svgWidth} ${height}`}
          aria-hidden="true"
        >
          {/* Wires only when read-model connection exists — never from case adjacency. */}
          {Array.from({ length: pairCount }, (_, p) => {
            const conn = pairConnection(p);
            if (!conn) {
              return null;
            }
            const y1 = leafYs[p * 2]!;
            const y2 = leafYs[p * 2 + 1]!;
            const mid = (y1 + y2) / 2;
            const x = 2;
            const xMid = 2 + m.colGap / 2;
            const xNext = 2 + m.colGap;
            const label = labelFromConnection(conn);
            return (
              <g key={`pair-wire-${p}`}>
                <path
                  d={`M ${x} ${y1} H ${xMid} M ${x} ${y2} H ${xMid} M ${xMid} ${y1} V ${y2} M ${xMid} ${mid} H ${xNext}`}
                  className="schematic-cup__wire-line"
                />
                {label ? (
                  <PairOrdinalText
                    label={label}
                    x={xMid + 8}
                    y={mid - 5}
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
        </svg>
        {showTrophy ? (
          <span className="schematic-cup__trophy" aria-hidden="true">
            <TrophyIcon size="md" strokeWidth={1.75} />
          </span>
        ) : null}
      </div>
    </div>
  );
}

/**
 * Orders bracket leaves by real first-round pairings (match number order),
 * appending unpaired cases in their original order. No pairing is invented.
 */
function orderLeafCases(
  cases: SchematicCase[],
  firstRoundConnections: SchematicConnection[],
): SchematicCase[] {
  if (firstRoundConnections.length === 0) return cases;

  const bySlotKey = new Map<string, SchematicCase>();
  const byFixtureSide = new Map<string, SchematicCase>();
  for (const c of cases) {
    if (c.formPosition.slotKey) bySlotKey.set(c.formPosition.slotKey, c);
    if (c.formPosition.fixtureId && c.formPosition.side) {
      byFixtureSide.set(
        `${c.formPosition.fixtureId}|${c.formPosition.side}`,
        c,
      );
    }
  }

  const ordered: SchematicCase[] = [];
  const used = new Set<SchematicCase>();
  const sorted = [...firstRoundConnections].sort((a, b) => {
    const byMatch = a.matchNumber - b.matchNumber;
    if (byMatch !== 0) {
      return byMatch;
    }
    return (a.pairKey ?? '').localeCompare(b.pairKey ?? '');
  });
  for (const conn of sorted) {
    const a =
      (conn.slotAKey ? bySlotKey.get(conn.slotAKey) : undefined) ??
      (conn.fixtureId ? byFixtureSide.get(`${conn.fixtureId}|A`) : undefined);
    const b =
      (conn.slotBKey ? bySlotKey.get(conn.slotBKey) : undefined) ??
      (conn.fixtureId ? byFixtureSide.get(`${conn.fixtureId}|B`) : undefined);
    if (!a || !b || used.has(a) || used.has(b)) continue;
    ordered.push(a, b);
    used.add(a);
    used.add(b);
  }

  if (ordered.length === 0) return cases;
  for (const c of cases) {
    if (!used.has(c)) ordered.push(c);
  }
  return ordered;
}

/**
 * Structure projection: resolved participant is case primary for all feeds.
 * Qual/Prog path stays on the case only when unresolved; provenance in tooltip when resolved.
 */
function structureCaseLabels(
  c: SchematicCase,
  t: Translate,
): { primary: string | null; secondary: string | null } {
  const occupant =
    c.assignment?.displayName?.trim() ||
    c.assignment?.shortName?.trim() ||
    c.entry?.displayName?.trim() ||
    null;
  const feed = c.feedOrigin;

  if (!feed) {
    return { primary: occupant, secondary: null };
  }

  // Direct = occupant identity, not a concurrent construction rule.
  if (feed.kind === 'Direct') {
    return { primary: occupant, secondary: null };
  }

  // Draw: Published Slot WhoFeeds on Cup places.
  // Provenance after materialization — occupant primary; tip = placed by draw.
  if (feed.kind === 'Draw') {
    if (occupant) {
      return { primary: occupant, secondary: null };
    }
    return { primary: feedOriginLabel(feed, t), secondary: null };
  }

  // Qualification / Progression — occupant primary when resolved.
  if (occupant) {
    return { primary: occupant, secondary: null };
  }
  return {
    primary: feedOriginLabel(feed, t),
    secondary: null,
  };
}

function feedOriginLabel(origin: SchematicFeedOrigin, t: Translate): string {
  switch (origin.kind) {
    case 'Qualification': {
      const mode = (origin.selectionMode ?? 'Position') as SelectionMode;
      const value = origin.selectionValue ?? 1;
      const place =
        value === 1
          ? t('structure:fiche.rule.placeFirst')
          : t('structure:fiche.rule.placeNth', { value });
      if (origin.groupName) {
        return t('structure:fiche.rule.groupPosition', {
          place,
          group: origin.groupName,
        });
      }
      if (origin.rankingScope === 'AcrossGroups') {
        return t('structure:fiche.rule.acrossPosition', { place });
      }
      if (mode === 'Top') {
        return t('structure:fiche.rule.selectionTop', { value });
      }
      return t('structure:fiche.rule.overallPosition', { place });
    }
    case 'Progression': {
      const outcome =
        origin.outcome === 'Loser'
          ? t('structure:fiche.rule.loser', { count: 1 })
          : t('structure:fiche.rule.winner', { count: 1 });
      const pair = origin.sourcePairKey?.trim();
      if (pair) {
        return t('structure:fiche.rule.outcomeOfPair', { outcome, pair });
      }
      if (origin.sourceFixtureNumber != null) {
        return `${outcome} · ${t('structure:fiche.rule.matchNumber', {
          n: origin.sourceFixtureNumber,
        })}`;
      }
      return outcome;
    }
    case 'Direct':
      return t('structure:entries.originAffectation');
    case 'Draw':
      return t('structure:fiche.tiles.tirage');
    default:
      return origin.kind;
  }
}

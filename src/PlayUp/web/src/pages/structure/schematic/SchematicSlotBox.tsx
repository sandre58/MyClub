import type { CSSProperties, ReactNode } from 'react';
import { useId } from 'react';
import type { DynamicTranslate } from '../../../i18n/dynamicTranslate';
import type { SchematicCase } from '../../../types';
import type { ManualPlacementStage } from '../../../model/structure/draw/manualPlacementUi';
import { TeamCrest } from '../../../playup-ui/TeamCrest';
import { Tooltip } from '@myclub/design-system';
import {
  ArrowRightIcon,
  DrawPendingIcon,
  PersonIcon,
  WithdrawIcon,
} from '../../../playup-ui/icons/contentIcons';
import { placeChromeLabel } from '../../../model/structure/draw/structurePlaceLabel';
import { resolveManualPlaceModeForFormat } from '../../../model/structure/draw/manualPlacementUi';
import { isSchematicPlacePlaceable } from '../../../model/structure/schematic/schematicPlaceable';
import { resolveGroupSeatInteraction } from '../../../model/structure/draw/manualGroupPlacementUi';
import type { SchematicCupDensity } from '../../../model/structure/schematic/cupSchematicCupMetrics';
import { useStructureCascadeReplace } from '../resolution/structureCascadeReplaceContext';
import { useStructureResolutionRelease } from '../resolution/structureResolutionReleaseContext';
import { StructureResolutionFreshnessBadge } from '../resolution/StructureResolutionFreshnessBadge';
import {
  lookupSchematicCaseResolutionOccupant,
  type StructureResolutionOccupantIndex,
} from '../../../model/structure/resolution/structureResolutionOccupants';
import { buildSchematicCaseTooltipModel } from '../../../model/structure/schematic/phaseSchematicTooltip';
import {
  cupSchematicHiddenWinnerFeedLabel,
  feedOriginLabel,
  groupSeatAddress,
  structureCaseLabels,
} from '../../../model/structure/schematic/schematicCaseLabels';

function isSchematicCaseWithdrawn(c?: SchematicCase | null): boolean {
  return c?.entry?.status === 'Withdrawn';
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
export function SlotBox({
  c,
  t,
  ghost,
  density = 'full',
  style,
  onActivate,
  resolutionIndex,
  groupActions = [],
  manualPlacementStages,
  cupEntryRoundOrder,
  formatKind,
}: {
  c?: SchematicCase | null;
  t: DynamicTranslate;
  ghost?: boolean;
  density?: SchematicCupDensity;
  style?: CSSProperties;
  onActivate?: (place: SchematicCase) => void;
  resolutionIndex?: StructureResolutionOccupantIndex | null;
  groupActions?: readonly string[];
  manualPlacementStages?: readonly ManualPlacementStage[];
  /** When set, cup multi-round defers visible winner-feed copy on later rounds. */
  cupEntryRoundOrder?: number;
  formatKind: string;
}) {
  const address = c ? placeChromeLabel(c.formPosition) : null;
  const rawLabels = c
    ? structureCaseLabels(c, t)
    : { primary: null as string | null, secondary: null as string | null };
  const hiddenWinnerFeedLabel =
    c && cupEntryRoundOrder != null
      ? cupSchematicHiddenWinnerFeedLabel(c, cupEntryRoundOrder, t)
      : null;
  const primary =
    hiddenWinnerFeedLabel && rawLabels.primary === hiddenWinnerFeedLabel
      ? null
      : rawLabels.primary;
  const secondary = rawLabels.secondary;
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
    resolveManualPlaceModeForFormat(c, manualPlacementStages, {
      formatKind,
    }) === 'editable';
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
  const nonPlaceableCupSlot =
    c?.formPosition.kind === 'CupSlot' && !isSchematicPlacePlaceable(c!);
  const swissStructuralFeed =
    formatKind === 'Swiss' &&
    (c?.feedOrigin?.kind === 'Qualification' ||
      c?.feedOrigin?.kind === 'Progression');
  const treeProgressionHint =
    !swissStructuralFeed && nonPlaceableCupSlot && !resolvedName
      ? t('structure:fiche.schematicTooltipTreeProgression')
      : null;
  const tipCanManualPlace =
    (canManualPlace || groupManualTip) && !nonPlaceableCupSlot;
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

  const emptyNonPlaceableCup =
    !swissStructuralFeed && nonPlaceableCupSlot && !resolvedName;
  const constructionPathLabel =
    emptyNonPlaceableCup ||
    !(
      c?.feedOrigin?.kind === 'Qualification' ||
      c?.feedOrigin?.kind === 'Progression'
    )
      ? null
      : feedOriginLabel(c.feedOrigin, t);

  const tip =
    !ghost && c
      ? buildSchematicCaseTooltip({
          address: groupTipAddress ?? address,
          primary: emptyNonPlaceableCup ? null : primary,
          resolvedName,
          constructionPathLabel,
          feed: emptyNonPlaceableCup ? null : c.feedOrigin,
          crest: c.assignment
            ? {
                logoMediaId: c.assignment.logoMediaId,
                primaryColor: c.assignment.primaryColor,
              }
            : null,
          canManualPlace: tipCanManualPlace,
          action: tipAction,
          treeProgressionHint,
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
  const showFullBody =
    density === 'full' && (primary || showSlotCrest || !!hiddenWinnerFeedLabel);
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
              {hiddenWinnerFeedLabel ? (
                <span className="ds-visually-hidden">
                  {hiddenWinnerFeedLabel}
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
        aria-label={(() => {
          if (groupAccessibleName) {
            return groupAccessibleName;
          }
          const parts = [address, hiddenWinnerFeedLabel].filter(Boolean);
          if (parts.length > 0) {
            return parts.join(' · ');
          }
          return c!.formPosition.slotKey ?? undefined;
        })()}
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

/** Structured DS Tooltip body for a schematic case (all formats). */
function buildSchematicCaseTooltip(
  args: Parameters<typeof buildSchematicCaseTooltipModel>[0],
): ReactNode {
  const model = buildSchematicCaseTooltipModel(args);
  if (!model) return null;

  const OriginIcon =
    model.origin?.kind === 'draw'
      ? DrawPendingIcon
      : model.origin?.kind === 'manualEntries'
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
      {model.treeProgressionHint ? (
        <>
          {model.subject || model.resolvedTeam || model.origin ? (
            <div className="schematic-case-tip__rule" aria-hidden="true" />
          ) : null}
          <p className="schematic-case-tip__primary">
            {model.treeProgressionHint}
          </p>
        </>
      ) : null}
      {model.action ? (
        <>
          {model.subject ||
          model.resolvedTeam ||
          model.origin ||
          model.treeProgressionHint ? (
            <div className="schematic-case-tip__rule" aria-hidden="true" />
          ) : null}
          <p className="schematic-case-tip__action">{model.action}</p>
        </>
      ) : null}
    </div>
  );
}

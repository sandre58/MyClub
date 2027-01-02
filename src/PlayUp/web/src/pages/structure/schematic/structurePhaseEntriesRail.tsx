import type { DynamicTranslate } from '../../../i18n/dynamicTranslate';
// Population (Équipes) rail — affectation list + cardinality meter.
import { useMemo, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { FoldableTeamList } from './FoldableTeamList';
import { resolutionOccupantNeedsBadge } from '../../../model/structure/resolution/structureResolutionOccupants';
import {
  Button,
  Tooltip,
  type PanelHeadDisclosure,
} from '@myclub/design-system';
import {
  EmptySelectionIcon,
  PencilIcon,
  PlusIcon,
} from '../../../playup-ui/icons/contentIcons';
import { StructureDiagnosticIssueIcon } from '../shared/StructureDiagnosticIssueIcon';
import { StructurePhaseTeamLine } from '../composition/StructurePhaseTeamLine';
import { entryCellListItemClassName } from '../../../playup-ui/components/entryCellListItemClassName';
import { EmptyState } from '../../../ui';
import type {
  StageSchematic,
  StructureEntry,
  StructureFormatKind,
  StructureInboundComposition,
  StructureBlockedInboundReason,
  StructureStageHubSummary,
} from '../../../types';
import {
  type EntryPlaceProjection,
  placedHintShortPlace,
  isEntryPlacedInPhase,
  primaryPlaceLabel,
  showPerEntryPlacement,
} from '../../../model/structure/draw/structureEntryPlacementProjection';
import { qualifierSeatShowUnplacedOpacity } from '../../../model/structure/composition/qualifierSeatPresentation';
import { CompositionQualifierRuleRow } from '../composition/CompositionQualifierRuleRow';
import { resolvePlacesN } from '../../../model/structure/composition/structurePlaces';
import { structureDiagnosticPresentation } from '../../../model/structure/issues/structureDiagnosticPresentationPolicy';
import { OccupancyMeter } from '../shared/OccupancyMeter';
import { listComposedManualEntries } from '../../../model/structure/composition/composedManualEntries';
import { occupancyMeterState } from '../../../model/structure/composition/occupancyMeterMath';
import {
  isDraftLikeStageStatus,
  isSuspendedStageStatus,
} from '../../../model/structure/fiche/structureOperationalMeterPresentation';
import {
  listEngagedCompositionEntries,
  resolveEngagedPoolResolution,
  type CompositionTileMode,
} from '../../../model/structure/composition/compositionTilePresentation';
import type {
  CompositionTeamProvenance,
  CompositionTeamRow,
} from '../../../model/structure/composition/compositionTeamsInboundRows';
import { useStructureCascadeReplace } from '../resolution/structureCascadeReplaceContext';
import { useStructureResolutionRelease } from '../resolution/structureResolutionReleaseContext';
import {
  buildStructureResolutionOccupantIndex,
  lookupListedResolutionOccupant,
} from '../../../model/structure/resolution/structureResolutionOccupants';

const emptyPlaceProjections = new Map<string, EntryPlaceProjection>();

/** Cardinality gauge — expected Population vs Places N (phase-aware chrome). */
export function CompositionMeter({
  entries,
  places,
  t,
  stage,
}: {
  entries: number;
  places: number | null;
  t: DynamicTranslate;
  stage?: import('../../../types').StructureStageHubSummary;
}) {
  if (places == null || places <= 0) {
    return (
      <div className="structure-assembly" aria-label={t('entries.meterAria')}>
        <div className="structure-assembly__row">
          <span>{t('entries.meter.population')}</span>
          <strong>{entries}</strong>
        </div>
        <div className="structure-assembly__row">
          <span>{t('entries.meter.places')}</span>
          <strong>—</strong>
        </div>
      </div>
    );
  }

  // The Host decides the verdict; the gap only words it.
  const shortfall =
    stage?.structureIssues?.includes('PopulationShortfall') === true;
  const surplus = stage?.structureIssues?.includes('OverCapacityEdge') === true;
  const gap = entries - places;
  const state = occupancyMeterState(entries, places);
  const gapDiagnosticTone = shortfall
    ? structureDiagnosticPresentation('PopulationShortfall', {
        formatKind: stage?.formatKind,
        stageStatus: stage?.status,
        manualEntryCount: stage?.manualEntryCount ?? 0,
      }).tone
    : surplus
      ? structureDiagnosticPresentation('OverCapacityEdge', {
          formatKind: stage?.formatKind,
          stageStatus: stage?.status,
        }).tone
      : null;
  const showDeficitChrome = shortfall && gapDiagnosticTone === 'danger';
  const draftIncomplete = shortfall && isDraftLikeStageStatus(stage?.status);
  const pausedPopulationGap =
    shortfall && isSuspendedStageStatus(stage?.status);
  const pausedPopulationSurplus =
    surplus && isSuspendedStageStatus(stage?.status);
  const assemblyClass = [
    'structure-assembly',
    showDeficitChrome ? 'structure-assembly--deficit' : null,
    surplus ? 'structure-assembly--over' : null,
    draftIncomplete ? 'structure-assembly--incomplete' : null,
    pausedPopulationGap || pausedPopulationSurplus
      ? 'structure-assembly--paused'
      : null,
  ]
    .filter(Boolean)
    .join(' ');

  return (
    <OccupancyMeter
      current={entries}
      capacity={places}
      state={state}
      fillVariant={draftIncomplete ? 'brand' : 'default'}
      ariaLabel={t('entries.meterAria')}
      className={assemblyClass}
      header={
        <div className="structure-assembly__row">
          <span>{t('entries.meter.population')}</span>
          <strong>{entries}</strong>
        </div>
      }
      footer={
        <>
          <div className="structure-assembly__row">
            <span>{t('entries.meter.places')}</span>
            <strong>{places}</strong>
          </div>
          {shortfall || surplus ? (
            <p
              className={
                draftIncomplete
                  ? 'structure-assembly__gap structure-assembly__gap--expected'
                  : pausedPopulationGap || pausedPopulationSurplus
                    ? 'structure-assembly__gap structure-assembly__gap--paused'
                    : 'structure-assembly__gap'
              }
              role="status"
            >
              {!draftIncomplete &&
              !pausedPopulationGap &&
              !pausedPopulationSurplus &&
              gapDiagnosticTone != null ? (
                <span
                  className="structure-assembly__gap-icon"
                  aria-hidden="true"
                >
                  <StructureDiagnosticIssueIcon
                    tone={gapDiagnosticTone}
                    size="sm"
                  />
                </span>
              ) : null}
              {shortfall
                ? pausedPopulationGap
                  ? t('entries.meter.shortfallPaused', { count: Math.abs(gap) })
                  : t('entries.meter.shortfall', { count: Math.abs(gap) })
                : pausedPopulationSurplus
                  ? t('entries.meter.surplusPaused', { count: gap })
                  : t('entries.meter.surplus', { count: gap })}
            </p>
          ) : null}
        </>
      }
    />
  );
}
export function RootEntriesRail({
  stage,
  entries,
  sources,
  canCompose,
  onEditCompose,
  variant = 'default',
  formatKind,
  placedEntryIds,
  entryPlaceProjections,
  schematicReady = false,
  compositionTileMode = 'prep',
  compositionTeamRows = null,
  inboundComposition = null,
  schematic = null,
  entryProvenanceByEntryId,
  teamReasonsByFeedKey,
  onViewPlace,
  suppressRuntimeEmptyPresentation = false,
  renderHead,
}: {
  stage: StructureStageHubSummary;
  entries: readonly StructureEntry[];
  /** Inbound Qualif/Prog rules (same rail as Affectation teams). */
  sources?: ReactNode;
  canCompose?: boolean;
  onEditCompose?: () => void;
  variant?: 'default' | 'composition-band';
  formatKind?: StructureFormatKind | null;
  placedEntryIds?: ReadonlySet<string>;
  entryPlaceProjections?: ReadonlyMap<string, EntryPlaceProjection>;
  schematicReady?: boolean;
  compositionTileMode?: CompositionTileMode;
  compositionTeamRows?: CompositionTeamRow[] | null;
  inboundComposition?: StructureInboundComposition | null;
  schematic?: StageSchematic | null;
  entryProvenanceByEntryId?: ReadonlyMap<string, CompositionTeamProvenance>;
  /** Reasons that keep an expected team out of its place, by rule. */
  teamReasonsByFeedKey?: ReadonlyMap<string, StructureBlockedInboundReason[]>;
  onViewPlace?: (slotKey: string) => void;
  /** Runtime empty / undetermined rendered by Composition band header zone. */
  suppressRuntimeEmptyPresentation?: boolean;
  /** Composition band section head, rendered above the teams. */
  renderHead?: (disclosure?: PanelHeadDisclosure) => ReactNode;
}) {
  const { t } = useTranslation(['structure', 'teams']);
  const cascade = useStructureCascadeReplace();
  const release = useStructureResolutionRelease();
  const resolutionIndex = useMemo(
    () => buildStructureResolutionOccupantIndex(stage.resolutionOccupants),
    [stage.resolutionOccupants],
  );
  const inboundRulesByFeedKey = useMemo(() => {
    const map = new Map(
      (inboundComposition?.rules ?? []).map((rule) => [rule.feedKey, rule]),
    );
    return map;
  }, [inboundComposition]);
  const placeProjections = entryPlaceProjections ?? emptyPlaceProjections;
  const n = resolvePlacesN(stage);
  const runtimeMode = compositionTileMode !== 'prep';
  const ineligible = runtimeMode
    ? (stage.compositionIneligibleCount ?? 0)
    : (stage.manualEntryIneligibleCount ?? 0);
  const previewNames = runtimeMode
    ? (stage.compositionPreviewNames ?? [])
    : (stage.manualEntryPreviewNames ?? []);
  // Population gauge always covers authoring alimentations (never runtime membership).
  const meterEntries = stage.expectedPopulationCount ?? 0;
  const composed = useMemo(
    () =>
      runtimeMode
        ? listEngagedCompositionEntries(stage, entries)
        : listComposedManualEntries(stage, entries),
    [stage, entries, runtimeMode],
  );
  const engagedPoolUndetermined =
    runtimeMode && resolveEngagedPoolResolution(stage).kind === 'undetermined';
  const perEntryPlacement = showPerEntryPlacement(
    formatKind ?? stage.formatKind,
  );
  const placedIds = placedEntryIds ?? new Set<string>();

  let state: 'E0' | 'E1' | 'E2' | 'E3' | 'E4';
  if (n == null) {
    state = 'E4';
  } else if (meterEntries === 0) {
    state = 'E0';
  } else if (stage.structureIssues?.includes('OverCapacityEdge')) {
    state = 'E3';
  } else if (stage.structureIssues?.includes('PopulationShortfall')) {
    state = 'E1';
  } else {
    state = 'E2';
  }

  const danger = state === 'E0' || state === 'E1';
  const warn = state === 'E3';
  const soft = state === 'E4';

  const hasTeams =
    composed.length > 0 || previewNames.length > 0 || ineligible > 0;
  // Hide empty Affectation when not editable (e.g. Coupe 16es: feeds only, no authoring).
  const showAffectationSection = hasTeams || Boolean(canCompose);

  const manualEntriesActionLabel = hasTeams
    ? t('entries.editComposition')
    : t('entries.addAffectation');
  const manualEntriesEdit =
    canCompose && onEditCompose ? (
      <Tooltip content={manualEntriesActionLabel}>
        <Button
          variant="ghost"
          iconOnly
          iconDensity="compact"
          aria-label={manualEntriesActionLabel}
          onClick={onEditCompose}
          icon={hasTeams ? <PencilIcon size="sm" /> : <PlusIcon size="sm" />}
        />
      </Tooltip>
    ) : null;

  const teamListClass = [
    'structure-entries__teams',
    variant === 'composition-band' ? 'structure-entries__teams--band' : null,
  ]
    .filter(Boolean)
    .join(' ');

  const showPlacementChrome =
    variant !== 'composition-band' && perEntryPlacement;

  const renderTeamCell = (
    entry: StructureEntry,
    provenance?: CompositionTeamProvenance | null,
  ) => {
    const trackPlacement =
      (showPlacementChrome || variant === 'composition-band') &&
      showPerEntryPlacement(formatKind ?? stage.formatKind);
    const placed = trackPlacement
      ? isEntryPlacedInPhase(
          entry.entryId,
          placedIds,
          formatKind ?? stage.formatKind,
          schematicReady,
        )
      : false;
    const showUnplacedOpacity =
      trackPlacement && schematicReady && entry.status === 'Active' && !placed;
    const projection = placeProjections.get(entry.entryId);
    const placeLabel = primaryPlaceLabel(projection);
    const placedHintShort =
      placed && projection ? placedHintShortPlace(projection) : null;
    const provenanceLabel =
      provenance ?? entryProvenanceByEntryId?.get(entry.entryId) ?? null;
    const listedResolution = lookupListedResolutionOccupant(
      resolutionIndex,
      entry.entryId,
    );
    return (
      <li
        key={entry.entryId}
        className={[
          entryCellListItemClassName({
            ineligible: entry.status !== 'Active',
            unplaced: showUnplacedOpacity,
          }),
          'structure-entries__team--line',
        ]
          .filter(Boolean)
          .join(' ')}
        aria-label={
          showPlacementChrome && schematicReady && entry.status === 'Active'
            ? placed
              ? t('entries.entryPlacedAria', { name: entry.displayName })
              : t('entries.entryNotPlacedAria', { name: entry.displayName })
            : undefined
        }
      >
        <StructurePhaseTeamLine
          displayName={entry.displayName}
          logoMediaId={entry.logoMediaId}
          primaryColor={entry.primaryColor}
          withdrawn={entry.status === 'Withdrawn'}
          ineligible={entry.status !== 'Active'}
          placed={placed}
          placedPlaceLabel={placeLabel}
          placedHintShortPlace={placedHintShort}
          provenanceMeta={provenanceLabel?.badge ?? null}
          provenanceTitle={provenanceLabel?.full ?? null}
          resolutionOccupant={listedResolution.occupant}
          multiplePlacements={listedResolution.multiplePlacements}
          entryName={entry.displayName}
          onReplace={cascade?.requestReplace}
          onRelease={release?.requestRelease}
        />
      </li>
    );
  };

  const hasStaleOccupant = (entryId: string) => {
    const { occupant } = lookupListedResolutionOccupant(
      resolutionIndex,
      entryId,
    );
    return occupant != null && resolutionOccupantNeedsBadge(occupant);
  };
  const needsAction = (entry: StructureEntry) =>
    entry.status !== 'Active' || hasStaleOccupant(entry.entryId);

  if (variant === 'composition-band') {
    const bandStateClass = runtimeMode
      ? null
      : danger
        ? 'structure-entries--danger'
        : warn
          ? 'structure-entries--warn'
          : soft
            ? 'structure-entries--soft'
            : null;
    const bandClass = [
      'structure-entries',
      'structure-entries--composition-band',
      runtimeMode ? 'structure-entries--engaged-pool' : null,
      bandStateClass,
    ]
      .filter(Boolean)
      .join(' ');

    if (compositionTeamRows && compositionTeamRows.length > 0) {
      return (
        <FoldableTeamList
          key={stage.stageId}
          count={compositionTeamRows.length}
          openByDefault={compositionTeamRows.some(
            (row) =>
              (row.entry != null && needsAction(row.entry)) ||
              (row.kind === 'inbound' &&
                teamReasonsByFeedKey?.has(row.rule.key)),
          )}
          className={teamListClass}
          wrapperClassName={bandClass}
          renderHead={renderHead}
        >
          {compositionTeamRows.map((row) => {
            if (row.kind === 'inbound') {
              const showUnplacedOpacity = qualifierSeatShowUnplacedOpacity(
                formatKind ?? stage.formatKind,
                row.seat,
                row.entry,
              );
              return (
                <li
                  key={row.key}
                  className={[
                    'structure-entries__team',
                    'structure-entries__team--line',
                    'structure-entries__team--inbound',
                    'structure-composition-qualifiers__rule-line--after',
                    showUnplacedOpacity
                      ? 'structure-composition-qualifiers__rule-line--unplaced'
                      : null,
                  ]
                    .filter(Boolean)
                    .join(' ')}
                >
                  <CompositionQualifierRuleRow
                    rule={row.rule}
                    seat={row.seat}
                    entry={row.entry}
                    inboundRule={inboundRulesByFeedKey.get(row.rule.key)}
                    schematic={schematic}
                    entryPlaceProjections={placeProjections}
                    listedResolution={
                      row.entry
                        ? lookupListedResolutionOccupant(
                            resolutionIndex,
                            row.entry.entryId,
                          )
                        : null
                    }
                    onReplace={cascade?.requestReplace}
                    onRelease={release?.requestRelease}
                    destinationStageId={stage.stageId}
                    blockedReasons={teamReasonsByFeedKey?.get(row.rule.key)}
                    onViewPlace={onViewPlace}
                    sourcePhaseName={row.sourcePhaseName}
                    sourcePhaseFormatKind={row.sourcePhaseFormatKind}
                  />
                </li>
              );
            }
            return renderTeamCell(row.entry, row.provenance);
          })}
        </FoldableTeamList>
      );
    }

    if (!engagedPoolUndetermined && composed.length > 0) {
      return (
        <FoldableTeamList
          key={stage.stageId}
          count={composed.length}
          openByDefault={composed.some(needsAction)}
          className={teamListClass}
          wrapperClassName={bandClass}
          renderHead={renderHead}
        >
          {composed.map((entry) => renderTeamCell(entry))}
        </FoldableTeamList>
      );
    }

    return (
      <>
        {renderHead?.()}
        <div className={bandClass}>
          {engagedPoolUndetermined ? (
            suppressRuntimeEmptyPresentation ? null : (
              <EmptyState
                variant="idle"
                icon={<EmptySelectionIcon size="lg" />}
              >
                <p className="structure-entries__engaged-undetermined-title">
                  {t('composition.tile.engagedPoolUndeterminedTitle')}
                </p>
                <p className="structure-entries__engaged-undetermined-body">
                  {t('composition.tile.engagedPoolUndeterminedBody')}
                </p>
              </EmptyState>
            )
          ) : previewNames.length > 0 ? (
            <p className="structure-entries__preview" role="status">
              {previewNames.join(' · ')}
            </p>
          ) : ineligible > 0 ? (
            <p className="structure-entries__anomaly" role="status">
              {t('entries.ineligibleOverlay', { count: ineligible })}
            </p>
          ) : suppressRuntimeEmptyPresentation && runtimeMode ? null : (
            <EmptyState variant="idle" icon={<EmptySelectionIcon size="lg" />}>
              {runtimeMode
                ? t('composition.tile.engagedPoolEmpty')
                : t('entries.emptyCompositionExtra')}
            </EmptyState>
          )}
        </div>
      </>
    );
  }

  return (
    <div
      className={[
        'structure-entries',
        danger ? 'structure-entries--danger' : null,
        warn ? 'structure-entries--warn' : null,
        soft ? 'structure-entries--soft' : null,
      ]
        .filter(Boolean)
        .join(' ')}
    >
      <div className="structure-entries__main">
        {sources ? (
          <section
            className="structure-entries__section"
            aria-labelledby="population-sources-title"
          >
            <header className="structure-entries__section-head">
              <h4
                id="population-sources-title"
                className="structure-entries__section-title"
              >
                {t('population.sectionSources')}
              </h4>
            </header>
            <div className="structure-entries__sources">{sources}</div>
          </section>
        ) : null}
        {showAffectationSection ? (
          <section
            className="structure-entries__section"
            aria-labelledby="population-manual-entries-title"
          >
            <header className="structure-entries__section-head">
              <h4
                id="population-manual-entries-title"
                className="structure-entries__section-title"
              >
                {t('population.sectionAffectation')}
              </h4>
              {manualEntriesEdit}
            </header>
            {composed.length > 0 ? (
              <ul className={teamListClass}>
                {composed.map((entry) => renderTeamCell(entry))}
              </ul>
            ) : previewNames.length > 0 ? (
              <p className="structure-entries__preview" role="status">
                {previewNames.join(' · ')}
              </p>
            ) : ineligible > 0 ? (
              <p className="structure-entries__anomaly" role="status">
                {t('entries.ineligibleOverlay', { count: ineligible })}
              </p>
            ) : null}
          </section>
        ) : !sources ? (
          <EmptyState
            variant="idle"
            icon={<EmptySelectionIcon size="lg" />}
            title={t('entries.emptyTitle')}
          >
            {t('entries.emptyBody')}
          </EmptyState>
        ) : null}
      </div>
      <div className="structure-entries__footer">
        <CompositionMeter
          entries={meterEntries}
          places={n}
          t={t}
          stage={stage}
        />
      </div>
    </div>
  );
}

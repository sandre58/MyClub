import type { ComponentProps, ReactNode } from 'react';
import { useTranslation } from 'react-i18next';

import {
  Button,
  GradientSeparator,
  PanelHead,
  Tooltip,
} from '@myclub/design-system';
import {
  ArrowRightIcon,
  DrawPendingIcon,
  EmptySelectionIcon,
  LayersIcon,
  PencilIcon,
  PlusIcon,
  TeamsIcon,
} from '../../../playup-ui/icons/contentIcons';
import type {
  StageSchematic,
  StructureEntry,
  StructureStageHubSummary,
} from '../../../types';
import { EmptyState } from '../../../ui';
import { CompositionQualifiersPanel } from '../composition/CompositionQualifiersPanel';
import { InboundQualificationActions } from '../composition/InboundQualificationActions';
import { InboundProgressionAction } from '../composition/InboundProgressionAction';
import { blockedInboundReasonText } from '../composition/blockedInboundCopy';
import { RootEntriesRail } from '../schematic/StructurePhaseRails';
import { StructurePhaseOperationalStrip } from './StructurePhaseOperationalStrip';
import type { CompositionQualifierFeedGroup } from '../../../model/structure/composition/structureCompositionQualifierFeeds';
import type { EntryPlaceProjection } from '../../../model/structure/draw/structureEntryPlacementProjection';
import type { MaterializePresentation } from '../../../model/structure/fiche/structureMaterializeCopy';
import type {
  CompositionTileMode,
  PlacesStripLayout,
  TeamsSectionRuntimePresentation,
} from '../../../model/structure/composition/compositionTilePresentation';
import type {
  CompositionTeamProvenance,
  CompositionTeamRow,
} from '../../../model/structure/composition/compositionTeamsInboundRows';
import { shouldShowCompositionPrepActions } from '../../../model/structure/composition/compositionTilePresentation';

type PlacementStripProps = ComponentProps<
  typeof StructurePhaseOperationalStrip
>;

export type StructurePhaseCompositionBandProps = {
  stage: StructureStageHubSummary;
  competitionId: string;
  structureStages: readonly StructureStageHubSummary[];
  entries: readonly StructureEntry[];
  schematic: StageSchematic | null | undefined;
  schematicReady: boolean;
  backgroundRefresh: boolean;
  layout: {
    bandEmpty: boolean;
    gridClass: string;
    tileMode: CompositionTileMode;
    placesStripLayout: PlacesStripLayout;
    showQualifiers: boolean;
    showTeams: boolean;
    showContentEmpty: boolean;
    showPopulationColumn: boolean;
    showPlaceAssignment: boolean;
    showDrawColumn: boolean;
    sharedPopulationGauge: boolean;
  };
  /** Content built by the fiche and placed by the band. */
  slots: {
    emptyAction: ReactNode;
    qualifiersEyebrow: ReactNode;
    composeToolbar: ReactNode;
    populationGauge: ReactNode;
    capacityBanner: ReactNode;
  };
  qualifiers: {
    feedGroups: CompositionQualifierFeedGroup[];
  };
  teams: {
    rows: CompositionTeamRow[] | null;
    provenanceByEntryId: ReadonlyMap<string, CompositionTeamProvenance>;
    placedEntryIds: ReadonlySet<string>;
    placeProjections: ReadonlyMap<string, EntryPlaceProjection>;
    hasListContent: boolean;
    presentation: TeamsSectionRuntimePresentation;
    canCompose: boolean;
    composeActionLabel: string;
  };
  operations: {
    placement: PlacementStripProps['placement'];
    materialize: MaterializePresentation | null;
    showPlacement: boolean;
    showDrawCta: boolean;
    showActivateDrawCta: boolean;
    drawApplied: boolean;
  };
  actions: {
    openCompose: (focusSearch: boolean) => void;
    onViewPhase?: (peerId: string) => void;
    renderSourceAction: (group: CompositionQualifierFeedGroup) => ReactNode;
  };
};

export function StructurePhaseCompositionBand({
  stage,
  competitionId,
  structureStages,
  entries,
  schematic,
  schematicReady,
  backgroundRefresh,
  layout,
  slots,
  qualifiers,
  teams,
  operations,
  actions,
}: StructurePhaseCompositionBandProps) {
  const { t } = useTranslation('structure');
  const compositionPrep = shouldShowCompositionPrepActions(layout.tileMode);
  const applicable = stage.applicableQualificationSources ?? [];
  const applicableProgression = stage.applicableProgressionSources ?? [];
  const blocked = stage.blockedInboundSources ?? [];
  const showInboundBanner =
    !layout.showQualifiers &&
    stage.status !== 'Completed' &&
    (applicable.length > 0 ||
      applicableProgression.length > 0 ||
      blocked.length > 0);
  const inboundBanner = showInboundBanner ? (
    <section
      id="composition-qualifiers"
      tabIndex={-1}
      className="structure-phase-composition__section structure-composition-qualifiers__banner"
      aria-labelledby="composition-qualifiers-heading"
    >
      <PanelHead
        id="composition-qualifiers-heading"
        density="inset"
        titleStyle="section"
        icon={<ArrowRightIcon size="sm" />}
        title={
          applicable.length > 0 || applicableProgression.length > 0
            ? t('composition.qualifiers.arrivalsToApply')
            : t('composition.qualifiers.arrivalsBlocked')
        }
      />
      <InboundQualificationActions
        competitionId={competitionId}
        destinationStageId={stage.stageId}
        applicable={applicable}
        blocked={blocked.filter((source) => source.kind === 'Qualification')}
      />
      {applicableProgression.map((source) => (
        <InboundProgressionAction
          key={source.stageId}
          competitionId={competitionId}
          source={source}
        />
      ))}
      {blocked
        .filter((source) => source.kind === 'Progression')
        .flatMap((source) =>
          source.reasons.map((reason, index) => (
            <p
              key={`${source.stageId}-${reason.code}-${reason.blockedStageId}-${index}`}
              className="structure-composition-qualifiers__hint"
            >
              {blockedInboundReasonText(t, reason, stage.stageId)}
            </p>
          )),
        )}
    </section>
  ) : null;
  if (layout.bandEmpty) {
    return (
      <>
        {inboundBanner}
        <EmptyState
          variant="idle"
          iconSize="lg"
          icon={<EmptySelectionIcon />}
          action={slots.emptyAction}
        >
          {t('entries.emptyCompositionBandHint')}
        </EmptyState>
      </>
    );
  }

  return (
    <div className={layout.gridClass}>
      {inboundBanner}
      {layout.showQualifiers ? (
        <section
          id="composition-qualifiers"
          tabIndex={-1}
          className="structure-phase-composition__section"
          aria-labelledby="composition-qualifiers-heading"
        >
          <PanelHead
            id="composition-qualifiers-heading"
            density="inset"
            titleStyle="section"
            icon={<ArrowRightIcon size="sm" />}
            iconRefreshing={backgroundRefresh}
            title={t('population.sectionSources')}
            aside={slots.qualifiersEyebrow}
            metaVariant="count"
            actions={
              compositionPrep && !layout.showTeams
                ? slots.composeToolbar
                : undefined
            }
          />
          <CompositionQualifiersPanel
            groups={qualifiers.feedGroups}
            inboundComposition={stage.inboundComposition}
            entries={entries}
            formatKind={stage.formatKind}
            entryPlaceProjections={teams.placeProjections}
            schematic={schematic}
            resolutionOccupants={stage.resolutionOccupants}
            onViewPhase={actions.onViewPhase}
            renderGroupAction={actions.renderSourceAction}
            destinationStageId={stage.stageId}
            blockedInboundSources={stage.blockedInboundSources}
          />
          {slots.populationGauge &&
          !layout.sharedPopulationGauge &&
          layout.showQualifiers &&
          !layout.showTeams &&
          !layout.showContentEmpty
            ? slots.populationGauge
            : null}
        </section>
      ) : null}

      {layout.showQualifiers &&
      (layout.showPopulationColumn ||
        layout.showPlaceAssignment ||
        layout.showDrawColumn) ? (
        <GradientSeparator
          orientation="responsive"
          className="structure-phase-composition__sep structure-phase-composition__sep--population"
        />
      ) : null}

      {layout.showTeams ? (
        <section
          id="rail-entries"
          className="structure-phase-composition__section"
          aria-labelledby="composition-teams-heading"
        >
          <PanelHead
            id="composition-teams-heading"
            density="inset"
            titleStyle="section"
            icon={<TeamsIcon size="sm" />}
            iconRefreshing={backgroundRefresh}
            title={t('population.sectionAffectation')}
            actions={
              compositionPrep && teams.canCompose ? (
                <Tooltip content={teams.composeActionLabel}>
                  <Button
                    variant="ghost"
                    iconOnly
                    iconDensity="compact"
                    aria-label={teams.composeActionLabel}
                    onClick={() => actions.openCompose(false)}
                    icon={
                      teams.hasListContent ? (
                        <PencilIcon size="sm" />
                      ) : (
                        <PlusIcon size="sm" />
                      )
                    }
                  />
                </Tooltip>
              ) : undefined
            }
          />
          {teams.presentation.kind === 'empty' ? (
            <EmptyState
              variant="idle"
              icon={<EmptySelectionIcon size="lg" />}
              title={t('composition.tile.engagedPoolEmpty')}
            />
          ) : teams.presentation.kind === 'undetermined' ? (
            <EmptyState variant="idle" icon={<EmptySelectionIcon size="lg" />}>
              <p className="structure-entries__engaged-undetermined-title">
                {t('composition.tile.engagedPoolUndeterminedTitle')}
              </p>
              <p className="structure-entries__engaged-undetermined-body">
                {t('composition.tile.engagedPoolUndeterminedBody')}
              </p>
            </EmptyState>
          ) : (
            <RootEntriesRail
              variant="composition-band"
              stage={stage}
              entries={entries}
              formatKind={stage.formatKind}
              placedEntryIds={teams.placedEntryIds}
              entryPlaceProjections={teams.placeProjections}
              schematicReady={schematicReady}
              schematic={schematic}
              inboundComposition={stage.inboundComposition}
              compositionTileMode={layout.tileMode}
              entryProvenanceByEntryId={teams.provenanceByEntryId}
              compositionTeamRows={teams.rows}
              suppressRuntimeEmptyPresentation
            />
          )}
          {slots.capacityBanner}
          {slots.populationGauge &&
          layout.showTeams &&
          !layout.sharedPopulationGauge
            ? slots.populationGauge
            : null}
        </section>
      ) : null}

      {layout.sharedPopulationGauge ? slots.populationGauge : null}

      {layout.showContentEmpty && !layout.showTeams ? (
        <section
          className="structure-phase-composition__section structure-phase-composition__section--population-empty"
          aria-label={t('entries.emptyCompositionBandHint')}
        >
          <EmptyState
            variant="idle"
            icon={<EmptySelectionIcon size="lg" />}
            action={slots.emptyAction}
          >
            {t('entries.emptyCompositionBandHint')}
          </EmptyState>
          {slots.populationGauge ? slots.populationGauge : null}
        </section>
      ) : null}

      {layout.showPopulationColumn &&
      (layout.showPlaceAssignment || layout.showDrawColumn) ? (
        <GradientSeparator
          orientation="responsive"
          className="structure-phase-composition__sep structure-phase-composition__sep--before-manual-entries"
        />
      ) : null}

      {layout.showPlaceAssignment ? (
        <section
          className="structure-phase-composition__section structure-phase-composition__section--manual-entries"
          aria-labelledby="composition-place-assignment-heading"
        >
          <PanelHead
            id="composition-place-assignment-heading"
            density="inset"
            titleStyle="section"
            icon={<LayersIcon size="sm" />}
            iconRefreshing={backgroundRefresh}
            title={t('fiche.composition.placeAssignment')}
          />
          <div className="structure-phase-operational-bar">
            <section
              className="structure-fiche-section structure-fiche-section--operational"
              aria-label={t('fiche.section.phaseState')}
            >
              <StructurePhaseOperationalStrip
                layoutVariant="composition"
                placesStripLayout={layout.placesStripLayout}
                placement={operations.placement}
                showPlaces={operations.showPlacement}
                showDraw={
                  operations.showDrawCta || operations.showActivateDrawCta
                }
                competitionId={competitionId}
                stage={stage}
                structureStages={structureStages}
                presentation={operations.materialize}
                structureHubBackgroundRefresh={backgroundRefresh}
                drawApplied={operations.drawApplied}
              />
            </section>
          </div>
        </section>
      ) : null}

      {layout.showDrawColumn ? (
        <div className="structure-phase-composition__section structure-phase-composition__section--composition-draw">
          <PanelHead
            density="inset"
            titleStyle="section"
            icon={<DrawPendingIcon size="sm" />}
            iconRefreshing={backgroundRefresh}
            title={t('fiche.operational.cluster.draw')}
          />
          <div className="structure-phase-operational-bar">
            <div className="structure-fiche-section structure-fiche-section--operational">
              <StructurePhaseOperationalStrip
                layoutVariant="composition"
                placesStripLayout="full"
                compositionDrawColumnHead
                placement={operations.placement}
                showPlaces={false}
                showDraw={true}
                competitionId={competitionId}
                stage={stage}
                structureStages={structureStages}
                presentation={operations.materialize}
                structureHubBackgroundRefresh={backgroundRefresh}
                drawApplied={operations.drawApplied}
              />
            </div>
          </div>
        </div>
      ) : null}
    </div>
  );
}

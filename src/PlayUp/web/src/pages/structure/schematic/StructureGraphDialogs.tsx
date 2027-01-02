import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useId, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import {
  addCompetitionStage,
  fetchStageOverview,
  insertCompetitionStage,
  rebuildStageStructure,
  removeCompetitionStage,
  replaceCupShape,
  setGroupCapacity,
} from '../../../api';
import { Alert, Button } from '@myclub/design-system';
import { ChoiceTile } from '@myclub/design-system';
import { ChoiceTileGroup } from '@myclub/design-system';
import { ConfirmDialog } from '@myclub/design-system';
import { Dialog } from '@myclub/design-system';
import { Field } from '@myclub/design-system';
import { TextInput } from '@myclub/design-system';
import { useClearMutationsOnOpen } from '@myclub/design-system';
import { useSyncWhen } from '@myclub/design-system';
import { useDiscardConfirm } from '@myclub/design-system';
import {
  ChampionshipFormatIcon,
  CupFormatIcon,
  EmptySelectionIcon,
  GroupsFormatIcon,
  PlusIcon,
  StructureIcon,
  SwissFormatIcon,
  TrashIcon,
} from '../../../playup-ui/icons/contentIcons';
import { CloseIcon } from '../../../playup-ui/icons/shellIcons';
import { structureFormatKindLabel } from '../../../i18n/enumLabels';
import { queryKeys } from '../../../queryKeys';
import { EmptyState, MutationError, PendingLabel } from '../../../ui';
import type {
  StageInsertPosition,
  StructureFormatKind,
  StructureStageHubSummary,
  StructureView,
} from '../../../types';
import { AddPhaseFormatParams } from './AddPhaseFormatParams';
import { CupTreeFormatParams } from './CupTreeFormatParams';
import { scheduleStructureRefresh } from '../shared/structureInvalidation';
import { StructureProgressionDialog } from '../intents/StructureProgressionDialog';
import { StructureQualificationDialog } from '../intents/StructureQualificationDialog';
import {
  defaultSkeletonForm,
  skeletonFromStage,
  skeletonGroupCapacities,
  skeletonGroupsConfigEqual,
  skeletonPayload,
  skeletonStepValid,
} from './structureSkeletonForm';
import { insertSplitsLinkedPhases } from '../../../model/structure/schematic/structureInsertLinkedPhases';
import { countInboundQualProgRules } from '../../../model/structure/intents/structureStageQualProgProjection';

const ADD_PHASE_FORMATS: StructureFormatKind[] = [
  'Championship',
  'Groups',
  'Cup',
  'Swiss',
];

function addPhaseFormatIcon(format: StructureFormatKind) {
  switch (format) {
    case 'Championship':
      return <ChampionshipFormatIcon size="sm" />;
    case 'Groups':
      return <GroupsFormatIcon size="sm" />;
    case 'Cup':
      return <CupFormatIcon size="sm" />;
    case 'Swiss':
      return <SwissFormatIcon size="sm" />;
  }
}

/** Thin wrapper — Progression authoring lives in StructureProgressionDialog. */
export function ProgressionRulesDialog({
  data,
  stage,
  open,
  onClose,
  openedFromDestinationStageId = null,
}: {
  data: StructureView;
  stage: StructureStageHubSummary;
  open: boolean;
  onClose: () => void;
  openedFromDestinationStageId?: string | null;
}) {
  return (
    <StructureProgressionDialog
      key={stage.stageId}
      data={data}
      stage={stage}
      open={open}
      onClose={onClose}
      openedFromDestinationStageId={openedFromDestinationStageId}
    />
  );
}

export function AddPhaseDialog({
  competitionId,
  structureStages = [],
  open,
  onClose,
  onCreated,
  placement = null,
  anchorName = '',
  competitionMaximumTeams = null,
}: {
  competitionId: string;
  structureStages?: readonly StructureStageHubSummary[];
  competitionMaximumTeams?: number | null;
  open: boolean;
  onClose: () => void;
  /** Called after a successful create so the hub can select the new phase. */
  onCreated?: (stageId: string) => void;
  /** When set, birth is positioned against this anchor. Append stays the default. */
  placement?: {
    anchorStageId: string;
    position: StageInsertPosition;
  } | null;
  anchorName?: string;
}) {
  const { t } = useTranslation('structure');
  const { t: tCommon } = useTranslation('common');
  const formId = useId();
  const nameId = useId();
  const queryClient = useQueryClient();
  const [name, setName] = useState('');
  const [formatPicked, setFormatPicked] = useState(false);
  const [skeleton, setSkeleton] = useState(defaultSkeletonForm());

  const dirty = name.trim().length > 0 || formatPicked;
  const {
    discardOpen,
    requestClose: requestDiscardClose,
    cancelDiscard,
    confirmDiscard,
    resetDiscard,
  } = useDiscardConfirm(dirty, onClose);

  const placementKey = placement
    ? `${placement.anchorStageId}:${placement.position}`
    : 'append';
  useSyncWhen(open, `add-phase:${placementKey}`, () => {
    setName('');
    setFormatPicked(false);
    setSkeleton(defaultSkeletonForm());
    resetDiscard();
  });

  const birthPayload = {
    format: skeleton.format,
    name: name.trim(),
    ...skeletonPayload(skeleton),
  };
  const mutation = useMutation({
    mutationFn: () =>
      placement
        ? insertCompetitionStage(competitionId, {
            ...birthPayload,
            anchorStageId: placement.anchorStageId,
            position: placement.position,
          })
        : addCompetitionStage(competitionId, birthPayload),
    onSuccess: (response) => {
      queryClient.setQueryData(
        queryKeys.competitions.structure(competitionId),
        response.structure,
      );
      onClose();
      onCreated?.(response.stageId);
      scheduleStructureRefresh(queryClient, competitionId, ['graph']);
    },
  });

  useClearMutationsOnOpen(open, mutation);

  const canSubmit =
    name.trim().length > 0 && formatPicked && skeletonStepValid(skeleton);
  const splitsLinkedPhases =
    placement !== null && insertSplitsLinkedPhases(structureStages, placement);

  function requestClose() {
    requestDiscardClose(mutation.isPending);
  }

  return (
    <>
      <Dialog
        open={open}
        onClose={requestClose}
        title={
          placement ? t('graph.insertPhaseTitle') : t('graph.addPhaseTitle')
        }
        description={
          placement
            ? t('graph.insertPhaseLede', {
                position: t(
                  placement.position === 'Before'
                    ? 'graph.positionBefore'
                    : 'graph.positionAfter',
                ),
                anchor: anchorName,
              })
            : t('skeleton.wizardIdentityLede')
        }
        closeLabel={tCommon('close')}
        closeDisabled={mutation.isPending || discardOpen}
        trapFocus={!discardOpen}
        size="md"
        footer={
          <>
            <Button
              variant="ghost"
              disabled={mutation.isPending || discardOpen}
              onClick={requestClose}
              icon={<CloseIcon size="sm" />}
            >
              {tCommon('cancel')}
            </Button>
            <Button
              type="submit"
              form={formId}
              variant="primary"
              disabled={!canSubmit || mutation.isPending}
              icon={mutation.isPending ? undefined : <PlusIcon size="sm" />}
            >
              {mutation.isPending ? (
                <PendingLabel>{t('working')}</PendingLabel>
              ) : placement ? (
                t('graph.insertPhaseSubmit')
              ) : (
                t('graph.addPhaseSubmit')
              )}
            </Button>
          </>
        }
        footerStatus={
          mutation.isError ? (
            <MutationError
              error={mutation.error}
              structureStages={structureStages}
            />
          ) : null
        }
      >
        <form
          id={formId}
          className="structure-add-phase"
          onSubmit={(event: FormEvent) => {
            event.preventDefault();
            if (!canSubmit || mutation.isPending) {
              return;
            }
            mutation.mutate();
          }}
        >
          {splitsLinkedPhases ? (
            <Alert tone="warning" role="status">
              {t('graph.insertLinkedPhasesWarning')}
            </Alert>
          ) : null}

          <Field label={t('graph.phaseName')} htmlFor={nameId} required>
            <TextInput
              id={nameId}
              value={name}
              onChange={(event) => setName(event.target.value)}
              placeholder={t('structure.stageNamePlaceholder')}
              required
              autoFocus
            />
          </Field>

          <ChoiceTileGroup
            className="structure-dialog-scope-tiles"
            data-count="4"
            aria-label={t('skeleton.phaseType')}
          >
            {ADD_PHASE_FORMATS.map((format) => (
              <ChoiceTile
                key={format}
                label={structureFormatKindLabel(format)}
                description={t(`skeleton.formatTile.${format}`)}
                leading={addPhaseFormatIcon(format)}
                selected={formatPicked && skeleton.format === format}
                onChange={(selected) => {
                  if (!selected) return;
                  setFormatPicked(true);
                  setSkeleton(
                    defaultSkeletonForm(format, competitionMaximumTeams),
                  );
                }}
              />
            ))}
          </ChoiceTileGroup>

          <div
            className="structure-add-phase__props"
            data-filled={formatPicked ? 'true' : 'false'}
          >
            {formatPicked ? (
              <>
                <p
                  className="structure-add-phase__format-consequence"
                  role="status"
                >
                  {t('skeleton.formatConsequence')}
                </p>
                <AddPhaseFormatParams
                  state={skeleton}
                  onChange={setSkeleton}
                  competitionMaximumTeams={competitionMaximumTeams}
                />
              </>
            ) : (
              <EmptyState
                variant="idle"
                icon={<EmptySelectionIcon size="lg" />}
                title={t('skeleton.formatAwaitingTitle')}
              >
                {t('skeleton.formatAwaitingType')}
              </EmptyState>
            )}
          </div>
        </form>
      </Dialog>
      <ConfirmDialog
        open={discardOpen}
        title={t('skeleton.discardTitle')}
        message={t('skeleton.discardMessage')}
        confirmLabel={t('skeleton.discardConfirm')}
        cancelLabel={tCommon('cancel')}
        closeLabel={tCommon('close')}
        onCancel={cancelDiscard}
        onConfirm={confirmDiscard}
      />
    </>
  );
}

export function EditSkeletonDialog({
  data,
  stage,
  open,
  onClose,
}: {
  data: StructureView;
  stage: StructureStageHubSummary;
  open: boolean;
  onClose: () => void;
}) {
  const { t } = useTranslation('structure');
  const { t: tCommon } = useTranslation('common');
  const formId = useId();
  const queryClient = useQueryClient();
  const format = (stage.formatKind ?? 'Championship') as StructureFormatKind;
  const [baseline, setBaseline] = useState(() =>
    skeletonFromStage(stage, data.structure.matchGenerationFormat),
  );
  const [skeleton, setSkeleton] = useState(baseline);

  const dirty = !skeletonFormEqual(skeleton, baseline);
  const {
    discardOpen,
    requestClose: requestDiscardClose,
    cancelDiscard,
    confirmDiscard,
    resetDiscard,
  } = useDiscardConfirm(dirty, onClose);

  useSyncWhen(
    open,
    `${stage.stageId}:${data.structure.matchGenerationFormat}`,
    () => {
      const next = skeletonFromStage(
        stage,
        data.structure.matchGenerationFormat,
      );
      setBaseline(next);
      setSkeleton(next);
      resetDiscard();
    },
  );

  const cupShapeEdit = stage.cupShape != null && stage.matchCount === 0;
  const cupFirstRoundChanged =
    cupShapeEdit &&
    skeleton.firstRoundConfrontations !== baseline.firstRoundConfrontations;
  const cupShapeMetadataOnlyEdit = cupShapeEdit && !cupFirstRoundChanged;
  const cupLegacyWithoutTreeEdit = format === 'Cup' && stage.cupShape == null;
  const overviewQuery = useQuery({
    queryKey: queryKeys.stages.detail(stage.stageId),
    queryFn: () => fetchStageOverview(stage.stageId),
    enabled: open && format === 'Groups',
  });
  const capacityOnlyEdit =
    format === 'Groups' &&
    skeleton.groupCount === baseline.groupCount &&
    skeleton.matchGenerationFormat === baseline.matchGenerationFormat;

  const mutation = useMutation({
    mutationFn: async () => {
      if (cupShapeMetadataOnlyEdit) {
        await replaceCupShape(stage.stageId, {
          roundCount: skeleton.cupRoundCount,
          thirdPlace: skeleton.thirdPlace,
        });
        return null;
      }
      if (capacityOnlyEdit) {
        const overview =
          overviewQuery.data ?? (await fetchStageOverview(stage.stageId));
        const groups = overview.groups ?? [];
        const next = skeletonGroupCapacities(skeleton);
        if (groups.length !== next.length) {
          return rebuildStageStructure(stage.stageId, {
            format: skeleton.format,
            stageName: null,
            ...skeletonPayload(skeleton),
          });
        }
        for (let index = 0; index < groups.length; index += 1) {
          const group = groups[index]!;
          const capacity = next[index]!;
          if (group.capacity !== capacity) {
            await setGroupCapacity(stage.stageId, group.id, capacity);
          }
        }
        return null;
      }
      return rebuildStageStructure(stage.stageId, {
        format: skeleton.format,
        stageName: null,
        ...skeletonPayload(skeleton),
      });
    },
    onSuccess: (response) => {
      if (response) {
        queryClient.setQueryData(
          queryKeys.competitions.structure(data.competitionId),
          response.structure,
        );
      }
      onClose();
      scheduleStructureRefresh(queryClient, data.competitionId, ['graph']);
    },
    onError: () => {
      scheduleStructureRefresh(queryClient, data.competitionId, ['graph']);
    },
  });

  useClearMutationsOnOpen(open, mutation);

  const canSubmit =
    skeletonStepValid(skeleton) &&
    (!capacityOnlyEdit || overviewQuery.isSuccess || overviewQuery.isError);

  function requestClose() {
    requestDiscardClose(mutation.isPending);
  }

  return (
    <>
      <Dialog
        open={open}
        onClose={requestClose}
        title={t('skeleton.editTitle', { phase: stage.name })}
        description={t('skeleton.editLede')}
        closeLabel={tCommon('close')}
        closeDisabled={mutation.isPending || discardOpen}
        trapFocus={!discardOpen}
        size="md"
        footer={
          <>
            <Button
              variant="ghost"
              disabled={mutation.isPending || discardOpen}
              onClick={requestClose}
              icon={<CloseIcon size="sm" />}
            >
              {tCommon('cancel')}
            </Button>
            <Button
              type="submit"
              form={formId}
              variant="primary"
              disabled={
                !canSubmit ||
                (cupLegacyWithoutTreeEdit && !dirty) ||
                (cupFirstRoundChanged && !dirty) ||
                mutation.isPending
              }
              icon={
                mutation.isPending ||
                cupShapeMetadataOnlyEdit ||
                capacityOnlyEdit ? undefined : (
                  <StructureIcon size="sm" />
                )
              }
            >
              {mutation.isPending ? (
                <PendingLabel>{t('structure.configuring')}</PendingLabel>
              ) : cupShapeMetadataOnlyEdit || capacityOnlyEdit ? (
                t(
                  capacityOnlyEdit
                    ? 'structure.capacitySaveSubmit'
                    : 'cupShape.saveSubmit',
                )
              ) : (
                t('cupShape.rebuildSubmit')
              )}
            </Button>
          </>
        }
        footerStatus={
          mutation.isError ? (
            <MutationError
              error={mutation.error}
              structureStages={data.stages}
            />
          ) : null
        }
      >
        <form
          id={formId}
          className="structure-edit-forme"
          onSubmit={(event: FormEvent) => {
            event.preventDefault();
            if (
              !canSubmit ||
              (cupLegacyWithoutTreeEdit && !dirty) ||
              (cupFirstRoundChanged && !dirty) ||
              mutation.isPending
            ) {
              return;
            }
            mutation.mutate();
          }}
        >
          <ChoiceTileGroup
            className="structure-dialog-scope-tiles"
            data-count="1"
            aria-label={t('skeleton.phaseType')}
          >
            <ChoiceTile
              label={structureFormatKindLabel(format)}
              description={t(`skeleton.formatTile.${format}`)}
              leading={addPhaseFormatIcon(format)}
              selected
              disabled
              onChange={() => undefined}
            />
          </ChoiceTileGroup>

          {cupShapeEdit ? (
            <CupTreeFormatParams
              state={skeleton}
              onChange={setSkeleton}
              competitionMaximumTeams={data.regulation.maximumTeams}
            />
          ) : (
            <AddPhaseFormatParams
              state={skeleton}
              onChange={setSkeleton}
              competitionMaximumTeams={data.regulation.maximumTeams}
            />
          )}

          <Alert tone="warning" role="status">
            {cupFirstRoundChanged
              ? t('structure.rebuildImpact')
              : cupShapeMetadataOnlyEdit
                ? t('cupShape.editImpact')
                : capacityOnlyEdit
                  ? t('structure.capacityEditImpact')
                  : t('structure.rebuildImpact')}
          </Alert>
        </form>
      </Dialog>
      <ConfirmDialog
        open={discardOpen}
        title={t('skeleton.editDiscardTitle')}
        message={t('skeleton.editDiscardMessage')}
        confirmLabel={t('skeleton.discardConfirm')}
        cancelLabel={tCommon('cancel')}
        closeLabel={tCommon('close')}
        danger
        onCancel={cancelDiscard}
        onConfirm={confirmDiscard}
      />
    </>
  );
}

function skeletonFormEqual(
  a: ReturnType<typeof defaultSkeletonForm>,
  b: ReturnType<typeof defaultSkeletonForm>,
): boolean {
  const groupsEqual =
    a.format !== 'Groups' ||
    (skeletonGroupsConfigEqual(a, b) &&
      a.matchGenerationFormat === b.matchGenerationFormat);
  return (
    a.format === b.format &&
    groupsEqual &&
    a.bracketSize === b.bracketSize &&
    a.swissRoundCount === b.swissRoundCount &&
    (a.format === 'Groups' ||
      a.matchGenerationFormat === b.matchGenerationFormat) &&
    a.swissTeamCount === b.swissTeamCount &&
    a.firstRoundConfrontations === b.firstRoundConfrontations &&
    a.cupRoundCount === b.cupRoundCount &&
    a.thirdPlace === b.thirdPlace
  );
}

export function RemovePhaseDialog({
  data,
  stage,
  open,
  onClose,
}: {
  data: StructureView;
  stage: StructureStageHubSummary;
  open: boolean;
  onClose: () => void;
}) {
  const { t } = useTranslation('structure');
  const { t: tCommon } = useTranslation('common');
  const queryClient = useQueryClient();

  const { qual: inboundQual, prog: inboundProg } = countInboundQualProgRules(
    data.stages,
    stage.stageId,
    stage.stageId,
  );

  const mutation = useMutation({
    mutationFn: () => removeCompetitionStage(data.competitionId, stage.stageId),
    onSuccess: (response) => {
      queryClient.setQueryData(
        queryKeys.competitions.structure(data.competitionId),
        response.structure,
      );
      onClose();
      scheduleStructureRefresh(queryClient, data.competitionId, ['graph']);
    },
  });

  useClearMutationsOnOpen(open, mutation);

  return (
    <Dialog
      open={open}
      onClose={onClose}
      title={t('graph.removePhaseTitle')}
      closeLabel={tCommon('close')}
      closeDisabled={mutation.isPending}
      footer={
        <>
          <Button
            variant="ghost"
            disabled={mutation.isPending}
            onClick={onClose}
            icon={<CloseIcon size="sm" />}
          >
            {tCommon('cancel')}
          </Button>
          <Button
            variant="destructive"
            disabled={mutation.isPending}
            onClick={() => mutation.mutate()}
            icon={mutation.isPending ? undefined : <TrashIcon size="sm" />}
          >
            {mutation.isPending ? (
              <PendingLabel>{t('working')}</PendingLabel>
            ) : (
              t('graph.removePhaseSubmit')
            )}
          </Button>
        </>
      }
      footerStatus={
        mutation.isError ? (
          <MutationError error={mutation.error} structureStages={data.stages} />
        ) : null
      }
    >
      <p>{t('graph.removePhaseBody', { name: stage.name })}</p>
      <p className="structure-issues__hint">
        {t('graph.removePhaseStructure')}
      </p>
      {(inboundQual > 0 || inboundProg > 0) && (
        <p className="structure-issues__hint">
          {t('graph.removePhaseImpact', {
            qualification: inboundQual,
            progression: inboundProg,
          })}
        </p>
      )}
    </Dialog>
  );
}

export function QualificationRulesDialog({
  data,
  stage,
  open,
  onClose,
  openedFromDestinationStageId = null,
}: {
  data: StructureView;
  stage: StructureStageHubSummary;
  open: boolean;
  onClose: () => void;
  /** Stage card when the dialog was opened from destination Population. */
  openedFromDestinationStageId?: string | null;
}) {
  return (
    <StructureQualificationDialog
      key={stage.stageId}
      data={data}
      stage={stage}
      open={open}
      onClose={onClose}
      openedFromDestinationStageId={openedFromDestinationStageId}
    />
  );
}

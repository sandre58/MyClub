import { useMutation, useQueryClient } from '@tanstack/react-query';
import {
  useId,
  useMemo,
  useState,
  type SubmitEvent,
  type ReactNode,
} from 'react';
import { useTranslation } from 'react-i18next';
import { replaceCompetitionRegulation } from '../../api';
import { Button } from '@myclub/design-system';
import { ChoiceSwatch, ChoiceTile } from '@myclub/design-system';
import { ConfirmDialog } from '@myclub/design-system';
import { Dialog } from '@myclub/design-system';
import { Field } from '@myclub/design-system';
import { FormGroup } from '@myclub/design-system';
import { FormSection } from '@myclub/design-system';
import { InputNumber } from '@myclub/design-system';
import {
  OutcomePoints,
  OutcomePointsCard,
} from '../../playup-ui/components/OutcomePoints';
import { pointsBaremeWarning } from '../../playup-ui/components/pointsBaremeWarning';
import { ReorderList } from '@myclub/design-system';
import { Select } from '@myclub/design-system';
import { SwitchPanel } from '@myclub/design-system';
import { useClearMutationsOnOpen } from '@myclub/design-system';
import { useDiscardConfirm } from '@myclub/design-system';
import {
  CheckIcon,
  CrossIcon,
  EqualIcon,
  MinusIcon,
  OverviewAttentionIcon,
  PersonIcon,
  PlusIcon,
  TrophyIcon,
} from '../../playup-ui/icons/contentIcons';
import {
  ClassementsNavIcon,
  CloseIcon,
  MatchesNavIcon,
  RegulationNavIcon,
} from '../../playup-ui/icons/shellIcons';
import { MutationError, PendingLabel } from '../../ui';
import type {
  DisciplinaryType,
  HeadToHeadMode,
  StructureView,
  RankingCriterion,
  RegulationForm,
  ReplaceRegulationRequest,
} from '../../types';
import {
  invalidateStructureQueries,
  scheduleStructureRefresh,
} from '../structure/shared/structureInvalidation';
import { queryKeys } from '../../queryKeys';
import {
  isContentStale,
  isQueryFresh,
  useServerDraft,
} from '../../shell/useServerDraft';
import {
  buildRegulationImpactPreview,
  type FamilyImpactLine,
  type HeritablePartKey,
  type RegulationImpactPreview,
} from './regulationImpact';
import {
  ALL_RANKING_CRITERIA,
  DEFAULT_RANKING_CRITERIA,
  criteriaIncludeHeadToHead,
  normalizeCriteria,
  normalizeHeadToHeadMode,
} from '../classements/standingCriteria';
import { MAX_COMPETITION_TEAMS } from './regulationEntryRules';
import type { DynamicTranslate } from '../../i18n/dynamicTranslate';
import './regulation.css';

const CARD_SWATCH: Record<DisciplinaryType, string> = {
  Yellow: '#F5C518',
  Red: '#E11D48',
  White: '#F8FAFC',
};

function formFromView(data: StructureView): RegulationForm {
  const regulation = data.regulation;
  return {
    minimumTeams: regulation.minimumTeams,
    maximumTeams: regulation.maximumTeams,
    durationPerPeriod: regulation.durationPerPeriod,
    numberOfPeriods: regulation.numberOfPeriods,
    halfTimeDuration: regulation.halfTimeDuration ?? 15,
    winPoints: regulation.winPoints,
    drawPoints: regulation.drawPoints,
    lossPoints: regulation.lossPoints,
    forfeitWinnerGoals: regulation.forfeitWinnerGoals ?? 3,
    forfeitLoserGoals: regulation.forfeitLoserGoals ?? 0,
    allowedTypes: [...(regulation.allowedTypes ?? [])],
    rankingCriteria: normalizeCriteria(regulation.rankingCriteria),
    headToHeadMode: normalizeHeadToHeadMode(regulation.headToHeadMode),
    hasExtraTime: regulation.hasExtraTime === true,
    extraTimeDurationPerPeriod: regulation.extraTimeDurationPerPeriod ?? 15,
    extraTimeNumberOfPeriods: regulation.extraTimeNumberOfPeriods ?? 2,
    hasPenaltyShootout: regulation.hasPenaltyShootout === true,
    penaltyInitialKicksPerTeam: regulation.penaltyInitialKicksPerTeam ?? 5,
  };
}

/** Normalize for dirty compare — criteria order + sorted allowedTypes. */
function stableForm(form: RegulationForm): RegulationForm {
  return {
    ...form,
    rankingCriteria: normalizeCriteria(form.rankingCriteria),
    allowedTypes: [...(form.allowedTypes ?? [])].sort(),
  };
}

function forfeitScoreError(
  winner: number | null | undefined,
  loser: number | null | undefined,
  t: (key: string) => string,
): string | undefined {
  if (winner == null || loser == null) {
    return undefined;
  }
  if (winner <= loser) {
    return t('editor.forfeitScoreError');
  }
  return undefined;
}

function familyDetail(
  line: FamilyImpactLine,
  t: (key: string) => string,
): string {
  return line.changedParts
    .map((part: HeritablePartKey) => t(`editor.impact.part.${part}`))
    .join(t('editor.impact.detailSeparator'));
}

function buildImpactMessage(
  preview: RegulationImpactPreview,
  t: DynamicTranslate,
): ReactNode {
  return (
    <div className="regulation-impact">
      {preview.demotesToDraft ? (
        <section
          className="regulation-impact__section"
          aria-label={t('editor.impact.competitionState')}
        >
          <h4 className="regulation-impact__heading">
            {t('editor.impact.competitionState')}
          </h4>
          <p className="regulation-impact__consequence regulation-impact__consequence--attention">
            <span
              className="regulation-impact__consequence-icon"
              aria-hidden="true"
            >
              <OverviewAttentionIcon size="sm" />
            </span>
            <span>{t('editor.impact.demotesToDraft')}</span>
          </p>
        </section>
      ) : null}

      {preview.competitionOnly.entry || preview.competitionOnly.discipline ? (
        <section
          className="regulation-impact__section"
          aria-label={t('editor.impact.frame')}
        >
          <h4 className="regulation-impact__heading">
            {t('editor.impact.frame')}
          </h4>
          {preview.competitionOnly.entry ? (
            <div className="regulation-impact__family-block">
              <p className="regulation-impact__family">
                {t('families.entries')}
              </p>
              <p className="regulation-impact__consequence regulation-impact__consequence--updated">
                <span
                  className="regulation-impact__consequence-icon"
                  aria-hidden="true"
                >
                  <CheckIcon size="sm" />
                </span>
                <span>{t('editor.impact.competitionOnlyLine')}</span>
              </p>
            </div>
          ) : null}
          {preview.competitionOnly.discipline ? (
            <div className="regulation-impact__family-block">
              <p className="regulation-impact__family">
                {t('families.discipline')}
              </p>
              <p className="regulation-impact__consequence regulation-impact__consequence--updated">
                <span
                  className="regulation-impact__consequence-icon"
                  aria-hidden="true"
                >
                  <CheckIcon size="sm" />
                </span>
                <span>{t('editor.impact.competitionOnlyLine')}</span>
              </p>
            </div>
          ) : null}
        </section>
      ) : null}

      {preview.families.length > 0 ? (
        <section
          className="regulation-impact__section"
          aria-label={t('editor.impact.stagesUpdate')}
        >
          <h4 className="regulation-impact__heading">
            {t('editor.impact.stagesUpdate')}
          </h4>
          {preview.families.map((line) => {
            const detail = familyDetail(line, t);
            return (
              <div
                key={line.family}
                className="regulation-impact__family-block"
              >
                <p className="regulation-impact__family">
                  {t(`editor.impact.family.${line.family}`)}
                </p>
                {detail ? (
                  <p className="regulation-impact__changes">{detail}</p>
                ) : null}
                {line.inherit > 0 ? (
                  <p className="regulation-impact__consequence regulation-impact__consequence--updated">
                    <span
                      className="regulation-impact__consequence-icon"
                      aria-hidden="true"
                    >
                      <CheckIcon size="sm" />
                    </span>
                    <span>
                      {t('editor.impact.updated', { count: line.inherit })}
                    </span>
                  </p>
                ) : null}
                {line.keepOverride > 0 ? (
                  <p className="regulation-impact__consequence regulation-impact__consequence--kept">
                    <span
                      className="regulation-impact__consequence-icon"
                      aria-hidden="true"
                    >
                      <CrossIcon size="sm" />
                    </span>
                    <span>
                      {t('editor.impact.keep', { count: line.keepOverride })}
                    </span>
                  </p>
                ) : null}
                {line.inherit === 0 && line.keepOverride === 0 ? (
                  <p className="regulation-impact__consequence regulation-impact__consequence--none">
                    <span
                      className="regulation-impact__consequence-icon"
                      aria-hidden="true"
                    >
                      <MinusIcon size="sm" />
                    </span>
                    <span>{t('editor.impact.noneUpdated')}</span>
                  </p>
                ) : null}
              </div>
            );
          })}
        </section>
      ) : null}

      {preview.readyDeferred ? (
        <p className="regulation-impact__footnote">
          {t('editor.impact.readyDeferred')}
        </p>
      ) : null}

      {preview.runningIgnored ? (
        <p className="regulation-impact__footnote">
          {t('editor.impact.runningIgnored')}
        </p>
      ) : null}
    </div>
  );
}

/** Shared ReplaceRegulation dialog — Regulation hub + Structure hub. */
export function RegulationEditorDialog({
  data,
  open,
  onClose,
}: {
  data: StructureView;
  open: boolean;
  onClose: () => void;
}) {
  const { t } = useTranslation('regulation');
  const { t: tCommon } = useTranslation('common');
  const queryClient = useQueryClient();
  const formId = useId();
  const [form, setForm] = useState(() => formFromView(data));
  const [baseline, setBaseline] = useState(() => formFromView(data));
  const [expectedVersion, setExpectedVersion] = useState(
    data.regulation.version,
  );
  const [confirmOpen, setConfirmOpen] = useState(false);
  const [pendingPreview, setPendingPreview] =
    useState<RegulationImpactPreview | null>(null);
  const [addCriterion, setAddCriterion] = useState<string | null>(null);

  const isDirty =
    JSON.stringify(stableForm(form)) !== JSON.stringify(stableForm(baseline));

  const {
    discardOpen,
    requestClose: requestDiscardClose,
    cancelDiscard,
    confirmDiscard,
    resetDiscard,
  } = useDiscardConfirm(isDirty, onClose);

  const reloadDraft = useServerDraft(
    open,
    `${data.competitionId}:${JSON.stringify(data.regulation)}`,
    isDirty,
    () => {
      const next = formFromView(data);
      setForm(next);
      setBaseline(next);
      setExpectedVersion(data.regulation.version);
      setConfirmOpen(false);
      setPendingPreview(null);
      setAddCriterion(null);
      resetDiscard();
    },
  );

  const mutation = useMutation({
    mutationFn: () => {
      const body: ReplaceRegulationRequest = {
        ...form,
        rankingCriteria: normalizeCriteria(form.rankingCriteria),
        headToHeadMode: normalizeHeadToHeadMode(form.headToHeadMode),
        extraTimeDurationPerPeriod: form.hasExtraTime
          ? form.extraTimeDurationPerPeriod
          : null,
        extraTimeNumberOfPeriods: form.hasExtraTime
          ? form.extraTimeNumberOfPeriods
          : null,
        penaltyInitialKicksPerTeam: form.hasPenaltyShootout
          ? form.penaltyInitialKicksPerTeam
          : null,
        expectedVersion,
      };
      return replaceCompetitionRegulation(data.competitionId, body);
    },
    onSuccess: () => {
      setConfirmOpen(false);
      setPendingPreview(null);
      onClose();
      scheduleStructureRefresh(queryClient, data.competitionId, [
        'competitionReads',
      ]);
    },
    onError: async (error) => {
      if (!isContentStale(error)) {
        return;
      }
      setConfirmOpen(false);
      setPendingPreview(null);
      await invalidateStructureQueries(queryClient, data.competitionId, [
        'competitionReads',
      ]);
      // A failed refetch keeps the typed input instead of showing old content.
      if (
        isQueryFresh(
          queryClient,
          queryKeys.competitions.structure(data.competitionId),
        )
      ) {
        reloadDraft();
      }
    },
  });

  useClearMutationsOnOpen(open, mutation);
  useClearMutationsOnOpen(confirmOpen && pendingPreview != null, mutation);

  const setNumber = (key: keyof RegulationForm) => (value: number | null) => {
    if (value == null || !Number.isFinite(value)) {
      return;
    }
    setForm((current) => ({ ...current, [key]: value }));
  };

  const baremeWarning = pointsBaremeWarning(
    form.winPoints,
    form.drawPoints,
    form.lossPoints,
    t('editor.pointsBaremeWarning'),
  );
  // Validated instead of adjusted: a bound being typed must not move the other.
  const teamBoundsInvalid = form.minimumTeams > form.maximumTeams;
  const forfeitError = forfeitScoreError(
    form.forfeitWinnerGoals,
    form.forfeitLoserGoals,
    t,
  );
  const forfeitScoreInvalid = forfeitError != null;

  const criteria = form.rankingCriteria ?? DEFAULT_RANKING_CRITERIA;
  const availableCriteria = useMemo(
    () =>
      ALL_RANKING_CRITERIA.filter((criterion) => !criteria.includes(criterion)),
    [criteria],
  );
  const headToHeadEnabled = criteriaIncludeHeadToHead(criteria);
  const headToHeadMode = normalizeHeadToHeadMode(form.headToHeadMode);

  function toggleAllowedType(type: DisciplinaryType) {
    setForm((current) => {
      const selected = current.allowedTypes ?? [];
      const next = selected.includes(type)
        ? selected.filter((item) => item !== type)
        : [...selected, type];
      return { ...current, allowedTypes: next };
    });
  }

  function requestSave() {
    if (
      mutation.isPending ||
      !isDirty ||
      teamBoundsInvalid ||
      forfeitScoreInvalid
    ) {
      return;
    }
    const preview = buildRegulationImpactPreview(
      {
        ...form,
        rankingCriteria: normalizeCriteria(form.rankingCriteria),
        headToHeadMode: normalizeHeadToHeadMode(form.headToHeadMode),
      },
      data,
    );
    if (!preview.hasChanges) {
      // The stored regulation already matches the draft: nothing to confirm.
      mutation.mutate();
      return;
    }
    setPendingPreview(preview);
    setConfirmOpen(true);
  }

  function requestClose() {
    if (confirmOpen) {
      return;
    }
    requestDiscardClose(mutation.isPending);
  }

  return (
    <>
      <Dialog
        open={open}
        onClose={requestClose}
        title={t('editor.title')}
        description={t('editor.subtitle')}
        closeLabel={tCommon('close')}
        closeDisabled={mutation.isPending || confirmOpen || discardOpen}
        trapFocus={!confirmOpen && !discardOpen}
        size="lg"
        footer={
          <>
            <Button
              variant="ghost"
              disabled={mutation.isPending || confirmOpen || discardOpen}
              icon={<CloseIcon size="sm" />}
              onClick={requestClose}
            >
              {tCommon('cancel')}
            </Button>
            <Button
              type="submit"
              form={formId}
              variant="primary"
              disabled={
                mutation.isPending ||
                !isDirty ||
                teamBoundsInvalid ||
                forfeitScoreInvalid
              }
              icon={mutation.isPending ? undefined : <CheckIcon size="sm" />}
            >
              {mutation.isPending ? (
                <PendingLabel>{t('editor.saving')}</PendingLabel>
              ) : (
                t('editor.save')
              )}
            </Button>
          </>
        }
        footerStatus={
          mutation.isError ? <MutationError error={mutation.error} /> : null
        }
      >
        <form
          id={formId}
          className="regulation-editor"
          onSubmit={(event: SubmitEvent) => {
            event.preventDefault();
            requestSave();
          }}
        >
          <div className="regulation-editor__grid">
            <div className="regulation-editor__column">
              <FormSection
                id={`${formId}-entries`}
                title={t('families.entries')}
                description={t('editor.hint.entry')}
                icon={<PersonIcon size="md" />}
              >
                <div className="ds-form--inline">
                  <Field label={t('editor.minimumTeams')} required>
                    <InputNumber
                      value={form.minimumTeams}
                      min={1}
                      max={MAX_COMPETITION_TEAMS}
                      controlsLayout="split"
                      aria-label={t('editor.minimumTeams')}
                      onChange={setNumber('minimumTeams')}
                      required
                    />
                  </Field>
                  <Field
                    label={t('editor.maximumTeams')}
                    message={
                      teamBoundsInvalid
                        ? t('editor.teamBoundsInvalid')
                        : undefined
                    }
                    messageTone="error"
                    required
                  >
                    <InputNumber
                      value={form.maximumTeams}
                      min={1}
                      max={MAX_COMPETITION_TEAMS}
                      controlsLayout="split"
                      aria-label={t('editor.maximumTeams')}
                      invalid={teamBoundsInvalid}
                      onChange={setNumber('maximumTeams')}
                      required
                    />
                  </Field>
                </div>
              </FormSection>

              <FormSection
                id={`${formId}-standing`}
                title={t('families.standing')}
                description={t('editor.hint.points')}
                icon={<ClassementsNavIcon size="md" />}
              >
                <Field
                  label={t('points.heading')}
                  message={baremeWarning}
                  messageTone={baremeWarning ? 'warning' : 'hint'}
                >
                  <OutcomePoints aria-label={t('points.aria')}>
                    <OutcomePointsCard
                      tone="win"
                      label={t('points.win')}
                      icon={<TrophyIcon size="sm" />}
                      value={
                        <InputNumber
                          value={form.winPoints}
                          min={0}
                          max={99}
                          controlsLayout="split"
                          aria-label={t('editor.winPoints')}
                          onChange={setNumber('winPoints')}
                          required
                        />
                      }
                    />
                    <OutcomePointsCard
                      tone="draw"
                      label={t('points.draw')}
                      icon={<EqualIcon size="sm" />}
                      value={
                        <InputNumber
                          value={form.drawPoints}
                          min={0}
                          max={99}
                          controlsLayout="split"
                          aria-label={t('editor.drawPoints')}
                          onChange={setNumber('drawPoints')}
                          required
                        />
                      }
                    />
                    <OutcomePointsCard
                      tone="loss"
                      label={t('points.loss')}
                      icon={<CrossIcon size="sm" />}
                      value={
                        <InputNumber
                          value={form.lossPoints}
                          min={0}
                          max={99}
                          controlsLayout="split"
                          aria-label={t('editor.lossPoints')}
                          onChange={setNumber('lossPoints')}
                          required
                        />
                      }
                    />
                  </OutcomePoints>
                </Field>

                <Field label={t('criteria.heading')}>
                  <p className="ds-field__message ds-field__message--hint">
                    {t('editor.hint.rankingCriteria')}
                  </p>
                  <ReorderList
                    items={criteria}
                    getKey={(item) => item}
                    minMoveIndex={1}
                    canDrag={(item) => item !== 'Points'}
                    canRemove={(item) => item !== 'Points'}
                    onReorder={(next) => {
                      const withoutPoints = next.filter(
                        (item) => item !== 'Points',
                      );
                      setForm((current) => ({
                        ...current,
                        rankingCriteria: ['Points', ...withoutPoints],
                      }));
                    }}
                    onRemove={(item) => {
                      if (item === 'Points') {
                        return;
                      }
                      setForm((current) => ({
                        ...current,
                        rankingCriteria: normalizeCriteria(
                          (current.rankingCriteria ?? []).filter(
                            (entry) => entry !== item,
                          ),
                        ),
                      }));
                    }}
                    aria-label={t('criteria.aria')}
                    renderContent={(item) => t(`criteria.${item}`)}
                  />
                  <Select
                    className="regulation-editor__add-criteria"
                    value={addCriterion}
                    placeholder={t('editor.addCriterionPlaceholder')}
                    leadingIcon={<PlusIcon size="sm" />}
                    options={availableCriteria.map((criterion) => ({
                      value: criterion,
                      label: t(`criteria.${criterion}`),
                    }))}
                    onChange={(next) => {
                      setAddCriterion(null);
                      if (!next || next === 'Points') {
                        return;
                      }
                      setForm((current) => ({
                        ...current,
                        rankingCriteria: normalizeCriteria([
                          ...(current.rankingCriteria ?? []),
                          next as RankingCriterion,
                        ]),
                      }));
                    }}
                  />
                </Field>

                <Field
                  label={t('headToHeadMode.heading')}
                  message={
                    !headToHeadEnabled
                      ? t('headToHeadMode.disabledHint')
                      : headToHeadMode === 'Recursive'
                        ? t('headToHeadMode.hint')
                        : t('headToHeadMode.singlePassHint')
                  }
                  messageTone="hint"
                >
                  <Select
                    value={headToHeadMode}
                    disabled={!headToHeadEnabled}
                    options={[
                      {
                        value: 'SinglePass',
                        label: t('headToHeadMode.SinglePass'),
                      },
                      {
                        value: 'Recursive',
                        label: t('headToHeadMode.Recursive'),
                      },
                    ]}
                    onChange={(next) => {
                      if (next !== 'SinglePass' && next !== 'Recursive') {
                        return;
                      }
                      setForm((current) => ({
                        ...current,
                        headToHeadMode: next as HeadToHeadMode,
                      }));
                    }}
                  />
                </Field>

                <FormGroup
                  title={t('forfeit.heading')}
                  description={t('editor.hint.administrativeResult')}
                >
                  <div className="ds-form--inline">
                    <Field
                      label={t('editor.forfeitWinner')}
                      required
                      message={forfeitError}
                      messageTone={forfeitError ? 'error' : 'hint'}
                    >
                      <InputNumber
                        value={form.forfeitWinnerGoals ?? 3}
                        min={0}
                        max={20}
                        controlsLayout="split"
                        aria-label={t('editor.forfeitWinner')}
                        onChange={setNumber('forfeitWinnerGoals')}
                      />
                    </Field>
                    <Field label={t('editor.forfeitLoser')} required>
                      <InputNumber
                        value={form.forfeitLoserGoals ?? 0}
                        min={0}
                        max={20}
                        controlsLayout="split"
                        aria-label={t('editor.forfeitLoser')}
                        onChange={setNumber('forfeitLoserGoals')}
                      />
                    </Field>
                  </div>
                </FormGroup>
              </FormSection>
            </div>

            <div className="regulation-editor__column">
              <FormSection
                id={`${formId}-match`}
                title={t('families.match')}
                description={t('editor.hint.matchDuration')}
                icon={<MatchesNavIcon size="md" />}
              >
                <div className="regulation-editor__triple">
                  <Field label={t('editor.numberOfPeriods')} required>
                    <InputNumber
                      value={form.numberOfPeriods}
                      min={1}
                      max={4}
                      controlsLayout="split"
                      onChange={setNumber('numberOfPeriods')}
                      required
                    />
                  </Field>
                  <Field label={t('editor.durationPerPeriod')} required>
                    <InputNumber
                      value={form.durationPerPeriod}
                      min={1}
                      max={120}
                      controlsLayout="split"
                      suffix={t('editor.minutesSuffix')}
                      onChange={setNumber('durationPerPeriod')}
                      required
                    />
                  </Field>
                  <Field label={t('editor.halfTimeDuration')} required>
                    <InputNumber
                      value={form.halfTimeDuration ?? 0}
                      min={0}
                      max={60}
                      controlsLayout="split"
                      suffix={t('editor.minutesSuffix')}
                      onChange={setNumber('halfTimeDuration')}
                      required
                    />
                  </Field>
                </div>

                <SwitchPanel
                  title={t('editor.extraTime')}
                  description={t('editor.hint.extraTime')}
                  checked={form.hasExtraTime === true}
                  onChange={(checked) =>
                    setForm((current) => ({
                      ...current,
                      hasExtraTime: checked,
                    }))
                  }
                  switchLabel={t('editor.enableExtraTime')}
                >
                  <div className="ds-form--inline">
                    <Field label={t('editor.extraTimePeriods')} required>
                      <InputNumber
                        value={form.extraTimeNumberOfPeriods ?? 2}
                        min={1}
                        max={4}
                        controlsLayout="split"
                        onChange={setNumber('extraTimeNumberOfPeriods')}
                      />
                    </Field>
                    <Field label={t('editor.extraTimeDuration')} required>
                      <InputNumber
                        value={form.extraTimeDurationPerPeriod ?? 15}
                        min={1}
                        max={45}
                        controlsLayout="split"
                        suffix={t('editor.minutesSuffix')}
                        onChange={setNumber('extraTimeDurationPerPeriod')}
                      />
                    </Field>
                  </div>
                </SwitchPanel>

                <SwitchPanel
                  title={t('editor.shootout')}
                  description={t('editor.hint.penaltyShootout')}
                  checked={form.hasPenaltyShootout === true}
                  onChange={(checked) =>
                    setForm((current) => ({
                      ...current,
                      hasPenaltyShootout: checked,
                    }))
                  }
                  switchLabel={t('editor.enableShootout')}
                >
                  <Field label={t('editor.shootoutKicks')} required width="sm">
                    <InputNumber
                      value={form.penaltyInitialKicksPerTeam ?? 5}
                      min={1}
                      max={15}
                      controlsLayout="split"
                      onChange={setNumber('penaltyInitialKicksPerTeam')}
                    />
                  </Field>
                </SwitchPanel>
              </FormSection>

              <FormSection
                id={`${formId}-discipline`}
                title={t('families.discipline')}
                description={t('editor.hint.discipline')}
                icon={<RegulationNavIcon size="md" />}
              >
                <Field label={t('discipline.subtitle')}>
                  <div
                    className="ds-choice-tile-row"
                    role="group"
                    aria-label={t('discipline.aria')}
                  >
                    {(['Yellow', 'Red', 'White'] as const).map((type) => (
                      <ChoiceTile
                        key={type}
                        label={t(`discipline.${type}`)}
                        layout="inline"
                        selected={(form.allowedTypes ?? []).includes(type)}
                        leading={<ChoiceSwatch color={CARD_SWATCH[type]} />}
                        onChange={() => toggleAllowedType(type)}
                      />
                    ))}
                  </div>
                </Field>
              </FormSection>
            </div>
          </div>
        </form>
      </Dialog>

      <ConfirmDialog
        open={confirmOpen && pendingPreview != null}
        title={t('editor.impactTitle')}
        message={pendingPreview ? buildImpactMessage(pendingPreview, t) : null}
        confirmLabel={t('editor.impactConfirm')}
        cancelLabel={tCommon('cancel')}
        closeLabel={tCommon('close')}
        confirmPending={mutation.isPending}
        confirmPendingLabel={t('editor.saving')}
        footerStatus={
          mutation.isError ? <MutationError error={mutation.error} /> : null
        }
        onCancel={() => {
          setConfirmOpen(false);
          setPendingPreview(null);
        }}
        onConfirm={() => mutation.mutate()}
      />

      <ConfirmDialog
        open={discardOpen}
        title={t('editor.discardTitle')}
        message={t('editor.discardMessage')}
        confirmLabel={t('editor.discardConfirm')}
        cancelLabel={tCommon('cancel')}
        closeLabel={tCommon('close')}
        onCancel={cancelDiscard}
        onConfirm={confirmDiscard}
      />
    </>
  );
}

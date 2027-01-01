import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { Button, notify } from '@myclub/design-system';
import { applyQualification } from '../../../api';
import { MutationError } from '../../../ui';
import {
  HourglassIcon,
  StructureIssueIcon,
} from '../../../playup-ui/icons/contentIcons';
import {
  resolveInboundSourceState,
  type InboundSourceStage,
} from '../../../model/structure/composition/inboundSourceState';
import type { StageSchematic } from '../../../types';
import { invalidateStructureQueries } from '../shared/structureInvalidation';
import { blockedInboundReasonText } from './blockedInboundCopy';
import { useInboundProgressionAction } from './InboundProgressionAction';
import { InboundTeamReasons } from './InboundTeamReasons';

/** Right side of a source phase line: matches left, apply button, or what blocks it. */
export function InboundSourceState({
  competitionId,
  stage,
  sourceStageId,
  shownFeedKeys,
  schematic,
  onViewPhase,
  onViewPlace,
}: {
  competitionId: string;
  stage: InboundSourceStage & { name: string };
  sourceStageId: string;
  /** Rules listed on screen, which show their own team reasons. */
  shownFeedKeys: ReadonlySet<string>;
  schematic: StageSchematic | null | undefined;
  onViewPhase?: (stageId: string) => void;
  onViewPlace?: (slotKey: string) => void;
}) {
  const { t, i18n } = useTranslation('structure');
  const { t: tActions } = useTranslation('actions');
  const queryClient = useQueryClient();
  const state = resolveInboundSourceState(stage, sourceStageId);
  const qualification = state?.apply?.qualification ?? null;
  const progression = state?.apply?.progression ?? null;
  const progressionAction = useInboundProgressionAction(progression);
  const alsoFilled = [
    ...new Set([
      ...(qualification?.alsoAppliesToStageNames ?? []),
      ...(progression?.alsoAppliesToStageNames ?? []),
    ]),
  ];
  const listNames = (names: readonly string[]) =>
    new Intl.ListFormat(i18n.language, { type: 'conjunction' }).format(names);

  const mutation = useMutation({
    mutationFn: async () => {
      if (qualification) {
        await applyQualification(qualification.stageId);
      }
      await progressionAction?.apply();
    },
    onSuccess: () => {
      notify.success(
        t('composition.qualifiers.applied', {
          destinations: listNames([stage.name, ...alsoFilled]),
        }),
      );
    },
    onSettled: () =>
      invalidateStructureQueries(queryClient, competitionId, [
        'graph',
        'matchReads',
      ]),
  });

  const error = mutation.isError ? (
    <div className="structure-inbound-source__details">
      <MutationError error={mutation.error} />
    </div>
  ) : null;
  if (!state) {
    return error;
  }

  const issue = state.issue;
  const issueText =
    issue == null
      ? null
      : issue.kind === 'reason'
        ? blockedInboundReasonText(
            t,
            issue.reason,
            stage.stageId,
            null,
            stage.blockedInboundSources
              ?.filter((source) => source.stageId === sourceStageId)
              .flatMap((source) => source.reasons)
              .filter(
                (reason) =>
                  reason.blockedStageId === issue.reason.blockedStageId,
              ),
          )
        : t(`composition.qualifiers.issue.${issue.kind}`, {
            count: issue.count,
          });
  const issuePhaseId =
    issue?.kind === 'reason' && issue.reason.blockedStageId !== stage.stageId
      ? issue.reason.blockedStageId
      : null;
  const issueNode = issueText ? (
    <span className="structure-inbound-source__issue">
      <StructureIssueIcon size="xs" aria-hidden="true" />
      {issuePhaseId && onViewPhase ? (
        <button
          type="button"
          className="ds-text-link structure-inbound-source__link"
          onClick={() => onViewPhase(issuePhaseId)}
        >
          {issueText}
        </button>
      ) : (
        issueText
      )}
    </span>
  ) : null;

  const unlistedReasons = state.teamReasons.filter(
    (reason) => !reason.feedKeys?.some((key) => shownFeedKeys.has(key)),
  );
  const applyLabel = [
    qualification
      ? tActions('ApplyQualification', { stageName: qualification.stageName })
      : null,
    progressionAction?.label,
  ]
    .filter(Boolean)
    .join(', ');
  const progress = state.waiting?.progress;

  return (
    <>
      {state.apply ? (
        <div className="structure-inbound-source__state">
          {alsoFilled.length > 0 ? (
            <span className="structure-inbound-source__note">
              {t('composition.qualifiers.alsoFills', {
                destinations: listNames(alsoFilled),
              })}
            </span>
          ) : null}
          {progression?.alsoAdvancesInSourceCup ? (
            <span className="structure-inbound-source__note">
              {t('composition.qualifiers.alsoAdvances', {
                source: progression.stageName,
              })}
            </span>
          ) : null}
          <Button
            variant="secondary"
            size="sm"
            data-inbound-apply=""
            aria-label={applyLabel}
            pending={mutation.isPending}
            disabled={!qualification && progression?.fixtureIds.length === 0}
            onClick={() => mutation.mutate()}
          >
            {t('composition.qualifiers.apply')}
          </Button>
        </div>
      ) : state.waiting ? (
        <div className="structure-inbound-source__state">
          <span className="structure-inbound-source__note">
            <HourglassIcon size="xs" aria-hidden="true" />
            {progress
              ? t('composition.qualifiers.matchProgress', {
                  ...progress,
                  count: progress.planned,
                })
              : t('composition.qualifiers.reason.SourceMatchesIncomplete')}
          </span>
        </div>
      ) : issueNode ? (
        <div className="structure-inbound-source__state">{issueNode}</div>
      ) : null}
      {state.apply && issueNode ? (
        <div className="structure-inbound-source__details">{issueNode}</div>
      ) : null}
      {unlistedReasons.length > 0 ? (
        <div className="structure-inbound-source__details">
          <InboundTeamReasons
            reasons={unlistedReasons}
            destinationStageId={stage.stageId}
            schematic={schematic}
            onViewPlace={onViewPlace}
          />
        </div>
      ) : null}
      {error}
    </>
  );
}

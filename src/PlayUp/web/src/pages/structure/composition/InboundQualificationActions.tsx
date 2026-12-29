import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { applyQualification } from '../../../api';
import { Button } from '@myclub/design-system';
import { MutationError } from '../../../ui';
import type {
  StructureApplicableQualificationSource,
  StructureBlockedInboundSource,
} from '../../../types';
import { invalidateStructureQueries } from '../shared/structureInvalidation';
import { blockedInboundReasonText } from './blockedInboundCopy';

export function InboundQualificationActions({
  competitionId,
  destinationStageId,
  applicable,
  blocked,
}: {
  competitionId: string;
  destinationStageId: string;
  applicable: readonly StructureApplicableQualificationSource[];
  blocked: readonly StructureBlockedInboundSource[];
}) {
  const { t } = useTranslation('structure');
  const { t: tActions } = useTranslation('actions');
  const queryClient = useQueryClient();
  const mutation = useMutation({
    mutationFn: (sourceStageId: string) => applyQualification(sourceStageId),
    onSuccess: async () => {
      await invalidateStructureQueries(queryClient, competitionId, [
        'graph',
        'matchReads',
      ]);
    },
  });

  if (applicable.length === 0 && blocked.length === 0) {
    return null;
  }

  return (
    <div className="structure-composition-qualifiers__inbound-actions">
      {applicable.map((source) => (
        <div key={source.stageId}>
          <Button
            variant="secondary"
            data-inbound-apply=""
            disabled={mutation.isPending}
            onClick={() => mutation.mutate(source.stageId)}
          >
            {tActions('ApplyQualification', { stageName: source.stageName })}
          </Button>
          {source.alsoAppliesToStageNames &&
          source.alsoAppliesToStageNames.length > 0 ? (
            <p className="structure-composition-qualifiers__hint">
              {t('composition.qualifiers.alsoAppliesTo', {
                destinations: source.alsoAppliesToStageNames.join(', '),
              })}
            </p>
          ) : null}
        </div>
      ))}
      {blocked
        .filter((source) => source.kind === 'Qualification')
        .map((source) => (
          <div key={`${source.kind}-${source.stageId}`}>
            {source.reasons.map((reason, index) => (
              <p
                key={`${reason.code}-${reason.blockedStageId}-${index}`}
                className="structure-composition-qualifiers__hint"
              >
                {blockedInboundReasonText(t, reason, destinationStageId)}
              </p>
            ))}
          </div>
        ))}
      {mutation.isError ? <MutationError error={mutation.error} /> : null}
    </div>
  );
}

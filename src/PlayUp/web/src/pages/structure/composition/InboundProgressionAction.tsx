import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useTranslation } from 'react-i18next';
import { Button } from '@myclub/design-system';
import { MutationError } from '../../../ui';
import type { StructureApplicableProgressionSource } from '../../../types';
import { applyProgressionFixturesSequential } from '../../competition/applyProgressionSequential';
import { invalidateStructureQueries } from '../shared/structureInvalidation';

export function InboundProgressionAction({
  competitionId,
  source,
}: {
  competitionId: string;
  source: StructureApplicableProgressionSource;
}) {
  const { t } = useTranslation('structure');
  const { t: tActions } = useTranslation('actions');
  const queryClient = useQueryClient();
  const mutation = useMutation({
    mutationFn: () =>
      applyProgressionFixturesSequential(source.stageId, source.fixtureIds),
    onSettled: async () => {
      await invalidateStructureQueries(queryClient, competitionId, [
        'graph',
        'matchReads',
      ]);
    },
  });

  return (
    <div className="structure-composition-qualifiers__inbound-actions">
      <Button
        variant="secondary"
        data-inbound-apply=""
        disabled={mutation.isPending || source.fixtureIds.length === 0}
        onClick={() => mutation.mutate()}
      >
        {tActions('ApplyProgressionFromSource', {
          stageName: source.stageName,
        })}
      </Button>
      {source.alsoAppliesToStageNames &&
      source.alsoAppliesToStageNames.length > 0 ? (
        <p className="structure-composition-qualifiers__hint">
          {t('composition.qualifiers.alsoAppliesTo', {
            destinations: source.alsoAppliesToStageNames.join(', '),
          })}
        </p>
      ) : null}
      {source.alsoAdvancesInSourceCup ? (
        <p className="structure-composition-qualifiers__hint">
          {t('composition.qualifiers.alsoAdvancesInSourceCup', {
            source: source.stageName,
          })}
        </p>
      ) : null}
      {mutation.isError ? <MutationError error={mutation.error} /> : null}
    </div>
  );
}

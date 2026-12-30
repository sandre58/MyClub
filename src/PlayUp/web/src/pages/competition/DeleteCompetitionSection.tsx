import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router-dom';
import { Button, ConfirmDialog, TrashIcon } from '@myclub/design-system';
import { deleteCompetition } from '../../api';
import { queryKeys } from '../../queryKeys';
import type { OverviewView } from '../../types';
import { MutationError } from '../../ui';

/**
 * Deletion entry point of the Overview, offered only when the Read allows it.
 * An open confirmation stays mounted when a refusal refreshes the Read, so its error remains visible.
 */
export function DeleteCompetitionSection({ data }: { data: OverviewView }) {
  const { t } = useTranslation('overview');
  const { t: tCommon } = useTranslation('common');
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const [confirming, setConfirming] = useState(false);
  const teamCount = Number(
    data.constructionDimensions.teams.facts.activeCount ?? 0,
  );
  const matchCount = data.operationalFocus.matchCounts.total;

  const mutation = useMutation({
    mutationFn: () => deleteCompetition(data.competitionId),
    onSuccess: async () => {
      await navigate('/');
      queryClient.removeQueries({
        queryKey: queryKeys.competitions.scope(data.competitionId),
      });
      // Stage and match reads are not keyed by competition.
      queryClient.removeQueries({ queryKey: ['stages'] });
      queryClient.removeQueries({ queryKey: ['matches'] });
      queryClient.removeQueries({ queryKey: queryKeys.stages.schematics });
      await queryClient.resetQueries({
        queryKey: queryKeys.competitions.all,
        exact: true,
      });
    },
    // The rule may have changed since the Overview was read.
    onError: () =>
      queryClient.invalidateQueries({
        queryKey: queryKeys.competitions.overview(data.competitionId),
      }),
  });

  const close = () => {
    setConfirming(false);
    mutation.reset();
  };

  if (!data.canDelete && !confirming) {
    return null;
  }

  return (
    <div className="plain-stack" data-testid="overview-region-delete">
      {data.canDelete && (
        <div>
          <Button
            variant="destructive"
            icon={<TrashIcon size="sm" />}
            onClick={() => setConfirming(true)}
          >
            {t('deleteCompetition.action')}
          </Button>
        </div>
      )}
      {confirming && (
        <ConfirmDialog
          open
          danger
          title={t('deleteCompetition.title')}
          message={
            <div className="plain-stack">
              <p className="ds-body">
                {t('deleteCompetition.message', { name: data.name })}
              </p>
              <ul className="ds-body">
                <li>{t('deleteCompetition.teams', { count: teamCount })}</li>
                <li>{t('deleteCompetition.matches', { count: matchCount })}</li>
              </ul>
            </div>
          }
          confirmLabel={t('deleteCompetition.confirm')}
          cancelLabel={tCommon('cancel')}
          closeLabel={tCommon('close')}
          confirmPending={mutation.isPending}
          footerStatus={
            mutation.isError ? (
              <MutationError error={mutation.error} />
            ) : undefined
          }
          onConfirm={() => mutation.mutate()}
          onCancel={close}
        />
      )}
    </div>
  );
}

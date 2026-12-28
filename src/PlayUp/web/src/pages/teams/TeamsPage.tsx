import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate, useParams } from 'react-router-dom';
import { useSyncWhen } from '@myclub/design-system';
import {
  deleteCompetitionEntries,
  deleteCompetitionEntry,
  fetchStructureView,
  withdrawCompetitionEntries,
  withdrawCompetitionEntry,
} from '../../api';
import { Button } from '@myclub/design-system';
import { ConfirmDialog } from '@myclub/design-system';
import { Meter, type MeterTone } from '@myclub/design-system';
import { PageHead } from '@myclub/design-system';
import { SelectionBar } from '@myclub/design-system';
import { Tooltip } from '@myclub/design-system';
import { useClearMutationsOnOpen } from '@myclub/design-system';
import { useDismissLayer } from '@myclub/design-system';
import { CloseIcon } from '../../playup-ui/icons/shellIcons';
import { TeamCrest } from '../../playup-ui/TeamCrest';
import {
  EmptySelectionIcon,
  LayersIcon,
  PersonIcon,
  PencilIcon,
  PlusIcon,
  TrashIcon,
  WithdrawIcon,
} from '../../playup-ui/icons/contentIcons';
import { queryKeys } from '../../queryKeys';
import { Status } from '@myclub/design-system';
import { statusToneFromBadgeTone } from '@myclub/design-system';
import { ErrorState, LoadingState, MutationError, EmptyState } from '../../ui';
import type { EntryStatus, StructureView } from '../../types';
import { TeamRosterDrawer } from './TeamRosterDrawer';
import { TeamIdentityDialog } from './TeamIdentityDialog';
import { invalidateAfterTeamsMutation } from './teamsMutationInvalidation';
import { isTeamsNarrowViewport } from '../../layout/viewportBreakpoints';
import './teams.css';

/**
 * Teams — tile grid + roster drawer.
 * Read: GET …/structure. Mutations: Add/Rename/Presentation/Delete/Withdraw.
 */
export function TeamsPage() {
  const { competitionId = '', entryId } = useParams();

  const query = useQuery({
    queryKey: queryKeys.competitions.structure(competitionId),
    queryFn: () => fetchStructureView(competitionId),
    enabled: competitionId.length > 0,
  });

  return (
    <main id="main" className="page page--teams">
      {query.isPending && !query.data && <LoadingState />}
      {query.isError && !query.data && <ErrorState error={query.error} />}
      {query.data && <TeamsView data={query.data} routeEntryId={entryId} />}
    </main>
  );
}

function TeamsView({
  data,
  routeEntryId,
}: {
  data: StructureView;
  routeEntryId?: string;
}) {
  const { t } = useTranslation('teams');
  const { t: tCommon } = useTranslation('common');
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const can = (action: string) => data.actions.includes(action);
  const canAddAction = can('AddEntry');
  const canDelete = can('DeleteEntry');
  const canWithdraw = can('WithdrawEntry');
  const atCap =
    data.participants.occupyingCount >= data.regulation.maximumTeams;
  const canAdd = canAddAction && !atCap;
  const showPlateauReading = true;
  const missingMinimum = Math.max(
    0,
    data.regulation.minimumTeams - data.participants.activeCount,
  );
  const emptyCount = canAdd ? missingMinimum : 0;
  const entries = data.participants.entries;
  const teamsHref = `/competitions/${data.competitionId}/teams`;
  const [selectedIds, setSelectedIds] = useState<string[]>(() =>
    routeEntryId ? [routeEntryId] : [],
  );
  const [addOpen, setAddOpen] = useState(false);
  const [identityEntryId, setIdentityEntryId] = useState<string | null>(null);
  const [pendingRemove, setPendingRemove] = useState<{
    verb: 'delete' | 'withdraw';
    targets: string[];
    title: string;
    message: string;
    confirmLabel: string;
  } | null>(null);

  const selectedCount = selectedIds.length;
  const multi = selectedCount >= 2;
  const drawerEntryId = selectedCount === 1 ? selectedIds[0] : undefined;
  const identityEntry =
    identityEntryId == null
      ? undefined
      : entries.find((entry) => entry.entryId === identityEntryId);

  function goToSelection(
    nextIds: string[],
    options?: { openRoster?: boolean },
  ) {
    setSelectedIds(nextIds);
    if (nextIds.length === 0) {
      navigate(teamsHref, { replace: true });
      return;
    }
    if (nextIds.length >= 2) {
      navigate(teamsHref, { replace: true });
      return;
    }
    const openRoster = options?.openRoster === true;
    if (openRoster || !isTeamsNarrowViewport()) {
      navigate(`${teamsHref}/${nextIds[0]}`, { replace: true });
      return;
    }
    navigate(teamsHref, { replace: true });
  }

  useSyncWhen(Boolean(routeEntryId), routeEntryId ?? '', () => {
    setSelectedIds([routeEntryId!]);
  });

  useDismissLayer(selectedIds.length > 0, () => {
    goToSelection([]);
  });

  const deleteMutation = useMutation({
    mutationFn: (ids: string[]) =>
      ids.length === 1
        ? deleteCompetitionEntry(data.competitionId, ids[0])
        : deleteCompetitionEntries(data.competitionId, { entryIds: ids }),
    onSuccess: async () => {
      setPendingRemove(null);
      goToSelection([]);
      await invalidateAfterTeamsMutation(queryClient, data.competitionId);
    },
  });

  const withdrawMutation = useMutation({
    mutationFn: (ids: string[]) =>
      ids.length === 1
        ? withdrawCompetitionEntry(data.competitionId, ids[0])
        : withdrawCompetitionEntries(data.competitionId, { entryIds: ids }),
    onSuccess: async () => {
      setPendingRemove(null);
      goToSelection([]);
      await invalidateAfterTeamsMutation(queryClient, data.competitionId);
    },
  });

  useClearMutationsOnOpen(
    pendingRemove != null,
    deleteMutation,
    withdrawMutation,
  );

  function removeKind(): 'delete' | 'withdraw' {
    return data.status === 'Draft' || data.status === 'Ready'
      ? 'delete'
      : 'withdraw';
  }

  function canRemove() {
    return removeKind() === 'delete' ? canDelete : canWithdraw;
  }

  function confirmAndRemove(ids: string[]) {
    if (ids.length === 0 || !canRemove()) {
      return;
    }
    const verb = removeKind();
    const targets =
      verb === 'withdraw'
        ? ids.filter(
            (id) =>
              entries.find((entry) => entry.entryId === id)?.status ===
              'Active',
          )
        : ids;
    if (targets.length === 0) {
      return;
    }
    const first = entries.find((entry) => entry.entryId === targets[0]);
    const name = first?.displayName ?? targets[0];
    if (verb === 'delete') {
      setPendingRemove({
        verb,
        targets,
        title:
          targets.length === 1
            ? t('confirmDeleteTitle', { name })
            : t('confirmDeleteLotTitle', { count: targets.length }),
        message:
          targets.length === 1
            ? t('confirmDelete', { name })
            : t('confirmDeleteLot', { count: targets.length }),
        confirmLabel: t('deleteEntry'),
      });
      return;
    }
    setPendingRemove({
      verb,
      targets,
      title:
        targets.length === 1
          ? t('confirmWithdrawTitle', { name })
          : t('confirmWithdrawLotTitle', { count: targets.length }),
      message:
        targets.length === 1
          ? t('confirmWithdraw', { name })
          : t('confirmWithdrawLot', { count: targets.length }),
      confirmLabel: t('withdrawEntry'),
    });
  }

  function onTileBody(entryId: string) {
    if (selectedCount < 2) {
      goToSelection([entryId], { openRoster: true });
      return;
    }
    if (selectedIds.includes(entryId)) {
      goToSelection(selectedIds.filter((id) => id !== entryId));
      return;
    }
    goToSelection([...selectedIds, entryId]);
  }

  function onToggleCheck(entryId: string) {
    if (selectedIds.includes(entryId)) {
      goToSelection(selectedIds.filter((id) => id !== entryId));
      return;
    }
    goToSelection([...selectedIds, entryId]);
  }

  const mutationError = deleteMutation.error ?? withdrawMutation.error;
  const removePending = deleteMutation.isPending || withdrawMutation.isPending;
  const removing = removeKind();
  const removeEnabled = canRemove();
  const selectedActiveCount = selectedIds.filter(
    (id) => entries.find((entry) => entry.entryId === id)?.status === 'Active',
  ).length;
  const barRemoveEnabled =
    removeEnabled && (removing === 'delete' || selectedActiveCount > 0);
  const removeLabel =
    removing === 'delete' ? t('deleteEntry') : t('withdrawEntry');
  const removeDisabledHint =
    removing === 'delete' ? t('deleteDisabledHint') : t('withdrawDisabledHint');
  const barRemoveHint =
    removing === 'withdraw' && selectedActiveCount === 0
      ? t('alreadyWithdrawnHint')
      : removeEnabled
        ? removeLabel
        : removeDisabledHint;

  const removeIconVariant =
    removing === 'delete'
      ? { variant: 'ghost' as const, className: 'ds-btn--destructive' }
      : { variant: 'destructive' as const };

  const rosterOpen =
    selectedCount === 1 &&
    routeEntryId != null &&
    routeEntryId === selectedIds[0];
  const teamsView =
    selectedCount >= 2 ? 'multi' : rosterOpen ? 'detail' : 'list';

  return (
    <div
      className="teams"
      data-teams-view={teamsView}
      data-teams-multi={multi ? 'true' : 'false'}
    >
      <div className="teams__layout">
        <div className="teams__main">
          <PageHead
            title={t('title')}
            titleMeta={
              showPlateauReading ? data.participants.occupyingCount : undefined
            }
            tools={
              <div className="teams__ops-row">
                {showPlateauReading && (
                  <TeamsPlateauReading
                    activeCount={data.participants.activeCount}
                    occupyingCount={data.participants.occupyingCount}
                    minimumTeams={data.regulation.minimumTeams}
                    maximumTeams={data.regulation.maximumTeams}
                  />
                )}
                <div className="teams__ops-tail">
                  {selectedCount >= 1 && (
                    <SelectionBar
                      countLabel={t('selectionCount', { count: selectedCount })}
                    >
                      {barRemoveEnabled ? (
                        <Tooltip content={removeLabel}>
                          <Button
                            {...removeIconVariant}
                            iconOnly
                            iconDensity="compact"
                            disabled={removePending}
                            aria-label={removeLabel}
                            onClick={() => confirmAndRemove(selectedIds)}
                          >
                            {removing === 'delete' ? (
                              <TrashIcon size="sm" />
                            ) : (
                              <WithdrawIcon size="sm" />
                            )}
                          </Button>
                        </Tooltip>
                      ) : (
                        <Tooltip content={barRemoveHint}>
                          <Button
                            {...removeIconVariant}
                            iconOnly
                            iconDensity="compact"
                            disabled
                            aria-label={removeLabel}
                          >
                            {removing === 'delete' ? (
                              <TrashIcon size="sm" />
                            ) : (
                              <WithdrawIcon size="sm" />
                            )}
                          </Button>
                        </Tooltip>
                      )}
                      <Tooltip content={t('clearSelection')}>
                        <Button
                          variant="ghost"
                          iconOnly
                          iconDensity="compact"
                          aria-label={t('clearSelection')}
                          onClick={() => goToSelection([])}
                        >
                          <CloseIcon size="sm" />
                        </Button>
                      </Tooltip>
                    </SelectionBar>
                  )}
                  {canAdd ? (
                    <Button
                      variant="primary"
                      className="teams__add"
                      aria-label={t('addAction')}
                      icon={<PlusIcon size="sm" />}
                      onClick={() => setAddOpen(true)}
                    >
                      <span className="teams__add-label">{t('addAction')}</span>
                    </Button>
                  ) : (
                    <Tooltip content={t('addDisabledHint')}>
                      <Button
                        variant="primary"
                        className="teams__add"
                        disabled
                        aria-label={t('addAction')}
                        icon={<PlusIcon size="sm" />}
                      >
                        <span className="teams__add-label">
                          {t('addAction')}
                        </span>
                      </Button>
                    </Tooltip>
                  )}
                </div>
              </div>
            }
          />

          {mutationError && <MutationError error={mutationError} />}

          <ul className="teams__grid">
            {entries.map((entry) => {
              const selected = selectedIds.includes(entry.entryId);
              const withdrawn = entry.status === 'Withdrawn';
              const playerCount = (entry.declaredMembers ?? []).filter(
                (member) => member.role === 'Player',
              ).length;
              const tileCanRemove =
                removeEnabled && !(removing === 'withdraw' && withdrawn);
              const tileRemoveHint =
                withdrawn && removing === 'withdraw'
                  ? t('alreadyWithdrawnHint')
                  : tileCanRemove
                    ? removeLabel
                    : removeDisabledHint;
              const tileRemoveLabel =
                removing === 'delete'
                  ? t('deleteEntryNamed', { name: entry.displayName })
                  : t('withdrawEntryNamed', { name: entry.displayName });
              const statusBadge = tileStatusBadge(entry.status, t);
              return (
                <li key={entry.entryId}>
                  <article
                    className="teams-tile ds-selectable-tile"
                    data-selected={selected ? 'true' : 'false'}
                    data-withdrawn={withdrawn ? 'true' : 'false'}
                  >
                    <button
                      type="button"
                      className="teams-tile__hit"
                      aria-label={entry.displayName}
                      onClick={() => onTileBody(entry.entryId)}
                    />
                    <div className="teams-tile__chrome">
                      {selectedCount >= 1 && (
                        <label className="teams-tile__check">
                          <input
                            type="checkbox"
                            checked={selected}
                            aria-label={t('selectEntry', {
                              name: entry.displayName,
                            })}
                            onChange={() => onToggleCheck(entry.entryId)}
                          />
                        </label>
                      )}
                      {!multi && (
                        <div className="ds-icon-toolbar">
                          <Tooltip content={t('editIdentityTooltip')}>
                            <Button
                              variant="ghost"
                              iconOnly
                              iconDensity="compact"
                              aria-label={t('editIdentity', {
                                name: entry.displayName,
                              })}
                              onClick={() => setIdentityEntryId(entry.entryId)}
                            >
                              <PencilIcon size="sm" />
                            </Button>
                          </Tooltip>
                          {tileCanRemove ? (
                            <Tooltip content={removeLabel}>
                              <Button
                                {...removeIconVariant}
                                iconOnly
                                iconDensity="compact"
                                disabled={removePending}
                                aria-label={tileRemoveLabel}
                                onClick={() =>
                                  confirmAndRemove([entry.entryId])
                                }
                              >
                                {removing === 'delete' ? (
                                  <TrashIcon size="sm" />
                                ) : (
                                  <WithdrawIcon size="sm" />
                                )}
                              </Button>
                            </Tooltip>
                          ) : (
                            <Tooltip content={tileRemoveHint}>
                              <Button
                                {...removeIconVariant}
                                iconOnly
                                iconDensity="compact"
                                disabled
                                aria-label={tileRemoveLabel}
                              >
                                {removing === 'delete' ? (
                                  <TrashIcon size="sm" />
                                ) : (
                                  <WithdrawIcon size="sm" />
                                )}
                              </Button>
                            </Tooltip>
                          )}
                        </div>
                      )}
                    </div>
                    <div className="teams-tile__body">
                      <span className="teams-tile__figure" aria-hidden="true">
                        <TeamCrest
                          name={entry.displayName}
                          logoMediaId={entry.logoMediaId}
                          primaryColor={entry.primaryColor}
                          size="lg"
                        />
                        <p className="teams-tile__name">{entry.displayName}</p>
                      </span>
                      <span className="teams-tile__meta">
                        <span
                          className="teams-tile__meta-slot teams-tile__players"
                          aria-label={t('playerCount', { count: playerCount })}
                        >
                          <PersonIcon size="sm" />
                          <span className="ds-num">{playerCount}</span>
                        </span>
                        <span
                          className="teams-tile__swatches"
                          aria-hidden="true"
                        >
                          <span
                            className="teams-tile__swatch"
                            style={{
                              background: entry.primaryColor || 'transparent',
                            }}
                          />
                          <span
                            className="teams-tile__swatch"
                            style={{
                              background: entry.secondaryColor || 'transparent',
                            }}
                          />
                        </span>
                        <span className="teams-tile__meta-slot">
                          {statusBadge}
                        </span>
                      </span>
                    </div>
                  </article>
                </li>
              );
            })}
            {Array.from({ length: emptyCount }, (_, index) => (
              <li key={`empty-${index}`}>
                <article className="teams-tile teams-tile--empty ds-selectable-tile">
                  <button
                    type="button"
                    className="teams-tile__hit"
                    aria-label={t('emptyTileAria')}
                    onClick={() => setAddOpen(true)}
                  />
                  <div className="teams-tile__chrome" aria-hidden="true" />
                  <div className="teams-tile__body">
                    <PlusIcon size="lg" />
                    <span>{t('emptyTile')}</span>
                  </div>
                </article>
              </li>
            ))}
          </ul>
        </div>

        <aside
          className="ds-panel teams-drawer"
          aria-label={t('roster.panelLabel')}
        >
          {selectedCount === 0 && (
            <EmptyState
              variant="idle"
              icon={<EmptySelectionIcon size="lg" />}
              title={t('roster.idleTitle')}
            >
              {t('roster.idleBody')}
            </EmptyState>
          )}
          {selectedCount >= 2 && (
            <EmptyState
              variant="idle"
              icon={<LayersIcon size="lg" />}
              title={t('roster.multiTitle', { count: selectedCount })}
            >
              {t('roster.multiBody')}
            </EmptyState>
          )}
          {drawerEntryId && (
            <TeamRosterDrawer
              data={data}
              entryId={drawerEntryId}
              onBack={() => navigate(teamsHref, { replace: true })}
              onEditIdentity={() => setIdentityEntryId(drawerEntryId)}
            />
          )}
        </aside>
      </div>

      <TeamIdentityDialog
        mode="add"
        data={data}
        open={addOpen}
        onClose={() => setAddOpen(false)}
      />
      {identityEntry ? (
        <TeamIdentityDialog
          mode="edit"
          competitionId={data.competitionId}
          entry={identityEntry}
          entries={data.participants.entries}
          open
          onClose={() => setIdentityEntryId(null)}
        />
      ) : null}
      <ConfirmDialog
        open={pendingRemove != null}
        title={pendingRemove?.title ?? ''}
        message={pendingRemove?.message ?? ''}
        confirmLabel={pendingRemove?.confirmLabel ?? t('deleteEntry')}
        cancelLabel={tCommon('cancel')}
        closeLabel={tCommon('close')}
        danger
        confirmDisabled={removePending}
        confirmPending={removePending}
        confirmPendingLabel={
          pendingRemove?.verb === 'withdraw' ? t('withdrawing') : t('deleting')
        }
        footerStatus={
          deleteMutation.isError || withdrawMutation.isError ? (
            <MutationError
              error={deleteMutation.error ?? withdrawMutation.error}
            />
          ) : null
        }
        onCancel={() => {
          if (removePending) {
            return;
          }
          setPendingRemove(null);
        }}
        onConfirm={() => {
          if (!pendingRemove || removePending) {
            return;
          }
          const { verb, targets } = pendingRemove;
          if (verb === 'delete') {
            deleteMutation.mutate(targets);
            return;
          }
          withdrawMutation.mutate(targets);
        }}
      />
    </div>
  );
}

function TeamsPlateauReading({
  activeCount,
  occupyingCount,
  minimumTeams,
  maximumTeams,
}: {
  activeCount: number;
  occupyingCount: number;
  minimumTeams: number;
  maximumTeams: number;
}) {
  const { t } = useTranslation('teams');
  const availableSlots = Math.max(0, maximumTeams - occupyingCount);
  const belowMinimum = activeCount < minimumTeams;
  const atCap = occupyingCount >= maximumTeams;
  const missingMinimum = Math.max(0, minimumTeams - activeCount);
  const fillRatio =
    maximumTeams > 0 ? Math.min(1, occupyingCount / maximumTeams) : 0;
  const markerRatio =
    maximumTeams > 0 ? Math.min(1, minimumTeams / maximumTeams) : 0;
  const showMarker =
    minimumTeams > 0 && maximumTeams > 0 && minimumTeams < maximumTeams;

  const statusTone = atCap ? 'cap' : belowMinimum ? 'blocking' : 'ok';

  const meterTone: MeterTone =
    statusTone === 'cap'
      ? 'info'
      : statusTone === 'blocking'
        ? 'error'
        : 'success';

  const statusLabel = atCap
    ? t('plateauCapReached')
    : belowMinimum
      ? t('plateauStillNeeded', { count: missingMinimum })
      : t('plateauMinimumReached');

  const gaugeAria = t('plateauGaugeAria', {
    count: occupyingCount,
    occupying: occupyingCount,
    active: activeCount,
    min: minimumTeams,
    max: maximumTeams,
    available: t('plateauPlacesAvailable', { count: availableSlots }),
  });

  return (
    <div className="teams__plateau" role="status">
      <p
        className={`teams__plateau-status teams__plateau-status--${statusTone}`}
      >
        {statusLabel}
      </p>

      {maximumTeams > 0 && (
        <div className="teams__plateau-gaugeBlock">
          <Meter
            ratio={fillRatio}
            tone={meterTone}
            aria-label={t('plateauGaugeLabel')}
            aria-valuemin={0}
            aria-valuemax={maximumTeams}
            aria-valuenow={occupyingCount}
            aria-valuetext={gaugeAria}
            marker={
              showMarker
                ? {
                    ratio: markerRatio,
                    label: t('plateauMinMarker', { min: minimumTeams }),
                  }
                : undefined
            }
          />

          {!atCap && (
            <p className="teams__plateau-capacity">
              {t('plateauPlacesAvailable', { count: availableSlots })}
            </p>
          )}
        </div>
      )}
    </div>
  );
}

function tileStatusBadge(
  status: EntryStatus,
  t: (key: string) => string,
): ReactNode {
  if (status === 'Withdrawn') {
    return (
      <Status density="compact" tone={statusToneFromBadgeTone('warn')}>
        {t('withdrawnBadge')}
      </Status>
    );
  }
  return null;
}

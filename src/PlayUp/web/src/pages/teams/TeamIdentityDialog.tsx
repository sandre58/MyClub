import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useId, useState, type ReactNode, type SubmitEvent } from 'react';
import { useTranslation } from 'react-i18next';
import {
  addCompetitionEntry,
  renameCompetitionEntry,
  updateEntryPresentation,
} from '../../api';
import { Button } from '@myclub/design-system';
import { Dialog } from '@myclub/design-system';
import { ConfirmDialog } from '@myclub/design-system';
import { Field, type FieldMessageTone } from '@myclub/design-system';
import { TextInput } from '@myclub/design-system';
import { ColorPicker } from '@myclub/design-system';
import { useClearMutationsOnOpen } from '@myclub/design-system';
import { useDiscardConfirm } from '@myclub/design-system';
import { useSyncWhen } from '@myclub/design-system';
import { queryKeys } from '../../queryKeys';
import {
  isContentStale,
  isQueryFresh,
  useServerDraft,
} from '../../shell/useServerDraft';
import { CheckIcon, PlusIcon } from '../../playup-ui/icons/contentIcons';
import { CloseIcon } from '../../playup-ui/icons/shellIcons';
import type { StructureEntry, StructureView } from '../../types';
import { MutationError, PendingLabel } from '../../ui';
import { deriveShortName, SHORT_NAME_MAX_LENGTH } from './deriveShortName';
import { LogoMediaField } from './LogoMediaField';
import { useLogoUpload, type LogoUpload } from './useLogoUpload';
import { invalidateAfterTeamsMutation } from './teamsMutationInvalidation';

function hasDuplicateEntryName(
  entries: StructureEntry[],
  name: string,
  excludeEntryId?: string,
): boolean {
  const normalized = name.trim().toLocaleLowerCase('fr');
  if (normalized.length === 0) {
    return false;
  }
  return entries.some(
    (entry) =>
      entry.entryId !== excludeEntryId &&
      entry.displayName.trim().toLocaleLowerCase('fr') === normalized,
  );
}

type TeamIdentityDialogProps =
  | {
      mode: 'add';
      data: StructureView;
      open: boolean;
      onClose: () => void;
    }
  | {
      mode: 'edit';
      competitionId: string;
      entry: StructureEntry | null;
      entries: StructureEntry[];
      open: boolean;
      onClose: () => void;
    };

export function TeamIdentityDialog(props: TeamIdentityDialogProps) {
  if (props.mode === 'add') {
    return <AddMode {...props} />;
  }
  return <EditMode {...props} />;
}

function AddMode({
  data,
  open,
  onClose,
}: {
  data: StructureView;
  open: boolean;
  onClose: () => void;
}) {
  const { t } = useTranslation('teams');
  const queryClient = useQueryClient();
  const formId = useId();
  const [displayName, setDisplayName] = useState('');
  const [shortName, setShortName] = useState('');
  const [nameTouched, setNameTouched] = useState(false);
  const [shortNameTouched, setShortNameTouched] = useState(false);
  const [logoMediaId, setLogoMediaId] = useState<string | null>(null);
  const [primaryColor, setPrimaryColor] = useState('');
  const [secondaryColor, setSecondaryColor] = useState('');
  const [submitted, setSubmitted] = useState(false);
  const logoUpload = useLogoUpload(open, setLogoMediaId);

  const isDirty =
    logoUpload.uploading ||
    displayName.trim().length > 0 ||
    shortName.trim().length > 0 ||
    logoMediaId != null ||
    primaryColor.trim().length > 0 ||
    secondaryColor.trim().length > 0;

  const {
    discardOpen,
    requestClose: requestDiscardClose,
    cancelDiscard,
    confirmDiscard,
    resetDiscard,
  } = useDiscardConfirm(isDirty, onClose);

  useSyncWhen(open, 'add-entry', () => {
    setDisplayName('');
    setShortName('');
    setNameTouched(false);
    setShortNameTouched(false);
    setLogoMediaId(null);
    setPrimaryColor('');
    setSecondaryColor('');
    setSubmitted(false);
    resetDiscard();
  });

  const duplicateName = hasDuplicateEntryName(
    data.participants.entries,
    displayName,
  );

  const nameError =
    (submitted || nameTouched) && displayName.trim().length === 0
      ? t('nameRequired')
      : undefined;
  const shortNameError =
    (submitted || shortNameTouched) && shortName.trim().length === 0
      ? t('shortNameRequired')
      : undefined;

  const addMutation = useMutation({
    mutationFn: () =>
      addCompetitionEntry(data.competitionId, {
        displayName: displayName.trim(),
        shortName: shortName.trim(),
        logoMediaId,
        primaryColor: primaryColor.trim() || null,
        secondaryColor: secondaryColor.trim() || null,
      }),
    onSuccess: async () => {
      await invalidateAfterTeamsMutation(queryClient, data.competitionId);
      onClose();
    },
  });

  useClearMutationsOnOpen(open, addMutation);

  const canSubmit =
    displayName.trim().length > 0 &&
    shortName.trim().length > 0 &&
    shortName.trim().length <= SHORT_NAME_MAX_LENGTH &&
    !logoUpload.uploading &&
    !addMutation.isPending;

  function requestClose() {
    requestDiscardClose(addMutation.isPending);
  }

  return (
    <IdentityDialogChrome
      open={open}
      onRequestClose={requestClose}
      title={t('addDialogTitle')}
      closeDisabled={addMutation.isPending || discardOpen}
      discardOpen={discardOpen}
      onDiscardCancel={cancelDiscard}
      onDiscardConfirm={confirmDiscard}
      formId={formId}
      canSubmit={canSubmit}
      pending={addMutation.isPending}
      pendingLabel={t('adding')}
      submitLabel={t('add')}
      submitIcon={<PlusIcon size="sm" />}
      cancelVariant="ghost"
      footerStatus={
        addMutation.isError ? <MutationError error={addMutation.error} /> : null
      }
      onBeforeSubmit={() => setSubmitted(true)}
      onSubmit={() => addMutation.mutate()}
    >
      <TeamIdentityFields
        name={displayName}
        shortName={shortName}
        logoMediaId={logoMediaId}
        primaryColor={primaryColor}
        secondaryColor={secondaryColor}
        disabled={addMutation.isPending}
        nameMessage={
          nameError ?? (duplicateName ? t('duplicateNameWarning') : undefined)
        }
        nameMessageTone={nameError ? 'error' : 'warning'}
        shortNameMessage={shortNameError}
        shortNameMessageTone="error"
        onName={(value) => {
          setNameTouched(true);
          setDisplayName(value);
          if (!shortNameTouched) {
            setShortName(deriveShortName(value));
          }
        }}
        onShortName={(value) => {
          setShortNameTouched(true);
          setShortName(value);
        }}
        logoUpload={logoUpload}
        onPrimary={setPrimaryColor}
        onSecondary={setSecondaryColor}
      />
    </IdentityDialogChrome>
  );
}

function draftFromEntry(entry: StructureEntry | null) {
  return {
    name: entry?.displayName ?? '',
    shortName: entry?.shortName ?? '',
    logoMediaId: entry?.logoMediaId ?? null,
    primaryColor: entry?.primaryColor ?? '',
    secondaryColor: entry?.secondaryColor ?? '',
    version: entry?.presentationVersion ?? '',
  };
}

function EditMode({
  competitionId,
  entry,
  entries,
  open,
  onClose,
}: {
  competitionId: string;
  entry: StructureEntry | null;
  entries: StructureEntry[];
  open: boolean;
  onClose: () => void;
}) {
  const { t } = useTranslation('teams');
  const queryClient = useQueryClient();
  const formId = useId();
  const [baseline, setBaseline] = useState(() => draftFromEntry(entry));
  const [name, setName] = useState(baseline.name);
  const [shortName, setShortName] = useState(baseline.shortName);
  const [logoMediaId, setLogoMediaId] = useState(baseline.logoMediaId);
  const [primaryColor, setPrimaryColor] = useState(baseline.primaryColor);
  const [secondaryColor, setSecondaryColor] = useState(baseline.secondaryColor);
  const [nameTouched, setNameTouched] = useState(false);
  const [shortNameTouched, setShortNameTouched] = useState(false);
  const [submitted, setSubmitted] = useState(false);
  const logoUpload = useLogoUpload(open, setLogoMediaId);

  const nameChanged = name.trim() !== baseline.name.trim();
  const presentationChanged =
    shortName.trim() !== baseline.shortName.trim() ||
    logoMediaId !== baseline.logoMediaId ||
    primaryColor.trim() !== baseline.primaryColor.trim() ||
    secondaryColor.trim() !== baseline.secondaryColor.trim();
  const isDirty = logoUpload.uploading || nameChanged || presentationChanged;

  const {
    discardOpen,
    requestClose: requestDiscardClose,
    cancelDiscard,
    confirmDiscard,
    resetDiscard,
  } = useDiscardConfirm(isDirty, onClose);

  const reloadDraft = useServerDraft(
    open && Boolean(entry),
    entry
      ? `${entry.entryId}:${entry.displayName}:${entry.presentationVersion}`
      : '',
    isDirty,
    () => {
      const next = draftFromEntry(entry);
      setBaseline(next);
      setName(next.name);
      setShortName(next.shortName);
      setLogoMediaId(next.logoMediaId);
      setPrimaryColor(next.primaryColor);
      setSecondaryColor(next.secondaryColor);
      setNameTouched(false);
      setShortNameTouched(false);
      setSubmitted(false);
      resetDiscard();
    },
  );

  const duplicateName = hasDuplicateEntryName(entries, name, entry?.entryId);

  const nameError =
    (submitted || nameTouched) && name.trim().length === 0
      ? t('nameRequired')
      : undefined;
  const shortNameError =
    (submitted || shortNameTouched) && shortName.trim().length === 0
      ? t('shortNameRequired')
      : undefined;

  const saveMutation = useMutation({
    mutationFn: async () => {
      if (!entry) {
        return;
      }
      // Presentation goes first: when it is refused, nothing has been written.
      // A rename alone does not resend it, so it cannot undo another edit.
      if (presentationChanged || !nameChanged) {
        await updateEntryPresentation(competitionId, entry.entryId, {
          shortName: shortName.trim(),
          logoMediaId,
          primaryColor: primaryColor.trim() || null,
          secondaryColor: secondaryColor.trim() || null,
          expectedVersion: baseline.version,
        });
      }
      if (nameChanged) {
        await renameCompetitionEntry(competitionId, entry.entryId, {
          displayName: name.trim(),
        });
      }
    },
    onSuccess: async () => {
      await invalidateAfterTeamsMutation(queryClient, competitionId);
      onClose();
    },
    onError: async (error) => {
      if (!isContentStale(error)) {
        return;
      }
      await invalidateAfterTeamsMutation(queryClient, competitionId);
      // A failed refetch keeps the typed input instead of showing old content.
      if (
        isQueryFresh(
          queryClient,
          queryKeys.competitions.structure(competitionId),
        )
      ) {
        reloadDraft();
      }
    },
  });

  useClearMutationsOnOpen(open, saveMutation);

  const canSubmit =
    name.trim().length > 0 &&
    shortName.trim().length > 0 &&
    shortName.trim().length <= SHORT_NAME_MAX_LENGTH &&
    !logoUpload.uploading &&
    !saveMutation.isPending;

  function requestClose() {
    requestDiscardClose(saveMutation.isPending);
  }

  return (
    <IdentityDialogChrome
      open={open}
      onRequestClose={requestClose}
      title={t('identityDialogTitle')}
      closeDisabled={saveMutation.isPending || discardOpen}
      discardOpen={discardOpen}
      onDiscardCancel={cancelDiscard}
      onDiscardConfirm={confirmDiscard}
      formId={formId}
      canSubmit={canSubmit}
      pending={saveMutation.isPending}
      pendingLabel={t('saving')}
      submitLabel={t('saveIdentity')}
      submitIcon={<CheckIcon size="sm" />}
      cancelVariant="ghost"
      footerStatus={
        saveMutation.isError ? (
          <MutationError error={saveMutation.error} />
        ) : null
      }
      onBeforeSubmit={() => setSubmitted(true)}
      onSubmit={() => saveMutation.mutate()}
    >
      <TeamIdentityFields
        name={name}
        shortName={shortName}
        logoMediaId={logoMediaId}
        primaryColor={primaryColor}
        secondaryColor={secondaryColor}
        disabled={saveMutation.isPending}
        nameMessage={
          nameError ?? (duplicateName ? t('duplicateNameWarning') : undefined)
        }
        nameMessageTone={nameError ? 'error' : 'warning'}
        shortNameMessage={shortNameError}
        shortNameMessageTone="error"
        onName={(value) => {
          setNameTouched(true);
          setName(value);
        }}
        onShortName={(value) => {
          setShortNameTouched(true);
          setShortName(value);
        }}
        logoUpload={logoUpload}
        onPrimary={setPrimaryColor}
        onSecondary={setSecondaryColor}
      />
    </IdentityDialogChrome>
  );
}

function IdentityDialogChrome({
  open,
  onRequestClose,
  title,
  closeDisabled,
  discardOpen,
  onDiscardCancel,
  onDiscardConfirm,
  formId,
  canSubmit,
  pending,
  pendingLabel,
  submitLabel,
  submitIcon,
  cancelVariant,
  footerStatus,
  onBeforeSubmit,
  onSubmit,
  children,
}: {
  open: boolean;
  onRequestClose: () => void;
  title: string;
  closeDisabled: boolean;
  discardOpen: boolean;
  onDiscardCancel: () => void;
  onDiscardConfirm: () => void;
  formId: string;
  canSubmit: boolean;
  pending: boolean;
  pendingLabel: string;
  submitLabel: string;
  submitIcon: React.ReactNode;
  cancelVariant: 'ghost' | 'secondary';
  footerStatus?: ReactNode;
  onBeforeSubmit: () => void;
  onSubmit: () => void;
  children: ReactNode;
}) {
  const { t } = useTranslation('teams');
  const { t: tCommon } = useTranslation('common');

  return (
    <>
      <Dialog
        open={open}
        onClose={onRequestClose}
        title={title}
        closeLabel={tCommon('close')}
        closeDisabled={closeDisabled}
        trapFocus={!discardOpen}
        size="sm"
        footer={
          <>
            <Button
              variant={cancelVariant}
              disabled={pending || discardOpen}
              icon={<CloseIcon size="sm" />}
              onClick={onRequestClose}
            >
              {tCommon('cancel')}
            </Button>
            <Button
              type="submit"
              form={formId}
              variant="primary"
              disabled={!canSubmit}
              icon={pending ? undefined : submitIcon}
            >
              {pending ? (
                <PendingLabel>{pendingLabel}</PendingLabel>
              ) : (
                submitLabel
              )}
            </Button>
          </>
        }
        footerStatus={footerStatus}
      >
        <form
          id={formId}
          className="ds-form"
          data-density="comfortable"
          onSubmit={(event: SubmitEvent) => {
            event.preventDefault();
            onBeforeSubmit();
            if (!canSubmit) {
              return;
            }
            onSubmit();
          }}
        >
          {children}
        </form>
      </Dialog>
      <ConfirmDialog
        open={discardOpen}
        title={t('discardIdentityTitle')}
        message={t('discardIdentityChanges')}
        confirmLabel={t('discardIdentityConfirm')}
        cancelLabel={tCommon('cancel')}
        closeLabel={tCommon('close')}
        onCancel={onDiscardCancel}
        onConfirm={onDiscardConfirm}
      />
    </>
  );
}

function TeamIdentityFields({
  name,
  shortName,
  logoMediaId,
  primaryColor,
  secondaryColor,
  disabled,
  nameMessage,
  nameMessageTone = 'hint',
  shortNameMessage,
  shortNameMessageTone = 'hint',
  onName,
  onShortName,
  logoUpload,
  onPrimary,
  onSecondary,
}: {
  name: string;
  shortName: string;
  logoMediaId: string | null;
  primaryColor: string;
  secondaryColor: string;
  disabled: boolean;
  nameMessage?: string;
  nameMessageTone?: FieldMessageTone;
  shortNameMessage?: string;
  shortNameMessageTone?: FieldMessageTone;
  onName: (value: string) => void;
  onShortName: (value: string) => void;
  logoUpload: LogoUpload;
  onPrimary: (value: string) => void;
  onSecondary: (value: string) => void;
}) {
  const { t } = useTranslation('teams');
  const nameId = useId();
  const shortId = useId();
  const primaryId = useId();
  const secondaryId = useId();

  return (
    <>
      <Field
        label={t('newEntryName')}
        htmlFor={nameId}
        required
        counter={`${name.length}/100`}
        message={nameMessage}
        messageTone={nameMessageTone}
      >
        <TextInput
          id={nameId}
          value={name}
          maxLength={100}
          required
          disabled={disabled}
          allowClear
          invalid={nameMessageTone === 'error' && Boolean(nameMessage)}
          placeholder={t('newEntryPlaceholder')}
          onChange={(event) => onName(event.target.value)}
        />
      </Field>
      <Field
        label={t('shortName')}
        htmlFor={shortId}
        required
        width="sm"
        counter={`${shortName.length}/${SHORT_NAME_MAX_LENGTH}`}
        message={shortNameMessage}
        messageTone={shortNameMessageTone}
      >
        <TextInput
          id={shortId}
          value={shortName}
          maxLength={SHORT_NAME_MAX_LENGTH}
          required
          disabled={disabled}
          allowClear
          invalid={
            shortNameMessageTone === 'error' && Boolean(shortNameMessage)
          }
          onChange={(event) => onShortName(event.target.value)}
        />
      </Field>
      <LogoMediaField
        value={logoMediaId}
        upload={logoUpload}
        disabled={disabled}
        label={t('logo')}
      />
      <div className="ds-form--inline">
        <Field label={t('primaryColor')} htmlFor={primaryId}>
          <ColorPicker
            id={primaryId}
            aria-label={t('primaryColor')}
            value={primaryColor}
            disabled={disabled}
            onChange={onPrimary}
          />
        </Field>
        <Field label={t('secondaryColor')} htmlFor={secondaryId}>
          <ColorPicker
            id={secondaryId}
            aria-label={t('secondaryColor')}
            value={secondaryColor}
            disabled={disabled}
            onChange={onSecondary}
          />
        </Field>
      </div>
    </>
  );
}

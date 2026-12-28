import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  type SubmitEvent,
  type RefObject,
  useId,
  useRef,
  useState,
} from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useNavigate } from 'react-router-dom';
import { createCompetition, fetchCompetitions } from '../api';
import { Button } from '@myclub/design-system';
import { Dialog } from '@myclub/design-system';
import { useClearMutationsOnOpen } from '@myclub/design-system';
import { useOpenEdge } from '@myclub/design-system';
import { Field } from '@myclub/design-system';
import { HomeBrand } from '../playup-ui/components/HomeBrand';
import { TextInput } from '@myclub/design-system';
import { TeamCrest } from '../playup-ui/TeamCrest';
import { ChevronRightIcon, CloseIcon } from '../playup-ui/icons/shellIcons';
import { PlusIcon } from '../playup-ui/icons/contentIcons';
import '../app-theme/fonts';
import { queryKeys } from '../queryKeys';
import { toIntlLocale } from '../i18n/intlLocale';
import {
  CompetitionStatusBadge,
  ErrorState,
  LoadingState,
  MutationError,
  PendingLabel,
} from '../ui';
import { declaredSchedule } from '../shell/competitionPeriod';
import { PreferencesMenu } from '../shell/PreferencesMenu';
import { useDocumentTitle } from '../shell/useDocumentTitle';
import { useThemeRoot } from '@myclub/design-system';
import {
  COMPETITION_NAME_MAX_LENGTH,
  type CompetitionListItem,
} from '../types';

/**
 * Home hub ops — outside the competition Shell (`.ds-root` only).
 * Choose or create a competition. Competition shell starts at `/competitions/:id…`.
 */
export function HomePage() {
  useThemeRoot();
  const { t } = useTranslation('home');
  const { t: tc } = useTranslation('competitions');
  const { t: tCommon } = useTranslation('common');
  const { t: tShell } = useTranslation('shell');
  useDocumentTitle([tShell('pageTitle.home')]);
  const [dialogOpen, setDialogOpen] = useState(false);
  const createTriggerRef = useRef<HTMLButtonElement>(null);

  const query = useQuery({
    queryKey: queryKeys.competitions.all,
    queryFn: fetchCompetitions,
  });

  const openCreate = () => setDialogOpen(true);
  const closeCreate = () => setDialogOpen(false);

  const isEmpty = query.data !== undefined && query.data.length === 0;

  return (
    <div
      className="ds-root pu-home"
      data-font="plex"
      data-palette="slate"
      data-density="standard"
    >
      <a className="ds-skip-link" href="#main">
        {tCommon('skipToContent')}
      </a>

      <PreferencesMenu className="shell-preferences--home" />

      <main id="main" className="pu-home__main">
        <HomeBrand lede={isEmpty ? tc('emptyHint') : t('lede')} />

        {query.isPending && <LoadingState size="home" />}

        {query.isError && <ErrorState error={query.error} />}

        {isEmpty && (
          <div className="ds-empty">
            <CreateButton
              buttonRef={createTriggerRef}
              onClick={openCreate}
              label={tc('create.cta')}
            />
          </div>
        )}

        {query.isError && (
          <CompetitionSection
            items={[]}
            onCreateClick={openCreate}
            createTriggerRef={createTriggerRef}
            showList={false}
          />
        )}

        {query.data && query.data.length > 0 && (
          <CompetitionSection
            items={query.data}
            onCreateClick={openCreate}
            createTriggerRef={createTriggerRef}
            showList
          />
        )}

        <CreateCompetitionDialog
          open={dialogOpen}
          onClose={closeCreate}
          returnFocusRef={createTriggerRef}
        />
      </main>
    </div>
  );
}

function CreateButton({
  onClick,
  label,
  buttonRef,
}: {
  onClick: () => void;
  label: string;
  buttonRef?: RefObject<HTMLButtonElement | null>;
}) {
  return (
    <span
      ref={(node) => {
        const button =
          node?.querySelector<HTMLButtonElement>('button') ?? null;
        if (buttonRef) {
          buttonRef.current = button;
        }
      }}
    >
      <Button
        variant="primary"
        icon={<PlusIcon size="sm" />}
        onClick={onClick}
      >
        {label}
      </Button>
    </span>
  );
}

function CompetitionSection({
  items,
  onCreateClick,
  createTriggerRef,
  showList,
}: {
  items: CompetitionListItem[];
  onCreateClick: () => void;
  createTriggerRef: RefObject<HTMLButtonElement | null>;
  showList: boolean;
}) {
  const { t } = useTranslation('competitions');

  return (
    <section
      className="ds-group"
      aria-labelledby="accueil-competitions-heading"
    >
      <div className="pu-home__section-head">
        <h2
          id="accueil-competitions-heading"
          className="pu-home__section-title"
        >
          {t('listLabel')}
        </h2>
        <CreateButton
          buttonRef={createTriggerRef}
          onClick={onCreateClick}
          label={t('create.cta')}
        />
      </div>

      {showList && (
        <div className="pu-home__panel">
          <ul className="pu-home__list" aria-label={t('listLabel')}>
            {items.map((item) => (
              <li key={item.id}>
                <CompetitionRow item={item} />
              </li>
            ))}
          </ul>
        </div>
      )}
    </section>
  );
}

function CompetitionRow({ item }: { item: CompetitionListItem }) {
  const { t, i18n } = useTranslation('competitions');
  const schedule = declaredSchedule(
    item.scheduledStart,
    item.scheduledEnd,
    toIntlLocale(i18n.language),
  );
  const scheduleLabel =
    schedule?.kind === 'both'
      ? t('schedule.both', { start: schedule.start, end: schedule.end })
      : schedule?.kind === 'start'
        ? t('schedule.from', { date: schedule.date })
        : schedule?.kind === 'end'
          ? t('schedule.until', { date: schedule.date })
          : null;

  return (
    <Link
      className="ds-interactive-row pu-home__row"
      to={`/competitions/${item.id}`}
    >
      <span className="pu-home__row-main">
        <TeamCrest name={item.name} logoMediaId={item.logoMediaId} size="md" />
        <span className="pu-home__row-copy">
          <span className="pu-home__row-name">{item.name}</span>
          {scheduleLabel ? (
            <span className="pu-home__row-meta">{scheduleLabel}</span>
          ) : null}
        </span>
      </span>
      <span className="pu-home__row-aside">
        <CompetitionStatusBadge status={item.status} />
        <span className="ds-interactive-row__chevron" aria-hidden="true">
          <ChevronRightIcon size="sm" />
        </span>
      </span>
    </Link>
  );
}

function CreateCompetitionDialog({
  open,
  onClose,
  returnFocusRef,
}: {
  open: boolean;
  onClose: () => void;
  returnFocusRef: RefObject<HTMLButtonElement | null>;
}) {
  const { t } = useTranslation('competitions');
  const { t: tCommon } = useTranslation('common');
  const navigate = useNavigate();
  const queryClient = useQueryClient();
  const formId = useId();
  const nameId = useId();
  const [name, setName] = useState('');

  useOpenEdge(open, { onOpen: () => setName('') });

  const mutation = useMutation({
    mutationFn: () => createCompetition({ name: name.trim() }),
    onSuccess: async (created) => {
      await queryClient.invalidateQueries({
        queryKey: queryKeys.competitions.all,
      });
      void navigate(`/competitions/${created.id}/structure`);
    },
  });

  useClearMutationsOnOpen(open, mutation);

  const trimmed = name.trim();
  const canSubmit =
    trimmed.length > 0 &&
    trimmed.length <= COMPETITION_NAME_MAX_LENGTH &&
    !mutation.isPending;

  return (
    <Dialog
      open={open}
      onClose={onClose}
      title={t('create.heading')}
      closeLabel={tCommon('close')}
      closeDisabled={mutation.isPending}
      returnFocusRef={returnFocusRef}
      size="sm"
      footer={
        <>
          <Button
            variant="ghost"
            disabled={mutation.isPending}
            icon={<CloseIcon size="sm" />}
            onClick={onClose}
          >
            {tCommon('cancel')}
          </Button>
          <Button
            type="submit"
            form={formId}
            variant="primary"
            disabled={!canSubmit}
            icon={mutation.isPending ? undefined : <PlusIcon size="sm" />}
          >
            {mutation.isPending ? (
              <PendingLabel>{t('create.submitting')}</PendingLabel>
            ) : (
              t('create.submit')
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
        className="ds-form"
        data-density="comfortable"
        onSubmit={(event: SubmitEvent) => {
          event.preventDefault();
          if (!canSubmit) {
            return;
          }
          mutation.mutate();
        }}
      >
        <Field
          label={t('create.nameLabel')}
          htmlFor={nameId}
          required
          counter={`${name.length}/${COMPETITION_NAME_MAX_LENGTH}`}
        >
          <TextInput
            id={nameId}
            value={name}
            onChange={(event) => setName(event.target.value)}
            disabled={mutation.isPending}
            placeholder={t('create.namePlaceholder')}
            maxLength={COMPETITION_NAME_MAX_LENGTH}
            required
            autoComplete="off"
            allowClear
          />
        </Field>
      </form>
    </Dialog>
  );
}

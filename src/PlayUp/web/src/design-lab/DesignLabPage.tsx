import { useLayoutEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import '../app-theme/fonts';
import './design-lab.css';
import { Status } from '@myclub/design-system';
import {
  AttentionBellIcon,
  ClassementsNavIcon,
  MatchesNavIcon,
  StructureNavIcon,
  OverviewNavIcon,
  RegulationNavIcon,
  SidebarCollapseIcon,
  SidebarExpandIcon,
  CloseIcon,
  TeamsNavIcon,
} from '../playup-ui/icons/shellIcons';
import { PlayUpLockupMark } from '../playup-ui/PlayUpLockupMark';
import { PlayUpWordmark } from '../playup-ui/PlayUpWordmark';
import { TeamCrest } from '../playup-ui/TeamCrest';
import { LabOverview } from './LabOverview';
import { LabHome } from './LabHome';
import { LabMatches } from './LabMatches';
import { LabMatchSheet } from './LabMatchSheet';
import { LabStandings } from './LabStandings';
import { LabDialog } from './LabDialog';
import { LabToast } from './LabToast';
import { LabTooltip } from './LabTooltip';
import { LabScrollbars } from './LabScrollbars';
import { LabForm } from './LabForm';
import { LabRegulation } from './LabRegulation';
import { LabStructurePageHead } from './LabStructurePageHead';
import { LabButton } from './LabButton';
import { LabWait, LabWaitAtom, type LabWaitKind } from './LabWait';
import {
  Toaster,
  Tooltip,
  getThemePreference,
  setThemePreference,
  useThemeRoot,
  type ThemePreference,
} from '@myclub/design-system';
import type { LabLifecycle } from './labData';
import { useShellChromeMotion } from '../shell/useShellChromeMotion';

type LabChromeVp = 'desktop' | 'tablet' | 'phone';

type LabView =
  | 'home'
  | 'home-empty'
  | 'home-loading'
  | 'wait'
  | 'dialog'
  | 'toast'
  | 'tooltip'
  | 'button'
  | 'scrollbars'
  | 'form'
  | 'regulation'
  | 'overview'
  | 'overview-loading'
  | 'matches'
  | 'match'
  | 'standings'
  | 'structure-pagehead';

/**
 * /design-lab — visual prototype for the competition-grid direction.
 *
 * Visual reference, outside product: fictional data, no API,
 * no existing surface modified. The top bar drives the prototype
 * (surface + lifecycle state); everything else is the proposed product.
 */
export function DesignLabPage() {
  useThemeRoot();
  const [view, setView] = useState<LabView>('overview');
  const [lifecycle, setLifecycle] = useState<LabLifecycle>('live');
  const [railCollapsed, setRailCollapsed] = useState(false);
  const [chromeVp, setChromeVp] = useState<LabChromeVp>('desktop');
  const [phoneNavOpen, setPhoneNavOpen] = useState(false);
  const { motionViewport, chromeReady } = useShellChromeMotion(chromeVp);
  const [waitKind, setWaitKind] = useState<LabWaitKind>('c');
  const [themePreference, setThemePreferenceState] =
    useState<ThemePreference>(getThemePreference);
  const labShellRef = useRef<HTMLDivElement>(null);

  const isHome =
    view === 'home' || view === 'home-empty' || view === 'home-loading';
  const isWaitBoard = view === 'wait';
  const isDialogBoard = view === 'dialog';
  const isToastBoard = view === 'toast';
  const isTooltipBoard = view === 'tooltip';
  const isButtonBoard = view === 'button';
  const isScrollbarsBoard = view === 'scrollbars';
  const isFormBoard = view === 'form';
  const isRegulationBoard = view === 'regulation';
  const labCollapsed = chromeVp === 'phone' ? false : railCollapsed;

  useLayoutEffect(() => {
    const root = labShellRef.current;
    if (!root || chromeVp !== 'phone') {
      root?.style.removeProperty('--shell-phone-chrome-end');
      return;
    }

    const header = root.querySelector('.ds-shell-header');
    if (
      !(header instanceof HTMLElement) ||
      typeof ResizeObserver === 'undefined'
    ) {
      return;
    }

    const sync = () => {
      root.style.setProperty(
        '--shell-phone-chrome-end',
        `${header.offsetHeight}px`,
      );
    };

    sync();
    const observer = new ResizeObserver(sync);
    observer.observe(header);
    return () => {
      observer.disconnect();
      root.style.removeProperty('--shell-phone-chrome-end');
    };
  }, [chromeVp]);

  const navReady = chromeVp === motionViewport && chromeReady;

  return (
    <div
      className="ds-root dlab"
      data-font="plex"
      data-palette="slate"
      data-density="standard"
    >
      <LabBar
        view={view}
        lifecycle={lifecycle}
        waitKind={waitKind}
        railCollapsed={railCollapsed}
        chromeVp={chromeVp}
        themePreference={themePreference}
        onView={setView}
        onLifecycle={setLifecycle}
        onWaitKind={setWaitKind}
        onRailCollapsed={setRailCollapsed}
        onChromeVp={(next) => {
          setChromeVp(next);
          setPhoneNavOpen(false);
          if (next === 'tablet') {
            setRailCollapsed(true);
          }
        }}
        onThemePreference={setThemePreferenceState}
      />

      {isWaitBoard ? (
        <LabWait />
      ) : isDialogBoard ? (
        <main
          className="dlab-dialog-board ds-shell-workspace"
          data-visual-surface="dialog"
        >
          <LabDialog />
        </main>
      ) : isToastBoard ? (
        <main className="dlab-toast-board ds-shell-workspace">
          <LabToast />
          <Toaster />
        </main>
      ) : isTooltipBoard ? (
        <main className="dlab-toast-board ds-shell-workspace">
          <LabTooltip />
        </main>
      ) : isButtonBoard ? (
        <main className="dlab-toast-board ds-shell-workspace">
          <LabButton />
        </main>
      ) : isScrollbarsBoard ? (
        <main className="dlab-toast-board ds-shell-workspace">
          <LabScrollbars />
        </main>
      ) : isFormBoard ? (
        <main
          className="dlab-form-board ds-shell-workspace"
          data-visual-surface="form"
        >
          <LabForm />
        </main>
      ) : isRegulationBoard ? (
        <main className="dlab-form-board ds-shell-workspace">
          <LabRegulation />
        </main>
      ) : isHome ? (
        <LabHome
          empty={view === 'home-empty'}
          waiting={view === 'home-loading' ? waitKind : undefined}
        />
      ) : (
        <div
          ref={labShellRef}
          className="dlab-shell"
          data-shell-vp={chromeVp}
          data-nav-open={phoneNavOpen ? 'true' : 'false'}
          data-nav-ready={navReady ? 'true' : 'false'}
        >
          <LabRail
            view={view}
            collapsed={labCollapsed}
            hideCollapse={chromeVp === 'phone'}
            onView={(next) => {
              setView(next);
              setPhoneNavOpen(false);
            }}
            onToggleCollapse={() => setRailCollapsed((value) => !value)}
          />
          <div className="dlab-column">
            <LabHeader
              lifecycle={lifecycle}
              chromeVp={chromeVp}
              phoneNavOpen={phoneNavOpen}
              onTogglePhoneNav={() => setPhoneNavOpen((value) => !value)}
            />
            {chromeVp === 'phone' && phoneNavOpen ? (
              <button
                type="button"
                className="shell-nav-backdrop"
                tabIndex={-1}
                aria-hidden="true"
                onClick={() => setPhoneNavOpen(false)}
              />
            ) : null}
            <main className="dlab-main ds-shell-workspace">
              {view === 'overview' && <LabOverview lifecycle={lifecycle} />}
              {view === 'overview-loading' && (
                <LabWaitAtom kind={waitKind} scale="page" />
              )}
              {view === 'matches' && <LabMatches />}
              {view === 'match' && <LabMatchSheet lifecycle={lifecycle} />}
              {view === 'standings' && <LabStandings />}
              {view === 'structure-pagehead' && <LabStructurePageHead />}
            </main>
          </div>
        </div>
      )}
    </div>
  );
}

/* ------------------------------------------------------------------ */
/* Lab chrome bar (outside product)                                    */
/* ------------------------------------------------------------------ */

const viewOptions: Array<{ key: LabView; label: string }> = [
  { key: 'home', label: 'Accueil' },
  { key: 'home-empty', label: 'Accueil vide' },
  { key: 'home-loading', label: 'Accueil chargement' },
  { key: 'wait', label: 'Attente' },
  { key: 'dialog', label: 'Dialog' },
  { key: 'toast', label: 'Toast' },
  { key: 'tooltip', label: 'Tooltip' },
  { key: 'button', label: 'Button' },
  { key: 'scrollbars', label: 'Scrollbars' },
  { key: 'form', label: 'Form' },
  { key: 'regulation', label: 'Règlement' },
  { key: 'overview', label: "Vue d'ensemble" },
  { key: 'overview-loading', label: "Vue d'ensemble chargement" },
  { key: 'matches', label: 'Matchs' },
  { key: 'match', label: 'Fiche match' },
  { key: 'standings', label: 'Classements' },
  { key: 'structure-pagehead', label: 'Structure PageHead' },
];

const waitKindOptions: Array<{ key: LabWaitKind; label: string }> = [
  { key: 'b', label: 'B — spinner' },
  { key: 'c', label: 'C — marque' },
];

const lifecycleOptions: Array<{ key: LabLifecycle; label: string }> = [
  { key: 'preparation', label: 'Préparation' },
  { key: 'live', label: 'En cours' },
  { key: 'done', label: 'Terminée' },
];

const chromeVpOptions: Array<{ key: LabChromeVp; label: string }> = [
  { key: 'desktop', label: 'Desktop' },
  { key: 'tablet', label: 'Tablette 768' },
  { key: 'phone', label: 'Phone 390' },
];

function LabBar({
  view,
  lifecycle,
  waitKind,
  railCollapsed,
  chromeVp,
  themePreference,
  onView,
  onLifecycle,
  onWaitKind,
  onRailCollapsed,
  onChromeVp,
  onThemePreference,
}: {
  view: LabView;
  lifecycle: LabLifecycle;
  waitKind: LabWaitKind;
  railCollapsed: boolean;
  chromeVp: LabChromeVp;
  themePreference: ThemePreference;
  onView: (v: LabView) => void;
  onLifecycle: (l: LabLifecycle) => void;
  onWaitKind: (kind: LabWaitKind) => void;
  onRailCollapsed: (collapsed: boolean) => void;
  onChromeVp: (vp: LabChromeVp) => void;
  onThemePreference: (preference: ThemePreference) => void;
}) {
  const showWaitKind = view === 'home-loading' || view === 'overview-loading';

  return (
    <div className="dlab-bar">
      <span className="dlab-bar__title">Design Lab</span>
      <span className="dlab-bar__group">
        <span className="dlab-bar__group-label">Surface</span>
        {viewOptions.map((option) => (
          <button
            key={option.key}
            type="button"
            className="dlab-bar__chip"
            data-active={view === option.key}
            onClick={() => onView(option.key)}
          >
            {option.label}
          </button>
        ))}
      </span>
      {showWaitKind ? (
        <span className="dlab-bar__group">
          <span className="dlab-bar__group-label">Atome</span>
          {waitKindOptions.map((option) => (
            <button
              key={option.key}
              type="button"
              className="dlab-bar__chip"
              data-active={waitKind === option.key}
              onClick={() => onWaitKind(option.key)}
            >
              {option.label}
            </button>
          ))}
        </span>
      ) : null}
      <span className="dlab-bar__group">
        <span className="dlab-bar__group-label">Cycle</span>
        {lifecycleOptions.map((option) => (
          <button
            key={option.key}
            type="button"
            className="dlab-bar__chip"
            data-active={lifecycle === option.key}
            onClick={() => onLifecycle(option.key)}
          >
            {option.label}
          </button>
        ))}
      </span>
      <span className="dlab-bar__group">
        <span className="dlab-bar__group-label">Chrome</span>
        {chromeVpOptions.map((option) => (
          <button
            key={option.key}
            type="button"
            className="dlab-bar__chip"
            data-active={chromeVp === option.key}
            onClick={() => onChromeVp(option.key)}
          >
            {option.label}
          </button>
        ))}
      </span>
      <span className="dlab-bar__group">
        <span className="dlab-bar__group-label">Theme</span>
        {(
          [
            ['system', 'Système'],
            ['light', 'Clair'],
            ['dark', 'Sombre'],
          ] as const
        ).map(([key, label]) => (
          <button
            key={key}
            type="button"
            className="dlab-bar__chip"
            data-active={themePreference === key}
            onClick={() => {
              setThemePreference(key);
              onThemePreference(key);
            }}
          >
            {label}
          </button>
        ))}
      </span>
      <span className="dlab-bar__group">
        <span className="dlab-bar__group-label">Rail</span>
        <button
          type="button"
          className="dlab-bar__chip"
          data-active={!railCollapsed}
          onClick={() => onRailCollapsed(false)}
        >
          Déplié
        </button>
        <button
          type="button"
          className="dlab-bar__chip"
          data-active={railCollapsed}
          onClick={() => onRailCollapsed(true)}
        >
          Replié
        </button>
      </span>
      <span className="dlab-bar__spacer" />
      <Link to="/dev/foundations">Foundations</Link>
      <Link to="/">← Quitter le lab</Link>
    </div>
  );
}

/* ------------------------------------------------------------------ */
/* Proposed shell                                                      */
/* ------------------------------------------------------------------ */

const labNavGroups: Array<{
  id: string;
  label: string;
  items: Array<{
    key: LabView | 'teams' | 'regulation';
    label: string;
    icon: typeof OverviewNavIcon;
    dest?: LabView;
  }>;
}> = [
  {
    id: 'pilotage',
    label: 'Pilotage',
    items: [
      {
        key: 'overview',
        label: "Vue d'ensemble",
        icon: OverviewNavIcon,
        dest: 'overview',
      },
    ],
  },
  {
    id: 'competition',
    label: 'Compétition',
    items: [
      {
        key: 'structure-pagehead',
        label: 'Structure',
        icon: StructureNavIcon,
        dest: 'structure-pagehead',
      },
      {
        key: 'matches',
        label: 'Calendrier & matchs',
        icon: MatchesNavIcon,
        dest: 'matches',
      },
      {
        key: 'standings',
        label: 'Classements',
        icon: ClassementsNavIcon,
        dest: 'standings',
      },
    ],
  },
  {
    id: 'referentiel',
    label: 'Référentiel',
    items: [
      { key: 'teams', label: 'Équipes', icon: TeamsNavIcon },
      { key: 'regulation', label: 'Règlement', icon: RegulationNavIcon },
    ],
  },
];

function LabRail({
  view,
  collapsed,
  hideCollapse = false,
  onView,
  onToggleCollapse,
}: {
  view: LabView;
  collapsed: boolean;
  hideCollapse?: boolean;
  onView: (v: LabView) => void;
  onToggleCollapse: () => void;
}) {
  return (
    <aside
      className="ds-shell-rail dlab-rail"
      data-collapsed={collapsed ? 'true' : 'false'}
      aria-label="Navigation"
    >
      <button
        type="button"
        className="ds-shell-rail__brand"
        onClick={() => onView('home')}
      >
        <PlayUpLockupMark />
        <span className="ds-shell-rail__wordmark">
          <PlayUpWordmark surface="chrome" />
        </span>
      </button>

      <nav className="ds-shell-rail__nav">
        {labNavGroups.map((group) => (
          <div key={group.id} className="ds-shell-rail__group">
            <p className="ds-shell-rail__group-label">{group.label}</p>
            {group.items.map((item) => {
              const Icon = item.icon;
              const railView = view === 'overview-loading' ? 'overview' : view;
              const isActive =
                item.dest !== undefined &&
                item.dest === railView &&
                item.key === item.dest;
              if (!item.dest) {
                return (
                  <Tooltip
                    key={item.key}
                    content={`${item.label} — bientôt disponible`}
                  >
                    <button
                      type="button"
                      className="ds-shell-rail__link"
                      disabled
                    >
                      <Icon className="ds-shell-rail__icon" />
                      <span className="ds-shell-rail__label">{item.label}</span>
                    </button>
                  </Tooltip>
                );
              }
              return (
                <button
                  key={item.key}
                  type="button"
                  className="ds-shell-rail__link"
                  data-active={isActive}
                  onClick={() => onView(item.dest!)}
                >
                  <Icon className="ds-shell-rail__icon" />
                  <span className="ds-shell-rail__label">{item.label}</span>
                </button>
              );
            })}
          </div>
        ))}
      </nav>

      {hideCollapse ? null : (
        <div className="ds-shell-rail__footer">
          <button
            type="button"
            className="ds-shell-rail__collapse"
            aria-expanded={!collapsed}
            onClick={onToggleCollapse}
          >
            {collapsed ? (
              <SidebarExpandIcon size="sm" />
            ) : (
              <SidebarCollapseIcon size="sm" />
            )}
          </button>
        </div>
      )}
    </aside>
  );
}

function LabHeader({
  lifecycle,
  chromeVp,
  phoneNavOpen,
  onTogglePhoneNav,
}: {
  lifecycle: LabLifecycle;
  chromeVp: LabChromeVp;
  phoneNavOpen: boolean;
  onTogglePhoneNav: () => void;
}) {
  const statusLabel =
    lifecycle === 'preparation'
      ? 'Préparation'
      : lifecycle === 'done'
        ? 'Terminée'
        : 'En cours';

  const statusTone =
    lifecycle === 'preparation'
      ? 'info'
      : lifecycle === 'done'
        ? 'neutral'
        : 'live';

  return (
    <header className="ds-shell-header dlab-header">
      {chromeVp === 'phone' ? (
        <button
          type="button"
          className="ds-shell-header__nav-toggle ds-btn ds-btn--ghost ds-icon-button"
          aria-expanded={phoneNavOpen}
          aria-label={phoneNavOpen ? 'Fermer le menu' : 'Ouvrir le menu'}
          onClick={onTogglePhoneNav}
        >
          {phoneNavOpen ? (
            <CloseIcon size="sm" aria-hidden="true" />
          ) : (
            <SidebarExpandIcon size="sm" aria-hidden="true" />
          )}
        </button>
      ) : null}
      <span
        className="ds-shell-header__crest dlab-header__crest"
        aria-hidden="true"
      >
        <TeamCrest
          name="Championnat des Vétérans — Automne 2026"
          size={chromeVp === 'phone' ? 'md' : 'lg'}
        />
      </span>
      <div className="ds-shell-header__identity">
        <span className="ds-shell-header__name">
          Championnat des Vétérans — Automne 2026
        </span>
        <span className="ds-shell-header__meta">
          <Status density="compact" tone={statusTone} variant="soft">
            {statusLabel}
          </Status>
          <span className="shell-header__meta-separator" aria-hidden="true">
            ·
          </span>
          <span className="shell-header__period">12 sept. — 10 oct. 2026</span>
        </span>
      </div>
      <span className="ds-shell-header__spacer" aria-hidden="true" />
      <button
        type="button"
        className="ds-btn ds-btn--ghost ds-icon-button ds-shell-header__bell"
        aria-label="À traiter (2)"
        disabled={lifecycle !== 'live'}
      >
        <AttentionBellIcon />
        {lifecycle === 'live' ? (
          <span className="ds-shell-header__badge ds-num">2</span>
        ) : null}
      </button>
    </header>
  );
}

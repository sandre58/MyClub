import type { ReactNode } from 'react';
import {
  ClassementsNavIcon,
  MatchesNavIcon,
  OverviewNavIcon,
  RegulationNavIcon,
  StructureNavIcon,
  TeamsNavIcon,
} from '../design-system/icons/shellIcons';
import { PlayUpLockupMark } from '../design-system/PlayUpLockupMark';
import { PlayUpWordmark } from '../design-system/PlayUpWordmark';

const verticalItems = [
  'Journée 1 — Racing Sablons / FC Nord',
  'Journée 2 — US Montagne / Racing Sablons',
  'Journée 3 — Racing Sablons / AS Rivière',
  'Journée 4 — Olympique Est / Racing Sablons',
  'Journée 5 — Racing Sablons / Stade Laval',
  'Journée 6 — FC Ouest / Racing Sablons',
  'Journée 7 — Racing Sablons / Union Parc',
  'Journée 8 — Les Aigles / Racing Sablons',
  'Journée 9 — Racing Sablons / RC Vallons',
  'Journée 10 — Port Atlantique / Racing Sablons',
  'Journée 11 — Racing Sablons / Étoile Bleue',
  'Journée 12 — Trélazé FC / Racing Sablons',
];

const railDestinations = [
  { icon: OverviewNavIcon, label: "Vue d'ensemble" },
  { icon: StructureNavIcon, label: 'Structure' },
  { icon: MatchesNavIcon, label: 'Calendrier & matchs' },
  { icon: ClassementsNavIcon, label: 'Classements' },
  { icon: TeamsNavIcon, label: 'Équipes' },
  { icon: RegulationNavIcon, label: 'Règlement' },
  { icon: OverviewNavIcon, label: 'Archives saison 24' },
  { icon: StructureNavIcon, label: 'Formats personnalisés' },
  { icon: MatchesNavIcon, label: 'Plateaux' },
  { icon: ClassementsNavIcon, label: 'Fair-play' },
  { icon: TeamsNavIcon, label: 'Arbitres' },
  { icon: RegulationNavIcon, label: 'Documents ligue' },
];

function ScrollbarThemePair({
  title,
  children,
}: {
  title: string;
  children: ReactNode;
}) {
  return (
    <section className="ds-panel dlab-toast__panel" aria-label={title}>
      <h2 className="dlab-form__panel-title">{title}</h2>
      <div className="dlab-scrollbar-pair">
        <div
          className="ds-root dlab-scrollbar-theme"
          data-theme="light"
          data-palette="slate"
          data-density="standard"
        >
          <p className="ds-eyebrow dlab-scrollbar-theme__label">Clair</p>
          {children}
        </div>
        <div
          className="ds-root dlab-scrollbar-theme"
          data-theme="dark"
          data-palette="slate"
          data-density="standard"
        >
          <p className="ds-eyebrow dlab-scrollbar-theme__label">Sombre</p>
          {children}
        </div>
      </div>
    </section>
  );
}

/**
 * Design Lab — scrollbar specimens (direction A, global foundation).
 */
export function LabScrollbars() {
  return (
    <div className="dlab-toast dlab-scrollbars">
      <header className="dlab-toast__intro">
        <p className="ds-eyebrow">Design System</p>
        <h1 className="dlab-toast__title">Scrollbars</h1>
        <p className="dlab-toast__lede">
          Direction A « Fin discret » — voie 12&nbsp;px, pouce 6&nbsp;px au
          repos et 8&nbsp;px au survol ou à l&apos;appui. Marque bleue à
          l&apos;appui seulement. Rail marine : variante on-chrome. Pas
          d&apos;animation.
        </p>
      </header>

      <section
        className="ds-panel dlab-toast__panel"
        aria-label="Tokens et états"
      >
        <h2 className="dlab-form__panel-title">États (tokens)</h2>
        <div className="dlab-scrollbar-pair">
          <div
            className="ds-root dlab-scrollbar-theme"
            data-theme="light"
            data-palette="slate"
          >
            <ul className="dlab-scrollbar-tokens" aria-label="Clair">
              <li>
                <span
                  className="dlab-scrollbar-tokens__swatch"
                  style={{ background: 'var(--color-scrollbar-thumb)' }}
                />
                Repos — <code>--color-scrollbar-thumb</code>
              </li>
              <li>
                <span
                  className="dlab-scrollbar-tokens__swatch"
                  style={{ background: 'var(--color-scrollbar-thumb-hover)' }}
                />
                Survol — <code>--color-scrollbar-thumb-hover</code>
              </li>
              <li>
                <span
                  className="dlab-scrollbar-tokens__swatch"
                  style={{ background: 'var(--color-scrollbar-thumb-active)' }}
                />
                Appui — <code>--color-scrollbar-thumb-active</code>
              </li>
            </ul>
          </div>
          <div
            className="ds-root dlab-scrollbar-theme"
            data-theme="dark"
            data-palette="slate"
          >
            <ul className="dlab-scrollbar-tokens" aria-label="Sombre">
              <li>
                <span
                  className="dlab-scrollbar-tokens__swatch"
                  style={{ background: 'var(--color-scrollbar-thumb)' }}
                />
                Repos
              </li>
              <li>
                <span
                  className="dlab-scrollbar-tokens__swatch"
                  style={{ background: 'var(--color-scrollbar-thumb-hover)' }}
                />
                Survol
              </li>
              <li>
                <span
                  className="dlab-scrollbar-tokens__swatch"
                  style={{ background: 'var(--color-scrollbar-thumb-active)' }}
                />
                Appui
              </li>
            </ul>
          </div>
        </div>
        <p className="dlab-form__hint">
          Épaisseur réelle : interactif dans les zones ci-dessous (survol /
          appui du pouce).
        </p>
      </section>

      <ScrollbarThemePair title="Défilement vertical">
        <div className="dlab-scrollbar-scroll dlab-scrollbar-scroll--vertical">
          <ul className="dlab-scrollbar-list">
            {verticalItems.map((label) => (
              <li key={label}>{label}</li>
            ))}
          </ul>
        </div>
      </ScrollbarThemePair>

      <ScrollbarThemePair title="Défilement horizontal (classement)">
        <div className="ds-standings-wrap">
          <table className="ds-standings dlab-scrollbar-table">
            <thead>
              <tr>
                <th scope="col">Rang</th>
                <th scope="col" className="team">
                  Équipe
                </th>
                <th scope="col">J</th>
                <th scope="col">G</th>
                <th scope="col">N</th>
                <th scope="col">P</th>
                <th scope="col">BP</th>
                <th scope="col">BC</th>
                <th scope="col">Diff</th>
                <th scope="col">Pts</th>
                <th scope="col">Domicile</th>
                <th scope="col">Extérieur</th>
                <th scope="col">Forme</th>
              </tr>
            </thead>
            <tbody>
              {verticalItems.slice(0, 8).map((label, index) => (
                <tr key={label}>
                  <td className="rank ds-num">{index + 1}</td>
                  <td className="team">{label.split(' — ')[0]}</td>
                  <td className="ds-num">12</td>
                  <td className="ds-num">7</td>
                  <td className="ds-num">2</td>
                  <td className="ds-num">3</td>
                  <td className="ds-num">24</td>
                  <td className="ds-num">15</td>
                  <td className="ds-num">+9</td>
                  <td className="ds-num">23</td>
                  <td className="ds-num">WWDWL</td>
                  <td className="ds-num">LDWWL</td>
                  <td className="ds-num">↑2</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </ScrollbarThemePair>

      <ScrollbarThemePair title="Défilement vertical et horizontal (coin)">
        <div className="dlab-scrollbar-scroll dlab-scrollbar-scroll--both">
          <BidirectionalGrid />
        </div>
      </ScrollbarThemePair>

      <section className="ds-panel dlab-toast__panel" aria-label="Rail marine">
        <h2 className="dlab-form__panel-title">
          Rail shell (`.ds-shell-rail`)
        </h2>
        <p className="dlab-form__hint">
          Fond marine fixe — pouce on-chrome, accent à l&apos;appui. Défiler la
          navigation.
        </p>
        <aside
          className="ds-shell-rail dlab-scrollbar-rail"
          aria-label="Exemple rail"
        >
          <div className="ds-shell-rail__brand">
            <PlayUpLockupMark />
            <span className="ds-shell-rail__wordmark">
              <PlayUpWordmark surface="chrome" />
            </span>
          </div>
          <nav className="ds-shell-rail__nav" aria-label="Destinations">
            {railDestinations.map(({ icon: Icon, label }) => (
              <button key={label} type="button" className="ds-shell-rail__link">
                <Icon className="ds-shell-rail__icon" />
                <span className="ds-shell-rail__label">{label}</span>
              </button>
            ))}
          </nav>
        </aside>
      </section>
    </div>
  );
}

function BidirectionalGrid() {
  const rows = 14;
  const cols = 12;
  return (
    <table className="dlab-scrollbar-grid">
      <tbody>
        {Array.from({ length: rows }, (_, row) => (
          <tr key={row}>
            {Array.from({ length: cols }, (_, col) => (
              <td key={col}>
                L{row + 1}·C{col + 1}
              </td>
            ))}
          </tr>
        ))}
      </tbody>
    </table>
  );
}

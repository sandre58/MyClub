# Design system split — core / Play'Up (2026-12-15)

The web design system will serve several applications. This inventory records
what stays in the application-agnostic core and what moved to the Play'Up
layers, so the next app starts from a clean core.

Root: `src/PlayUp/web/src/`.

## Layers

| Layer         | Path                    | Contents                                                                                                                                                                    |
| ------------- | ----------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Core          | `DesignSystem/web/src/` | Default palette (light / dark), tokens, generic foundations (`.ds-*`), generic components, `icons/coreIcons.tsx`, `theme/` runtime, hooks and stores, contrast test helpers |
| Play'Up theme | `app-theme/`            | Slate brand + chrome overrides, IBM Plex face (`fonts.ts`, `typography.css`), numeric display roles, domain colors (`--playup-*`)                                           |
| Play'Up UI    | `playup-ui/`            | Lockups, crest, trend icon, product components and recipes (`.pu-*`), product icon sets, router link adapter                                                                |

Stylesheet entry for Play'Up: `src/playup.css` (core → theme → recipes).

## Moved to `playup-ui/`

| Item                                                                                               | Reason                                                                                             |
| -------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------- |
| `PlayUpLockupMark`, `PlayUpWordmark`, `HomeBrand`, `foundations/brand.css`, `foundations/home.css` | Play'Up brand assets and Accueil                                                                   |
| `TeamCrest`, `foundations/team-crest.css`, `mediaContentUrl`                                       | Sport team identity; Media URL is Play'Up API                                                      |
| `TrendIcon`                                                                                        | 12° brand angle (Play'Up)                                                                          |
| `MatchHero`, `MatchRound`, `MatchRoundStatus`, `MatchRow`, `foundations/match.css`                 | Match domain                                                                                       |
| `LiveStatus`, `foundations/live.css`                                                               | Live match status (the `live` tone itself stays core)                                              |
| `Overview*`, `CycleLine`, `AttentionGroup`, `AttentionRow`, `foundations/overview.css`             | Competition overview                                                                               |
| `StandingsLegend`, `OutcomePoints`, `pointsBaremeWarning`, `foundations/standings.css`             | Standings and points rules                                                                         |
| `EntryCell`, `entryCellListItemClassName`, `AlreadyPlacedStatus`                                   | Draw / entries domain                                                                              |
| `WaitMark` (wrapper)                                                                               | Passes the Play'Up mark to the core `WaitMark mark={…}`                                            |
| `icons/contentIcons`, `shellIcons`, `metaIcons`                                                    | Product vocabulary icons; generic ones re-exported from `DesignSystem/web/src/icons/coreIcons.tsx` |
| Numeric roles `.pu-num-*` (`foundations/numbers.css`)                                              | Score / points display sizes; core keeps `.ds-num`                                                 |
| `routerLink.tsx` (`renderRouterLink`)                                                              | react-router adapter passed to `configureLinkRenderer`                                             |

## Moved to `app-theme/`

| Item                                                                                            | Reason                                                                                   |
| ----------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------------------------- |
| `palettes/slate.css`, `slate-dark.css`                                                          | Now brand + chrome overrides only; neutrals and tones come from the core default palette |
| `fonts.ts`, `typography.css`                                                                    | IBM Plex is Play'Up's choice; core defaults to the platform UI font                      |
| `--text-score`, `--text-hero-num`, `--text-row-score`, `--text-standings-pts`, `--text-counter` | Sport numeric roles                                                                      |
| `domain.css`                                                                                    | Medals, disciplinary cards                                                               |

`--brand-skew` was removed (no consumer left).

## Decoupled in place (core)

| Item                    | Change                                                                                                   |
| ----------------------- | -------------------------------------------------------------------------------------------------------- |
| `TextLink`              | Renders through `configureLinkRenderer` / `LinkProvider` (plain `<a>` by default); no `react-router-dom` |
| `theme/config.ts`       | `configureThemeStorage(key)`; default key `ds:theme`, Play'Up sets `playup:theme`                        |
| `Upload`                | `fallback?: ReactNode` instead of `name` / `primaryColor` / crest                                        |
| `WaitMark`              | Required `mark: ReactNode`                                                                               |
| `foundations/shell.css` | Rail lockup sizing moved to `playup-ui/foundations/brand.css`                                            |

## Kept in core (decided)

- `live` tone: an activity signal, generic beyond sport (live sync, on air).
- `GradientSeparator`, `RatioMessageGauge`, `ReorderList`, `useDiscardConfirm`,
  `useClearMutationsOnOpen`: no product vocabulary.
- Shell layout foundation (`foundations/shell.css`): generic rail / header
  geometry; chrome colors come from the app theme.

## Guards

- `DesignSystem/web/src/boundary.contract.test.ts` — no import outside the core
  except `react`, `react-dom`, `lucide-react` and test tools; no `pu-` class.
- `DesignSystem/web/src/foundations/contrast.contract.test.ts` — default palette.
- `app-theme/theme.contrast.test.ts` — Play'Up theme and medals.

## Workspace package (done)

`@myclub/design-system` ships from `src/DesignSystem/web/` as an npm workspace package (repo root `package.json` workspaces). Play'Up web depends on it alongside `src/PlayUp/web/package.json` scripts.

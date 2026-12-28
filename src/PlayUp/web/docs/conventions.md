# Conventions — Play’Up web

Source of truth for **file / component / CSS / hook / i18n key naming** in `src/PlayUp/web`.

Product vocabulary (Stage → Phase, Entry → Équipe, …) lives in [i18n.md](./i18n.md) (glossary). This document does **not** redefine product copy.

Preference for change: **suppression > simplification > factorisation > abstraction**. No mass renames for cosmetic homogeneity.

## Stack & tooling (facts, not promises)

| Concern | Tool                                                                   |
| ------- | ---------------------------------------------------------------------- |
| Lint    | **Oxlint** (`.oxlintrc.json`) — not ESLint                             |
| Format  | **Prettier** (`.prettierrc.json`, `npm run format` / `format:check`)   |
| Types   | `tsc -p … --noEmit` (`npm run typecheck`); `tsc -b` in `npm run build` |
| Tests   | Vitest + Testing Library (`npm run test:run`)                          |
| Editor  | Rider or VS Code, optional — `.vscode/launch.json` is committed        |

Local checks before a push: [AGENTS.md](../../../../AGENTS.md). Oxlint **warnings** fail CI (`--deny-warnings`).

## Folders and dependency direction

```txt
types → model → api, queryKeys → shell, ui.tsx → pages → App
```

| Folder                                | Holds                                                              | Must not import                                         |
| ------------------------------------- | ------------------------------------------------------------------ | ------------------------------------------------------- |
| `types/`, `api/`                      | HTTP wire types and calls                                          | `pages/`                                                |
| `model/`                              | Pure logic: diagnostics, navigation, problem messages, view models | React, TanStack Query, `playup-ui/`, `shell/`, `pages/` |
| `playup-ui/`, `layout/`, `app-theme/` | Product visuals and brand                                          | `pages/`                                                |
| `shell/`, `ui.tsx`                    | Application chrome and shared states                               | `pages/`                                                |
| `pages/<domain>/`                     | Screens of one functional domain                                   | —                                                       |

`model/` may import `types/`, `i18n/`, errors and constants from `api`, and `i18next`. A translation function is passed in as a parameter (`t`); type-only imports from packages are allowed.

`pages/` is grouped by functional domain (`structure/`, `match/`, `teams/`, `regulation/`, `competition/`, `stage/`, `classements/`). Isolated pages (`HomePage`, `NotFoundPage`) stay at its root. This is not `features/`.

`pages/structure/` is layered, and a layer imports only the layers below it, without cycles between folders:

```txt
shared/ → composition/, draw/, issues/, … → fiche/ → StructurePage.tsx
```

The phase fiche derives everything it shows from `model/structure/phase/buildPhaseView`, and holds its open dialog in one `PhaseDialog` state.

Shared page components (same folder as their screens, not `playup-ui/`): `pages/structure/intents/StructureIntentEditorShell`, `StructureIntentFiguresBanner`, `StructureIntentExpandableRow` (qualification / progression / final ranking dialog chrome); `pages/teams/TeamIdentityDialog` (add + edit entry identity).

[`src/architecture.contract.test.ts`](../src/architecture.contract.test.ts) enforces these rules.

Do **not** invent other app-level folders (`hooks/`, `services/`, `features/`, `components/`) without an explicit architecture decision.

## Files

| Kind                              | Convention                 | Examples                                   |
| --------------------------------- | -------------------------- | ------------------------------------------ |
| React components / pages          | `PascalCase.tsx`           | `TeamsPage.tsx`, `StructurePhaseFiche.tsx` |
| Helpers / pure modules            | `camelCase.ts`             | `structureInvalidation.ts`, `queryKeys.ts` |
| Tests                             | colocated `Nom.test.ts(x)` | `TeamsPage.test.tsx`                       |
| Page CSS (multi-component domain) | `domaine.css`              | `structure.css`, `regulation.css`          |
| Page CSS (single isolated page)   | `PageName.css`             | `StructurePage.css` (page-local layout)    |
| DS foundations                    | `kebab-case.css`           | `panels.css`, `selectable-tile.css`        |
| DS React                          | `PascalCase.tsx`           | `Dialog.tsx`, `ChoiceTile.tsx`             |

## React & hooks

- Hooks named `useX`, **colocated** with the consumer (page/shell/DS) — no catch-all `hooks/` dump.
- Server state = TanStack Query + `queryKeys` factory only.
- Local UI state = `useState` next to the UI; no global store / Context “god”.
- Comments in source: **English**. User-facing copy: **French default** via i18n (see [i18n.md](./i18n.md)).

## CSS

| Layer          | Prefix / tokens                                                       |
| -------------- | --------------------------------------------------------------------- |
| Public tokens  | `--color-*`, `--space-*`, type, geometry, density, motion             |
| DS foundations | `.ds-*`                                                               |
| Page / domain  | domain prefix (`structure-`, `teams-`, `overview-`, `regulation-`, …) |

Surfaces: Canvas / Groupe / Panneau (`.ds-panel`) / Overlay — no fifth “card farm” level. Tile families **A** (ChoiceTile) / **B** (`.ds-selectable-tile`) / **C** (panel) — see [design-system.md](./design-system.md) § Surfaces / tiles / panels.

## i18n keys (naming only)

- Semantic keys, not French prose (`competition.change`, not `changer`).
- One key = one product meaning; named interpolation (`{{count}}`, `{{name}}`).
- Namespaces stay the existing set (`common`, `shell`, `structure`, …) — see [i18n.md](./i18n.md).
- Wire / DTO enums stay English PascalCase; labels go through i18n.

## Icons

- **Always** consume icons via wrappers: `Icon` + `coreIcons` / `toastIcons` (`@myclub/design-system`, `DesignSystem/web/src/icons/`) or the Play'Up sets `contentIcons` / `shellIcons` / `metaIcons` (`src/playup-ui/icons/`).
- `from 'lucide-react'` is allowed **only** inside `DesignSystem/web/src/icons/**` and `src/playup-ui/icons/**` (and optionally `design-lab/` playground specimens).
- Distinguish **technical chrome** (chevron, close, theme sun/moon) in `shellIcons` / `metaIcons` from **product content** glyphs in `contentIcons` / `toastIcons`.
- Do not invent one-off semantic wrappers for a single decorative use; reuse an existing named icon when the concept matches.
- Usage rules (where icons belong / are forbidden): `.cursor/rules/design/09-icons.mdc`.

### Content glyph map

Same meaning shares one glyph. A repeated object family may share one glyph.

| Wrapper                             | Glyph     | Meaning                                                               |
| ----------------------------------- | --------- | --------------------------------------------------------------------- |
| `NextActionIcon`                    | Flag      | Next action, and completing a phase (finish)                          |
| `RoundsStatIcon`                    | Milestone | Cup / Swiss round count                                               |
| `MatchdayStatIcon`                  | Calendar  | Matchdays                                                             |
| `DrawPendingIcon`, `DrawConfigIcon` | Shuffle   | Draw object (pending state and draw configuration). Shared on purpose |
| `RandomIcon`                        | Dices     | Random draw action                                                    |

Decorative per-row glyphs stay out. `lucide-react` stays inside the icon wrapper folders.

## Routes & query keys

- Product routes may stay French (`classements`, …) — intentional.
- Query keys: English, stable, only via `queryKeys.ts`.

## CSS tooling and audits

| Goal                                         | Command                                                                                                                                             |
| -------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------------------------- |
| **CI / normative CSS**                       | `npm run lint:css` (Stylelint, `src/**/*.css`)                                                                                                      |
| **Repo-wide hygiene report**                 | `npm run frontend:audit` (orphan classes, import graph, duplicate decl blocks — heuristic)                                                          |
| **FE module graph (dead-code audit)**        | `npm run frontend:module-graph` (static reachability from `main.tsx` + test-only support — report-only)                                             |
| **CSS class buckets (S4)**                   | `npm run frontend:css:qualify` (companion to `frontend:audit` — dynamic `className` false positives)                                                |
| **Repo-wide i18n keys**                      | `npm run i18n:audit:repo`                                                                                                                           |
| **i18n suspicious buckets (S3)**             | `npm run i18n:audit:qualify` (report-only; pluriels `_one`/`_other` ≠ défauts)                                                                      |
| **Structure fiche only**                     | `npm run css:audit`, `npm run i18n:audit`                                                                                                           |
| **Rider selector / unknown `var(--*)` scan** | `npm run css:audit:rider` (report); `npm run css:audit:rider -- --fix` joins broken selector lines only — **never** merges comment lines with rules |

### JetBrains Rider

Rider shows **built-in CSS inspections** (duplicate properties, unknown properties, etc.) in addition to Stylelint. Those warnings are **not** identical to `npm run lint:css`. To align the editor with CI:

1. **Settings → Languages & Frameworks → Style Sheets → Stylelint** — enable and use the project `node_modules` (`.stylelintrc.json` at web root).
2. Treat **`npm run lint:css`** as the merge gate; triage Rider-only highlights separately (often duplicate declarations across selectors or DS modifier classes that Stylelint allows).

Hygiene scripts (`frontend:audit`, …) are **report-only** — verify before deleting CSS or keys.

## HTTP contract modules

- Callers keep importing from barrels `src/api.ts` and `src/types.ts`.
- Implementation lives under `src/api/*` and `src/types/*` by Host domain (competitions, entries, stages, matches, draws, …).
- One HTTP path only (`src/api/http.ts`). No OpenAPI code generation.

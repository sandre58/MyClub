# Design System (Play’Up web)

Operational SoT for the design system package `@myclub/design-system` (`src/DesignSystem/web/src/`, repo root) and its Play'Up theme and recipes (`src/app-theme/`, `src/playup-ui/`). Product intent: Notion **Identité visuelle**.

## Principle

> **One visual source of truth.** Tokens + foundations live in the Design System. The Design Lab and `/dev/foundations` demonstrate; they never redefine controls or tokens.

## Layers

The design system is **application-agnostic**: it will serve several apps. Play'Up is one theme plus one set of product recipes on top of it.

### CSS cascade layers (Play'Up)

Stylesheet priority is fixed in `src/playup-layers.css` (lowest → highest). Later layers win over earlier ones without relying on `!important` or selector arms races.

| Cascade layer | Stylesheet source                                          | Role                                                       |
| ------------- | ---------------------------------------------------------- | ---------------------------------------------------------- |
| `playup-base` | `src/index.css`                                            | Global reset, native control defaults, shared admin chrome |
| `ds`          | `@myclub/design-system/index.css`                          | Tokens, default palette, generic `.ds-*` foundations       |
| `theme`       | `src/app-theme/index.css`                                  | Slate brand + chrome primitives, font, domain colors       |
| `recipes`     | `src/playup-ui/index.css`, `src/shell/*.css`               | Play'Up visual recipes (`.pu-*`) and shell layout chrome   |
| `pages`       | `src/pages/**/*.css`, Design Lab / Foundations harness CSS | Route-local layout and dev harness surfaces                |

`playup-base`, `ds`, `theme`, and `playup-ui` use `layer()` on their `@import` in `src/playup.css`. Shell stylesheets wrap rules in `@layer recipes`; page and harness CSS wrap rules in `@layer pages`. Code-split page and harness stylesheets repeat `@layer playup-base, ds, theme, recipes, pages;` at the top so layer order stays defined when that chunk loads without `playup-layers.css` ahead of it. At equal specificity, `pages` wins over `recipes` because of cascade layer order, not because of stylesheet load order.

Entry: `src/playup.css` (loaded once from `main.tsx`). Token sheets are imported only through the `ds` + `theme` stack — not duplicated in `index.css`.

| Layer                 | Path                                                                | Role                                                                   |
| --------------------- | ------------------------------------------------------------------- | ---------------------------------------------------------------------- |
| Default palette       | `DesignSystem/web/src/palettes/default.css`, `default-dark.css`     | Neutrals, semantic tones, generic brand + chrome (`--primitive-*`)     |
| Tokens                | `DesignSystem/web/src/tokens/*.css`                                 | Public API (`--color-*`, `--space-*`, type, geometry, density, motion) |
| Foundations           | `DesignSystem/web/src/foundations/*.css`                            | Generic recipes (`.ds-*` classes)                                      |
| React                 | `DesignSystem/web/src/components/`, `icons/coreIcons.tsx`, `theme/` | Primitives without product vocabulary, i18n, router or API             |
| App theme (Play'Up)   | `app-theme/`                                                        | Slate brand + chrome overrides, IBM Plex, numeric roles, domain colors |
| App recipes (Play'Up) | `playup-ui/`                                                        | Lockups, crests, matches, standings, overview, home (`.pu-*` classes)  |

Stylesheet order in the main bundle (`src/playup.css` via `main.tsx`, plus `shell/*.css` from the static `AppShell` import): layered `index.css` (`playup-base`) → `DesignSystem/web/src/index.css` (`ds`) → `app-theme/index.css` (`theme`) → `playup-ui/index.css` (`recipes`) and shell CSS (`recipes`). Route code-split chunks add `pages/**/*.css` and harness CSS (`pages`). The app theme only overrides primitives; it never redefines `--color-*` roles.

### DS boundary

**Allowed in `DesignSystem/web/src/`:** interaction primitives (Dialog, Field, inputs, Status, Toaster…), generic icons, hooks, theme runtime, `react`, `react-dom`, `lucide-react`.

**Forbidden in `DesignSystem/web/src/`:** anything from `playup-ui/`, `app-theme/`, `pages/`, `shell/`, `i18n/`, `api/`; `react-router-dom`, `react-i18next`, `@tanstack/*`; product words in class names (`pu-*`). Enforced by `DesignSystem/web/src/boundary.contract.test.ts`.

**Injection points** (the app wires them once in `main.tsx`):

- **Links** — `configureLinkRenderer(renderLink)` once at startup (or `LinkProvider` for a subtree); `TextLink` renders through it (plain `<a href>` by default). Play'Up: `playup-ui/routerLink.tsx` (react-router), wired in `main.tsx` and `test/setup.tsx`.
- **Built-in labels** — `LabelsProvider` (or `configureDesignSystemLabels`) supplies localized chrome (`close`, `increment`, `ReorderList` move controls, color-picker `aria-label`s, …). Play'Up: `DesignSystemLabelsBridge` in `main.tsx` maps the `ds` i18n namespace into the provider so language preference updates portaled UI. Per-component props (`closeLabel`, `incrementLabel`, …) still win.
- **Theme storage key** — `configureThemeStorage('playup:theme')` before `initTheme()` (default `ds:theme`).
- **Brand marks** — `WaitMark mark={…}`, `Upload fallback={…}`: the DS takes a node, the app passes its lockup / crest (`playup-ui/components/WaitMark.tsx`).
- **Font** — the DS defaults `--font-sans` to the platform UI font; the app sets its face and loads it (`app-theme/typography.css`, `app-theme/fonts.ts`).

Feature adapters (e.g. logo upload + Media) live under `pages/` (see `pages/teams/LogoMediaField.tsx`). Inventory of what moved and why: [`docs/audit/design-system-split.md`](../../../../docs/audit/design-system-split.md).

## Color budget

Public **`--color-*`** roles on `.ds-root` (see `tokens/colors.css`). Default palette: neutral slate greys + indigo brand + charcoal chrome. Play'Up theme: **Slate** (`app-theme/palettes/slate*.css`, brand + chrome only).

- **`brand` vs `brand-fill`** — `--color-brand` colors text, links and icons (≥ 4.5:1 on canvas, surface and surface-secondary). `--color-brand-fill` (+ `-hover`) is the solid fill under `--color-on-brand` text (primary button, selected toggle, switch on). In dark they differ: a light brand for text, a deeper fill for buttons.
- **Shadows** — `--color-shadow` / `--color-shadow-soft` (black, opacity per theme) and the composed `--shadow-overlay` / `--shadow-raised`. Never build a shadow from `--color-ink`: ink turns light in dark.
- **`--color-workspace-edge`** — hairline between Shell chrome and the workspace. Transparent in light, visible in dark, where it adds to the chrome / canvas step (Play'Up chrome `oklch(33% 0.055 260)` vs dark canvas ≈ 1.4:1, guarded by `app-theme/theme.contrast.test.ts`).
- **Field outlines** — `--color-border-control` reaches 3:1 on surface and raised surface (WCAG 1.4.11): `.ds-input`, native inputs, switch track off, **secondary buttons**, **choice tiles**, and the **Upload** dashed border. `--color-border` / `--color-border-strong` / `--color-border-subtle` stay decorative on panels and separators.
- **Disabled controls** — `--opacity-disabled` (`tokens/geometry.css`, 0.55) on every disabled control recipe. Exceptions: primary/secondary buttons with an in-flight spinner (full opacity, wait cursor); `SwitchPanel` body when the switch is off (0.48 — gated inactive content, not a disabled control).
- **Tones** — for `brand`, `success`, `attention`, `error`, `info`, `live`: `--color-{tone}-soft` (tinted fill), `--color-{tone}-border` (tinted outline), `--color-{tone}-strong` (text on soft, ≥ 4.5:1). Amounts are palette primitives (`--primitive-tone-soft/border/strong`), tuned per theme. Pages never write `color-mix()`; the only exception carries a `/* color-mix-allowed: reason */` comment.
- **Surfaces** — `--color-surface-raised` (popover, dialog, tooltip, Select list; lighter than surface in dark), `--color-surface-subtle` (between surface and surface-secondary), `--color-surface-translucent` (frosted bars).
- **Interaction** — `--color-overlay-hover` / `--color-overlay-pressed` (translucent, theme-aware) and `--color-scrim` under modal layers (dialog, drawer). Never ink at N% for these: ink turns light in dark.
- **Contrast contract** — `DesignSystem/web/src/testing/paletteContrast.ts` lists every pair the DS promises: text roles on canvas / surface / surface-secondary / surface-raised (4.5:1), on-brand on brand-fill, tone strong on soft (4.5:1), soft `Status` ink on its tone wash over canvas / surface / surface-secondary (4.5:1), field outline and focus (3:1). `foundations/contrast.contract.test.ts` runs it on the default palette; each app runs it on its resolved theme (`app-theme/theme.contrast.test.ts`, which also checks the Play'Up medals). A palette change that breaks it fails CI.
- **Domain colors** (podium medals, disciplinary cards) are not design-system roles: they live in `src/app-theme/domain.css` as `--playup-*`, per theme.

## Palettes in OKLCH

Palette primitives (`palettes/default*.css`, `app-theme/palettes/slate*.css`) are written as `oklch(L% C H)`. Lightness is perceptual, so a lighter or darker variant of a hue keeps a predictable contrast; hue and chroma read directly. Values round-trip to the former hex exactly (no visual change).

- Convert or tune with `hexToOklch` / `oklchToHex` / `formatOklch` (`@myclub/design-system`). Contrast tests resolve `oklch()` to hex (`cssColorToHex`).
- Only palettes and `app-theme/` may write `oklch()` (stylelint).

### Brand blue and radii (arbitrated 2026-12-16)

Chosen in the Design Lab among scoped candidates (light and dark, live WCAG ratios):

- **Play'Up brand** (`app-theme/palettes/slate*.css`) — fill `oklch(55% 0.17 255)` / hover `oklch(50% 0.17 255)` for actions; text, links and focus `oklch(50% 0.17 255)`. Dark: text `oklch(74% 0.12 255)`, fill `oklch(52% 0.16 255)`. Rejected: `oklch(55% 0.17 255)` as text color (4.42:1 on canvas).
- **Radii** (design system, all apps) — `--radius-control` 6px, `--radius-panel` 8px; `--radius-round` unchanged.

## Theme (light / dark)

- User preference: `system` | `light` | `dark` — persisted under the key set by `configureThemeStorage` (Play'Up: `playup:theme`; default `system`).
- Resolved theme on DOM: `data-theme="light|dark"` on `.ds-root` and `document.documentElement`.
- **`applyTheme()`** (`src/DesignSystem/web/src/theme/applyTheme.ts`) is the **sole DOM authority** — do not set `data-theme` in React JSX.
- Dark content tokens: `DesignSystem/web/src/palettes/default-dark.css` (then the app's dark brand, e.g. `app-theme/palettes/slate-dark.css`) overrides **content primitives only** under `.ds-root[data-theme='dark']`.
- **Chrome primitives** (`--primitive-chrome*`) are set once per app (light file) and **never** overridden in dark — the shell chrome is theme-invariant.
- Preference UI: `ToggleButtonGroup` in **Préférences** (icon + label inline; binds to preference, not resolved theme).
- Accueil `PlayUpWordmark surface="home"` swaps light/dark rasters via CSS when `data-theme` changes.
- `useThemeRoot()` re-stamps `data-theme` after each React commit (React strips attributes it does not own).

## Validation surfaces

| Surface            | Role                                                                                                                  |
| ------------------ | --------------------------------------------------------------------------------------------------------------------- |
| `/dev/foundations` | Atom / token playground (Status, icons, crest, density, buttons CSS). **Not** the Form/Dialog/Toast specimen gallery. |
| `/design-lab`      | Compositions + **specimens of real DS components** (Button, Form, Dialog, Toast, …).                                  |
| Product            | Consumes DS; must adopt form stack for new/edited forms.                                                              |

### Design Lab anti-drift

- Specimens import DS components only.
- `design-lab.css` = harness (bar, viewport, boards) — never a parallel Input/Select/Dialog stylesheet.

## Button

- Canonical: `components/Button.tsx` + `foundations/actions.css` (`.ds-btn`, icon toolbars).
- **React `Button`** composes the existing classes — variants (`primary`, `secondary`, `ghost`, `destructive`, `attention`), `size="sm"`, leading `icon`, `iconOnly` (+ `iconDensity` / `iconTone`), and `pending` (spinner + label, `disabled` + `aria-busy`). Navigation: optional `to` renders through the app link renderer (styled anchor); pending/disabled falls back to a disabled `<button>`.
- **Icon-only** controls require an accessible name (`aria-label`). Pair with `Tooltip` for hint copy when useful.
- **Pending** on mutations: pass `pending` and usually `pendingLabel`; do not hand-roll spinner/disabled wiring in new code.
- Interactive specimen: Design Lab surface **Button** only. `/dev/foundations` still demonstrates raw CSS for atoms.
- Adopt **`Button` in new code**; migrate hand-authored `ds-btn` markup when a product task already touches the page (no big-bang).

## Dialog

- Canonical: `components/Dialog.tsx` + `foundations/dialog.css`.
- **`height`:** default `auto` (panel `max-height` only). `height="fixed"` sets `height` and `max-height` to `min(92vh, 52rem)` and makes the body a column flex region with `overflow: hidden` so only the inner scroll host moves (intent editors, draw, composition). Manual placement dialogs stay on the default height. Specimen: Design Lab **Dialog** → « Hauteur fixe (lg) ».
- **Portal:** `createPortal` to `document.body` so `--z-index-dialog` (40) stacks above shell chrome (workspace `isolation` no longer traps the overlay). Sibling portal hosts (toaster, tooltip, popover, select dropdown) stay outside the dialog `inert` walk. Full stack: `tokens/layer.css`.
- **Close = icon X**; accessible name via `closeLabel` (default « Fermer »). Do **not** replace with a text « Fermer » button.
- **Footer actions.** One right-aligned group. Order: destructive (`.ds-btn--destructive`) first, then a `--space-16` gap, then secondary actions, then the primary (`.ds-btn--primary`) last. Close stays the header X.
- **Initial focus.** Default `initialFocus="body"` focuses the first control in the body, then the footer rule below. `initialFocus="footer"` uses that footer rule only: focus never lands in the body. `pickFooterInitialFocus` order: enabled `.ds-btn--primary`, then the first enabled footer button that is neither primary nor destructive, then the header close X. Never a destructive button. Never the body. Pass `focusKey` to apply that focus again while the dialog stays open. The Structure draw dialog is the only product surface that sets `initialFocus="footer"`. `ConfirmDialog` keeps the default body path; its message is not focusable, so a danger confirm follows the same footer rule and focuses the ghost cancel (then X), not the destructive confirm.
- Interactive specimen: Design Lab surface **Dialog** only.
- `AttentionDrawer` is Shell triage — not Dialog.

## Hero facts

- Shared classes: `.structure-dialog-facts__facts`, `.structure-dialog-facts__fact`, `--primary` / `--secondary`, and `.structure-dialog-facts__fact-rule` between facts.
- Order is secondary, then the rule, then primary. The container sets `aria-live="polite"`.
- The draw dialog uses the same pattern: groups show the group count then the team count; a cup shows places then the team count. The facts stay the same whichever execution is selected.
- Shared shell: `StructureIntentFiguresBanner` in `pages/structure/intents/` (presentation only).

## Structure dialog page overrides (retained)

Large authoring dialogs use `height="fixed"` on `Dialog` — **do not** reach into `.ds-dialog__*` from page CSS.

Page-local layout and appearance that stay in `structure-dialogs.css` / related Structure sheets (`@layer pages`):

- **Choice tile overrides** inside dialogs — cup format tiles, scope tiles (`.structure-dialog-scope-tiles` on `ChoiceTile`), final-ranking rank controls (`.structure-attribution__*`), domain tiles in fiche dialogs.
- **Intent editor rows** — `.structure-intent-editor__*` list, row, flow, place map (qualification / progression).
- **Draw / placement** — `.structure-draw-dialog`, manual placement field stack (layout only).

Dialog **content** breakpoints (independent of shell chrome and page grid tiers): `28rem`, `30rem`, `36rem`, `40rem` as viewport `@media` width queries in `structure-dialogs.css` (not `@container` on the dialog panel). Regulation shared surfaces use `40rem` and `52rem` in `pages/regulation/regulation-shared.css` instead of the page grid `51.999rem` narrow tier.

## Match row

- Canonical: `playup-ui/components/MatchRow.tsx` + `playup-ui/foundations/match.css`.
- Optional `density?: 'compact'` sets `data-density="compact"`. Compact rows use `--text-label` on `.pu-match-row__team`, `--text-meta` on the muted score and the aside, and `min-height: 2rem`.
- Omitting `density` leaves the default row unchanged. Crest size stays a design-system size (`TeamCrest` `size="sm"`).

## Popover

- Canonical: `components/Popover.tsx` + `foundations/popover.css`.
- Anchored surface: portal to `document.body`, fixed placement, Escape + outside click.
- Shared caret notch: `data-side="below|above"` + `--ds-popover-caret-inset` toward the trigger.
- Enter/exit: `data-state="open|closed"` — opacity + 6px translate (tokens `--motion-*`).
- Consumers: **ColorPicker** panel, Shell **Preferences** menu.
- Density tokens (`--control-height`) are on `:root` so portaled panels resolve them.

## Tooltip

- Canonical: `components/Tooltip.tsx` + `foundations/tooltip.css`.
- V1 = **Hint** + **DisabledReason** + short **Labels** on icon-only controls (case-by-case; do not mass-migrate every `title`). Specimen: Design Lab **Tooltip**.
- Chrome: Overlay family — `surface` + border + `radius-control` (6px). Local shadow `0 2px 6px` (lighter than `--shadow-overlay`; no `--shadow-tooltip` token). Not `ink`/`on-ink` (explored in Design Lab only).
- Desktop: hover open **400 ms**, focus **0**, leave close **100 ms**, Escape/blur immediate.
- Mobile: long-press (**500 ms**) on primary-action triggers; tap-toggle otherwise; auto-dismiss **~3 s**.
- `role="tooltip"` + `aria-describedby`; text only; interactive content → Popover.
- Prefer short Tooltip when `aria-label` is richer (e.g. named entity). Crest: Tooltip only when the crest is the sole name cue. Do not infer Tooltip from the mere presence of `title` (Label vs Hint vs DisabledReason vs duplicate of visible text).

## Toast

- `Toaster` + `toastStore` (`notify`) + `foundations/toast.css`.
- Mount from `ShellMain` (or Design Lab); the component portals to `document.body` at `--z-index-toast` (45) so toasts stay above portaled dialogs.
- Specimen: Design Lab **Toast**. Contract: Notion Toast decision.
- Soft fill ≈ **16%** tone wash (icon + progress carry tone; no border). Docs previously said ~8% — CSS recipe is the SoT.

## LiveStatus vs Status

|         | `LiveStatus`                                 | `Status tone="live"`                 |
| ------- | -------------------------------------------- | ------------------------------------ |
| Role    | Match clock / in-play indicator              | Chip / badge for live tone           |
| Chrome  | Pulse `pu-live-dot` + soft live wash         | Status density/variant/shape recipes |
| Product | Prefer where a pulsing live mark is required | Prefer for list/chip “live” labels   |

Do not collapse them: pulse activity ≠ tone chip.

## Chip

- Canonical: `components/Chip.tsx` + `foundations/chips.css`.
- Fact / rule token (neutral, soft, accent, win/draw/loss) — **not** a lifecycle `Status`.
- Hint copy: wrap with `Tooltip` (native `title` is not the V1 tip path).

## Status

- Canonical: `components/Status.tsx` + `foundations/status.css`.
- Icon + label rows: wrap children in `.ds-status-inline` / `.ds-status-inline__icon`.
- Hub notes (Structure PageHead): `context` · `outline` · `pill`, short nominal label + `.ds-status-inline`; specimen in Design Lab **Structure PageHead**. Use `multiline` + `textBody` only when a longer wrapped label is explicitly required elsewhere.
- **Déjà placée** (`AlreadyPlacedStatus`): pin icon + **Tooltip** only (class `ds-placed-hint`, no Status chip). Specimen in Foundations (D2). In the draw grid, team name uses `.structure-draw-slot__name--placed` (secondary, semibold). No extra crest ring.
- **Tirage hero (cup):** before a partial launch with free slots and unplaced teams, the dialog shows a **duo** only — « Places libres » (secondary) and « À placer » (primary). Full grid or nothing left to draw → duo « Places » × « Équipes ». « Déjà en place » is not duplicated in the header (visible on rows via the pin).

## PageHead

- Canonical: `components/PageHead.tsx` + `foundations/page-head.css`.
- Workspace Shell destinations (Équipes, Règlement, Structure, Matchs, Classements): **title `--text-display`**, optional `actions` / `note` / `tools`, **no back** (rail is enough).
- Drill-downs (Stage, fiche match…): `PageHead` with `back` + optional `eyebrow` / badges.
- Do **not** confuse with `PanelHead` (panel/section titles, `--text-body`).

## TextLink / SkipLink

- Cross-surface CTA: `TextLink` + `.ds-text-link` (replaces page-local overview/classements links).
- Skip to main: `.ds-skip-link` (Accueil) / `.ds-skip-link--on-chrome` (Shell).

## Focus (keyboard)

- Geometry: `--focus-ring-width` (2px), `--focus-ring-offset` (2px), `--focus-ring-extent` (offset + width = 4px), and `--opacity-disabled` (0.55) in `tokens/geometry.css`. Semantic color `--color-focus` in `tokens/colors.css`.
- Aliases on **`:root` and `.ds-root`** in `foundations/focus.css` (so portaled lists resolve tokens): `--focus-halo` (surface gap + outer ring, keyboard only), `--focus-inset` (2px inset ring for active list options when `data-nav="keyboard"`).
- **Edit fields** (`.ds-input`, native `input` / `select` / `textarea` except checkbox, radio, range — including portaled Popover / Select surfaces): on `:focus` / `:focus-within` / `:focus-visible`, **state border** (`--color-brand` by default; `--color-error` / `--color-attention` when the parent `Field` is invalid or warning) **plus** outer `--focus-halo` on the shell (inner `.ds-input__control` stays borderless). Upload picture-card uses the same `--focus-halo` on `:focus-visible` (border still follows hover/focus brand rule in `foundations/forms/upload.css`).
- **List options (Select, DropDownButton):** background on hover/active; **inner ring only** when the list has `data-nav="keyboard"` and the option has `data-active="true"`. Set `data-nav` to `pointer` on pointer open or list hover, `keyboard` on arrow / Enter / Space navigation.
- **Other interactives** (buttons, links, tabs, choice tiles, checkboxes…): unchanged outer `--focus-halo` on `:focus-visible` only.
- **Clipping:** `.ds-dialog__body` and `.ds-scroll-safe` use negative margin + padding from `--focus-ring-extent` so halos are not clipped in dialogs and internal scroll lists.
- **`forced-colors`:** `outline: 2px solid CanvasText` on `:focus-visible` and `.ds-input:focus-within` (Windows High Contrast ignores box-shadow).
- **Measured contrast (WCAG, outer ring vs adjacent fill, Play'Up light `slate.css`):** surface **6.10:1**; canvas **5.49:1**; chrome **2.02:1**. `paletteContrast.ts` / CI enforce focus on canvas and surface (≥ 3:1); chrome is not in that contract and is below 3:1 with the current Slate focus on navy chrome.
- Selectable tiles (family **B**) move the halo to the tile container via `:has(.ds-selectable-tile__trigger:focus-visible)` — `foundations/selectable-tile.css`.
- Do not page-local override focus chrome on `.ds-*` controls; adjust tokens or the foundation recipe instead.

## Scrollbars

- **Direction** — global foundation A « Fin discret » in `foundations/scrollbars.css` (imported from `DesignSystem/web/src/index.css`). No utility class; all scrollable regions inherit the same recipe.
- **Tokens** — `--color-scrollbar-thumb`, `--color-scrollbar-thumb-hover`, `--color-scrollbar-thumb-active` (`tokens/colors.css`, primitives in `DesignSystem/web/src/palettes/default.css`); geometry `--scrollbar-size` (12px track) in `tokens/geometry.css`. UI and pages consume `--color-scrollbar-*` only, never `--primitive-scrollbar-*`.
- **WebKit** — transparent track; thumb via `border` inset on a 12px groove (6px visible at rest, 8px on hover/active). Brand blue on **active** only; rest and hover stay grey (theme-aware via `--primitive-text-secondary` / dark palette).
- **Firefox** — `scrollbar-width: thin` and `scrollbar-color` only inside `@supports not selector(::-webkit-scrollbar)` so Chromium 121+ keeps full `::-webkit-scrollbar` styling.
- **`forced-colors`** — entire custom block is under `@media (forced-colors: none)`; system scrollbars apply in high-contrast modes.
- **Shell rail** — `.ds-shell-rail` overrides the three scrollbar color tokens for on-chrome thumb (35% / 55% / chrome accent); marine background never follows light/dark content theme.
- **Lab** — `/design-lab` → **Scrollbars**: vertical list, horizontal standings wrap, bidirectional corner, rail specimen; light and dark via nested `.ds-root[data-theme]` harness (not product `applyTheme`).

## Meter

- Capsule track + fill (+ optional marker): `Meter` + `.ds-meter`.
- Used by Teams plateau and Règlement point gauges. **Not** the Règlement capacity min/max rail (page-local).

## Alert

- Prefer `Alert` over bare `.ds-notice` when an icon helps scan. Soft-fill tone recipes in `feedback.css`.

## BackLink

- Drill-down back navigation: `BackLink` + `.ds-back-link` (left arrow + label).
- Navigation uses the same link mechanism as `TextLink` (`configureLinkRenderer` / `LinkProvider`).
- Play'Up re-exports from `ui.tsx` for existing imports; new code may import from `@myclub/design-system`.

## PendingLabel

- Inline mutation / short status: `PendingLabel` + `.ds-pending-label` (small `ds-spinner` + text).
- Copy is always supplied by the app (i18n); the primitive has no built-in label catalog entry.
- Specimen: `/dev/foundations` (Feedback states). Buttons keep the spinner glyph, not `WaitMark`.

## EmptyState

- React: `EmptyState` in `@myclub/design-system`; Play'Up re-exports via `ui.tsx`. Styles in `foundations/panels.css` (`.ds-empty*`).
- Specimen: `/dev/foundations` (Feedback states).
- **variant** — `default` (left-aligned list empty) or `idle` (centered region empty: icon + title + optional hint/actions).
- **size** — pick by vertical budget, not by page:
  - `default` — full list / panel empty (padding `space-24`, large icon when present).
  - `compact` — nested sub-regions (Flux rails, composition hints): horizontal icon + copy via `.ds-empty__copy`, meta-sized title, minimal padding. Pair with `variant="idle"` and `iconSize="sm"` when an icon is shown.
  - `comfortable` — drawer / hub idle zones that need more air than default idle.
- **iconSize** — `sm` | `md` | `lg` on the icon slot (`.ds-empty__icon--*`); defaults to `sm` when `size="compact"`. Omit to keep the legacy default idle icon scale (2.75rem) on non-compact empties.
- Do not shrink empty states with page-local padding overrides when `size="compact"` fits; reserve local CSS for layout containers only (e.g. `.structure-phase-rail__empty`).

## Surfaces / tiles / panels (three families)

There is **no** generic `Card` foundation (see `foundations/surfaces.css`). New UI must pick one of the families below — do not invent a fourth “card” chrome.

| Family                 | Mechanism                                                               | Role                                                                                 | Typical usages                                                               |
| ---------------------- | ----------------------------------------------------------------------- | ------------------------------------------------------------------------------------ | ---------------------------------------------------------------------------- |
| **A. Choice tile**     | `ChoiceTile` + `.ds-choice-tile` (`role="checkbox"`, check glyph)       | Option inside a form, including a simple entity (crest + name) in a selection dialog | Structure scope, Regulation discipline, AddPhase format, Équipes affectation |
| **B. Selectable tile** | `SelectableTile` + `.ds-selectable-tile` + page layout (no check glyph) | Rich entity tile in a list or grid                                                   | Teams page, structure topology, qualif/prog rows, draw master                |
| **C. Panel**           | `.ds-panel` (+ `PanelHead`)                                             | Content container (not decorative card farm)                                         | Overview, Classements, Matches hub, Stage                                    |

Put tiles in a `ChoiceTileGroup`. A single choice is a `radiogroup` (one tab stop, arrow keys move the selection) and its tiles become radios; `multiple` keeps a group of checkboxes.

**PanelHead** — leading section icon uses `color-brand` (`.ds-panel-head__icon`). Do not recolor section icons to neutral gray.

**Also page-local (not a fourth family):**

| Pattern                  | Class                                  | Note                                                                       |
| ------------------------ | -------------------------------------- | -------------------------------------------------------------------------- |
| Phase fiche              | `.structure-fiche`                     | Structure layout métier — keep page-local until a second surface reuses it |
| Domain sections in fiche | `.structure-domain-tile`               | Internal fiche sections (FormSection-like), **not** family B selection     |
| Attribution tiles        | `.structure-attribution__tile`         | Dialog content blocks (not selection chrome)                               |
| Schematic pots           | `.regulation-schematic__card*`         | Diagram cells — naming historical; not family B                            |
| Disciplinary tokens      | `.regulation-card-token*`              | Literal “carton” glyphs — keep `card` in the name                          |
| Overview config height   | `.overview-config-card` on `.ds-panel` | Layout helper on family **C**, not a card system                           |

### Rules

1. **No new one-off “card” CSS** for selection or content chrome — reuse A / B / C.
2. **B** owns selection visuals exclusively via `.ds-selectable-tile` + `data-selected="true"` (brand border + tint tokens). Page classes may layout content only — **never** re-color selection (no hard-coded blues).
3. **A** is the checkbox option tile, including a simple entity (crest + name) chosen inside a selection form or dialog. **B** is the rich entity tile in a list or grid (Teams page, topology, draw master, qualif/prog rows) and has no check glyph. On **A**, `layout="inline"` is for an entity or option rendered on one line (the check is vertically centered). `layout="stacked"` (the default) applies as soon as there is a description or other multi-line content (the check stays on the first line).
4. **C** — no panel-in-panel card farm; prefer Group + proximity for clustering.
5. Prefer the `__tile` suffix for family **B** page classes (pilots: topology, draw master, qualification rows). Remaining `__card` names are debt to rename when the file is already open.
6. List rows with checkboxes (e.g. roster members) are **not** family B — use row layout + checkbox; do not fake tile selection chrome.

### Selectable tile (family B) recipe

- Canonical: `foundations/selectable-tile.css` (`.ds-selectable-tile`).
- React: `SelectableTile` sets `data-selected` and optional `tone="error"` (`data-tone="error"` only — no injected layout). Page classes supply triggers, chevrons, and panels.
- Compose: `className="<page-layout>"` + `selected` prop, or manual `ds-selectable-tile` + `data-selected="true|false"`.
- Hover / selected recipes live only in the foundation file (brand default; `[data-tone='error'][data-selected='true']` uses destructive error chrome, never brand).
- Hygiene audit: `npm run tile:check` (not a CI gate — see `playup-web-quality.mdc`).

#### Tuile repliable (B)

Structure qualification, progression, and draw **previous runs** share one anatomy (implemented inline per dialog today):

- **Container** — `.ds-selectable-tile` with `data-selected="true"` when open; optional `data-tone="error"` for cancelled / obsolete history (base chrome at rest, destructive tint when open).
- **Trigger** — `<button class="ds-selectable-tile__trigger">` inside a heading (`h5`), with `aria-expanded` and `aria-controls` pointing at the panel id; chevron `.ds-selectable-tile__chevron` at the end (`aria-hidden`), rotates when open. Draw **previous runs** wrap title + status in `.structure-draw-previous__lead` (flex wrap); badges live in `.structure-draw-previous__meta` (right cluster inside the lead); chevron is a sibling of the lead, top-right (`align-self: flex-start`).
- **Panel** — sibling block inside the tile (page class e.g. `structure-draw-previous__panel`), shown only when open; page CSS handles padding and entry animation (`prefers-reduced-motion: reduce` disables animation). No header/panel separator on draw previous runs.
- **Focus** — focus ring on the tile via `.ds-selectable-tile:has(.ds-selectable-tile__trigger:focus-visible)`; trigger itself has no box-shadow (avoids clipping under `overflow: hidden`). Error tone when open: focus uses the halo only (no extra inset ring).
- **Retired runs (draw)** — page applies light `opacity` (~0.85) on the whole error tile, including when open; hover and focus-visible return to opacity 1. Open state uses a single 1px error border and light error tint (no stacked inset ring). Prefer `variant="outline"` badges in the header meta cluster. Do not use brand selection on `tone="error"` tiles.
- **Debt** — extract a shared `DisclosureTile` and migrate Qual / Prog / Draw in a follow-up (not required for parity).

## Attention rows (two models — do not merge)

|       | `AttentionRow` (DS)                  | `AttentionSituationRow` (Shell)          |
| ----- | ------------------------------------ | ---------------------------------------- |
| Role  | D9 Lab / Match Hub count+icon recipe | Product triage from GET `/attention`     |
| Where | Overview Lab, MatchHub needs-result  | AttentionDrawer + Vue d’ensemble preview |

**Functional errors (V1 Structure / Tirage / Placement):** product surfaces use `Alert` / `Status` / PageHead note / Topology / dialog Incomplete — mapped by `functionalProblemPresentation`. Do **not** reuse Lab `AttentionRow` specimens as the product error pattern, and do **not** absorb construction blockers into AttentionDrawer (Q1).

## Form stack

Product forms (e.g. Teams identity dialogs) use:

`Field`, `TextInput`, `InputNumber`, `Select`, `Upload`, `ColorPicker`, `Alert`,
`Switch`, `SwitchPanel`, `ChoiceTile`, `ToggleButtonGroup`.

Logo identity uses the DS **Upload** picture-card via `pages/teams/LogoMediaField` (feature adapter). Do not reintroduce a crest+file-row chrome in product forms.

Do not reintroduce raw `<input>` / `<select>` chrome for those flows.

## Shell

`shell/` is Play’Up-local chrome. It consumes the DS; it does not redefine tokens.

## Shared `src/index.css`

Global reset + shared admin chrome classes only. **No second token ladder.**

Token sheets are imported for early paint; product foundations still load via Shell / Lab / Accueil.

Admin-local literals (page max-width/pad, mono, 140ms transitions) stay inlined until those surfaces leave this file. See [page-migration.md](./page-migration.md).

### Capsule / circle geometry

Fully rounded ends (`border-radius: 999px`) stay **local** where needed (progress tracks, circular swatches/avatars, Status `shape="pill"`, live dots). Geometry tokens intentionally have **no** shared product `--radius-pill`.

## Icons

- Core (`src/DesignSystem/web/src/icons/`): `Icon.tsx`, `coreIcons.tsx`, `toastIcons.tsx` (package `@myclub/design-system`).
- Play'Up product sets (`src/playup-ui/icons/`): `contentIcons.tsx`, `shellIcons.tsx`, `metaIcons.tsx`.
- Pages and shell **must not** import `lucide-react` directly; add a named wrapper when a glyph is missing.
- `design-lab/` may still import Lucide for playground specimens (prefer wrappers when they already exist).
- Naming & placement rules: [conventions.md](./conventions.md) · Cursor rule `09-icons`.

## Related

- [conventions.md](./conventions.md)
- [page-migration.md](./page-migration.md)
- [i18n.md](./i18n.md)
- Notion Identité visuelle

## Guardrails (lint)

`npm run lint:css` (CI) enforces the token API:

| Rule                                                                   | Scope                                                               | Escape hatch                                                                            |
| ---------------------------------------------------------------------- | ------------------------------------------------------------------- | --------------------------------------------------------------------------------------- |
| No hex, no `rgb()` / `hsl()` / `oklch()`…                              | everywhere except `DesignSystem/web/src/palettes/` and `app-theme/` | `stylelint-disable-next-line color-no-hex -- reason` (color picker spectrum only today) |
| No `color-mix()`                                                       | `pages/`, `shell/`                                                  | `stylelint-disable-next-line function-disallowed-list -- reason`                        |
| No `font-size` in px                                                   | everywhere                                                          | SVG text in viewBox units, with a reason                                                |
| `font-size` is a `--text-*` role (or `calc`/`clamp` of one, `em`, `%`) | `pages/`, `shell/`                                                  | crest initials that scale with the crest box, with a reason                             |
| No `999px` radius → `--radius-round`                                   | everywhere                                                          | none                                                                                    |

`scripts/css-spacing-audit.mjs` lists raw `gap` / `padding` / `margin` lengths in pages and shell (report only; `npm run css:spacing` is the strict mode to switch on in CI once the backlog is cleared). Remaining items are sub-4px optical offsets and icon-size `calc()`.

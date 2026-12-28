# Page migration — legacy classes → Design System + i18n

Checklist applied when reworking an organizer page. Pilot: `NotFoundPage`.

Do **not** big-bang migrate all pages. Apply this list when a product task already touches the page.

## Checklist

1. **Strings** — every new or touched user-facing string goes through `useTranslation` / `t()` (`common`, `shell`, `enums`, `actions`, `matches`, `draw`, `overview`, `structure`, `home`, `competitions`, `errors`). Prefer **wire codes → i18n** (`source`, `nextActionCode`, `blockers`, ProblemDetails `code`). See [i18n.md](./i18n.md).
2. **Visual** — replace legacy classes (`.btn`, `.card`, `.page`, …) with Design System foundations (`.ds-btn`, `.ds-group`, `.ds-heading`, …) under `.ds-root` (already provided by the Shell).
3. **Layout** — prefer `.shell-page` (narrow) or reuse foundations; co-locate `PageName.css` only for page-specific rules that cannot live in foundations.
4. **Data** — use `queryKeys` from `src/queryKeys.ts` for all `useQuery` / `invalidateQueries` keys.
5. **Tests** — wrap with `renderWithI18n`; assert accessible names in French (product locale).
6. **Retire legacy classes** — delete unused classes from `src/index.css` only when **no** remaining page references them.

## `index.css`

`src/index.css` holds the global reset and the legacy chrome still used by unmigrated pages (`.page`, `.button-row`, …). Visual tokens come from `DesignSystem/web/src/tokens/*` only.

## Retired token aliases

**SoT:** `DesignSystem/web/src/tokens/*` on `:root` + `.ds-root`.

| Previous name                            | Replacement                              | Where                     |
| ---------------------------------------- | ---------------------------------------- | ------------------------- |
| `--text-caption`                         | `--text-label`                           | pages / index             |
| `--space-xs/sm/md`                       | `--space-8/12/16`                        | index                     |
| `--space-2xs`                            | `--space-4`                              | index                     |
| `--space-lg`                             | `--space-24`                             | index                     |
| `--space-2xl`                            | `--space-48`                             | index                     |
| `--radius-sm`                            | `--radius-control`                       | index + Structure dialogs |
| `--radius-md`                            | `--radius-panel`                         | index + Structure dialogs |
| `--radius-lg`                            | `--radius-overlay`                       | index                     |
| `--color-bg` / `--color-surface` / …     | `--bg` / `--surface` / …                 | index + pages             |
| `--color-text` / `--color-muted`         | `--text` / `--text-muted`                | index + pages             |
| `--color-border`                         | `--border`                               | index + pages             |
| `--color-danger` / `--color-warning` / … | `--danger` / `--warning` / …             | index + pages             |
| `--font-size-sm`                         | `--text-meta`                            | Structure hub / prefs     |
| `--color-text-muted`                     | `--color-text-secondary`                 | Structure / schematic     |
| `--space-2` / `--space-6` / `--space-10` | `--space-4` / `--space-8` / `--space-12` | forms.css + Structure hub |
| `--font-weight-medium`                   | `--font-weight-semibold`                 | Structure hub             |
| `--line-height-body`                     | `--leading-normal`                       | Structure dialogs         |
| `--color-border-subtle`                  | `--color-border`                         | Match pages               |
| `--color-focus-ring` / `--color-accent`  | `--color-focus`                          | phase-schematic           |
| `--color-text-tertiary`                  | `--color-text-secondary`                 | phase-schematic           |

`--team-crest-fill` stays as a local CSS custom property set by `playup-ui/TeamCrest.tsx` (`primaryColor`), with `currentColor` fallback — not a token.

Do not reintroduce the previous names. New CSS uses only the replacement tokens.

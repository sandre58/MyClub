# Audit before PR

Assist preparing a pull request. This is **not** a second CI — recommend the right local checks; do not claim to replace GitHub Actions.

## Steps

1. Inspect the current diff (staged + unstaged) and list impacted areas (Domain / Application / Infrastructure / Host / TestKit / Development / web / docs / migrations).
2. Check architectural boundaries against `architecture.mdc` (Host ↛ Development/TestKit; TestKit ↛ Infra; etc.). Flag violations; do not “fix” silently unless asked.
3. Check source comments against `documentation.mdc` (English; no Notion/history/V1 framing).
4. If Play’Up web is touched: remind data path (`api.ts`, `queryKeys.ts`, TanStack Query; see `playup-web-quality.mdc`) and suggest the web checks from `AGENTS.md` (**Checks before a push**), including the design system ones if `src/DesignSystem/web` is touched.
5. If .NET is touched, suggest the backend checks from the same section.
6. If Host HTTP contracts or SPA types change: point at `docs/guides/http-api-contract.md` and flag contract drift.
7. If EF migrations are added/changed: point at `docs/guides/local-persistence.md` and note migration review.
8. If Markdown or Cursor rules are touched, or files moved, renamed or deleted: suggest the Markdown link check from `AGENTS.md` (**Checks before a push**).
9. Tests: are behaviour/regression tests present or missing for the change? Prefer TestKit for Domain/Application situations.
10. Summarize: ready / not ready, with a short checklist and exact commands to run. If asked to create or draft a PR: **English**, professional title and body; fill `.github/PULL_REQUEST_TEMPLATE.md`. Check the title with `bash .github/scripts/verify-pr-title.sh "<title>"` (`documentation.mdc`, **Public docs language**).

## Do not

- Re-run the entire CI matrix as a substitute for GitHub.
- Lecture on clean code or on the messages of individual commits — conventions live in CONTRIBUTING / `.gitmessage`.
- Expand scope beyond the diff.

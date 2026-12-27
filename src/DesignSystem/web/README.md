# @myclub/design-system

Application-agnostic web design system shared by MyClub apps: tokens, a
default palette (light / dark), generic CSS foundations (`.ds-*`), React
primitives, core icons and the theme runtime. It contains no product
vocabulary, brand, routing, i18n or API code.

## Use it in an app

1. Depend on it through npm workspaces (root `package.json`):
   `"@myclub/design-system": "*"`.
2. Styles, in this order (use [CSS cascade layers](https://developer.mozilla.org/en-US/docs/Web/CSS/@layer) so product CSS does not fight the design system):

   ```css
   @layer app-base, ds, theme, recipes, pages;

   @import './app-base.css' layer(app-base);
   @import '@myclub/design-system/index.css' layer(ds); /* tokens, default palette, foundations */
   @import './app-theme/index.css' layer(theme); /* brand + chrome primitives, font */
   @import './app-ui/index.css' layer(recipes); /* the app's own recipes (own class prefix) */
   ```

   Play'Up uses the layer names `playup-base`, `ds`, `theme`, `recipes`, and `pages` — see Play'Up `docs/design-system.md`.

   An app theme overrides `--primitive-brand*`, `--primitive-focus`,
   `--primitive-on-brand`, `--primitive-chrome*` and `--font-sans`; it never
   redefines `--color-*` roles.

3. Runtime (`main.tsx`):

   ```tsx
   import {
     configureLinkRenderer,
     configureThemeStorage,
     initTheme,
   } from '@myclub/design-system';

   configureThemeStorage('myapp:theme');
   configureLinkRenderer(renderRouterLink); // ({ to, className, children }) => <Link …/>
   initTheme();
   ```

   Built-in chrome copy (close, clear, steppers, reorder move controls,
   color-picker sliders, …) comes
   from English defaults or from `LabelsProvider` /
   `configureDesignSystemLabels`. Per-component props such as `closeLabel` still
   override individual strings. Components also take app content as props
   (`WaitMark mark`, `Upload fallback`).

4. Contrast: run `paletteContrastChecks` from `@myclub/design-system/testing`
   on the resolved app theme (see Play'Up `src/app-theme/theme.contrast.test.ts`).

## Entry points

| Import                          | Content                                                                            |
| ------------------------------- | ---------------------------------------------------------------------------------- |
| `@myclub/design-system`         | Components, hooks, stores, icons, theme runtime                                    |
| `@myclub/design-system/*.css`   | `index.css` (everything), or a single `palettes/`, `tokens/`, `foundations/` sheet |
| `@myclub/design-system/testing` | Node-only test helpers (contrast contract, CSS file access)                        |

Sources are consumed directly by Vite and TypeScript (no build step).

### Source layout

- `src/foundations/forms.css` — barrel import for form control recipes;
  `src/foundations/forms/*.css` — one sheet per component (same cascade order
  as the former monolith).
- `src/hooks/` — shared React hooks (`useDismissLayer`, `usePresence`, …).
- `src/overlayPlacement.ts` — anchored overlay placement + listener wiring
  (Popover, Select, Tooltip). `src/overlayZIndex.ts` mirrors `tokens/layer.css`
  for inline `zIndex`; CSS uses `--z-index-*` on portaled surfaces.
- `src/stores/` — module stores (`toastStore`, `tooltipStore`).

## Checks

```bash
npm run format:check
npm run lint
npm run lint:css
npm run typecheck
npm run test:run
```

Contracts: `src/boundary.contract.test.ts` (no import outside the package
except `react`, `react-dom`, `lucide-react`), `src/foundations/contrast.contract.test.ts`
(default palette, WCAG AA). Guidelines: Play'Up `docs/design-system.md`.

## Visual Studio

The package appears in `MyClub.slnx` (folder **src/DesignSystem**) through
[`MyClub.DesignSystem.Web.esproj`](MyClub.DesignSystem.Web.esproj) (JavaScript
SDK). It only shows the files: no dev server, no build output, and
`dotnet build` never runs npm. To see changes, run Play'Up (**PlayUp Host +
Web** profile): Vite reloads the package sources directly. The local
`Directory.Build.props` is intentionally empty to keep the repo .NET props
away from the esproj.

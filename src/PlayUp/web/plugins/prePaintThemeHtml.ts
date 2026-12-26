import type { Plugin } from 'vite';
import {
  createPrePaintThemeInlineScript,
  prePaintDarkFallbackCss,
} from '../../../DesignSystem/web/src/theme/prePaintThemeSnippet.ts';

const PLAYUP_THEME_STORAGE_KEY = 'playup:theme';

/**
 * Injects blocking head markup so the first paint respects stored / system theme
 * before the module bundle runs initTheme().
 */
export function prePaintThemeHtmlPlugin(): Plugin {
  return {
    name: 'playup-pre-paint-theme',
    transformIndexHtml: {
      order: 'pre',
      handler() {
        return [
          {
            tag: 'style',
            attrs: { id: 'theme-pre-paint' },
            children: prePaintDarkFallbackCss(),
            injectTo: 'head-prepend',
          },
          {
            tag: 'script',
            children: createPrePaintThemeInlineScript(PLAYUP_THEME_STORAGE_KEY),
            injectTo: 'head-prepend',
          },
        ];
      },
    },
  };
}

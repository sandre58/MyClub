import { readFileSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import {
  createPrePaintThemeInlineScript,
  prePaintDarkFallbackCss,
} from '../../../DesignSystem/web/src/theme/prePaintThemeSnippet.ts';
import { describe, expect, it } from 'vitest';
import { prePaintThemeHtmlPlugin } from './prePaintThemeHtml.ts';

describe('prePaintThemeHtmlPlugin', () => {
  it('registers head-prepend style and blocking script for PlayUp storage key', () => {
    const plugin = prePaintThemeHtmlPlugin();
    const transform = plugin.transformIndexHtml;
    expect(transform).toBeDefined();

    expect(typeof transform).toBe('object');
    if (typeof transform !== 'object' || transform === null) {
      return;
    }

    const tags = transform.handler.call(
      plugin,
      '<html><head></head><body></body></html>',
      {
        path: '/index.html',
        filename: 'index.html',
        server: undefined as never,
        bundle: undefined,
        chunk: undefined,
      },
    );

    expect(tags).toEqual([
      {
        tag: 'style',
        attrs: { id: 'theme-pre-paint' },
        children: prePaintDarkFallbackCss(),
        injectTo: 'head-prepend',
      },
      {
        tag: 'script',
        children: createPrePaintThemeInlineScript('playup:theme'),
        injectTo: 'head-prepend',
      },
    ]);
  });

  it('source index.html stays minimal (injection is build-time)', () => {
    const webRoot = path.dirname(fileURLToPath(import.meta.url + '/..'));
    const html = readFileSync(path.join(webRoot, 'index.html'), 'utf8');
    expect(html).not.toContain('theme-pre-paint');
  });
});
